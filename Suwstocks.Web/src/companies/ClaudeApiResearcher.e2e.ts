import { expect, type Page, test } from "@playwright/test";

import { ownerResearches, researchEnded, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import type { components } from "../api/openapi";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

const CLAUDE_SERVER = process.env["E2E_CLAUDE_SERVER_URL"] ?? "";
const ON_THE_STACK = (process.env["SUWGATE_STACK_URL"] ?? "") !== "";

type Run = components["schemas"]["ResearchRun"];

function workers(page: Page, label: string) {
    return page
        .getByRole("radiogroup", { name: label, exact: true })
        .locator("xpath=..")
        .getByRole("list", { name: text.budget.workers })
        .getByRole("listitem");
}

const SET_FOR_EACH_PROFILE = [
    "Light: DeepSeek V4 Flash, myślenie domyślne",
    "Zalecany: DeepSeek V4 Flash, myślenie średnie",
    "Extended: DeepSeek V4 Flash, myślenie głębokie",
];

test("AC-claude-api-researcher-4 under each budget profile you see the model and the depth of its thinking", async ({ page }) => {
    test.skip(ON_THE_STACK, "the browser tests set a different thinking for each profile; the stack keeps the settings of the app");
    await page.goto("/spolki/OPSM");

    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();

    await expect(workers(page, text.budget.research)).toHaveText(SET_FOR_EACH_PROFILE);
    await page.getByRole("dialog").getByRole("button", { name: text.buttons.cancel, exact: true }).click();
    const added = await page.request.post("/api/actions/add-company", { data: { ticker: "OPSM" } });
    expect(added.ok(), await added.text()).toBe(true);
    await ownerResearches(page, "OPSM");
    await researchEnded(page, "OPSM");
    await page.reload();
    await expect(workers(page, text.budget.daily)).toHaveText(SET_FOR_EACH_PROFILE);
});

const OPUSCOST = "OPCS";

const observation = {
    indicator: "shares-outstanding",
    period: "2025",
    value: { number: 12_500_000 },
    source: { url: "https://example.com/opuscost-shares", kind: "press", title: "Akcje", publishedOn: "2026-11-20" },
};

test("AC-claude-api-researcher-2 the amount of an Opus step follows from the price list and the usage, and adds up to what the research spent", async ({
    page,
}) => {
    test.skip(ON_THE_STACK, "the stack runs one server, on OpenRouter; this criterion runs in the gate, beside a server on the Claude API");
    const scripted = await page.request.post(`${TWIN}/anthropic/twin/script`, {
        data: [
            {
                kind: "CallsTools",
                company: OPUSCOST,
                promptTokens: 10_000,
                cacheWriteTokens: 2_000,
                cacheReadTokens: 30_000,
                outputTokens: 1_500,
                searches: 1,
                calls: [{ name: "record_observation", arguments: JSON.stringify(observation) }],
            },
            { kind: "Fails", company: OPUSCOST, status: 402, text: "Your organization is out of credits" },
        ],
    });
    expect(scripted.ok(), await scripted.text()).toBe(true);
    const budget = Number(
        ((await (await page.request.get(`${CLAUDE_SERVER}/api/research/budgets`)).json()) as components["schemas"]["BudgetOption"][]).find(
            (option) => option.profile === "recommended",
        )?.first,
    );

    const added = await page.request.post(`${CLAUDE_SERVER}/api/actions/add-company`, { data: { ticker: OPUSCOST } });
    expect(added.ok(), await added.text()).toBe(true);
    const started = await page.request.post(`${CLAUDE_SERVER}/api/actions/research-company`, { data: { ticker: OPUSCOST } });
    expect(started.ok(), await started.text()).toBe(true);
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get(`${CLAUDE_SERVER}/api/research`)).json()) as Run[];
            return runs.find((run) => run.ticker === OPUSCOST)?.state.kind;
        }, WHILE_RESEARCHING)
        .toBe("failed");

    const sql = `select step, cost_usd, searches, over_budget_usd from work_log where company = '${OPUSCOST}' and step in ('model-call', 'run-end') order by id`;
    const lines = (await (await page.request.get(`${CLAUDE_SERVER}/api/work-log?sql=${encodeURIComponent(sql)}`)).json()) as {
        step: string;
        cost_usd: number | null;
        searches: number | null;
        over_budget_usd: number | null;
    }[];
    const [step] = lines;
    expect(step).toMatchObject({ step: "model-call", searches: 1 });
    expect(step?.cost_usd).toBeCloseTo(0.096, 6);
    expect(lines.at(-1)?.over_budget_usd).toBeCloseTo(0.096 - budget, 6);
});
