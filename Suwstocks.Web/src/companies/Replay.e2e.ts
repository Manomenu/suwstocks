import { expect, type Page, test } from "@playwright/test";

import { act, done, fresh, OWNER } from "../../e2e/actions";
import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import { addCompany, REQUIRED_FACTS, type Run, scriptResearch, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const REPLAY_SERVER = process.env["E2E_REPLAY_SERVER_URL"] ?? "";
const REPLAY_WEB = process.env["E2E_REPLAY_WEB_URL"] ?? "";
const REPLAY_DOOR = `${REPLAY_SERVER}/mcp`;
const ON_THE_STACK = (process.env["SUWGATE_STACK_URL"] ?? "") !== "";
const ONE_SERVER = "the stack runs one server, outside a replay; these criteria run in the gate, beside a replay server of their own";
const COMPANY = "HLVD";
const DAY = "2026-11-10";
const NEXT_DAY = "2026-11-11";
const LATER_DAY = "2026-11-20";
const FILED_AFTER_THE_DAY = "0009000001-26-000014";
const THESIS = "Kalibracja i subskrypcje rosną szybciej niż sprzęt.";

interface ModelRequest {
    messages?: { role: string; content?: string | null }[];
}

async function seenByTheModel(page: Page, day: string): Promise<string[]> {
    const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    return bodies.map((body) => JSON.stringify(body)).filter((body) => body.includes(`(${COMPANY})`) && body.includes(`Today is ${day}`));
}

function publishedOn(value: unknown): string[] {
    if (Array.isArray(value)) return value.flatMap(publishedOn);
    if (typeof value !== "object" || value === null) return [];
    return Object.entries(value).flatMap(([key, item]) => (key === "publishedOn" && typeof item === "string" ? [item] : publishedOn(item)));
}

async function runOf(page: Page): Promise<Run | undefined> {
    const runs = (await (await page.request.get("/api/research")).json()) as Run[];
    return runs.find((run) => run.ticker === COMPANY);
}

async function ended(page: Page): Promise<void> {
    await expect.poll(async () => (await runOf(page))?.state.kind, WHILE_RESEARCHING).not.toBe("running");
}

test("AC-history-replay-5: only a replay of the debug mode has the replay, and nothing of it reaches the app you use every day", async ({
    page,
}) => {
    test.skip(ON_THE_STACK, ONE_SERVER);
    expect(((await (await page.request.get("/api/debug")).json()) as { replay: boolean }).replay).toBe(false);
    expect((await page.request.post("/api/replay/start", { data: { day: DAY } })).status()).toBe(404);
    const tools = await asClaude(MCP_DOOR, async (claude) => (await claude.listTools()).tools.map((tool) => tool.name));
    expect(tools).not.toContain("start-replay");
    expect(tools).not.toContain("next-day");
    await page.goto("/");
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.showDebug, exact: true })).toHaveCount(0);

    const ticker = fresh();
    await addCompany(page, ticker);
    const replayed = (await (await page.request.get(`${REPLAY_SERVER}/api/companies`)).json()) as { ticker: string }[];
    expect(replayed.map((company) => company.ticker)).not.toContain(ticker);
    const everyday = (await (await page.request.get("/api/research")).json()) as Run[];
    expect(everyday.filter((run) => run.startedAt.startsWith(DAY) || run.startedAt.startsWith(NEXT_DAY))).toEqual([]);
});

test.describe.serial("a history replay", () => {
    test.use({ baseURL: REPLAY_WEB });
    test.describe.configure(RESEARCH);
    test.skip(ON_THE_STACK, ONE_SERVER);

    test("AC-history-replay-10: Claude starts the replay on a past day, sees its day and researches a company on it", async ({ page }) => {
        await asClaude(REPLAY_DOOR, async (claude) => {
            expect(textOf(await claude.callTool({ name: "replay-day", arguments: {} }))).toContain('"day":null');
            const started = await claude.callTool({ name: "start-replay", arguments: { day: DAY } });
            expect(started.isError, textOf(started)).not.toBe(true);
            expect(textOf(await claude.callTool({ name: "replay-day", arguments: {} }))).toContain(`"day":"${DAY}"`);
            const added = await claude.callTool({ name: "add-company", arguments: { ownerAsked: true, input: { ticker: COMPANY } } });
            expect(added.isError, textOf(added)).not.toBe(true);
            const researched = await claude.callTool({
                name: "research-company",
                arguments: { ownerAsked: true, input: { ticker: COMPANY } },
            });
            expect(researched.isError, textOf(researched)).not.toBe(true);
        });
        await ended(page);
        expect((await runOf(page))?.startedAt.startsWith(DAY)).toBe(true);
        expect(((await (await page.request.get("/api/clock")).json()) as { now: string }).now.startsWith(DAY)).toBe(true);
    });

    test("AC-history-replay-7: the first research on the day reads only what was filed by that day", async ({ page }) => {
        const seen = await seenByTheModel(page, DAY);
        expect(seen.length).toBeGreaterThan(0);
        expect(seen.join("\n")).not.toContain(FILED_AFTER_THE_DAY);
        const knowledge: unknown = await (await page.request.get(`/api/companies/${COMPANY}/knowledge`)).json();
        const events: unknown = await (await page.request.get(`/api/companies/${COMPANY}/events`)).json();
        const days = [...publishedOn(knowledge), ...publishedOn(events)];
        expect(days.length).toBeGreaterThan(0);
        expect(days.filter((day) => day > DAY)).toEqual([]);
    });

    test("AC-analyst-consensus-6: on a replay day the consensus holds only the quarters reported by then, the researcher is told so, and an analysts' promise of a later period is refused", async ({
        page,
    }) => {
        await scriptResearch(page, COMPANY, [
            { kind: "CallsTools", calls: [{ name: "read_consensus", arguments: "{}" }] },
            {
                kind: "CallsTools",
                calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Read the consensus.", notFound: REQUIRED_FACTS }) }],
            },
        ]);
        await asClaude(REPLAY_DOOR, async (claude) => {
            const researched = await claude.callTool({
                name: "research-company",
                arguments: { ownerAsked: true, input: { ticker: COMPANY } },
            });
            expect(researched.isError, textOf(researched)).not.toBe(true);
        });
        await ended(page);
        await expect
            .poll(async () => (await seenByTheModel(page, DAY)).some((body) => body.includes("keeps no forecasts of later periods")))
            .toBe(true);

        await page.goto(`/companies/${COMPANY}/consensus/${DAY}`);
        const revenue = page.getByRole("table", { name: text.consensus.revenue, exact: true });
        await expect(revenue.getByRole("row").nth(1)).toBeVisible();
        const periods = (await revenue.getByRole("row").allInnerTexts()).slice(1).map((row) => row.split(/\s+/u)[0]);
        expect(periods).toEqual(["2026-Q3", "2025-Q4", "2025-Q3"]);

        const copy = (await (await page.request.get(`/api/companies/${COMPANY}/consensus/${DAY}`)).json()) as { url: string };
        const later = await act(page, "record-promise", {
            company: COMPANY,
            author: { kind: "analysts", name: "Analysts' consensus" },
            words: "Revenue of $461.8 million in 2026",
            deadline: "2026-12-31",
            target: { indicator: "revenue", period: "2026", low: 455_200_000, high: 470_100_000 },
            source: {
                url: copy.url,
                kind: "consensus",
                title: `Analysts' consensus of ${DAY}`,
                publishedOn: DAY,
                evidence: { kind: "explanation", words: "Fiscal year 2026: revenue from 455.2 to 470.1 million." },
            },
        });
        expect(((await later.json()) as { code: string }).code).toBe("consensus-not-in-copy");
    });

    test("AC-history-replay-9 AC-history-replay-8: the day moves only with the buttons, to the next day or a later one, and the thesis set on it works the next morning", async ({
        page,
    }) => {
        await done(
            page,
            "change-thesis",
            {
                company: COMPANY,
                sentence: THESIS,
                assumptions: [
                    {
                        change: "add",
                        draft: {
                            kind: "must-happen",
                            claim: "Subskrypcje rosną szybciej niż sprzęt",
                            watch: { event: "results" },
                            threshold: "dwa kwartały wolniej",
                            horizon: "do końca 2027",
                        },
                    },
                ],
            },
            OWNER,
        );
        await ended(page);
        await page.goto(`/companies/${COMPANY}`);
        await page.getByRole("button", { name: text.buttons.showDebug, exact: true }).click();
        const panel = page.getByRole("list", { name: text.debug.title, exact: true });
        await expect(panel.getByText(text.replay.day(DAY), { exact: true })).toBeVisible();
        expect(await seenByTheModel(page, NEXT_DAY)).toEqual([]);

        await panel.getByRole("button", { name: text.buttons.nextDay, exact: true }).click();

        await expect(panel.getByText(text.replay.day(NEXT_DAY), { exact: true })).toBeVisible();
        await expect
            .poll(async () => {
                const run = await runOf(page);
                return run?.startedBy === "morning-run" && run.startedAt.startsWith(NEXT_DAY);
            }, WHILE_RESEARCHING)
            .toBe(true);
        await expect.poll(async () => (await seenByTheModel(page, NEXT_DAY)).some((body) => body.includes(THESIS))).toBe(true);
        await expect(page.getByText(THESIS).first()).toBeVisible();
        await ended(page);

        await panel.getByLabel(text.replay.laterDay, { exact: true }).fill(DAY);
        await expect(panel.getByRole("alert")).toHaveText(text.replay.laterOutside);
        await expect(panel.getByRole("button", { name: text.buttons.goToDay, exact: true })).toBeDisabled();

        await panel.getByLabel(text.replay.laterDay, { exact: true }).fill(LATER_DAY);
        await panel.getByRole("button", { name: text.buttons.goToDay, exact: true }).click();

        await expect(panel.getByText(text.replay.day(LATER_DAY), { exact: true })).toBeVisible();
        await expect
            .poll(async () => {
                const run = await runOf(page);
                return run?.startedBy === "morning-run" && run.startedAt.startsWith(LATER_DAY);
            }, WHILE_RESEARCHING)
            .toBe(true);
        await ended(page);
    });
});
