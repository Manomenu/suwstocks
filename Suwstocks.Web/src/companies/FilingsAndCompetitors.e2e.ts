import { type Browser, expect, type Page, test } from "@playwright/test";

import { done, EVIDENCE, fresh } from "../../e2e/actions";
import { claudeResearches, noResearchRunning, REQUIRED_FACTS, scriptResearch, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import type { components } from "../api/openapi";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

type Run = components["schemas"]["ResearchRun"];

const CLAUDE_SERVER = process.env["E2E_CLAUDE_SERVER_URL"] ?? "";
const ON_THE_STACK = (process.env["SUWGATE_STACK_URL"] ?? "") !== "";

const FILER = "SLDM";
const FOLDER = `${TWIN}/sec/www/Archives/edgar/data/9000034/000900003426000002`;
const EXHIBIT = `${FOLDER}/sldm-ex991.htm`;
const SLIDE = `${FOLDER}/sldm-slide1.png`;
const RELEASED = "Field sensor subscriptions reached 1,850 utility sites at the end of October, up from 1,200 a year earlier.";
const READ_ON_SLIDE = "Slide 1 of the 8-K filed on 2026-11-18: the third bar, field sensor subscriptions in 2026-Q3.";
const FROM_EXHIBIT = `Czujniki ${fresh()}`;
const FROM_SLIDE = `Slajdy ${fresh()}`;

const RIVAL = "GLNM";
const RIVAL_SAID = "Our field diagnostics line won its first three utility labs this quarter";

interface ContentPart {
    type: string;
    text?: string;
    source?: { data?: string };
}

interface ClaudeRequest {
    messages: { role: string; content: string | { type: string; content?: string | ContentPart[] }[] }[];
}

function calls(...made: { name: string; args: object }[]) {
    return {
        kind: "CallsTools",
        company: FILER,
        promptTokens: 100,
        outputTokens: 50,
        calls: made.map(({ name, args }) => ({ name, arguments: JSON.stringify(args) })),
    };
}

function offering(engine: string, url: string, evidence: object, company?: string) {
    return {
        ...(company === undefined ? {} : { company }),
        indicator: "revenue-engine-offering",
        subject: { name: engine },
        value: { text: "Field sensor subscriptions for utilities" },
        source: { url, kind: "filing", title: "8-K of 2026-11-18", publishedOn: "2026-11-18", evidence },
    };
}

async function researchedOnClaude(browser: Browser): Promise<void> {
    const page = await browser.newPage();
    const added = await page.request.post(`${CLAUDE_SERVER}/api/actions/add-company`, { data: { ticker: FILER } });
    expect(added.ok() || added.status() === 422, await added.text()).toBe(true);
    const scripted = await page.request.post(`${TWIN}/anthropic/twin/script`, {
        data: [
            calls({ name: "read_filing", args: { accessionNumber: "0009000034-26-000002" } }),
            calls({ name: "read_document", args: { url: EXHIBIT } }),
            calls({ name: "read_document", args: { url: SLIDE } }),
            calls(
                { name: "record_observation", args: offering(FROM_EXHIBIT, EXHIBIT, { kind: "quote", words: RELEASED }) },
                { name: "record_observation", args: offering(FROM_SLIDE, SLIDE, { kind: "explanation", words: READ_ON_SLIDE }) },
            ),
            calls({ name: "finish", args: { summary: "Read the release and its slide.", notFound: REQUIRED_FACTS } }),
        ],
    });
    expect(scripted.ok(), await scripted.text()).toBe(true);
    const started = await page.request.post(`${CLAUDE_SERVER}/api/actions/research-company`, { data: { ticker: FILER } });
    expect(started.ok(), await started.text()).toBe(true);
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get(`${CLAUDE_SERVER}/api/research`)).json()) as Run[];
            return runs.find((run) => run.ticker === FILER)?.state.kind;
        }, WHILE_RESEARCHING)
        .toBe("finished");
    await page.close();
}

async function toolResults(page: Page): Promise<{ text: string; pictures: string[] }[]> {
    const bodies = (await (await page.request.get(`${TWIN}/anthropic/twin/requests`)).json()) as ClaudeRequest[];
    return bodies
        .flatMap((body) => body.messages)
        .flatMap((message) => (typeof message.content === "string" ? [] : message.content))
        .filter((block) => block.type === "tool_result")
        .map((block) => {
            const parts: ContentPart[] =
                typeof block.content === "string" ? [{ type: "text", text: block.content }] : (block.content ?? []);
            return {
                text: parts.map((part) => part.text ?? "").join(""),
                pictures: parts.flatMap((part) => (part.type === "image" && part.source?.data !== undefined ? [part.source.data] : [])),
            };
        });
}

function fact(page: Page, engine: string) {
    return page.getByRole("region", { name: engine, exact: true });
}

test.describe("a research on the Claude API reads the documents of a filing", () => {
    test.skip(ON_THE_STACK, "the stack runs one server, on OpenRouter; these criteria run in the gate, beside a server on the Claude API");
    test.beforeAll(async ({ browser }) => researchedOnClaude(browser));

    test("AC-filings-and-competitors-3: the source of a fact taken from an exhibit opens that exhibit, not the cover of the filing", async ({
        page,
    }) => {
        expect((await toolResults(page)).some((result) => result.text.includes(RELEASED))).toBe(true);

        await page.goto(`/companies/${FILER}?tab=knowledge`);
        await expect(fact(page, FROM_EXHIBIT).getByRole("link")).toHaveAttribute("href", EXHIBIT);
    });

    test("AC-filings-and-competitors-6: a fact read from a picture leads to that picture and explains where on it the value stands", async ({
        page,
    }) => {
        const slide = Buffer.from(await (await page.request.get(SLIDE)).body()).toString("base64");
        expect((await toolResults(page)).some((result) => result.pictures.includes(slide))).toBe(true);

        await page.goto(`/companies/${FILER}?tab=knowledge`);
        await expect(fact(page, FROM_SLIDE).getByRole("link")).toHaveAttribute("href", SLIDE);
        await fact(page, FROM_SLIDE).getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
        const explained = fact(page, FROM_SLIDE).getByText(READ_ON_SLIDE).locator("..");
        await expect(explained).toContainText(`${text.knowledge.explanation}:`);
    });
});

function turn(name: string, args: object) {
    return { kind: "CallsTools", calls: [{ name, arguments: JSON.stringify(args) }] };
}

async function statementOfRival(page: Page): Promise<string> {
    await scriptResearch(page, FILER, [
        turn("read_transcript", { ticker: RIVAL, quarter: "2026Q3" }),
        turn("finish", { summary: "Read the rival's call.", notFound: REQUIRED_FACTS }),
    ]);
    await researchedAgain(page);
    const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as {
        messages: { role: string; content?: string | null }[];
    }[];
    const reply = bodies
        .flatMap((body) => body.messages)
        .filter((message) => message.role === "tool" && (message.content ?? "").includes(RIVAL_SAID))
        .at(-1);
    const url = /"url":"([^"]+#statement-2)"/.exec(reply?.content ?? "")?.[1];
    expect(url).toBeDefined();
    return url ?? "";
}

async function researchedAgain(page: Page): Promise<void> {
    const runsOf = async () => ((await (await page.request.get("/api/research")).json()) as Run[]).filter((run) => run.ticker === FILER);
    const before = Math.max(0, ...(await runsOf()).map((run) => Number(run.id)));
    await claudeResearches(FILER);
    await expect
        .poll(async () => (await runsOf()).find((run) => Number(run.id) > before)?.state.kind ?? "not started", WHILE_RESEARCHING)
        .toMatch(/^(finished|failed)$/);
}

test("AC-filings-and-competitors-4: a fact about a competitor itself, taken from its own call, stands once in the competitor's knowledge", async ({
    page,
}) => {
    for (const ticker of [FILER, RIVAL]) {
        const added = await page.request.post("/api/actions/add-company", { data: { ticker } });
        expect(added.ok() || added.status() === 422).toBe(true);
    }
    await noResearchRunning(page, FILER);
    await done(page, "record-observation", {
        company: FILER,
        indicator: "competitor-strength",
        subject: { name: "Glenmar Diagnostics", ticker: RIVAL },
        value: { text: "field diagnostics for utility labs" },
        source: { url: `https://example.com/${fresh(12)}`, kind: "press", title: "Rynek", publishedOn: "2026-11-01", evidence: EVIDENCE },
    });
    const statement = await statementOfRival(page);
    const engine = `Diagnostyka ${fresh()}`;
    await scriptResearch(page, FILER, [
        turn("record_observation", {
            company: RIVAL,
            indicator: "revenue-engine-offering",
            subject: { name: engine },
            value: { text: "Field diagnostics for utility labs" },
            source: {
                url: statement,
                kind: "transcript",
                title: "Earnings call 2026Q3",
                publishedOn: "2026-10-29",
                evidence: { kind: "quote", words: RIVAL_SAID },
            },
        }),
        turn("finish", { summary: "Recorded the rival's offering.", notFound: REQUIRED_FACTS }),
    ]);
    await researchedAgain(page);

    await page.goto(`/companies/${RIVAL}?tab=knowledge`);
    await expect(fact(page, engine).getByText(text.knowledge.statement("2026Q3", "Nora Glenmar", "CEO"), { exact: false })).toBeVisible();
    await page.goto(`/companies/${FILER}?tab=knowledge`);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(fact(page, engine)).toHaveCount(0);
});
