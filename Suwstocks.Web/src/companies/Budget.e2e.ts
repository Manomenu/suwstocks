import { expect, type Locator, type Page, test } from "@playwright/test";

import { follow } from "../../e2e/actions";
import { amountOf, budgets, claudeResearches, REQUIRED_FACTS, researchEnded, scriptResearch, told, TWIN } from "../../e2e/research";
import { RESEARCH, SOLO } from "../../e2e/tags";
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
                    source: { url: `https://example.com/${number}`, kind: "press", title: "Akcje", publishedOn: "2026-11-20" },
                }),
            },
        ],
    };
}

const SPENT_AT_ONCE = { kind: "Says", text: "Gotowe.", cost: 1000 };

function list(cost: number) {
    return { kind: "CallsTools", cost, calls: [{ name: "list_filings", arguments: "{}" }] };
}

async function addedOnLight(page: Page, ticker: string, budget = "light"): Promise<void> {
    const added = await page.request.post("/api/actions/add-company", { data: { ticker, budget } });
    expect(added.ok(), await added.text()).toBe(true);
}

test("AC-research-budget-1 you pick the budget of the first research before it starts", async ({ page }) => {
    const options = await budgets(page);
    await scriptResearch(page, "TLLY", [SPENT_AT_ONCE]);
    await page.goto("/spolki/TLLY");

    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();

    const dialog = page.getByRole("dialog", { name: "Budżet rozpoznania" });
    const profiles = choice(page, "Budżet rozpoznania").getByRole("radio");
    await expect(profiles).toHaveText(options.map((option) => text.budget.option(option.profile, option.first)));
    await expect(profiles.nth(1)).toHaveAttribute("aria-checked", "true");
    expect((await page.request.get("/api/companies/TLLY")).status()).toBe(404);
    await profiles.nth(2).click();
    await dialog.getByRole("button", { name: "Zacznij badanie", exact: true }).click();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await researchEnded(page, "TLLY");
    expect(taskOf((await requestsOf(page, "Tallyford Corp.")).at(0))).toContain(told(options[2]?.first ?? 0));
});

test("AC-research-budget-4 a followed company keeps its daily budget, and the next research with its thesis spends no more", async ({
    page,
}) => {
    const options = await budgets(page);
    await scriptResearch(page, "FNSH", [SPENT_AT_ONCE, SPENT_AT_ONCE]);
    await follow(page, "FNSH");
    await researchEnded(page, "FNSH");
    await page.goto("/spolki/FNSH");
    const profiles = choice(page, "Budżet dzienny").getByRole("radio");
    await expect(profiles).toHaveText(options.map((option) => text.budget.option(option.profile, option.daily)));
    await expect(profiles.nth(1)).toHaveAttribute("aria-checked", "true");

    await profiles.nth(0).click();

    await page.reload();
    await expect(profiles.nth(0)).toHaveAttribute("aria-checked", "true");
    const before = (await requestsOf(page, "Finsham Corp.")).length;
    await scriptResearch(page, "FNSH", [SPENT_AT_ONCE]);
    await claudeResearches("FNSH");
    await researchEnded(page, "FNSH");
    expect(taskOf((await requestsOf(page, "Finsham Corp.")).at(before))).toContain(told(options[0]?.daily ?? 0));
});

test("AC-research-budget-6 a research starts no step its budget cannot pay for and keeps what it recorded", async ({ page }) => {
    const step = Number((0.3 * (await amountOf(page, "light", "first"))).toFixed(6));
    await scriptResearch(page, "BDGL", [shares(9_100_000, step), ...Array<object>(6).fill(list(step))]);

    await addedOnLight(page, "BDGL");
    await researchEnded(page, "BDGL");
    await page.goto("/spolki/BDGL?zakladka=wiedza");

    await expect(page.getByText(/^Zbadano /u)).toBeVisible();
    expect(await requestsOf(page, "Budgley Corp.")).toHaveLength(3);
    await expect(page.getByText("prasa, 2026-11-20")).toBeVisible();
});

test("AC-research-budget-6 a research starts no step whose full price could exceed its budget, however cheap the last step was", async ({
    page,
}) => {
    await scriptResearch(page, "HVPR", [{ ...shares(5_200_000, 0.0001), promptTokens: 600_000 }, list(0.0001)]);

    await addedOnLight(page, "HVPR");
    await researchEnded(page, "HVPR");
    await page.goto("/spolki/HVPR?zakladka=wiedza");

    await expect(page.getByText(/^Zbadano /u)).toBeVisible();
    expect(await requestsOf(page, "Heavyprompt Corp.")).toHaveLength(1);
    await expect(page.getByText("prasa, 2026-11-20")).toBeVisible();
});

test("AC-research-budget-10 a researcher dearer than the set price starts no research and says so", SOLO, async ({ page }) => {
    const priced = await page.request.post(`${TWIN}/openrouter/twin/price`, { data: { perToken: 1 } });
    expect(priced.ok(), await priced.text()).toBe(true);
    try {
        await addedOnLight(page, "PRCY");
        await researchEnded(page, "PRCY");
    } finally {
        await page.request.post(`${TWIN}/openrouter/twin/price`, { data: { perToken: null } });
    }
    await page.goto("/spolki/PRCY");

    await expect(page.getByText(text.research.failed(text.research.failures["model-too-expensive"]))).toBeVisible();
    expect(await requestsOf(page, "Pricey Corp.")).toHaveLength(0);
});

test("AC-research-budget-9 a research whose budget a step with too many searches spends ends finished, with what it recorded and the rest without data", async ({
    page,
}) => {
    const budget = await amountOf(page, "extended", "first");
    const searchedTooMuch = { ...list(Number((budget * 0.9).toFixed(6))), searches: 9 };
    await scriptResearch(page, "OVRS", [shares(4_400_000, Number((budget / 100).toFixed(6))), searchedTooMuch]);

    await addedOnLight(page, "OVRS", "extended");
    await researchEnded(page, "OVRS");
    await page.goto("/spolki/OVRS?zakladka=wiedza");

    await expect(page.getByText(/^Zbadano /u)).toBeVisible();
    await expect(page.getByRole("alert")).toHaveCount(0);
    await expect(page.getByText("prasa, 2026-11-20")).toBeVisible();
    const requests = await requestsOf(page, "Overson Corp.");
    expect(requests).toHaveLength(2);
    expect(requests[1]?.tools?.some((tool) => tool.type === "openrouter:web_search")).toBe(true);
});

test("AC-research-budget-8 when what is left pays for two steps, the researcher may only finish, and finishing with named gaps is a finished research", async ({
    page,
}) => {
    const step = Number((0.2 * (await amountOf(page, "light", "first"))).toFixed(6));
    await scriptResearch(page, "SPNW", [
        shares(7_300_000, step),
        list(step),
        list(step),
        list(step),
        {
            ...list(step),
            calls: [
                {
                    name: "finish",
                    arguments: JSON.stringify({
                        summary: "Zapisano akcje.",
                        notFound: REQUIRED_FACTS.filter((fact) => fact !== "shares-outstanding"),
                    }),
                },
            ],
        },
    ]);

    await addedOnLight(page, "SPNW");
    await researchEnded(page, "SPNW");
    await page.goto("/spolki/SPNW?zakladka=wiedza");

    await expect(page.getByText(/^Zbadano /u)).toBeVisible();
    const finishing = (await requestsOf(page, "Spenwick Corp.")).slice(-2);
    expect(finishing.map((body) => (body.tools ?? []).map((tool) => tool.function?.name))).toEqual([["finish"], ["finish"]]);
    expect(finishing.map((body) => body.tool_choice?.function.name)).toEqual(["finish", "finish"]);
});
