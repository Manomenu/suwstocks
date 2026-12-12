import { expect, type Locator, type Page, test } from "@playwright/test";
import { EVIDENCE } from "../../e2e/actions";

import { clearPrices, seedPrices, weekdays } from "../../e2e/prices";
import { claudeResearches, researchEnded, researchFinished } from "../../e2e/research";
import type { components } from "../api/openapi";
import { text } from "../text/text";
import { RESEARCH } from "../../e2e/tags";

type Schemas = components["schemas"];

const SESSIONS = 320;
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
const JUMPY_QUARTER = 60;
const YOUNG_SESSIONS = 100;
const AFTER_THE_QUARTER = -6;

test.describe.configure({ mode: "serial", ...RESEARCH });

const DAYS = weekdays(SESSIONS);
const seed = (page: Page, ticker: string, changes: (day: string, index: number) => number) => seedPrices(page, ticker, DAYS, changes);
const DROP_DAY = DAYS[SESSIONS - 15] ?? "";
const RISE_DAY = DAYS[SESSIONS - 5] ?? "";
const JUMPY_DAY = DAYS[SESSIONS - 8] ?? "";
const ABOVE_DAY = DAYS[SESSIONS - 12] ?? "";
const BELOW_DAY = DAYS[SESSIONS - 8] ?? "";
const MARKET_DAY = DAYS[SESSIONS - 4] ?? "";
const AFTER_THE_QUARTER_DAY = DAYS[SESSIONS - 60] ?? "";

async function done(page: Page, action: Schemas["ActionName"], data: object, agent = false): Promise<Schemas["JournalEntry"]> {
    const response = await page.request.post(`/api/actions/${action}`, { data, headers: agent ? { Actor: "agent" } : {} });
    expect(response.ok(), await response.text()).toBe(true);
    return (await response.json()) as Schemas["JournalEntry"];
}

async function added(page: Page, ticker: string): Promise<void> {
    await done(page, "add-company", { ticker });
    await researchEnded(page, ticker);
}

async function withThesis(page: Page, ticker: string, name: string): Promise<void> {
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
    await researchFinished(page, ticker);
}

async function researched(page: Page, ticker: string): Promise<void> {
    await claudeResearches(ticker);
    await researchFinished(page, ticker);
}

function events(page: Page): Locator {
    return page.getByRole("region", { name: text.knowledge.title, exact: true }).getByRole("listitem");
}

function moveThreads(page: Page): Locator {
    return page.getByRole("region", { name: text.threads.title, exact: true }).getByRole("article", { name: /^Ruch kursu /u });
}

test.afterAll(async ({ request }) => {
    await clearPrices(request);
});

test("AC-thesis-threads-22 AC-thesis-threads-23 AC-thesis-threads-24: research of a company with a thesis, here one listed for 100 sessions only, turns each unusual price move into a judged event with its cause or none, and does not judge it again", async ({
    page,
}) => {
    await seed(page, "SPY", () => 0);
    await seedPrices(page, "MRRW", DAYS.slice(-YOUNG_SESSIONS), (day, index) => {
        if (day === DROP_DAY) return CALM_DROP;
        if (day === RISE_DAY) return LATER_RISE;
        return index % 2 === 0 ? CALM : -CALM;
    });
    await added(page, "MRRW");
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
                evidence: EVIDENCE,
            },
        },
        true,
    );

    await withThesis(page, "MRRW", "Merrow Tools");
    await page.goto("/spolki/MRRW?zakladka=watki");

    await expect(moveThreads(page)).toHaveCount(2);
    for (const day of [DROP_DAY, RISE_DAY]) {
        await expect(moveThreads(page).filter({ hasText: day }).first()).toBeVisible();
    }
    await expect(page.getByRole("article", { name: `Ruch kursu ${DROP_DAY}`, exact: true })).toContainText(text.threads.verdicts.pressures);
    await expect(page.getByRole("article", { name: `Ruch kursu ${RISE_DAY}`, exact: true })).toContainText(text.threads.verdicts.supports);
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    const drop = events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] }).filter({ hasText: "Kurs -4,0%" });
    await expect(drop).toContainText(text.knowledge.cause("Sieć Hartwell rezygnuje z narzędzi Merrow"));
    const rise = events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] }).filter({ hasText: "Kurs +5,0%" });
    await expect(rise).toContainText(text.knowledge.noCause);

    await researched(page, "MRRW");

    await page.reload();
    await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(2);
    await page.getByRole("tab", { name: new RegExp(`^${text.companies.tabNames.threads}`, "u") }).click();
    await expect(moveThreads(page)).toHaveCount(2);
});

test("AC-thesis-threads-24: a drop larger than any of the calm company's but ordinary among its own jumpy days is not an unusual move", async ({
    page,
}) => {
    await seed(page, "SPY", () => 0);
    await seed(page, "KSTL", (day, index) => (day === JUMPY_DAY ? JUMPY_DROP : index % 2 === 0 ? JUMPY : -JUMPY));
    await added(page, "KSTL");

    await withThesis(page, "KSTL", "Kestrel Labs");
    await page.goto("/spolki/KSTL?zakladka=wiedza");

    await expect(page.getByRole("region", { name: text.knowledge.title, exact: true })).toBeVisible();
    await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(0);
    await page.getByRole("tab", { name: new RegExp(`^${text.companies.tabNames.threads}`, "u") }).click();
    await expect(page.getByRole("region", { name: text.threads.title, exact: true })).toBeVisible();
    await expect(moveThreads(page)).toHaveCount(0);
});

test("AC-thesis-threads-24: beyond what the S&P 500 explains through the company's beta, a move of more than three typical swings is unusual, one of less is not, and a fall twice the market's in a company that moves twice as much is not", async ({
    page,
}) => {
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
    await added(page, "TRNW");

    await withThesis(page, "TRNW", "Tern Works");
    await page.goto("/spolki/TRNW?zakladka=watki");

    await expect(page.getByRole("article", { name: `Ruch kursu ${ABOVE_DAY}`, exact: true })).toBeVisible();
    await expect(moveThreads(page)).toHaveCount(1);
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    await expect(events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] })).toHaveCount(1);
});

test("AC-thesis-threads-24: a jumpy last quarter of a calm year does not make a larger drop after it look ordinary", async ({ page }) => {
    await seed(page, "SPY", () => 0);
    await seed(page, "YRLN", (day, index) => {
        if (day === AFTER_THE_QUARTER_DAY) return AFTER_THE_QUARTER;
        const swing = index >= SESSIONS - 60 - JUMPY_QUARTER && index < SESSIONS - 60 ? JUMPY : CALM;
        return index % 2 === 0 ? swing : -swing;
    });
    await added(page, "YRLN");

    await withThesis(page, "YRLN", "Yearling Labs");
    await page.goto("/spolki/YRLN?zakladka=wiedza");

    const moves = events(page).filter({ hasText: text.knowledge.eventKinds["price-move"] });
    await expect(moves).toHaveCount(1);
    await expect(moves).toContainText("Kurs -6,0%");
});
