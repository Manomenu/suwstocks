import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { EVIDENCE, act, done, fresh } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";
import { text } from "../text/text";

type Schemas = components["schemas"];

const READ_ON = "2026-12-18";
const LOW = 455_200_000;
const HIGH = 470_100_000;
const WORDS = "Revenue of $461.8 million in 2026, from 9 analysts";

const PERIODS: Schemas["ConsensusPeriod"][] = [
    {
        period: "2026",
        ends: "2026-12-31",
        horizon: "fiscal-year",
        revenueAverage: 461_800_000,
        revenueLow: LOW,
        revenueHigh: HIGH,
        revenueAnalysts: 9,
        epsAverage: 2.95,
        epsLow: 2.88,
        epsHigh: 3.02,
        epsAnalysts: 10,
        epsAverage7DaysAgo: 2.95,
        epsAverage30DaysAgo: 2.93,
        epsAverage60DaysAgo: 2.85,
        epsAverage90DaysAgo: 2.81,
        epsUpLast7Days: 1,
        epsDownLast7Days: null,
        epsUpLast30Days: 5,
        epsDownLast30Days: 0,
    },
    {
        period: "2026-Q3",
        ends: "2026-09-30",
        horizon: "fiscal-quarter",
        revenueAverage: 113_500_000,
        revenueLow: 110_200_000,
        revenueHigh: 116_900_000,
        revenueAnalysts: 8,
        epsAverage: 0.71,
        epsLow: 0.66,
        epsHigh: 0.75,
        epsAnalysts: 9,
        epsAverage7DaysAgo: null,
        epsAverage30DaysAgo: null,
        epsAverage60DaysAgo: null,
        epsAverage90DaysAgo: 0.7,
        epsUpLast7Days: null,
        epsDownLast7Days: null,
        epsUpLast30Days: null,
        epsDownLast30Days: null,
    },
];

async function readConsensus(page: Page): Promise<{ ticker: string; url: string }> {
    const ticker = fresh();
    await addCompany(page, ticker);
    const url = `https://www.alphavantage.co/query?function=EARNINGS_ESTIMATES&symbol=${ticker}#read-${READ_ON}`;
    await done(page, "keep-consensus", { company: ticker, readOn: READ_ON, url, periods: PERIODS });
    return { ticker, url };
}

function analysts(ticker: string, url: string, change: Partial<Schemas["PromiseTargetInput"]> = {}, publishedOn = READ_ON) {
    return {
        company: ticker,
        author: { kind: "analysts", name: "Analysts' consensus" },
        words: WORDS,
        deadline: "2026-12-31",
        target: { indicator: "revenue", period: "2026", low: LOW, high: HIGH, ...change },
        source: {
            url,
            kind: "consensus",
            title: `Analysts' consensus of ${READ_ON}`,
            publishedOn,
            evidence: {
                kind: "explanation",
                words: "Fiscal year 2026: revenue average 461.8 million, from 455.2 to 470.1 million, 9 analysts.",
            },
        },
    };
}

function promiseOf(page: Page): Locator {
    return page
        .getByRole("region", { name: "Knowledge", exact: true })
        .getByRole("region", { name: "Promises", exact: true })
        .getByRole("listitem", { name: WORDS, exact: true });
}

test("AC-analyst-consensus-3: the consensus is an analysts' promise with its range, average and analysts, and it settles itself when the report gives the revenue", async ({
    page,
}) => {
    const { ticker, url } = await readConsensus(page);
    await done(page, "record-promise", analysts(ticker, url));

    await page.goto(`/companies/${ticker}?tab=knowledge`);
    const promise = promiseOf(page);
    await expect(promise).toContainText(`Analysts' consensus (${text.knowledge.authorKinds.analysts}) · said ${READ_ON} · by 2026-12-31`);
    await expect(promise).toContainText("Revenue · 2026: $455.2M–$470.1M");
    await expect(promise.getByText(text.knowledge.promiseStates.pending, { exact: true })).toBeVisible();

    await done(page, "record-observation", {
        company: ticker,
        indicator: "revenue",
        period: "2026",
        value: { number: 480_000_000 },
        source: {
            url: `https://example.com/${fresh(12)}`,
            kind: "filing",
            title: "10-K for 2026",
            publishedOn: "2027-02-20",
            evidence: EVIDENCE,
        },
    });
    await page.reload();
    await page.getByText(/^Settled: \d+$/u).click();
    await expect(promise.getByText(text.knowledge.promiseStates.above, { exact: true })).toBeVisible();
});

test("AC-analyst-consensus-4: the link of the consensus source opens the copy of the day it was read, every period with revenue and earnings per share, and a day the app has no copy of says so", async ({
    page,
}) => {
    const { ticker, url } = await readConsensus(page);
    await done(page, "record-promise", analysts(ticker, url));

    await page.goto(`/companies/${ticker}?tab=knowledge`);
    await promiseOf(page)
        .getByRole("link", { name: text.knowledge.source(text.knowledge.sourceKinds.consensus, READ_ON), exact: true })
        .click();

    await expect(page.getByRole("heading", { level: 1, name: text.consensus.title(READ_ON) })).toBeVisible();
    const revenue = page.getByRole("table", { name: text.consensus.revenue, exact: true });
    await expect(revenue.getByRole("row", { name: /^2026 2026-12-31 \$461\.8M \$455\.2M \$470\.1M 9$/u })).toBeVisible();
    await expect(revenue.getByRole("row", { name: /^2026-Q3 2026-09-30/u })).toBeVisible();
    const eps = page.getByRole("table", { name: text.consensus.eps, exact: true });
    await expect(eps.getByRole("row", { name: /^2026 2026-12-31 2\.95 2\.88 3\.02 10$/u })).toBeVisible();
    const moves = page.getByRole("table", { name: text.consensus.moves, exact: true });
    await expect(moves.getByRole("row", { name: /^2026 2\.95 2\.93 2\.85 2\.81 1 – 5 0$/u })).toBeVisible();

    await page.goto(`/companies/${ticker}/consensus/2026-12-17`);
    await expect(page.getByText(text.consensus.unknown, { exact: true })).toBeVisible();
});

test("AC-analyst-consensus-5: an analysts' promise whose period, range or day is not in the copy is refused and nothing changes", async ({
    page,
}) => {
    const { ticker, url } = await readConsensus(page);
    const refusals = [
        await act(page, "record-promise", analysts(ticker, url, { high: 480_000_000 })),
        await act(page, "record-promise", analysts(ticker, url, { period: "2027" })),
        await act(page, "record-promise", analysts(ticker, url, {}, "2026-12-17")),
        await act(page, "record-promise", { ...analysts(ticker, url), source: { ...analysts(ticker, url).source, kind: "press" } }),
    ];

    for (const refused of refusals) {
        expect(((await refused.json()) as { code: string }).code).toBe("consensus-not-in-copy");
    }
    const known = (await (await page.request.get(`/api/companies/${ticker}/knowledge`)).json()) as Schemas["CompanyKnowledge"];
    expect(known.promises).toEqual([]);
});
