import { expect, type Locator, type Page, test } from "@playwright/test";

import { EVIDENCE, follow } from "../../e2e/actions";
import { amountOf, budgets, claudeResearches, ownerResearches, researchEnded, scriptResearch, told, TWIN } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

interface ModelRequest {
    messages: { role: string; content?: string | null }[];
    tools?: { type: string; function?: { name: string } }[];
    tool_choice?: { function: { name: string } };
}

async function requestsOf(page: Page, name: string): Promise<ModelRequest[]> {
    const all = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    return all.filter((body) => JSON.stringify(body).includes(name));
}

function taskOf(request: ModelRequest | undefined): string {
    return request?.messages.find((message) => message.role === "user")?.content ?? "";
}

function choice(page: Page, label: string): Locator {
    return page.getByRole("radiogroup", { name: label, exact: true });
}

function shares(number: number, cost: number) {
    return {
        kind: "CallsTools",
        cost,
        calls: [
            {
                name: "record_observation",
                arguments: JSON.stringify({
                    indicator: "shares-outstanding",
                    period: "2025",
                    value: { number },
                    source: {
                        url: `https://example.com/${number}`,
                        kind: "press",
                        title: "Akcje",
                        publishedOn: "2026-11-20",
                        evidence: EVIDENCE,
                    },
                }),
            },
        ],
    };
}

const SPENT_AT_ONCE = { kind: "Says", text: "Gotowe.", cost: 1000 };

function list(cost: number) {
    return { kind: "CallsTools", cost, calls: [{ name: "list_filings", arguments: "{}" }] };
}

async function researchesOf(page: Page, ticker: string): Promise<number> {
    const runs = (await (await page.request.get("/api/research")).json()) as { ticker: string }[];
    return runs.filter((run) => run.ticker === ticker).length;
}

async function addedOnLight(page: Page, ticker: string, budget = "light"): Promise<void> {
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await ownerResearches(page, ticker, budget);
}

test("AC-research-budget-1 you pick the budget of the first research when you start it, not when you follow the company", async ({
    page,
}) => {
    const options = await budgets(page);
    await scriptResearch(page, "TLLY", [SPENT_AT_ONCE]);
    await page.goto("/companies/TLLY");

    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await expect(page.getByRole("dialog")).toHaveCount(0);
    await expect(choice(page, text.budget.research)).toHaveCount(0);

    await page.getByRole("button", { name: text.buttons.researchFirst, exact: true }).click();
    const dialog = page.getByRole("dialog", { name: text.budget.research });
    const profiles = choice(page, text.budget.research).getByRole("radio");
    await expect(profiles).toHaveText(options.map((option) => text.budget.option(option.profile, option.first)));
    await expect(profiles.nth(1)).toHaveAttribute("aria-checked", "true");
    expect(await researchesOf(page, "TLLY")).toBe(0);
    await profiles.nth(2).click();
    await dialog.getByRole("button", { name: text.buttons.startResearch, exact: true }).click();
    await researchEnded(page, "TLLY");
    expect(taskOf((await requestsOf(page, "Tallyford Corp.")).at(0))).toContain(told(options[2]?.first ?? 0));
});

test("AC-research-budget-4 a followed company keeps its daily budget, and the next research with its thesis is told it", async ({
    page,
}) => {
    const options = await budgets(page);
    await scriptResearch(page, "FNSH", [SPENT_AT_ONCE, SPENT_AT_ONCE]);
    await follow(page, "FNSH");
    await researchEnded(page, "FNSH");
    await page.goto("/companies/FNSH");
    const profiles = choice(page, "Daily budget").getByRole("radio");
    await expect(profiles).toHaveText(options.map((option) => text.budget.option(option.profile, option.daily)));
    await expect(profiles.nth(1)).toHaveAttribute("aria-checked", "true");

    await profiles.nth(0).click();
    await expect(profiles.nth(0)).toHaveAttribute("aria-checked", "true");
    await expect(profiles.nth(0)).toBeEnabled();

    await page.reload();
    await expect(profiles.nth(0)).toHaveAttribute("aria-checked", "true");
    const before = (await requestsOf(page, "Finsham Corp.")).length;
    await scriptResearch(page, "FNSH", [SPENT_AT_ONCE]);
    await claudeResearches("FNSH");
    await researchEnded(page, "FNSH");
    expect(taskOf((await requestsOf(page, "Finsham Corp.")).at(before))).toContain(told(options[0]?.daily ?? 0));
});

async function workLog<T>(page: Page, sql: string): Promise<T[]> {
    const response = await page.request.get(`/api/work-log?sql=${encodeURIComponent(sql)}`);
    expect(response.ok(), await response.text()).toBe(true);
    return (await response.json()) as T[];
}

test("AC-research-budget-16 AC-research-budget-18 once what is left covers only two closing steps the researcher may only record and finish, within two steps, and the trace says how much it went over", async ({
    page,
}) => {
    const budget = await amountOf(page, "light", "first");
    const step = Number((0.3 * budget).toFixed(6));
    const closing = Number((0.25 * budget).toFixed(6));
    await scriptResearch(page, "BDGL", [shares(9_100_000, step), list(step), list(closing), list(closing), list(0.001)]);

    await addedOnLight(page, "BDGL");
    await researchEnded(page, "BDGL");
    await page.goto("/companies/BDGL?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(page.getByText("press, 2026-11-20")).toBeVisible();
    const requests = await requestsOf(page, "Budgley Corp.");
    expect(requests).toHaveLength(4);
    expect(requests.slice(2).map((body) => (body.tools ?? []).map((tool) => tool.function?.name))).toEqual([
        ["record_observation", "record_event", "note_not_found", "finish"],
        ["record_observation", "record_event", "note_not_found", "finish"],
    ]);
    expect(requests.map((body) => body.tool_choice?.function.name)).toEqual([undefined, undefined, undefined, "finish"]);
    const [end] = await workLog<{ over_budget_usd: number; over_budget_percent: number }>(
        page,
        "select over_budget_usd, over_budget_percent from work_log where company = 'BDGL' and step = 'run-end'",
    );
    const over = 2 * step + 2 * closing - budget;
    expect(end?.over_budget_usd).toBeCloseTo(over, 6);
    expect(end?.over_budget_percent).toBeCloseTo((100 * over) / budget, 1);
});

test("AC-research-budget-9 a research that spent its budget ends finished, with what it recorded and the rest without data", async ({
    page,
}) => {
    const budget = await amountOf(page, "extended", "first");
    await scriptResearch(page, "OVRS", [
        shares(4_400_000, Number((budget / 100).toFixed(6))),
        list(Number((budget * 1.2).toFixed(6))),
        { kind: "CallsTools", cost: 0.001, calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Zapisano akcje." }) }] },
    ]);

    await addedOnLight(page, "OVRS", "extended");
    await researchEnded(page, "OVRS");
    await page.goto("/companies/OVRS?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(page.getByRole("alert")).toHaveCount(0);
    await expect(page.getByText("press, 2026-11-20")).toBeVisible();
    expect(await requestsOf(page, "Overson Corp.")).toHaveLength(3);
});

const SEARCH_PRICE = 0.001;

function searching(cost: number, ...queries: string[]) {
    return {
        kind: "CallsTools",
        cost,
        calls: queries.map((query) => ({ name: "web_search", arguments: JSON.stringify({ query }) })),
    };
}

async function searchesOf(page: Page, ticker: string): Promise<string[]> {
    const all = (await (await page.request.get(`${TWIN}/parallel/twin/searches`)).json()) as string[];
    return all.filter((query) => query.startsWith(ticker));
}

test("AC-research-budget-11 each search the researcher asks for is one search", async ({ page }) => {
    await scriptResearch(page, "QWLL", [searching(0.001, "QWLL customers", "QWLL suppliers"), shares(2_600_000, 0.001)]);

    await addedOnLight(page, "QWLL");
    await researchEnded(page, "QWLL");
    await page.goto("/companies/QWLL?tab=knowledge");

    await expect(page.getByText(text.research.searches(2), { exact: true })).toBeVisible();
    expect(await searchesOf(page, "QWLL")).toEqual(["QWLL customers", "QWLL suppliers"]);
    const paid = await workLog<{ cost_usd: number }>(
        page,
        "select cost_usd from work_log where company = 'QWLL' and step = 'model-call' and searches = 1",
    );
    expect(paid.map((line) => line.cost_usd)).toEqual([SEARCH_PRICE, SEARCH_PRICE]);
    const [end] = await workLog<{ over_budget_usd: number; over_budget_percent: number }>(
        page,
        "select over_budget_usd, over_budget_percent from work_log where company = 'QWLL' and step = 'run-end'",
    );
    expect(end).toEqual({ over_budget_usd: 0, over_budget_percent: 0 });
});

test("AC-research-budget-17 a search asked for once what is left covers only the closing steps does not run, also in the step of earlier searches", async ({
    page,
}) => {
    const budget = await amountOf(page, "light", "first");
    const asked = 6;
    const queries = Array.from({ length: asked }, (_, index) => `SPFD market ${String(index)}`);
    const first = 0.001;
    const searchingStep = Number(((budget - first - first - 2.5 * SEARCH_PRICE) / 2).toFixed(6));
    await scriptResearch(page, "SPFD", [list(first), searching(searchingStep, ...queries), shares(3_100_000, 0.001)]);

    await addedOnLight(page, "SPFD");
    await researchEnded(page, "SPFD");
    await page.goto("/companies/SPFD?tab=knowledge");

    const searched = await searchesOf(page, "SPFD");
    expect(searched).toEqual(queries.slice(0, 3));
    await expect(page.getByText(text.research.searches(searched.length), { exact: true })).toBeVisible();
    await expect(page.getByText("press, 2026-11-20")).toBeVisible();
});

test("AC-research-budget-17 a search asked for in a closing step stays refused when the step before it was cheap", async ({ page }) => {
    const budget = await amountOf(page, "light", "first");
    const step = Number((0.3 * budget).toFixed(6));
    const queries = ["SPRC market 1", "SPRC market 2"];
    await scriptResearch(page, "SPRC", [list(step), list(step), searching(0.001, ...queries), shares(4_200_000, 0.001)]);

    await addedOnLight(page, "SPRC");
    await researchEnded(page, "SPRC");
    await page.goto("/companies/SPRC?tab=knowledge");

    expect(await searchesOf(page, "SPRC")).toEqual([]);
    await expect(page.getByText(text.research.searches(0), { exact: true })).toBeVisible();
});

test("AC-research-budget-19 a step dearer than the whole budget or five times the typical step is marked in the trace, and the research goes on", async ({
    page,
}) => {
    const budget = await amountOf(page, "light", "first");
    await scriptResearch(page, "SPNW", [
        shares(7_300_000, 0.001),
        list(0.001),
        list(Number((budget / 10).toFixed(6))),
        list(Number((budget / 5).toFixed(6))),
        list(Number((budget * 1.5).toFixed(6))),
    ]);

    await addedOnLight(page, "SPNW");
    await researchEnded(page, "SPNW");

    const warnings = await workLog<{ warning: string | null }>(
        page,
        "select warning from work_log where company = 'SPNW' and step = 'model-call' order by at, id",
    );
    expect(warnings.map((line) => line.warning).slice(0, 5)).toEqual([null, null, null, "step-spike", "step-over-budget"]);
});

test("AC-research-budget-20 when the web search does not work the research goes on without it, ends finished and says so", async ({
    page,
}) => {
    await scriptResearch(page, "PSDN", [
        searching(0.001, "PSDN customers", "PSDN out-of-credits suppliers", "PSDN debt"),
        searching(0.001, "PSDN competitors"),
        shares(5_200_000, 0.001),
    ]);

    await addedOnLight(page, "PSDN");
    await researchEnded(page, "PSDN");
    await page.goto("/companies/PSDN?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(page.getByText(text.research.searchUnavailable(1), { exact: true })).toBeVisible();
    await expect(page.getByText(text.research.searches(1), { exact: true })).toHaveCount(0);
    await expect(page.getByText("press, 2026-11-20")).toBeVisible();
    expect(await searchesOf(page, "PSDN")).toEqual(["PSDN customers", "PSDN out-of-credits suppliers"]);
});
