import { expect, type Page, test } from "@playwright/test";
import { EVIDENCE } from "../../e2e/actions";

import { addHere, researchEnded, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import type { components } from "../api/openapi";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

const CLAUDE_SERVER = process.env["E2E_CLAUDE_SERVER_URL"] ?? "";
const ON_THE_STACK = (process.env["SUWGATE_STACK_URL"] ?? "") !== "";

type Run = components["schemas"]["ResearchRun"];

function chooses(page: Page, label: string) {
    const choice = page.getByRole("radiogroup", { name: label, exact: true });
    return {
        worker: choice.locator("xpath=..").getByText(/^Researched by /u),
        pick: (profile: components["schemas"]["BudgetProfile"]) =>
            choice.getByRole("radio", { name: new RegExp(`^${text.budget.profiles[profile]} `, "u") }).click(),
    };
}

const SET_FOR_EACH_PROFILE = [
    ["light", "Researched by DeepSeek V4 Flash, default thinking"],
    ["extended", "Researched by DeepSeek V4 Flash, deep thinking"],
    ["recommended", "Researched by DeepSeek V4 Flash, medium thinking"],
] as const;

async function showsEachWorker(page: Page, label: string) {
    const choice = chooses(page, label);
    await expect(choice.worker).toHaveText("Researched by DeepSeek V4 Flash, medium thinking");
    for (const [profile, worker] of SET_FOR_EACH_PROFILE) {
        await choice.pick(profile);
        await expect(choice.worker).toHaveText(worker);
    }
}

test("AC-claude-api-researcher-4 under the chosen budget profile you see its model and the depth of its thinking", async ({ page }) => {
    test.skip(ON_THE_STACK, "the browser tests set a different thinking for each profile; the stack keeps the settings of the app");
    await page.goto("/companies/OPSM");

    await addHere(page);
    await page.getByRole("button", { name: text.buttons.researchFirst, exact: true }).click();

    await showsEachWorker(page, text.budget.research);
    await page.getByRole("dialog").getByRole("button", { name: text.buttons.startResearch, exact: true }).click();
    await researchEnded(page, "OPSM");
    await page.reload();
    await showsEachWorker(page, text.budget.daily);
});

const OPUSCOST = "OPCS";

const observation = {
    indicator: "shares-outstanding",
    period: "2025",
    value: { number: 12_500_000 },
    source: { url: "https://example.com/opuscost-shares", kind: "press", title: "Akcje", publishedOn: "2026-11-20", evidence: EVIDENCE },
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
