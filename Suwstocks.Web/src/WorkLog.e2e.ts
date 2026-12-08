import { expect, type Page, test } from "@playwright/test";

import { fresh } from "../e2e/actions";
import { asClaude, MCP_DOOR, textOf } from "../e2e/claude-desktop";
import { addCompany, claudeResearches, researchEnded, scriptResearch, type Run } from "../e2e/research";
import { RESEARCH } from "../e2e/tags";
import type { components } from "./api/openapi";

type WorkLine = components["schemas"]["WorkLine"];

const RESEARCHED = "KSTL";

function today(): string {
    return new Date().toISOString().slice(0, 10);
}

async function workLog(page: Page): Promise<WorkLine[]> {
    const response = await page.request.get(`/api/work-log/${today()}`);
    expect(response.ok()).toBe(true);
    return (await response.json()) as WorkLine[];
}

function callTool(name: string, args: Record<string, unknown>) {
    return asClaude(MCP_DOOR, (claude) => claude.callTool({ name, arguments: args }));
}

function share(ticker: string, withSource: boolean) {
    return {
        company: ticker,
        indicator: "revenue-engine-share",
        subject: { name: "Chmura dowodów" },
        period: "2025-Q3",
        value: { number: 34.5 },
        ...(withSource
            ? { source: { url: `https://example.com/${fresh(12)}`, kind: "filing", title: "Raport 10-Q", publishedOn: "2025-10-28" } }
            : {}),
    };
}

const observation = {
    indicator: "shares-outstanding",
    period: "2026",
    value: { number: 18_400_000 },
    source: {
        url: "https://www.sec.gov/Archives/edgar/data/9000004/kstl-10k.htm",
        kind: "filing",
        title: "10-K",
        publishedOn: "2026-03-02",
    },
};

test("AC-work-trace-11 AC-work-trace-16: every call Claude makes leaves a line in the day's log with its tool, its request and its result", async ({
    page,
}) => {
    const ticker = fresh();
    await addCompany(page, ticker);

    await callTool("find-company", { ticker });
    const refused = await callTool("record-observation", { input: share(ticker, false) });

    expect(refused.isError).toBe(true);
    const lines = (await workLog(page)).filter((line) => line.company === ticker && line.actor === "claude");
    const read = lines.find((line) => line.tool === "find-company");
    expect(read).toMatchObject({ step: "tool-call", input: { ticker }, items: 1 });
    expect(read?.bytes).toBeGreaterThan(0);
    expect(lines.find((line) => line.tool === "record-observation")).toMatchObject({ refusal: "source-missing" });
    expect(lines.map((line) => line.tool)).toEqual(["find-company", "record-observation"]);
    expect((await page.request.get("/api/work-log/today")).status()).toBe(400);
});

test("AC-work-trace-12: the line of an action that changed something names its journal entry", async ({ page }) => {
    const ticker = fresh();
    await addCompany(page, ticker);

    const recorded = await callTool("record-observation", { input: share(ticker, true) });

    expect(recorded.isError).not.toBe(true);
    const entry = JSON.parse(textOf(recorded)) as { id: number };
    const line = (await workLog(page)).find((one) => one.company === ticker && one.tool === "record-observation");
    expect(line?.journal).toBe(entry.id);
});

test.describe(() => {
    test.describe.configure({ mode: "serial", ...RESEARCH });

    test("AC-work-trace-13 AC-work-trace-14 AC-work-trace-15: every step of the researcher leaves a line under its run, a model call with its cost or none, and the run ends with its sum", async ({
        page,
    }) => {
        const added = await page.request.post("/api/actions/add-company", { data: { ticker: RESEARCHED } });
        expect(added.ok() || added.status() === 422).toBe(true);
        await researchEnded(page, RESEARCHED);
        await scriptResearch(page, RESEARCHED, [
            { kind: "CallsTools", costUsd: 0.031, calls: [{ name: "record_observation", arguments: JSON.stringify(observation) }] },
            { kind: "CallsTools", costUsd: null, calls: [{ name: "record_observation", arguments: JSON.stringify(observation) }] },
            { kind: "Fails", status: 402, text: "Insufficient credits" },
        ]);

        await claudeResearches(RESEARCHED);
        await researchEnded(page, RESEARCHED);

        const runs = (await (await page.request.get("/api/research")).json()) as Run[];
        const run = runs.find((one) => one.ticker === RESEARCHED)?.id;
        const lines = (await workLog(page)).filter((line) => line.run === run);
        expect(lines.every((line) => line.actor === "agent" && line.company === RESEARCHED)).toBe(true);
        expect(lines.map((line) => line.step)).toEqual(["model-call", "tool-call", "model-call", "tool-call", "model-call", "run-end"]);
        expect(lines.filter((line) => line.step === "model-call").map((line) => line.costUsd ?? null)).toEqual([0.031, null, null]);
        const tool = lines.find((line) => line.step === "tool-call");
        expect(tool).toMatchObject({ tool: "record_observation", input: { indicator: "shares-outstanding" } });
        expect(tool?.bytes).toBeGreaterThan(0);
        const end = lines.at(-1);
        expect(end).toMatchObject({ steps: 5, costUsd: 0.031 });
        expect(end?.failure).toBeTruthy();
    });
});
