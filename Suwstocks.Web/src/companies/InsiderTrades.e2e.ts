import { expect, type Locator, type Page, test } from "@playwright/test";

import { EVIDENCE, act, done } from "../../e2e/actions";
import { addCompany, claudeResearches, researchEnded, TWIN } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

const TICKER = "HTHB";
const CIK = 9000032;
const { knowledge } = text;

function daysAgo(days: number): string {
    const day = new Date();
    day.setUTCDate(day.getUTCDate() - days);
    return day.toISOString().slice(0, 10);
}

interface Transaction {
    date: string;
    code: string;
    shares: number;
    price: number | null;
}

async function filed(
    page: Page,
    accession: string,
    filedOn: string,
    insider: string,
    who: { isDirector: boolean; officerTitle: string | null },
    planned: boolean,
    transactions: Transaction[],
): Promise<void> {
    const response = await page.request.post(`${TWIN}/sec/twin/insider-filings`, {
        data: { cik: CIK, accession, filedOn, insider, ...who, planned, transactions },
    });
    expect(response.ok(), await response.text()).toBe(true);
}

function management(page: Page): Locator {
    return page
        .getByRole("region", { name: knowledge.title, exact: true })
        .getByRole("region", { name: knowledge.management, exact: true })
        .getByRole("region", { name: knowledge.insiderTrades, exact: true })
        .getByRole("listitem");
}

function events(page: Page): Locator {
    return page
        .getByRole("region", { name: knowledge.title, exact: true })
        .getByRole("region", { name: knowledge.parts.events, exact: true })
        .getByRole("listitem");
}

const OFFICER = { isDirector: false, officerTitle: "Chief Financial Officer" };
const DIRECTOR = { isDirector: true, officerTitle: null };

test.afterAll(async ({ request }) => {
    await request.delete(`${TWIN}/sec/twin/insider-filings`);
});

test("AC-company-knowledge-37: a research records by itself only the insiders' own buys and sales from their filings of the last month up to the research day, shows them at management and on the events, and records a filing once", async ({
    page,
}) => {
    const sold = daysAgo(4);
    await filed(page, "0009000032-26-000001", daysAgo(3), "Moss Hana", OFFICER, false, [
        { date: daysAgo(4), code: "S", shares: 1000, price: 10 },
        { date: sold, code: "S", shares: 3000, price: 20 },
        { date: sold, code: "F", shares: 500, price: 20 },
    ]);
    await filed(page, "0009000032-26-000002", daysAgo(5), "Hale Ian", DIRECTOR, false, [
        { date: daysAgo(6), code: "P", shares: 500, price: 8 },
    ]);
    await filed(page, "0009000032-26-000003", daysAgo(2), "Reed Ola", DIRECTOR, true, [
        { date: daysAgo(3), code: "S", shares: 9000, price: 21 },
    ]);
    await filed(page, "0009000032-26-000004", daysAgo(2), "Vale Tom", OFFICER, false, [
        { date: daysAgo(3), code: "A", shares: 2000, price: null },
        { date: daysAgo(3), code: "M", shares: 400, price: 5 },
        { date: daysAgo(3), code: "G", shares: 100, price: null },
    ]);
    await filed(page, "0009000032-26-000005", daysAgo(45), "Moss Hana", OFFICER, false, [
        { date: daysAgo(46), code: "S", shares: 700, price: 15 },
    ]);

    await filed(page, "0009000032-26-000006", daysAgo(-2), "Moss Hana", OFFICER, false, [
        { date: daysAgo(-2), code: "P", shares: 300, price: 12 },
    ]);

    await addCompany(page, TICKER);
    await page.goto(`/companies/${TICKER}?tab=knowledge`);

    await expect(management(page)).toHaveText([
        `${daysAgo(4)}Moss Hana, Chief Financial Officer: sold 4,000 shares at $17.50 on average`,
        `${daysAgo(6)}Hale Ian, director: bought 500 shares at $8.00 on average`,
    ]);
    const trades = events(page).filter({ hasText: knowledge.eventKinds["insider-trade"] });
    await expect(trades).toHaveCount(2);
    for (const trade of await trades.all()) {
        await expect(trade.getByRole("link")).toHaveText(new RegExp(`^${knowledge.sourceKinds.regulator}, `, "u"));
        await expect(trade.getByRole("link")).toHaveAttribute("href", /\/Archives\/edgar\/data\/9000032\/\d+\/xslF345X06\/form4\.xml$/u);
        await trade.getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
        await expect(trade).toContainText(`${knowledge.explanation}: Table of non-derivative transactions:`);
    }

    const byResearcher = await act(page, "record-event", {
        company: TICKER,
        kind: "insider-trade",
        title: "Moss Hana",
        occurredOn: sold,
        source: { url: "https://example.com/insider", kind: "press", title: "Insider", publishedOn: sold, evidence: EVIDENCE },
    });
    expect(byResearcher.status()).toBe(422);
    expect(((await byResearcher.json()) as { code: string }).code).toBe("kind-collected-by-code");

    const lawsuit = await done(page, "record-event", {
        company: TICKER,
        kind: "legal",
        title: "Pozew",
        occurredOn: sold,
        source: { url: "https://example.com/lawsuit", kind: "press", title: "Pozew", publishedOn: sold, evidence: EVIDENCE },
    });
    const bySplit = await act(page, "split-event", {
        event: lawsuit.subject?.id,
        sources: [],
        kind: "insider-trade",
        title: "Moss Hana",
        occurredOn: sold,
    });
    expect(bySplit.status()).toBe(422);
    expect(((await bySplit.json()) as { code: string }).code).toBe("kind-collected-by-code");

    const again = await act(page, "record-insider-trade", {
        company: TICKER,
        source: { url: "https://example.com/form4", kind: "regulator", title: "SEC Form 4", publishedOn: daysAgo(3) },
        accession: "0009000032-26-000001",
        insider: "Moss Hana",
        role: "officer",
        direction: "sell",
        shares: 4000,
        tradedOn: sold,
        price: 17.5,
    });
    expect(again.ok(), await again.text()).toBe(true);

    await claudeResearches(TICKER);
    await researchEnded(page, TICKER);
    await page.reload();
    await expect(management(page)).toHaveCount(2);
    await expect(trades).toHaveCount(2);
});
