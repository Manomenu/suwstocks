import { expect, type Page } from "@playwright/test";

import type { components } from "../src/api/openapi";
import { text } from "../src/text/text";
import { asClaude, MCP_DOOR } from "./claude-desktop";

export const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";
export const WHILE_RESEARCHING = { timeout: 20_000 };
const LONG_RESEARCH = { timeout: 30_000 };

export type Run = components["schemas"]["ResearchRun"];
type BudgetOption = components["schemas"]["BudgetOption"];

export async function budgets(page: Page): Promise<BudgetOption[]> {
    return (await (await page.request.get("/api/research/budgets")).json()) as BudgetOption[];
}

export async function amountOf(page: Page, profile: BudgetOption["profile"], kind: "first" | "daily"): Promise<number> {
    return Number((await budgets(page)).find((option) => option.profile === profile)?.[kind]);
}

export function told(amount: number | string): string {
    return `This research has a budget of $${Number(amount).toFixed(3)}.`;
}

export async function researchEnded(page: Page, ticker: string): Promise<void> {
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            return runs.find((run) => run.ticker === ticker)?.state.kind ?? "not started";
        }, WHILE_RESEARCHING)
        .toMatch(/^(finished|failed)$/);
}

export async function noResearchRunning(page: Page, ticker: string): Promise<void> {
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            return runs.find((run) => run.ticker === ticker)?.state.kind ?? "finished";
        }, WHILE_RESEARCHING)
        .toMatch(/^(finished|failed)$/);
}

export async function researchFinished(page: Page, ticker: string): Promise<void> {
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            return runs.find((run) => run.ticker === ticker)?.state.kind;
        }, LONG_RESEARCH)
        .toBe("finished");
}

export async function researchStartedBy(page: Page, entry: { company: string; at: string }): Promise<boolean> {
    const runs = (await (await page.request.get("/api/research")).json()) as Run[];
    const run = runs.find((one) => one.ticker === entry.company);
    return run !== undefined && Date.parse(run.startedAt) >= Date.parse(entry.at);
}

export async function claudeResearches(ticker: string): Promise<void> {
    const result = await asClaude(MCP_DOOR, (claude) =>
        claude.callTool({ name: "research-company", arguments: { ownerAsked: true, input: { ticker } } }),
    );
    expect(result.isError).not.toBe(true);
}

export async function researchRead(page: Page, ticker: string): Promise<void> {
    await researchEnded(page, ticker);
    const runs = (await (await page.request.get("/api/research")).json()) as Run[];
    const run = runs.find((one) => one.ticker === ticker);
    if (run === undefined) return;
    const read = await page.request.post("/api/actions/mark-as-read", { data: { kind: "research", id: run.id } });
    expect(read.ok(), await read.text()).toBe(true);
}

export async function ownerResearches(page: Page, ticker: string, budget?: string): Promise<void> {
    const started = await page.request.post("/api/actions/research-company", { data: { ticker, budget } });
    expect(started.ok(), await started.text()).toBe(true);
}

export async function addCompany(page: Page, ticker: string): Promise<void> {
    const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(added.ok(), await added.text()).toBe(true);
    await ownerResearches(page, ticker);
    await researchRead(page, ticker);
}

export async function addHere(page: Page): Promise<void> {
    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();
}

export async function researchHere(page: Page): Promise<void> {
    await page.getByRole("button", { name: text.buttons.researchFirst, exact: true }).click();
    await page.getByRole("dialog").getByRole("button", { name: text.buttons.startResearch, exact: true }).click();
}

export async function startFollowingHere(page: Page): Promise<void> {
    await addHere(page);
    await researchHere(page);
}

export async function scriptResearch(page: Page, ticker: string, turns: object[]): Promise<void> {
    const response = await page.request.post(`${TWIN}/openrouter/twin/script`, {
        data: turns.map((turn) => ({ ...turn, company: ticker })),
    });
    expect(response.ok(), await response.text()).toBe(true);
}

export const REQUIRED_FACTS: components["schemas"]["Indicator"][] = [
    "revenue-engine-payer",
    "revenue-engine-offering",
    "revenue-engine-share",
    "revenue-engine-growth",
    "shares-outstanding",
    "net-debt",
    "cash-returned",
    "acquisition-spending",
    "leader",
    "leader-founder",
    "leader-since",
    "management-shareholding",
];
