import { expect, type Page, test } from "@playwright/test";

import { AGENT, OWNER, act, done, fresh } from "../../e2e/actions";
import { claudeResearches, noResearchRunning, REQUIRED_FACTS, researchEnded, scriptResearch, TWIN } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

test.describe.configure({ mode: "serial", ...RESEARCH });

const WORDS = "we raised prices by six percent without losing a single utility customer";
const WHOLE = "Calibration software grew to a third of our revenue this quarter";

interface ModelRequest {
    messages: { role: string; content?: string | null }[];
}

function call(name: string, args: object): { kind: string; calls: { name: string; arguments: string }[] } {
    return { kind: "CallsTools", calls: [{ name, arguments: JSON.stringify(args) }] };
}

async function statementRead(page: Page): Promise<string> {
    const response = await page.request.post("/api/actions/add-company", { data: { ticker: "HLVD" } });
    expect(response.ok() || response.status() === 422).toBe(true);
    await noResearchRunning(page, "HLVD");
    await scriptResearch(page, "HLVD", [
        call("read_transcript", { quarter: "2026Q3" }),
        call("finish", { summary: "Przeczytano rozmowę.", notFound: REQUIRED_FACTS }),
    ]);
    await claudeResearches("HLVD");
    await researchEnded(page, "HLVD");
    const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    const reply = bodies
        .flatMap((body) => body.messages)
        .filter((message) => message.role === "tool" && (message.content ?? "").includes(WORDS))
        .at(-1);
    const url = /"url":"([^"]+#statement-2)"/.exec(reply?.content ?? "")?.[1];
    expect(url).toBeDefined();
    return url ?? "";
}

const SOURCE = {
    kind: "transcript",
    title: "Rozmowa wynikowa 2026Q3",
    publishedOn: "2026-10-29",
    evidence: { kind: "quote", words: WORDS },
};

async function threadCiting(page: Page, url: string): Promise<string> {
    const ticker = fresh();
    const title = `Podwyżka cen ${ticker}`;
    await done(page, "add-company", { ticker }, OWNER);
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Ceny rosną bez utraty klientów.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Klienci zostają mimo podwyżek",
                        watch: { event: "results" },
                        threshold: "odejście dużego klienta",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
        OWNER,
    );
    const thesis = (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as {
        assumptions: { id: number }[];
    };
    const assumption = thesis.assumptions[0]?.id;
    const event = await done(
        page,
        "record-event",
        { company: ticker, kind: "announcement", title, occurredOn: "2026-10-29", source: { url, ...SOURCE } },
        AGENT,
    );
    await done(page, "assign-verdict", { event: event.subject?.id, verdict: "supports", assumption, reason: "Prezes o cenach." }, AGENT);
    await done(page, "open-thread", { event: event.subject?.id, title, summary: "Zarząd podniósł ceny.", assumption }, AGENT);
    await page.goto(`/companies/${ticker}?tab=threads`);
    return title;
}

function offering(ticker: string, engine: string, url: string) {
    return {
        company: ticker,
        indicator: "revenue-engine-offering",
        subject: { name: engine },
        value: { text: "Oprogramowanie kalibracyjne dla zakładów energetycznych" },
        source: { url, ...SOURCE },
    };
}

test("AC-call-transcripts-1: a source from a call, at a fact and at an event of a thread, shows the speaker, the role, opened the key sentences and one more click the whole statement", async ({
    page,
}) => {
    const url = await statementRead(page);
    const engine = `Kalibracja ${fresh()}`;
    await done(page, "record-observation", offering("HLVD", engine, url));

    await page.goto("/companies/HLVD?tab=knowledge");
    const said = page
        .getByRole("region", { name: engine, exact: true })
        .getByText(text.knowledge.statement("2026Q3", "Ingrid Halvard", "CEO"), { exact: false });
    await expect(said).toBeVisible();
    await expect(page.getByRole("blockquote")).toBeHidden();
    const fact = page.getByRole("region", { name: engine, exact: true });
    await fact.getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
    await expect(fact.getByRole("blockquote")).toHaveText(WORDS);
    await fact.getByText(text.knowledge.wholeStatement, { exact: true }).click();
    await expect(fact.getByText(WHOLE, { exact: false })).toBeVisible();

    const thread = page
        .getByRole("region", { name: text.threads.title, exact: true })
        .getByRole("article", { name: await threadCiting(page, url), exact: true });
    const cited = thread.getByText(text.knowledge.statement("2026Q3", "Ingrid Halvard", "CEO"), { exact: false });
    await expect(cited).toBeVisible();
    await expect(thread.getByRole("blockquote")).toBeHidden();
    await thread.getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
    await expect(thread.getByRole("blockquote")).toHaveText(WORDS);
    await thread.getByText(text.knowledge.wholeStatement, { exact: true }).click();
    await expect(thread.getByText(WHOLE, { exact: false })).toBeVisible();
});

test("AC-call-transcripts-4: the link of a source from a call opens the whole call in the app, the cited statement marked, and a call the app has no copy of says so", async ({
    page,
}) => {
    const url = await statementRead(page);
    const engine = `Kalibracja ${fresh()}`;
    await done(page, "record-observation", offering("HLVD", engine, url));

    await page.goto("/companies/HLVD?tab=knowledge");
    await page
        .getByRole("region", { name: engine, exact: true })
        .getByRole("link", { name: text.knowledge.statement("2026Q3", "Ingrid Halvard", "CEO") })
        .click();

    await expect(page.getByRole("heading", { level: 1, name: text.call.title("2026Q3") })).toBeVisible();
    const statements = page.getByRole("list", { name: text.call.statements, exact: true }).getByRole("listitem");
    expect(await statements.count()).toBeGreaterThan(1);
    const cited = page.locator('[aria-current="true"]');
    await expect(cited).toHaveCount(1);
    await expect(cited).toContainText("Ingrid Halvard");
    await expect(cited).toContainText(text.call.cited);
    await expect(cited).toContainText(WORDS);
    await expect(cited).toBeInViewport();

    await page.goto("/companies/HLVD/calls/2019Q1");
    await expect(page.getByText(text.call.unknown, { exact: true })).toBeVisible();
});

test("AC-call-transcripts-2: a statement the app has no copy of cannot be cited and nothing changes", async ({ page }) => {
    const url = (await statementRead(page)).replace("#statement-2", "#statement-99");
    const engine = `Kalibracja ${fresh()}`;

    const refused = await act(page, "record-observation", offering("HLVD", engine, url));

    expect(refused.status()).toBe(422);
    expect(await refused.text()).toContain("statement-unknown");
    await page.goto("/companies/HLVD?tab=knowledge");
    await expect(page.getByRole("region", { name: "Knowledge", exact: true })).toBeVisible();
    await expect(page.getByRole("region", { name: engine, exact: true })).toHaveCount(0);
});

test("AC-call-transcripts-3: the whole kept call of a quarter can be read, every statement with its speaker", async ({ page }) => {
    await statementRead(page);

    const read = await page.request.get("/api/companies/HLVD/transcripts/2026Q3");
    const missing = await page.request.get("/api/companies/HLVD/transcripts/2019Q1");

    expect(read.ok()).toBe(true);
    const transcript = (await read.json()) as { statements: { number: number; speaker: string; words: string }[] };
    expect(transcript.statements.length).toBeGreaterThan(2);
    expect(transcript.statements.find((statement) => statement.number === 2)).toMatchObject({ speaker: "Ingrid Halvard" });
    expect(transcript.statements.some((statement) => statement.words.includes(WORDS))).toBe(true);
    expect(missing.status()).toBe(404);
});

test("AC-fact-evidence-5: a quote from a call that is not in the words of the statement it names is refused and nothing changes", async ({
    page,
}) => {
    const url = await statementRead(page);
    const engine = `Kalibracja ${fresh()}`;
    const quoted = (evidence: object) => ({ ...offering("HLVD", engine, url), source: { url, ...SOURCE, evidence } });

    const unsaid = await act(page, "record-observation", quoted({ kind: "quote", words: "we doubled our prices last year" }));
    const explained = await act(page, "record-observation", quoted({ kind: "explanation", words: "The CEO spoke about prices." }));
    const broken = await act(page, "record-observation", quoted({ kind: "quote", words: "e raised pri" }));

    for (const refused of [unsaid, explained, broken]) {
        expect(refused.status()).toBe(422);
        expect(((await refused.json()) as { code: string }).code).toBe("quote-not-said");
    }
    await page.goto("/companies/HLVD?tab=knowledge");
    await expect(page.getByRole("region", { name: "Knowledge", exact: true })).toBeVisible();
    await expect(page.getByRole("region", { name: engine, exact: true })).toHaveCount(0);
});
