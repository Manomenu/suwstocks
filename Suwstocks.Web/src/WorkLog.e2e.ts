import { expect, type Page, test } from "@playwright/test";

import { EVIDENCE, fresh } from "../e2e/actions";
import { asClaude, MCP_DOOR, textOf } from "../e2e/claude-desktop";
import { addCompany, amountOf, claudeResearches, ownerResearches, researchEnded, scriptResearch, type Run } from "../e2e/research";
import { RESEARCH } from "../e2e/tags";

interface WorkLine {
    actor: string;
    step: string;
    tool: string | null;
    company: string | null;
    run: number | null;
    input: Record<string, unknown> | null;
    items: number | null;
    bytes: number | null;
    refusal: string | null;
    journal: number | null;
    cost_usd: number | null;
    searches: number | null;
    failure: string | null;
}

const RESEARCHED = "WKLG";

function asked(sql: string) {
    return `/api/work-log?sql=${encodeURIComponent(sql)}`;
}

async function workLog(page: Page, sql: string): Promise<WorkLine[]> {
    const response = await page.request.get(asked(sql));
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
            ? {
                  source: {
                      url: `https://example.com/${fresh(12)}`,
                      kind: "filing",
                      title: "Raport 10-Q",
                      publishedOn: "2025-10-28",
                      evidence: EVIDENCE,
                  },
              }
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
        evidence: EVIDENCE,
    },
};

test("AC-work-trace-11: every call Claude makes leaves a line in the log with its request and its result, a change with its journal entry", async ({
    page,
}) => {
    const ticker = fresh();
    await addCompany(page, ticker);

    await callTool("find-company", { ticker });
    const refused = await callTool("record-observation", { input: share(ticker, false) });
    const recorded = await callTool("record-observation", { input: share(ticker, true) });

    expect(refused.isError).toBe(true);
    const entry = JSON.parse(textOf(recorded)) as { id: number };
    const lines = await workLog(page, `select * from work_log where company = '${ticker}' and actor = 'claude' order by id`);
    const read = lines.find((line) => line.tool === "find-company");
    expect(read).toMatchObject({ step: "tool-call", input: { ticker }, items: 1 });
    expect(read?.bytes).toBeGreaterThan(0);
    expect(lines.map((line) => line.tool)).toEqual(["find-company", "record-observation", "record-observation"]);
    expect(lines[1]).toMatchObject({ refusal: "source-missing", journal: null });
    expect(lines[2]).toMatchObject({ refusal: null, journal: entry.id, input: null });
});

test("AC-work-trace-16: Claude asks the log any read-only SQL question and a change of the log is refused", async ({ page }) => {
    const ticker = fresh();
    await addCompany(page, ticker);
    await callTool("find-company", { ticker });
    await callTool("find-company", { ticker });

    const counted = await callTool("query-work-log", {
        sql: `select tool, count(*)::int as calls from work_log where company = '${ticker}' and actor = 'claude' group by tool -- by tool`,
    });

    expect(counted.isError).not.toBe(true);
    expect(JSON.parse(textOf(counted))).toEqual([{ tool: "find-company", calls: 2 }]);
    expect((await page.request.get(asked("select nextval('work_log_id_seq')"))).status()).toBe(400);
    expect((await page.request.get(asked("select * from work_log; delete from work_log"))).status()).toBe(400);
    expect((await callTool("query-work-log", { sql: "select from nowhere" })).isError).toBe(true);
});

test.describe(() => {
    test.describe.configure({ mode: "serial", ...RESEARCH });

    test("AC-work-trace-13: every step of the researcher leaves a line under its run, a model call with its cost or none, a refused tool with its reason, and the run ends with its failure", async ({
        page,
    }) => {
        const added = await page.request.post("/api/actions/add-company", { data: { ticker: RESEARCHED } });
        expect(added.ok(), await added.text()).toBe(true);
        await ownerResearches(page, RESEARCHED, "extended");
        await researchEnded(page, RESEARCHED);
        const cost = Number(((await amountOf(page, "extended", "first")) / 10).toFixed(6));
        await scriptResearch(page, RESEARCHED, [
            {
                kind: "CallsTools",
                cost,
                calls: [
                    { name: "record_observation", arguments: JSON.stringify(observation) },
                    { name: "record_observation", arguments: JSON.stringify({ ...observation, source: undefined }) },
                ],
            },
            { kind: "Fails", status: 402, text: "Insufficient credits" },
        ]);

        await claudeResearches(RESEARCHED);
        await researchEnded(page, RESEARCHED);

        const runs = (await (await page.request.get("/api/research")).json()) as Run[];
        const run = runs.find((one) => one.ticker === RESEARCHED)?.id;
        const lines = await workLog(page, `select * from work_log where run = ${String(run)} order by at, id`);
        expect(lines.every((line) => line.actor === "agent" && line.company === RESEARCHED)).toBe(true);
        expect(lines.map((line) => line.step)).toEqual(["model-call", "tool-call", "tool-call", "model-call", "run-end"]);
        const modelCalls = lines.filter((line) => line.step === "model-call");
        expect(modelCalls.map((line) => line.cost_usd)).toEqual([cost, null]);
        const [tool, refused] = lines.filter((line) => line.step === "tool-call");
        expect(tool).toMatchObject({ tool: "record_observation", input: null, refusal: null });
        expect(tool?.journal).toBeGreaterThan(0);
        expect(tool?.bytes).toBeGreaterThan(0);
        expect(refused).toMatchObject({ tool: "record_observation", refusal: "source-missing", journal: null });
        const end = lines.at(-1);
        expect(end?.failure).toBe("model-out-of-credits");
    });
});
