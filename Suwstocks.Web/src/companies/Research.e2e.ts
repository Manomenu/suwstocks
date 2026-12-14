import { expect, type Locator, type Page, test } from "@playwright/test";

import { EVIDENCE, done, fresh } from "../../e2e/actions";
import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { entriesOf, journalOf } from "../../e2e/history";
import {
    amountOf,
    claudeResearches,
    REQUIRED_FACTS,
    researchEnded,
    scriptResearch,
    addHere,
    researchHere,
    ownerResearches,
    told,
    TWIN,
    WHILE_RESEARCHING,
} from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];

test.describe.configure({ mode: "serial", ...RESEARCH });

async function known(page: Page, ticker: string): Promise<void> {
    const response = await page.request.post("/api/actions/add-company", { data: { ticker } });
    expect(response.ok() || response.status() === 422).toBe(true);
    if (response.ok()) await ownerResearches(page, ticker);
    await researchEnded(page, ticker);
}

interface ModelMessage {
    role: string;
    content?: string | null;
    tool_call_id?: string;
    tool_calls?: { id: string; function: { name: string } }[];
}

interface ModelRequest {
    messages: ModelMessage[];
    tools?: { type: string; function?: { name: string } }[];
    tool_choice?: { type: string; function: { name: string } };
}

async function researchSeen(page: Page, marker: string): Promise<{ offered: string[]; replies: [string, string][] }> {
    const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    const last = bodies.filter((body) => JSON.stringify(body).includes(marker)).at(-1);
    const messages = last?.messages ?? [];
    const names = new Map(messages.flatMap((message) => message.tool_calls ?? []).map((call) => [call.id, call.function.name]));
    return {
        offered: (last?.tools ?? []).flatMap((tool) => (tool.function === undefined ? [] : [tool.function.name])),
        replies: messages
            .filter((message) => message.role === "tool")
            .map((message) => [names.get(message.tool_call_id ?? "") ?? "", message.content ?? ""]),
    };
}

function call(name: string, args: object, cost?: number): { kind: string; calls: { name: string; arguments: string }[]; cost?: number } {
    return { kind: "CallsTools", calls: [{ name, arguments: JSON.stringify(args) }], ...(cost === undefined ? {} : { cost }) };
}

function costing<T extends object>(turns: T[], cost: number): (T & { cost: number })[] {
    return turns.map((turn) => ({ ...turn, cost }));
}

function knowledgeOf(page: Page): Locator {
    return page.getByRole("region", { name: "Knowledge", exact: true });
}

function capital(page: Page, indicator: string): Locator {
    return knowledgeOf(page)
        .getByRole("table", { name: "Capital", exact: true })
        .getByRole("row")
        .filter({ has: page.getByRole("rowheader", { name: indicator, exact: true }) })
        .locator("[data-fact]");
}

function amongResearched(ticker: string): RegExp {
    return new RegExp(`^Researching (.+, )?${ticker}(, .+)?$`, "u");
}

function researchMark(page: Page, ticker: string): Locator {
    return page.getByRole("banner").getByRole("link", { name: amongResearched(ticker) });
}

async function shownAsGoing(page: Page, ticker: string): Promise<void> {
    await expect(researchMark(page, ticker)).toBeVisible();
    await expect(page.getByRole("banner").getByText(/Researching/u)).toHaveCount(0);
    await expect(page.getByText(/^Research running since \d\d:\d\d$/u)).toBeVisible();
}

async function namedOnHoverAndFocus(page: Page, ticker: string): Promise<void> {
    const mark = researchMark(page, ticker);
    const tooltip = page.getByRole("tooltip");
    await page.mouse.move(10, 500);
    await mark.hover();
    await expect(tooltip).toHaveText(amongResearched(ticker));
    await page.mouse.move(10, 500, { steps: 10 });
    await expect(tooltip).toHaveCount(0);
    await mark.blur();
    await mark.focus();
    await expect(tooltip).toHaveText(amongResearched(ticker));
    await mark.blur();
    await expect(tooltip).toHaveCount(0);
}

async function shownAsEnded(page: Page, ticker: string): Promise<void> {
    await expect(researchMark(page, ticker)).toHaveCount(0);
    await expect(page.getByText(/^Research running/u)).toHaveCount(0);
}

test("AC-company-knowledge-30 AC-company-knowledge-31 AC-company-knowledge-36 AC-service-twin-11 AC-thesis-with-claude-4: adding a company starts no research, its button starts the first one, the bar and the page say it goes and its end says what it found, the researcher records as the agent and a correction in the conversation is Claude's, and with a thesis it judges the buy-back, opens its thread and reaches the list", async ({
    page,
}) => {
    await page.goto("/companies/HLVD");

    await addHere(page);
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    expect(await entriesOf(page, "HLVD", "research-company")).toHaveLength(0);
    await researchHere(page);

    await shownAsGoing(page, "HLVD");
    await expect(page.getByRole("button", { name: text.buttons.researchFirst, exact: true })).toHaveCount(0);
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    await expect(capital(page, "Shares outstanding")).toContainText("company filing, 2026-02-24", WHILE_RESEARCHING);
    await expect(page.getByText(/^Last research .+ added 3 facts and 1 event from 2 documents\.$/u)).toBeVisible(WHILE_RESEARCHING);
    const summary = page.getByText(/^Knowledge: 3 facts and 1 event, \d+ fields? without data\.$/u);
    await expect(summary).toBeVisible();
    const empty = knowledgeOf(page).getByText("no data", { exact: true });
    await expect.poll(async () => (await summary.textContent())?.includes(`event, ${await empty.count()} `)).toBe(true);
    await shownAsEnded(page, "HLVD");
    await expect(page.getByRole("button", { name: text.buttons.researchFirst, exact: true })).toHaveCount(0);
    expect((await entriesOf(page, "HLVD", "research-company"))[0]?.actor).toBe("owner");

    const correction = await asClaude(MCP_DOOR, (claude) =>
        claude.callTool({
            name: "record-observation",
            arguments: {
                input: {
                    company: "HLVD",
                    indicator: "net-debt",
                    period: "2025",
                    value: { number: 63_900_000 },
                    source: {
                        url: "https://www.sec.gov/Archives/edgar/data/9000001/000900000126000011/hlvd-20260930.htm",
                        kind: "filing",
                        title: "10-Q z 2026-11-05",
                        publishedOn: "2026-11-05",
                        evidence: EVIDENCE,
                    },
                },
            },
        }),
    );
    expect(correction.isError).not.toBe(true);

    const recordedBy = async (action: "record-observation" | "record-event") =>
        (await entriesOf(page, "HLVD", action)).map((entry) => entry.actor);
    await expect.poll(() => recordedBy("record-event"), WHILE_RESEARCHING).toContain("agent");
    expect(await recordedBy("record-observation")).toContain("agent");
    const journal = await journalOf(page, "HLVD");
    expect(journal.find((entry) => entry.action === "record-observation")?.actor).toBe("claude");
    expect(journal.filter((entry) => entry.action === "research-company").at(-1)?.actor).toBe("owner");

    const thesis = (await (await page.request.get("/api/companies/HLVD/thesis")).json()) as Schemas["CompanyThesis"];
    if (thesis.status.kind !== "accepted") {
        const accepted = await page.request.post("/api/actions/change-thesis", {
            data: {
                company: "HLVD",
                sentence: "Halvard zarabia na przyrządach, a nadwyżkę gotówki oddaje akcjonariuszom.",
                assumptions: [
                    {
                        change: "add",
                        draft: {
                            kind: "must-happen",
                            claim: "Spółka ma wolną gotówkę ponad potrzeby inwestycji",
                            watch: { event: "capital" },
                            threshold: "skup akcji wstrzymany albo nowy dług",
                            horizon: "do końca 2027",
                        },
                    },
                ],
            },
        });
        expect(accepted.ok(), await accepted.text()).toBe(true);
    }
    await page.goto("/companies/HLVD?tab=threads");

    if (thesis.status.kind === "accepted") await claudeResearches("HLVD");

    const thread = page.getByRole("region", { name: "Threads", exact: true }).getByRole("article", { name: "Share buyback", exact: true });
    await expect(thread).toContainText("supports", WHILE_RESEARCHING);
    await expect(thread).toContainText("Management announced a share buyback of up to USD 40 million, paid from cash.");
    await researchEnded(page, "HLVD");
    await page.goto("/");
    const finished = page.getByRole("list", { name: "Entries", exact: true }).getByRole("listitem", { name: "HLVD research", exact: true });
    await expect(finished).toContainText(/^.*Knowledge ready: \d+ fact/u);
    await finished.getByRole("link", { name: "research", exact: true }).click();
    await expect(page).toHaveURL("/companies/HLVD#research");
    await expect(page.getByText(/^Last research /u)).toBeInViewport();
});

test("AC-company-knowledge-30 AC-company-knowledge-32: research Claude starts on the owner's word shows as a mark in the bar, named on hover and focus, which leads to the company page and its chip, and a failed research says why in English and when the app tries again, and keeps what it recorded", async ({
    page,
}) => {
    await known(page, "QRNT");
    await scriptResearch(page, "QRNT", [{ ...call("finish", { summary: "Gotowe.", notFound: REQUIRED_FACTS }), delayMs: 10_000 }]);

    await claudeResearches("QRNT");
    await page.goto("/");

    await page
        .getByRole("banner")
        .getByRole("link", { name: text.bar.researching("QRNT"), exact: true })
        .click();

    await expect(page).toHaveURL("/companies/QRNT");
    await shownAsGoing(page, "QRNT");
    await namedOnHoverAndFocus(page, "QRNT");
    expect((await entriesOf(page, "QRNT", "research-company"))[0]?.actor).toBe("owner-via-claude");
    await researchEnded(page, "QRNT");
    await shownAsEnded(page, "QRNT");

    const before = (await (await page.request.get("/api/companies/QRNT/thesis")).json()) as Schemas["CompanyThesis"];
    await scriptResearch(page, "QRNT", [
        {
            kind: "CallsTools",
            calls: [
                {
                    name: "record_observation",
                    arguments: JSON.stringify({
                        indicator: "shares-outstanding",
                        period: "2026",
                        value: { number: 18_400_000 },
                        source: {
                            url: "https://www.sec.gov/Archives/edgar/data/9000002/000900000226000001/qrnt-s1.htm",
                            kind: "filing",
                            title: "S-1",
                            publishedOn: "2026-03-02",
                            evidence: EVIDENCE,
                        },
                    }),
                },
            ],
        },
        { kind: "Fails", status: 402, text: "Insufficient credits" },
    ]);
    const followed = await page.request.post("/api/actions/change-thesis", {
        data: {
            company: "QRNT",
            sentence: "Quarant Bio wprowadzi lek na rynek przed konkurencją.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Lek dostaje zgodę regulatora",
                        watch: { event: "regulatory" },
                        threshold: "odmowa albo opóźnienie zgody",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
    });
    expect(followed.ok(), await followed.text()).toBe(true);
    if (before.status.kind === "accepted") await claudeResearches("QRNT");
    await page.goto("/companies/QRNT?tab=knowledge");

    await expect(page.getByRole("alert")).toHaveText(
        /^Research stopped\. The researcher ran out of its paid allowance: it needs topping up\. The app will try again (today|tomorrow) at \d\d:\d\d\.$/u,
        WHILE_RESEARCHING,
    );
    await expect(page.getByRole("button", { name: text.buttons.researchFirst, exact: true })).toHaveCount(0);
    await expect(capital(page, "Shares outstanding")).toContainText("company filing, 2026-03-02");
});

test("AC-company-knowledge-24: during a research the researcher reads a company's knowledge, the facts pointing at a competitor and finds facts by words, and a wrong ticker is told what to correct", async ({
    page,
}) => {
    await known(page, "HLVD");
    const marker = fresh(10);
    const rival = fresh();
    const finding = `Merrow Tools obniżył ceny kalibratorów ${marker}`;
    await done(page, "record-observation", {
        company: "HLVD",
        indicator: "competitor-finding",
        subject: { name: "Merrow Tools", ticker: rival },
        value: { text: finding },
        source: { url: `https://example.com/${marker}`, kind: "press", title: "Merrow", publishedOn: "2026-11-20", evidence: EVIDENCE },
    });
    await scriptResearch(page, "HLVD", [
        call("read_knowledge", { ticker: "HLVD" }),
        call("read_relations", { ticker: rival }),
        call("search_knowledge", { text: marker }),
        call("read_relations", { ticker: "not a ticker" }),
        call("finish", { summary: "Przeczytano wiedzę.", notFound: REQUIRED_FACTS }),
    ]);

    await claudeResearches("HLVD");
    await researchEnded(page, "HLVD");

    const { offered, replies } = await researchSeen(page, marker);
    expect(offered).toEqual(expect.arrayContaining(["read_knowledge", "read_relations", "search_knowledge"]));
    const reads = replies.filter(([name]) => name !== "finish");
    expect(reads.map(([name]) => name)).toEqual(["read_knowledge", "read_relations", "search_knowledge", "read_relations"]);
    expect(reads[0]?.[1]).toContain(finding);
    expect(reads[1]?.[1]).toContain(finding);
    expect(reads[2]?.[1]).toContain(finding);
    expect(reads[3]?.[1]).toContain("is not a US ticker: send one such as AAPL.");
});

test("AC-company-knowledge-33: a research that reads until its last turn still ends finished with what it recorded, told its budget from the start, read a fourth part without a record, and after its budget only recording and finish in its last two, over a filings list that knows foreign reports and leaves out insider trades", async ({
    page,
}) => {
    await known(page, "WRNF");
    const budget = await amountOf(page, "recommended", "first");
    const marker = fresh(10);
    const annual = "0009000013-26-000003";
    await scriptResearch(
        page,
        "WRNF",
        costing(
            [
                call("list_filings", {}),
                call("read_filing", { accessionNumber: annual, find: "operating and financial review" }),
                call("record_observation", {
                    indicator: "shares-outstanding",
                    period: "2025",
                    value: { number: 30_500_000 },
                    source: {
                        url: "https://www.sec.gov/Archives/edgar/data/9000013/000900001326000003/wrnf-20251231.htm",
                        kind: "filing",
                        title: "20-F za 2025",
                        publishedOn: "2026-04-28",
                        evidence: EVIDENCE,
                    },
                }),
                ...Array.from({ length: 4 }, () => call("read_filing", { accessionNumber: annual })),
                call("note_not_found", { indicators: ["net-debt"] }),
                ...Array.from({ length: 11 }, () => call("read_filing", { accessionNumber: annual })),
                call("finish", { summary: `Przeczytano raport roczny ${marker}.`, notFound: REQUIRED_FACTS }),
            ],
            budget / 16,
        ),
    );

    await claudeResearches("WRNF");
    await researchEnded(page, "WRNF");
    await page.goto("/companies/WRNF?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(page.getByText("Research stopped")).toHaveCount(0);
    const all = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    const ofCompany = all.filter((body) => JSON.stringify(body).includes("Wrenfield Corp."));
    const task = ofCompany.filter((body) => body.messages.length === 2).at(-1);
    const last = ofCompany.at(-1);
    const finishing = ofCompany.slice(-2);
    expect(task?.messages.find((message) => message.role === "user")?.content).toContain(told(budget));
    const closing = ["record_observation", "record_event", "note_not_found", "finish"];
    expect(finishing.map((body) => (body.tools ?? []).map((tool) => tool.function?.name))).toEqual([closing, closing]);
    expect(finishing.map((body) => body.tool_choice?.function.name)).toEqual([undefined, "finish"]);
    expect(ofCompany.at(-3)?.tool_choice).toBeUndefined();
    const reads = last?.messages.filter((message) => message.role === "tool").slice(3) ?? [];
    expect(reads.slice(0, 3).map((message) => message.content?.startsWith("Characters "))).toEqual([true, true, true]);
    expect(reads[3]?.content).toMatch(/^Characters /u);
    expect(reads[4]?.content).toMatch(/^Noted as not found: net-debt/u);
    expect(reads[5]?.content).toMatch(/^Characters /u);
    expect(reads.at(-1)?.content).toMatch(/^Refused, nothing run: the budget is spent/u);
    expect(last?.messages.some((message) => message.role === "user" && message.content?.startsWith("The budget is spent"))).toBe(true);
    const listed = last?.messages.find((message) => message.role === "tool")?.content ?? "";
    expect(listed).toContain('"form":"20-F"');
    expect(listed).not.toContain('"form":"4"');
    const found = last?.messages.filter((message) => message.role === "tool")[1]?.content ?? "";
    expect(found).toMatch(
        /^"operating and financial review" occurs here in the \d+ characters; .*\n- offset \d+: Operating and Financial Review/u,
    );
    await expect(capital(page, "Shares outstanding")).toContainText("company filing, 2026-04-28");
});

test("AC-company-knowledge-34: a first research that ends without recording anything says so instead of passing for finished", async ({
    page,
}) => {
    await known(page, "LRKM");
    await scriptResearch(page, "LRKM", [call("finish", { summary: "Gotowe.", notFound: REQUIRED_FACTS })]);

    await claudeResearches("LRKM");
    await page.goto("/companies/LRKM?tab=knowledge");

    await expect(page.getByRole("alert")).toHaveText(
        /^Research stopped\. The researcher finished without recording any fact or event\. The app will try again (today|tomorrow) at \d\d:\d\d\.$/u,
        WHILE_RESEARCHING,
    );
});

test("AC-company-knowledge-34 AC-company-knowledge-31: a quiet research of a company that already has knowledge still ends finished, and the page tells what the knowledge holds apart from what the last research added", async ({
    page,
}) => {
    await known(page, "BRKL");
    const marker = fresh(10);
    await scriptResearch(page, "BRKL", [
        call("record_observation", {
            indicator: "shares-outstanding",
            period: "2025",
            value: { number: 9_000_000 },
            source: {
                url: `https://example.com/${marker}`,
                kind: "press",
                title: "Brackley",
                publishedOn: "2026-11-22",
                evidence: EVIDENCE,
            },
        }),
        call("finish", {
            summary: `Zapisano liczbę akcji ${marker}.`,
            notFound: REQUIRED_FACTS.filter((fact) => fact !== "shares-outstanding"),
        }),
    ]);
    await claudeResearches("BRKL");
    await researchEnded(page, "BRKL");
    await scriptResearch(page, "BRKL", [call("finish", { summary: `Nic nowego ${marker}.`, notFound: REQUIRED_FACTS })]);

    await claudeResearches("BRKL");
    await researchEnded(page, "BRKL");
    await page.goto("/companies/BRKL?tab=knowledge");

    await expect(page.getByText(/^Last research .+ found nothing new\.$/u)).toBeVisible();
    await expect(page.getByText(/^Knowledge: [1-9]\d* facts?/u)).toBeVisible();
    await expect(page.getByText("Research stopped")).toHaveCount(0);
});

test("AC-company-knowledge-35: a first research cannot finish until every required fact is recorded or named as not found, its task names those facts, and after each step the researcher is told only where it stands", async ({
    page,
}) => {
    await known(page, "CRVN");
    const marker = fresh(10);
    await scriptResearch(page, "CRVN", [
        call("record_observation", {
            indicator: "shares-outstanding",
            period: "2025",
            value: { number: 12_000_000 },
            source: {
                url: `https://example.com/${marker}`,
                kind: "press",
                title: "Corvane",
                publishedOn: "2026-11-20",
                evidence: EVIDENCE,
            },
        }),
        call("finish", { summary: `Zapisano liczbę akcji ${marker}.` }),
        call("finish", {
            summary: `Zapisano liczbę akcji ${marker}.`,
            notFound: REQUIRED_FACTS.filter((fact) => fact !== "shares-outstanding"),
        }),
    ]);

    await claudeResearches("CRVN");
    await researchEnded(page, "CRVN");
    await page.goto("/companies/CRVN?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(capital(page, "Shares outstanding")).toContainText("press, 2026-11-20");
    const all = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    const last = all.filter((body) => JSON.stringify(body).includes(marker)).at(-1);
    const told = (last?.messages ?? []).map((message) => message.content ?? "");
    const task = told.find((content) => content.startsWith("Research Corvane")) ?? "";
    expect(task).toContain("named in finish's notFound: ");
    expect(task).toContain("net-debt");
    const afterStep = told.filter((content) => content.startsWith("Turn "));
    expect(afterStep[0]).toMatch(
        /^Turn 1: the conversation is \d+ tokens, \d+ tokens in all so far, \$[\d.]+ of \$[\d.]+ spent, [\d.]+ minutes\.$/u,
    );
    expect(told.some((content) => content.startsWith("Not recorded yet: "))).toBe(false);
    expect(told.find((content) => content.startsWith("Not finished: the facts "))).toContain("are neither recorded nor listed in notFound");
});

test("AC-company-knowledge-38: a first research cannot finish until every revenue engine it recorded has its payer and its offering, recorded or named as not found for that engine", async ({
    page,
}) => {
    await known(page, "CRVN");
    const marker = fresh(10);
    const engine = (indicator: string, name: string, value: object, period?: string) =>
        call("record_observation", {
            indicator,
            subject: { name },
            ...(period === undefined ? {} : { period }),
            value,
            source: {
                url: `https://example.com/${marker}-${indicator}-${name}`,
                kind: "press",
                title: "Corvane",
                publishedOn: "2026-11-20",
                evidence: EVIDENCE,
            },
        });
    const others = REQUIRED_FACTS.filter((fact) => fact !== "revenue-engine-share");
    await scriptResearch(page, "CRVN", [
        engine("revenue-engine-payer", "Subskrypcje", { text: "floty ciężarówek" }),
        engine("revenue-engine-offering", "Subskrypcje", { text: "śledzenie pojazdów" }),
        engine("revenue-engine-share", "Sprzęt", { number: 20 }, "2025"),
        call("finish", { summary: `Zapisano silniki ${marker}.`, notFound: others }),
        call("list_filings", {}),
        call("note_not_found", { indicators: ["revenue-engine-offering of Sprzęt"] }),
        call("finish", { summary: `Zapisano silniki ${marker}.`, notFound: [...others, "revenue-engine-payer of Sprzęt"] }),
    ]);

    await claudeResearches("CRVN");
    await researchEnded(page, "CRVN");
    await page.goto("/companies/CRVN?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    const { replies } = await researchSeen(page, marker);
    const refused = replies.find(([name, content]) => name === "finish" && content.startsWith("Not finished: the facts "))?.[1] ?? "";
    expect(refused).toContain("revenue-engine-payer of Sprzęt");
    expect(refused).toContain("revenue-engine-offering of Sprzęt");
    expect(refused).not.toContain("of Subskrypcje");
    expect(replies.find(([name]) => name === "note_not_found")?.[1]).toContain("Noted as not found: revenue-engine-offering of Sprzęt");
    expect(replies.filter(([name]) => name === "finish")).toHaveLength(1);
});

test("AC-company-knowledge-35: a first research whose budget runs out before every required fact is recorded or named as not found ends finished and keeps what it recorded", async ({
    page,
}) => {
    await known(page, "PBWH");
    const budget = await amountOf(page, "recommended", "first");
    const marker = fresh(10);
    await scriptResearch(page, "PBWH", [
        call("record_observation", {
            indicator: "shares-outstanding",
            period: "2025",
            value: { number: 8_000_000 },
            source: {
                url: `https://example.com/${marker}`,
                kind: "press",
                title: "Pebworth",
                publishedOn: "2026-11-21",
                evidence: EVIDENCE,
            },
        }),
        ...Array.from({ length: 19 }, () => call("finish", { summary: `Zapisano liczbę akcji ${marker}.` }, budget / 16)),
    ]);

    await claudeResearches("PBWH");
    await researchEnded(page, "PBWH");
    await page.goto("/companies/PBWH?tab=knowledge");

    await expect(page.getByText(/^Last research /u)).toBeVisible();
    await expect(page.getByRole("alert")).toHaveCount(0);
    await expect(capital(page, "Shares outstanding")).toContainText("press, 2026-11-21");
});
