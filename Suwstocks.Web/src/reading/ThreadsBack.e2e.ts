import { expect, type Page, test } from "@playwright/test";

import { clearPrices, seedPrices, weekdays } from "../../e2e/prices";
import { claudeResearches, researchFinished } from "../../e2e/research";
import { done, OWNER } from "../../e2e/actions";
import { historyOf } from "../../e2e/history";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const TICKER = "ASHF";
const SESSIONS = 150;
const CALM = 0.3;
const DROP = -5;

test.describe.configure({ mode: "serial", ...RESEARCH });

const DAYS = weekdays(SESSIONS);
const seed = (page: Page, ticker: string, changes: (day: string, index: number) => number) => seedPrices(page, ticker, DAYS, changes);
const ENDED_DAY = DAYS[SESSIONS - 60] ?? "";
const GOING_DAY = DAYS[SESSIONS - 45] ?? "";
const RECENT_DAY = DAYS[SESSIONS - 10] ?? "";

test.afterAll(async ({ request }) => {
    await clearPrices(request);
});

test("AC-thesis-threads-31 AC-ontology-actions-19 AC-interface-54: accepting the first thesis starts research by itself that looks back 90 days, keeps going stories on the list, closes ended ones, says how many of each, and the next research looks back no further than a month", async ({
    page,
}) => {
    await seed(page, "SPY", () => 0);
    await seed(page, TICKER, (day, index) => ([ENDED_DAY, GOING_DAY, RECENT_DAY].includes(day) ? DROP : index % 2 === 0 ? CALM : -CALM));
    await done(page, "add-company", { ticker: TICKER }, OWNER);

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
    await researchFinished(page, TICKER);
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

    await claudeResearches(TICKER);
    await researchFinished(page, TICKER);
    const runs = (await (await page.request.get("/api/research")).json()) as {
        ticker: string;
        state: { kind: string; lookedBack?: unknown };
    }[];
    expect(runs.find((run) => run.ticker === TICKER)?.state).toMatchObject({ kind: "finished", lookedBack: null });
});
