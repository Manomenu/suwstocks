import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { RESEARCH } from "../../e2e/tags";

type Schemas = components["schemas"];

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";
const WHILE_RESEARCHING = { timeout: 30_000 };
const SESSIONS = 95;
const CALM = 0.3;
const CALM_DROP = -4;
const LATER_RISE = 5;
const JUMPY = 3;
const JUMPY_DROP = -6;
const MARKET_SWING = 0.5;
const OWN_SWING = 1;
const BETA = 2;
const ABOVE_THE_LINE = -3.5;
const BELOW_THE_LINE = -2.5;
const MARKET_FALL = -5;

test.describe.configure({ mode: "serial" });

function weekdays(count: number): string[] {
    const days: string[] = [];
    const day = new Date();
    day.setUTCHours(0, 0, 0, 0);
    while (days.length < count) {
        day.setUTCDate(day.getUTCDate() - 1);
        if (day.getUTCDay() !== 0 && day.getUTCDay() !== 6) days.unshift(day.toISOString().slice(0, 10));
    }
    return days;
}

const DAYS = weekdays(SESSIONS);
const DROP_DAY = DAYS[SESSIONS - 15] ?? "";
const RISE_DAY = DAYS[SESSIONS - 5] ?? "";
const JUMPY_DAY = DAYS[SESSIONS - 8] ?? "";
const ABOVE_DAY = DAYS[SESSIONS - 12] ?? "";
const BELOW_DAY = DAYS[SESSIONS - 8] ?? "";
const MARKET_DAY = DAYS[SESSIONS - 4] ?? "";

async function seed(page: Page, ticker: string, changes: (day: string, index: number) => number): Promise<void> {
    let close = 100;
    const closes = DAYS.map((date, index) => {
        close = close * (1 + changes(date, index) / 100);
        return { date, adjClose: Number(close.toFixed(4)) };
    });
    const response = await page.request.post(`${TWIN}/tiingo/twin/prices`, { data: { ticker, closes } });
    expect(response.ok()).toBe(true);
}

async function done(page: Page, action: Schemas["ActionName"], data: object, agent = false): Promise<Schemas["JournalEntry"]> {
    const response = await page.request.post(`/api/actions/${action}`, { data, headers: agent ? { Actor: "agent" } : {} });
    expect(response.ok(), await response.text()).toBe(true);
    return (await response.json()) as Schemas["JournalEntry"];
}

async function withThesis(page: Page, ticker: string, name: string): Promise<void> {
    await done(page, "add-company", { ticker, name });
    await done(page, "change-thesis", {
        company: ticker,
        sentence: `${name} sprzedaje narzędzia sieciom budowlanym.`,
        assumptions: [
            {
                change: "add",
                draft: {
                    kind: "must-happen",
                    claim: "Sieci budowlane zostają przy narzędziach spółki",
                    watch: { event: "contract" },
                    threshold: "utrata dwóch dużych sieci",
                    horizon: "do końca 2027",
                },
            },
        ],
    });
}

async function researched(page: Page, ticker: string, button: string): Promise<void> {
    await page.getByRole("button", { name: button, exact: true }).click();
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as { ticker: string; state: string }[];
            return runs.find((run) => run.ticker === ticker)?.state;
        }, WHILE_RESEARCHING)
        .toBe("finished");
}

function events(page: Page): Locator {
    return page.getByRole("region", { name: text.knowledge.title, exact: true }).getByRole("listitem");
}

function moveThreads(page: Page): Locator {
    return page.getByRole("region", { name: text.threads.title, exact: true }).getByRole("article", { name: /^Ruch kursu /u });
}

test.afterAll(async ({ request }) => {
    await request.delete(`${TWIN}/tiingo/twin/prices`);
});

test(
    "AC-thesis-threads-22 AC-thesis-threads-23 AC-thesis-threads-24: research of a company with a thesis turns each unusual price move into a judged event with its cause or none, and does not judge it again",
    RESEARCH,
    async ({ page }) => {
        await seed(page, "SPY", () => 0);
        await seed(page, "MRRW", (day, index) => {
            if (day === DROP_DAY) return CALM_DROP;
            if (day === RISE_DAY) return LATER_RISE;
            return index % 2 === 0 ? CALM : -CALM;
        });
        await withThesis(page, "MRRW", "Merrow Tools");
        await done(
            page,
            "record-event",
            {
                company: "MRRW",
                kind: "contract",
                title: "Sieć Hartwell rezygnuje z narzędzi Merrow",
                occurredOn: DROP_DAY,
                source: {
                    url: `https://example.com/hartwell-${DROP_DAY}`,
                    kind: "announcement",
                    title: "Komunikat Hartwell",
                    publishedOn: DROP_DAY,
                },
            },
            true,
        );
        await page.goto("/spolki/MRRW");

        await researched(page, "MRRW", "Zbadaj spółkę");

        await expect(moveThreads(page)).toHaveCount(2);
        for (const day of [DROP_DAY, RISE_DAY]) {
            await expect(moveThreads(page).filter({ hasText: day }).first()).toBeVisible();
        }
        await expect(page.getByRole("article", { name: `Ruch kursu ${DROP_DAY}`, exact: true })).toContainText(
            text.threads.verdicts.pressures,
        );
        await expect(page.getByRole("article", { name: `Ruch kursu ${RISE_DAY}`, exact: true })).toContainText(
            text.threads.verdicts.supports,
        );
        const drop = events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] }).filter({ hasText: "Kurs -4,0%" });
        await expect(drop).toContainText(text.knowledge.cause("Sieć Hartwell rezygnuje z narzędzi Merrow"));
        const rise = events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] }).filter({ hasText: "Kurs +5,0%" });
        await expect(rise).toContainText(text.knowledge.noCause);

        await researched(page, "MRRW", "Zbadaj ponownie");

        await page.reload();
        await expect(moveThreads(page)).toHaveCount(2);
        await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(2);
    },
);

test(
    "AC-thesis-threads-24: a drop larger than any of the calm company's but ordinary among its own jumpy days is not an unusual move",
    RESEARCH,
    async ({ page }) => {
        await seed(page, "SPY", () => 0);
        await seed(page, "KSTL", (day, index) => (day === JUMPY_DAY ? JUMPY_DROP : index % 2 === 0 ? JUMPY : -JUMPY));
        await withThesis(page, "KSTL", "Kestrel Labs");
        await page.goto("/spolki/KSTL");

        await researched(page, "KSTL", "Zbadaj spółkę");

        await page.reload();
        await expect(page.getByRole("region", { name: text.knowledge.title, exact: true })).toBeVisible();
        await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(0);
        await expect(moveThreads(page)).toHaveCount(0);
    },
);

test(
    "AC-thesis-threads-24: beyond what the S&P 500 explains through the company's beta, a move of more than three typical swings is unusual, one of less is not, and a fall twice the market's in a company that moves twice as much is not",
    RESEARCH,
    async ({ page }) => {
        const market = (day: string, index: number): number =>
            day === MARKET_DAY ? MARKET_FALL : index % 2 === 0 ? MARKET_SWING : -MARKET_SWING;
        const own = (index: number): number => (index % 4 < 2 ? OWN_SWING : -OWN_SWING);
        await seed(page, "SPY", market);
        await seed(page, "TRNW", (day, index) => {
            if (day === ABOVE_DAY) return BETA * market(day, index) + ABOVE_THE_LINE;
            if (day === BELOW_DAY) return BETA * market(day, index) + BELOW_THE_LINE;
            if (day === MARKET_DAY) return BETA * MARKET_FALL;
            return BETA * market(day, index) + own(index);
        });
        await withThesis(page, "TRNW", "Tern Works");
        await page.goto("/spolki/TRNW");

        await researched(page, "TRNW", "Zbadaj spółkę");

        await page.reload();
        await expect(page.getByRole("article", { name: `Ruch kursu ${ABOVE_DAY}`, exact: true })).toBeVisible();
        await expect(moveThreads(page)).toHaveCount(1);
        await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(1);
    },
);
