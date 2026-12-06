import { expect, type Page, test } from "@playwright/test";

import { researchEnded } from "../../e2e/research";
import { done, OWNER } from "../../e2e/actions";
import { historyOf } from "../../e2e/history";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";
const TICKER = "ASHF";
const SESSIONS = 150;
const CALM = 0.3;
const DROP = -5;
const WHILE_RESEARCHING = { timeout: 30_000 };

test.describe.configure({ mode: "serial", ...RESEARCH });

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
const ENDED_DAY = DAYS[SESSIONS - 60] ?? "";
const GOING_DAY = DAYS[SESSIONS - 45] ?? "";
const RECENT_DAY = DAYS[SESSIONS - 10] ?? "";

async function seed(page: Page, ticker: string, changes: (day: string, index: number) => number): Promise<void> {
    let close = 100;
    const closes = DAYS.map((date, index) => {
        close = close * (1 + changes(date, index) / 100);
        return { date, adjClose: Number(close.toFixed(4)) };
    });
    const response = await page.request.post(`${TWIN}/tiingo/twin/prices`, { data: { ticker, closes } });
    expect(response.ok()).toBe(true);
}

async function finished(page: Page, ticker: string): Promise<void> {
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as { ticker: string; state: string }[];
            return runs.find((run) => run.ticker === ticker)?.state;
        }, WHILE_RESEARCHING)
        .toBe("finished");
}

test.afterAll(async ({ request }) => {
    await request.delete(`${TWIN}/tiingo/twin/prices`);
});

test("AC-thesis-threads-31 AC-ontology-actions-19: accepting the first thesis starts research by itself that looks back 90 days, keeps going stories on the list, closes ended ones and says how many of each", async ({
    page,
}) => {
    await seed(page, "SPY", () => 0);
    await seed(page, TICKER, (day, index) => ([ENDED_DAY, GOING_DAY, RECENT_DAY].includes(day) ? DROP : index % 2 === 0 ? CALM : -CALM));
    await done(page, "add-company", { ticker: TICKER, name: "Ashford Pumps" }, OWNER);

    const accepted = await page.request.post("/api/actions/change-thesis", {
        data: {
            company: TICKER,
            sentence: "Ashford Pumps sprzedaje pompy wodociągom.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Wodociągi zostają przy pompach spółki",
                        watch: { event: "contract" },
                        threshold: "utrata dwóch dużych wodociągów",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
    });
    expect(accepted.ok(), await accepted.text()).toBe(true);
    await researchEnded(page, TICKER);
    await finished(page, TICKER);
    await page.goto("/");

    const entries = page.getByRole("list", { name: text.reading.entries, exact: true }).getByRole("listitem");
    const research = page.getByRole("listitem", { name: text.reading.entryLabel(TICKER, text.reading.research), exact: true });
    await expect(research).toContainText(text.reading.lookedBack(90, 2, 1));
    await expect(entries.filter({ hasText: `Ruch kursu ${GOING_DAY}` })).toHaveCount(1);
    await expect(entries.filter({ hasText: `Ruch kursu ${RECENT_DAY}` })).toHaveCount(1);
    await expect(entries.filter({ hasText: `Ruch kursu ${ENDED_DAY}` })).toHaveCount(0);

    await page.goto(`/spolki/${TICKER}`);
    const started = (await historyOf(page)).filter({ hasText: text.journal.actions["research-company"] });
    await expect(started.first()).toContainText(text.journal.actors["owner-via-agent"]);
});
