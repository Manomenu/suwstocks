import { expect, type Locator, type Page, test } from "@playwright/test";

import { done, fresh } from "../../e2e/actions";
import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { historyOf } from "../../e2e/history";
import { claudeResearches, researchEnded, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";

test.describe.configure({ mode: "serial", ...RESEARCH });

async function known(page: Page, ticker: string, name: string): Promise<void> {
    const response = await page.request.post("/api/actions/add-company", { data: { ticker, name } });
    expect(response.ok() || response.status() === 422).toBe(true);
    await researchEnded(page, ticker);
}

async function script(page: Page, turns: object[]): Promise<void> {
    const response = await page.request.post(`${TWIN}/openrouter/twin/script`, { data: turns });
    expect(response.ok()).toBe(true);
}

interface ModelMessage {
    role: string;
    content?: string | null;
    tool_call_id?: string;
    tool_calls?: { id: string; function: { name: string } }[];
}

interface ModelRequest {
    messages: ModelMessage[];
    tools?: { function: { name: string } }[];
}

async function researchSeen(page: Page, marker: string): Promise<{ offered: string[]; replies: [string, string][] }> {
    const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as ModelRequest[];
    const last = bodies.filter((body) => JSON.stringify(body).includes(marker)).at(-1);
    const messages = last?.messages ?? [];
    const names = new Map(messages.flatMap((message) => message.tool_calls ?? []).map((call) => [call.id, call.function.name]));
    return {
        offered: (last?.tools ?? []).map((tool) => tool.function.name),
        replies: messages
            .filter((message) => message.role === "tool")
            .map((message) => [names.get(message.tool_call_id ?? "") ?? "", message.content ?? ""]),
    };
}

function knowledgeOf(page: Page): Locator {
    return page.getByRole("region", { name: "Wiedza", exact: true });
}

function capital(page: Page, indicator: string): Locator {
    return knowledgeOf(page)
        .getByRole("table", { name: "Kapitał", exact: true })
        .getByRole("row")
        .filter({ has: page.getByRole("rowheader", { name: indicator, exact: true }) })
        .locator("[data-fact]");
}

function researchMark(page: Page, tickers: string): Locator {
    return page.getByRole("banner").getByRole("link", { name: `Badam ${tickers}`, exact: true });
}

async function shownAsGoing(page: Page, ticker: string): Promise<void> {
    await expect(researchMark(page, ticker)).toBeVisible();
    await expect(page.getByRole("banner").getByText(/Badam/u)).toHaveCount(0);
    await expect(page.getByText(/^Badanie trwa od \d\d:\d\d$/u)).toBeVisible();
}

async function namedOnHoverAndFocus(page: Page, ticker: string): Promise<void> {
    const mark = researchMark(page, ticker);
    const tooltip = page.getByRole("tooltip");
    await page.mouse.move(10, 500);
    await mark.hover();
    await expect(tooltip).toHaveText(`Badam ${ticker}`);
    await page.mouse.move(10, 500, { steps: 10 });
    await expect(tooltip).toHaveCount(0);
    await mark.blur();
    await mark.focus();
    await expect(tooltip).toHaveText(`Badam ${ticker}`);
    await mark.blur();
    await expect(tooltip).toHaveCount(0);
}

async function shownAsEnded(page: Page): Promise<void> {
    await expect(page.getByRole("banner").getByRole("link", { name: /^Badam/u })).toHaveCount(0);
    await expect(page.getByText(/^Badanie trwa/u)).toHaveCount(0);
}

test("AC-interface-54 AC-interface-31 AC-service-twin-11 AC-ontology-actions-12: adding a company starts its research with no button, the bar and the page say it goes, and its end says what it found", async ({
    page,
}) => {
    await page.goto("/spolki/HLVD");
    await page.getByLabel("Nazwa", { exact: true }).fill("Halvard Instruments");

    await page.getByRole("button", { name: "Dodaj spółkę", exact: true }).click();

    await shownAsGoing(page, "HLVD");
    await expect(page.getByRole("button", { name: /^Zbadaj/u })).toHaveCount(0);
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-02-24", WHILE_RESEARCHING);
    const summary = page.getByText(/^Zbadano .+: 3 fakty i 1 zdarzenie z 2 dokumentów, \d+ (pole|pola|pól) bez danych\.$/u);
    await expect(summary).toBeVisible(WHILE_RESEARCHING);
    const empty = await knowledgeOf(page).getByText("brak danych", { exact: true }).count();
    await expect(summary).toContainText(`dokumentów, ${empty} `);
    await shownAsEnded(page);
    await expect(page.getByRole("button", { name: /^Zbadaj/u })).toHaveCount(0);
    const history = await historyOf(page);
    await expect(history.filter({ hasText: "Zlecono badanie spółki" }).first()).toContainText("Automatycznie, po Twojej decyzji");
});

test("AC-ontology-actions-12: the researcher records knowledge as the agent after the company is added, and a correction in the conversation is Claude's", async ({
    page,
}) => {
    await known(page, "HLVD", "Halvard Instruments");
    await page.goto("/spolki/HLVD");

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
                    },
                },
            },
        }),
    );
    expect(correction.isError).not.toBe(true);

    const history = await historyOf(page);
    await expect(history.first()).toContainText("Claude", WHILE_RESEARCHING);
    await expect(history.first()).toContainText("Zapisano fakt");
    const research = history.filter({ hasText: "Zlecono badanie spółki" }).last();
    await expect(research).toContainText("Automatycznie, po Twojej decyzji");
    await expect(history.filter({ hasText: "Badacz" }).filter({ hasText: "Zapisano fakt" }).first()).toBeVisible();
    await expect(history.filter({ hasText: "Badacz" }).filter({ hasText: "Zapisano zdarzenie" }).first()).toBeVisible();
});

test("AC-interface-54: research Claude starts on the owner's word shows as a mark in the bar, named on hover and focus, which leads to the company page and its chip", async ({
    page,
}) => {
    await known(page, "QRNT", "Quarant Bio");
    await script(page, [{ kind: "Says", text: "Gotowe.", delayMs: 10_000 }]);

    await claudeResearches("QRNT");
    await page.goto("/");

    await researchMark(page, "QRNT").click();

    await expect(page).toHaveURL("/spolki/QRNT");
    await shownAsGoing(page, "QRNT");
    await namedOnHoverAndFocus(page, "QRNT");
    await expect((await historyOf(page)).filter({ hasText: "Zlecono badanie spółki" }).first()).toContainText("Ty, przez Claude'a");
    await researchEnded(page, "QRNT");
    await shownAsEnded(page);
});

test("AC-interface-32: a failed research says why in Polish and when the app tries again, and keeps what it recorded", async ({ page }) => {
    await known(page, "QRNT", "Quarant Bio");
    const before = (await (await page.request.get("/api/companies/QRNT/thesis")).json()) as { sentence: string | null };
    await script(page, [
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
    if (before.sentence !== null) await claudeResearches("QRNT");
    await page.goto("/spolki/QRNT?zakladka=wiedza");

    await expect(page.getByRole("alert")).toHaveText(
        /^Badanie przerwane\. Badaczowi skończył się opłacony limit pracy: trzeba go doładować\. Aplikacja spróbuje znowu (dziś|jutro) o \d\d:\d\d\.$/u,
        WHILE_RESEARCHING,
    );
    await expect(page.getByRole("button", { name: /^Zbadaj/u })).toHaveCount(0);
    await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-03-02");
});

test("AC-interface-41: with a thesis the researcher judges the buy-back toward an assumption and opens its thread, and the finished research reaches the list", async ({
    page,
}) => {
    await known(page, "HLVD", "Halvard Instruments");
    const thesis = (await (await page.request.get("/api/companies/HLVD/thesis")).json()) as { sentence: string | null };
    if (thesis.sentence === null) {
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
    await page.goto("/spolki/HLVD?zakladka=watki");

    if (thesis.sentence !== null) await claudeResearches("HLVD");

    const thread = page.getByRole("region", { name: "Wątki", exact: true }).getByRole("article", { name: "Skup akcji", exact: true });
    await expect(thread).toContainText("wspiera", WHILE_RESEARCHING);
    await expect(thread).toContainText("Zarząd ogłosił skup akcji do 40 mln USD, finansowany z gotówki.");
    await researchEnded(page, "HLVD");
    await page.goto("/");
    const finished = page.getByRole("list", { name: "Wpisy", exact: true }).getByRole("listitem", { name: "HLVD badanie", exact: true });
    await expect(finished).toContainText(/^.*Wiedza gotowa: \d+ fakt/u);
    await finished.getByRole("link", { name: "badanie", exact: true }).click();
    await expect(page).toHaveURL("/spolki/HLVD#badanie");
    await expect(page.getByText(/^Zbadano /u)).toBeInViewport();
});

test("AC-company-knowledge-24: during a research the researcher reads a company's knowledge, the facts pointing at a competitor and finds facts by words, and a wrong ticker is told what to correct", async ({
    page,
}) => {
    await known(page, "HLVD", "Halvard Instruments");
    const marker = fresh(10);
    const rival = fresh();
    const finding = `Merrow Tools obniżył ceny kalibratorów ${marker}`;
    await done(page, "record-observation", {
        company: "HLVD",
        indicator: "competitor-finding",
        subject: { name: "Merrow Tools", ticker: rival },
        value: { text: finding },
        source: { url: `https://example.com/${marker}`, kind: "press", title: "Merrow", publishedOn: "2026-11-20" },
    });
    const call = (name: string, args: object) => ({ kind: "CallsTools", calls: [{ name, arguments: JSON.stringify(args) }] });
    await script(page, [
        call("read_knowledge", { ticker: "HLVD" }),
        call("read_relations", { ticker: rival }),
        call("search_knowledge", { text: marker }),
        call("read_relations", { ticker: "not a ticker" }),
        call("finish", { summary: "Przeczytano wiedzę." }),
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
