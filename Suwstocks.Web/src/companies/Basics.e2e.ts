import { expect, test } from "@playwright/test";

import { fresh } from "../../e2e/actions";
import { BASICS_CHECKED, basicsOf, daysAgo, LAST_YEAR, row, RULES, screen, seedForecasts, seedPrice, seedReports } from "../../e2e/basics";
import { addHere, TWIN, type Run } from "../../e2e/research";
import { text } from "../text/text";

const { basics } = text;

const GROWING = {
    revenue: {
        [LAST_YEAR - 4]: 90_000_000,
        [LAST_YEAR - 3]: 100_000_000,
        [LAST_YEAR - 2]: 115_000_000,
        [LAST_YEAR - 1]: 128_000_000,
        [LAST_YEAR]: 140_000_000,
    },
    shares: 50_000_000,
    diluted: Object.fromEntries([0, 1, 2, 3, 4, 5, 6].map((back) => [LAST_YEAR - back, 50_000_000 - back * 2_000_000])),
};

function reports(lastAnnual: number, quarterly: string) {
    return [
        { form: "10-K" as const, filingDate: `${lastAnnual + 1}-02-20` },
        { form: "10-K" as const, filingDate: `${lastAnnual - 1}-02-20` },
        { form: "10-K" as const, filingDate: `${lastAnnual - 3}-02-20` },
        { form: "10-Q" as const, filingDate: quarterly },
    ];
}

async function growthCompany(page: import("@playwright/test").Page, ticker: string): Promise<void> {
    await seedReports(page, ticker, { ...GROWING, filings: reports(LAST_YEAR, daysAgo(20)) });
    await seedPrice(page, ticker, 100);
    await seedForecasts(page, ticker, 2.1, 2.55, 2.4);
}

test("AC-investment-basics-2 AC-investment-basics-8 right after adding, before any research, the page shows every style condition and flag with its answer, figures, period and source, and the list says whether it fits and how many flags", async ({
    page,
}) => {
    const ticker = fresh();
    await growthCompany(page, ticker);
    await page.goto(`/spolki/${ticker}`);

    await addHere(page);

    await expect(row(page, "not-microcap")).toContainText(basics.verdicts.fits, BASICS_CHECKED);
    await expect(row(page, "not-microcap")).toContainText(
        /5,00 mld \$ \(kurs z .+\) · granica mikrospółek 1,01 mld \$, 20\. percentyl spółek z NYSE/u,
    );
    await expect(row(page, "revenue-growing")).toContainText(
        `${basics.verdicts.fits}+11,9% rocznie przez 3 lata, lata obrotowe ${LAST_YEAR - 3}–${LAST_YEAR}`,
    );
    await expect(row(page, "forecasts-raised")).toContainText(
        /^Prognozypasuje2,10 \$ → 2,55 \$ na akcję, rok obrotowy \d{4} → \d{4} · prognoza na \d{4} była 2,40 \$/u,
    );
    await expect(row(page, "share-issuance")).toContainText(
        new RegExp(
            `bez flagi\\+\\d+,\\d% akcji w 5 lat, lata obrotowe ${LAST_YEAR - 5}–${LAST_YEAR} · najwyższa dziesiątka od \\+\\d+,\\d%`,
            "u",
        ),
    );
    for (const rule of ["not-microcap", "revenue-growing", "forecasts-raised"] as const) {
        await expect(row(page, rule)).toContainText(basics.yourDecision);
    }
    await expect(row(page, "share-issuance")).toContainText(/\d{1,3} na 100 · Daniel i Titman 2006/u);
    await expect(row(page, "share-issuance")).not.toContainText(basics.yourDecision);
    await expect(screen(page)).toContainText(`${basics.style.fits} · ${basics.flags(0)} · ${basics.afterReport("10-Q", "")}`);
    expect(((await (await page.request.get("/api/research")).json()) as Run[]).filter((run) => run.ticker === ticker)).toHaveLength(0);

    await page.goto("/spolki");
    await expect(page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: ticker })).toContainText(
        `${basics.style.fits} · ${basics.flags(0)}`,
    );
});

test("AC-investment-basics-4 a missing number is no data with its reason, never an answer from an incomplete window", async ({ page }) => {
    const unknown = fresh();
    const short = fresh();
    await seedReports(page, short, {
        revenue: { [LAST_YEAR - 1]: 120_000_000, [LAST_YEAR]: 140_000_000 },
        shares: 50_000_000,
        diluted: { [LAST_YEAR - 2]: 48_000_000, [LAST_YEAR - 1]: 49_000_000, [LAST_YEAR]: 50_000_000 },
        filings: [{ form: "10-K", filingDate: `${LAST_YEAR + 1}-02-20` }],
    });
    await seedPrice(page, short, 100);

    for (const ticker of [unknown, short]) {
        const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
        expect(added.ok(), await added.text()).toBe(true);
    }

    await page.goto(`/spolki/${unknown}`);
    for (const rule of ["not-microcap", "revenue-growing", "share-issuance"] as const) {
        await expect(row(page, rule)).toContainText(basics.noData(basics.gaps["no-figures"]), BASICS_CHECKED);
    }
    await expect(row(page, "forecasts-raised")).toContainText(basics.noData(basics.gaps["no-forecasts"]));
    await expect(screen(page)).toContainText(`${basics.style.unknown} · ${basics.flags(0)} · ${basics.noReport}`);

    await page.goto(`/spolki/${short}`);
    await expect(row(page, "revenue-growing")).toContainText(basics.noData(basics.gaps["short-revenue-history"]), BASICS_CHECKED);
    await expect(row(page, "share-issuance")).toContainText(basics.noData(basics.gaps["short-share-history"]));
    await expect(row(page, "not-microcap")).toContainText(basics.verdicts.fits);
    for (const rule of ["revenue-growing", "share-issuance"] as const) {
        await expect(row(page, rule)).not.toContainText(/%/u);
    }
});

test("AC-investment-basics-5 filling the screen spends nothing: no research starts and no model is asked", async ({ page }) => {
    const ticker = fresh();
    await growthCompany(page, ticker);

    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await basicsOf(page, ticker);

    expect(((await (await page.request.get("/api/research")).json()) as Run[]).filter((run) => run.ticker === ticker)).toHaveLength(0);
    expect(JSON.stringify(await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json())).not.toContain(ticker);
    const sql = `select count(*) as calls from work_log where company = '${ticker}' and step = 'model-call'`;
    expect(await (await page.request.get(`/api/work-log?sql=${encodeURIComponent(sql)}`)).json()).toEqual([{ calls: 0 }]);
});

test("AC-investment-basics-7 every rule has an answer at every checked company", async ({ page }) => {
    const ticker = fresh();
    await growthCompany(page, ticker);
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    const checked = await basicsOf(page, ticker);

    expect(checked.answers.map((answer) => answer.rule).sort()).toEqual([...RULES].sort());
    await page.goto(`/spolki/${ticker}`);
    for (const rule of RULES) await expect(row(page, rule)).toBeVisible();
    const summaries = (await (await page.request.get("/api/basics")).json()) as { ticker: string }[];
    for (const { ticker: each } of summaries) {
        const answers = (await (await page.request.get(`/api/companies/${each}/basics`)).json()) as typeof checked;
        expect(answers.answers.map((answer) => answer.rule).sort(), each).toEqual([...RULES].sort());
    }
});

test("AC-investment-basics-6 after a new report the screen is computed again and a changed answer shows the previous one beside it", async ({
    page,
}) => {
    const ticker = fresh();
    await seedReports(page, ticker, { ...GROWING, filings: reports(LAST_YEAR - 1, daysAgo(70)) });
    await seedPrice(page, ticker, 100);
    await seedForecasts(page, ticker, 2.1, 2.55, 2.4);
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await page.goto(`/spolki/${ticker}`);
    await expect(row(page, "share-issuance")).toContainText(basics.verdicts["no-flag"], BASICS_CHECKED);

    await seedReports(page, ticker, {
        ...GROWING,
        diluted: { ...GROWING.diluted, [LAST_YEAR]: 150_000_000 },
        filings: [...reports(LAST_YEAR - 1, daysAgo(70)), { form: "10-K", filingDate: daysAgo(0) }],
    });

    await expect(row(page, "share-issuance")).toContainText(basics.verdicts.flag, BASICS_CHECKED);
    await expect(row(page, "share-issuance")).toContainText(basics.previous(basics.verdicts["no-flag"]));
    await expect(screen(page)).toContainText(basics.afterReport("10-K", ""));
    await expect(row(page, "revenue-growing")).not.toContainText(basics.previous(""));
});
