import { expect, test } from "@playwright/test";

import { done, EVIDENCE, fresh, OWNER } from "../../e2e/actions";
import { BASICS_CHECKED, basicsOf, daysAgo, LAST_YEAR, row, RULES, screen, seedReports } from "../../e2e/basics";
import { addHere, researchHere, scriptResearch, TWIN, type Run } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const { basics } = text;

const STEADY = Object.fromEntries([0, 1, 2, 3, 4, 5, 6].map((back) => [LAST_YEAR - back, 50_000_000 - back * 2_000_000]));

function reports(lastAnnual: number, quarterly: string) {
    return [
        { form: "10-K" as const, filingDate: `${lastAnnual + 1}-02-20` },
        { form: "10-K" as const, filingDate: `${lastAnnual - 1}-02-20` },
        { form: "10-K" as const, filingDate: `${lastAnnual - 3}-02-20` },
        { form: "10-Q" as const, filingDate: quarterly },
    ];
}

async function steadyCompany(page: import("@playwright/test").Page, ticker: string): Promise<void> {
    await seedReports(page, ticker, { diluted: STEADY, filings: reports(LAST_YEAR, daysAgo(20)) });
}

test("AC-investment-basics-2 AC-investment-basics-8 right after adding, before any research, the page shows every red flag with its answer, figures, period, place on the NYSE scale and study, and the list says how many flags", async ({
    page,
}) => {
    const ticker = fresh();
    await steadyCompany(page, ticker);
    await page.goto(`/companies/${ticker}`);

    await addHere(page);

    await expect(row(page, "share-issuance")).toContainText(
        `${basics.rules["share-issuance"]}${basics.verdicts["no-flag"]}${basics.issuance("+25.0%", String(LAST_YEAR - 5), String(LAST_YEAR))}`,
        BASICS_CHECKED,
    );
    await expect(row(page, "share-issuance")).toContainText(`${basics.position(38)} · ${basics.studies["share-issuance"]}`);
    await expect(row(page, "share-issuance").getByRole("meter", { name: basics.scale(38, 90, "+87.0%"), exact: true })).toBeVisible();
    await expect(screen(page)).toContainText(`${basics.flags(0)} · ${basics.afterReport("10-Q", "")}`);
    expect(((await (await page.request.get("/api/research")).json()) as Run[]).filter((run) => run.ticker === ticker)).toHaveLength(0);

    await page.goto("/companies");
    await expect(page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: ticker })).toContainText(
        basics.flags(0),
    );
});

test("AC-investment-basics-4 a missing number is no data with its reason, never an answer from an incomplete window", async ({ page }) => {
    const unknown = fresh();
    const short = fresh();
    await seedReports(page, short, {
        diluted: { [LAST_YEAR - 2]: 48_000_000, [LAST_YEAR - 1]: 49_000_000, [LAST_YEAR]: 50_000_000 },
        filings: [{ form: "10-K", filingDate: `${LAST_YEAR + 1}-02-20` }],
    });

    for (const ticker of [unknown, short]) {
        const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
        expect(added.ok(), await added.text()).toBe(true);
    }

    await page.goto(`/companies/${unknown}`);
    await expect(row(page, "share-issuance")).toContainText(basics.noData(basics.gaps["no-figures"]), BASICS_CHECKED);
    await expect(screen(page)).toContainText(`${basics.flags(0)} · ${basics.noReport}`);

    await page.goto(`/companies/${short}`);
    await expect(row(page, "share-issuance")).toContainText(basics.noData(basics.gaps["short-share-history"]), BASICS_CHECKED);
    await expect(row(page, "share-issuance")).not.toContainText(/%/u);
    await expect(row(page, "share-issuance").getByRole("meter")).toHaveCount(0);
});

test("AC-investment-basics-5 checking the flags spends nothing: no research starts and no model is asked", async ({ page }) => {
    const ticker = fresh();
    await steadyCompany(page, ticker);

    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await basicsOf(page, ticker);

    expect(((await (await page.request.get("/api/research")).json()) as Run[]).filter((run) => run.ticker === ticker)).toHaveLength(0);
    expect(JSON.stringify(await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json())).not.toContain(ticker);
    const sql = `select count(*) as calls from work_log where company = '${ticker}' and step = 'model-call'`;
    expect(await (await page.request.get(`/api/work-log?sql=${encodeURIComponent(sql)}`)).json()).toEqual([{ calls: 0 }]);
});

test("AC-investment-basics-7 every red flag has an answer at every checked company", async ({ page }) => {
    const ticker = fresh();
    await steadyCompany(page, ticker);
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    const checked = await basicsOf(page, ticker);

    expect(checked.answers.map((answer) => answer.rule).sort()).toEqual([...RULES].sort());
    await page.goto(`/companies/${ticker}`);
    for (const rule of RULES) await expect(row(page, rule)).toBeVisible();
    const summaries = (await (await page.request.get("/api/basics")).json()) as { ticker: string }[];
    for (const { ticker: each } of summaries) {
        const answers = (await (await page.request.get(`/api/companies/${each}/basics`)).json()) as typeof checked;
        expect(answers.answers.map((answer) => answer.rule).sort(), each).toEqual([...RULES].sort());
    }
});

test("AC-investment-basics-6 after a new report the flags are computed again and a changed answer shows the previous one beside it", async ({
    page,
}) => {
    const ticker = fresh();
    await seedReports(page, ticker, { diluted: STEADY, filings: reports(LAST_YEAR - 1, daysAgo(70)) });
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await page.goto(`/companies/${ticker}`);
    await expect(row(page, "share-issuance")).toContainText(basics.verdicts["no-flag"], BASICS_CHECKED);
    await expect(row(page, "share-issuance")).not.toContainText(basics.previous(""));

    await seedReports(page, ticker, {
        diluted: { ...STEADY, [LAST_YEAR]: 150_000_000 },
        filings: [...reports(LAST_YEAR - 1, daysAgo(70)), { form: "10-K", filingDate: daysAgo(0) }],
    });

    await expect(row(page, "share-issuance")).toContainText(basics.verdicts.flag, BASICS_CHECKED);
    await expect(row(page, "share-issuance")).toContainText(basics.previous(basics.verdicts["no-flag"]));
    await expect(screen(page)).toContainText(`${basics.flags(1)} · ${basics.afterReport("10-K", "")}`);
});

test("a company you do not follow is not checked, so its page shows no red flags instead of a check that never ends", async ({ page }) => {
    const ticker = fresh();
    await steadyCompany(page, ticker);
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await done(page, "stop-following-company", { ticker }, OWNER);

    await page.goto(`/companies/${ticker}`);

    await expect(page.getByText(text.companies.notFollowed)).toBeVisible();
    await expect(screen(page)).toHaveCount(0);
});

test(
    "AC-thesis-threads-58 the company page keeps four tabs in one order, greys out the empty ones, opens on the red flags before research and stays there when knowledge arrives",
    RESEARCH,
    async ({ page }) => {
        const ticker = fresh();
        await steadyCompany(page, ticker);
        await scriptResearch(page, ticker, [
            {
                kind: "CallsTools",
                calls: [
                    {
                        name: "record_observation",
                        arguments: JSON.stringify({
                            indicator: "shares-outstanding",
                            period: "2025",
                            value: { number: 50_000_000 },
                            source: {
                                url: `https://example.com/${ticker}`,
                                kind: "press",
                                title: "Akcje",
                                publishedOn: "2026-11-20",
                                evidence: EVIDENCE,
                            },
                        }),
                    },
                ],
            },
            { kind: "Says", text: "Gotowe.", cost: 1000 },
        ]);
        await page.goto(`/companies/${ticker}`);
        await addHere(page);

        const tabs = page.getByRole("tablist", { name: text.companies.tabs, exact: true }).getByRole("tab");
        const names = text.companies.tabNames;
        await expect(tabs).toHaveText([names.overview, names.threads, names.knowledge, names.flags]);
        const flags = tabs.filter({ hasText: names.flags });
        await expect(flags).toHaveAttribute("aria-selected", "true", BASICS_CHECKED);
        await expect(flags).toBeEnabled();
        await expect(row(page, "share-issuance")).toBeVisible(BASICS_CHECKED);
        for (const empty of [names.overview, names.threads, names.knowledge]) {
            await expect(tabs.filter({ hasText: empty })).toBeDisabled();
        }
        await tabs.filter({ hasText: names.knowledge }).click({ force: true });
        await expect(flags).toHaveAttribute("aria-selected", "true");

        await researchHere(page);
        const knowledge = tabs.filter({ hasText: names.knowledge });
        await expect(knowledge).toBeEnabled({ timeout: 20_000 });
        await expect(tabs).toHaveText([names.overview, names.threads, names.knowledge, names.flags]);
        await expect(flags).toHaveAttribute("aria-selected", "true");
        await expect(row(page, "share-issuance")).toBeVisible();
        await knowledge.click();
        await expect(knowledge).toHaveAttribute("aria-selected", "true");
    },
);
