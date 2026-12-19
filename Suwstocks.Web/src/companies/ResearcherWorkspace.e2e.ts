import { type Browser, expect, type Page, test } from "@playwright/test";

import { EVIDENCE } from "../../e2e/actions";
import { REQUIRED_FACTS, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import type { components } from "../api/openapi";

test.describe.configure({ mode: "serial", ...RESEARCH });

type Run = components["schemas"]["ResearchRun"];

const CLAUDE_SERVER = process.env["E2E_CLAUDE_SERVER_URL"] ?? "";
const ON_THE_STACK = (process.env["SUWGATE_STACK_URL"] ?? "") !== "";

const SCRIPTED = "SCRM";
const FILINGS = ["0009000036-26-000001", "0009000036-26-000002", "0009000036-26-000003"];

const unsourced = { indicator: "shares-outstanding", period: "2025", value: { number: 12_500_000 } };
const sourced = {
    ...unsourced,
    source: { url: "https://example.com/scriptmoor-shares", kind: "press", title: "Shares", publishedOn: "2026-11-20", evidence: EVIDENCE },
};

interface Line {
    step: string;
    tool: string | null;
    script: string | null;
    refusal: string | null;
}

interface ClaudeRequest {
    messages: {
        role: string;
        content: string | { type: string; id?: string; name?: string; caller?: { type: string }; tool_use_id?: string; content?: string }[];
    }[];
}

function script(code: string, ...made: { name: string; args: object }[]) {
    return {
        kind: "CallsTools",
        company: SCRIPTED,
        promptTokens: 100,
        outputTokens: 50,
        code,
        calls: made.map(({ name, args }) => ({ name, arguments: JSON.stringify(args) })),
    };
}

async function researchedWithScripts(browser: Browser): Promise<void> {
    const page = await browser.newPage();
    const scripted = await page.request.post(`${TWIN}/anthropic/twin/script`, {
        data: [
            script(
                "for number in filings: await read_filing({'accessionNumber': number})",
                ...FILINGS.map((accessionNumber) => ({ name: "read_filing", args: { accessionNumber } })),
            ),
            script("print(await record_observation(fact))", { name: "record_observation", args: unsourced }),
            {
                kind: "CallsTools",
                company: SCRIPTED,
                promptTokens: 100,
                outputTokens: 50,
                calls: [
                    { name: "record_observation", arguments: JSON.stringify(sourced) },
                    { name: "finish", arguments: JSON.stringify({ summary: "Read three filings.", notFound: REQUIRED_FACTS }) },
                ],
            },
        ],
    });
    expect(scripted.ok(), await scripted.text()).toBe(true);
    const added = await page.request.post(`${CLAUDE_SERVER}/api/actions/add-company`, { data: { ticker: SCRIPTED } });
    expect(added.ok(), await added.text()).toBe(true);
    const started = await page.request.post(`${CLAUDE_SERVER}/api/actions/research-company`, { data: { ticker: SCRIPTED } });
    expect(started.ok(), await started.text()).toBe(true);
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get(`${CLAUDE_SERVER}/api/research`)).json()) as Run[];
            return runs.find((run) => run.ticker === SCRIPTED)?.state.kind;
        }, WHILE_RESEARCHING)
        .toBe("finished");
    await page.close();
}

async function lines(page: Page): Promise<Line[]> {
    const sql = `select step, tool, script, refusal from work_log where company = '${SCRIPTED}' and step in ('script', 'tool-call') order by id`;
    return (await (await page.request.get(`${CLAUDE_SERVER}/api/work-log?sql=${encodeURIComponent(sql)}`)).json()) as Line[];
}

test.beforeAll(async ({ browser }) => {
    test.skip(ON_THE_STACK, "the stack runs one server, on OpenRouter; the workspace runs in the gate, beside a server on the Claude API");
    await researchedWithScripts(browser);
});

test("AC-claude-api-researcher-5 a source called from a script shows in the work trace under that script", async ({ page }) => {
    const trace = await lines(page);
    const [ran] = trace.filter((line) => line.step === "script");
    expect(ran).toMatchObject({ step: "script", tool: "code_execution" });
    const reads = trace.filter((line) => line.tool === "read_filing");
    expect(reads).toHaveLength(3);
    for (const read of reads) {
        expect(read).toMatchObject({ step: "tool-call", script: ran?.script, refusal: null });
    }
});

test("AC-claude-api-researcher-6 a fact recorded from a script without a source is refused and the reason goes back to the script", async ({
    page,
}) => {
    const trace = await lines(page);
    const recorded = trace.filter((line) => line.tool === "record_observation" && line.script !== null);
    expect(recorded).toHaveLength(1);
    expect(recorded[0]).toMatchObject({ step: "tool-call", script: expect.any(String), refusal: expect.any(String) });

    const bodies = (await (await page.request.get(`${TWIN}/anthropic/twin/requests`)).json()) as ClaudeRequest[];
    const blocks = bodies
        .filter((body) => JSON.stringify(body.messages[0]).includes(`(${SCRIPTED})`))
        .flatMap((body) => body.messages)
        .flatMap((message) => (typeof message.content === "string" ? [] : message.content));
    const asked = new Set(
        blocks
            .filter(
                (block) =>
                    block.type === "tool_use" && block.name === "record_observation" && block.caller?.type === "code_execution_20260120",
            )
            .map((block) => block.id),
    );
    expect(asked.size).toBe(1);
    const answer = blocks.find((block) => block.type === "tool_result" && asked.has(block.tool_use_id))?.content ?? "";
    expect(answer).toMatch(/source/iu);
});
