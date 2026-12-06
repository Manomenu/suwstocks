import { expect, type Locator, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { historyOf } from "../../e2e/history";
import { RESEARCH } from "../../e2e/tags";

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";
const WHILE_RESEARCHING = { timeout: 20_000 };

test.describe.configure({ mode: "serial" });

interface Run {
    ticker: string;
    state: "running" | "finished" | "failed";
}

async function known(page: Page, ticker: string, name: string): Promise<void> {
    const response = await page.request.post("/api/actions/add-company", { data: { ticker, name } });
    expect(response.ok() || response.status() === 422).toBe(true);
}

async function script(page: Page, turns: object[]): Promise<void> {
    const response = await page.request.post(`${TWIN}/openrouter/twin/script`, { data: turns });
    expect(response.ok()).toBe(true);
}

async function ended(page: Page, ticker: string): Promise<void> {
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            return runs.find((run) => run.ticker === ticker)?.state;
        }, WHILE_RESEARCHING)
        .not.toBe("running");
}

async function claudeResearches(ticker: string): Promise<void> {
    const result = await asClaude(MCP_DOOR, (claude) =>
        claude.callTool({ name: "research-company", arguments: { ownerAsked: true, input: { ticker } } }),
    );
    expect(result.isError).not.toBe(true);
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

function researchButton(page: Page, name: string | RegExp = /^Zbadaj (spółkę|ponownie)$/u): Locator {
    return page.getByRole("button", { name, exact: true });
}

test(
    "AC-interface-29 AC-interface-30 AC-interface-31: the primary button starts the first research, the bar and the page say it goes, no second run starts meanwhile, its end says what it found and offers to research again, and a re-run keeps saying so",
    RESEARCH,
    async ({ page }) => {
        await known(page, "HLVD", "Halvard Instruments");
        await page.goto("/spolki/HLVD");
        await expect(researchButton(page, "Zbadaj spółkę")).toHaveAttribute("data-variant", "default");

        await researchButton(page, "Zbadaj spółkę").click();

        await shownAsGoing(page, "HLVD");
        await expect(researchButton(page, "Zbadaj spółkę")).toBeDisabled();
        const second = await page.request.post("/api/actions/research-company", { data: { ticker: "HLVD" } });
        expect(second.status()).toBe(422);
        expect(((await second.json()) as { code: string }).code).toBe("research-running");
        await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-02-24", WHILE_RESEARCHING);
        const summary = page.getByText(/^Zbadano .+: 3 fakty i 1 zdarzenie z 2 dokumentów, \d+ (pole|pola|pól) bez danych\.$/u);
        await expect(summary).toBeVisible(WHILE_RESEARCHING);
        const empty = await knowledgeOf(page).getByText("brak danych", { exact: true }).count();
        await expect(summary).toContainText(`dokumentów, ${empty} `);
        await shownAsEnded(page);
        await expect(researchButton(page, "Zbadaj ponownie")).toBeEnabled();
        await expect(researchButton(page, "Zbadaj ponownie")).toHaveAttribute("data-variant", "outline");

        await researchButton(page, "Zbadaj ponownie").click();

        await expect(researchMark(page, "HLVD")).toBeVisible();
        await expect(researchButton(page, "Zbadaj ponownie")).toBeDisabled();
        await ended(page, "HLVD");
        await expect(researchButton(page, "Zbadaj ponownie")).toBeEnabled();
        await shownAsEnded(page);
    },
);

test(
    "AC-ontology-actions-12: the researcher records knowledge as the agent on the owner's request, and a correction in the conversation is Claude's",
    RESEARCH,
    async ({ page }) => {
        await known(page, "HLVD", "Halvard Instruments");
        await page.goto("/spolki/HLVD");
        const started = page.waitForResponse("**/api/actions/research-company");
        await researchButton(page).click();
        expect((await started).ok()).toBe(true);
        await ended(page, "HLVD");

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
        const research = history.filter({ hasText: "Zlecono badanie spółki" }).first();
        await expect(research).toContainText("Ty");
        await expect(history.filter({ hasText: "Badacz" }).filter({ hasText: "Zapisano fakt" }).first()).toBeVisible();
        await expect(history.filter({ hasText: "Badacz" }).filter({ hasText: "Zapisano zdarzenie" }).first()).toBeVisible();
    },
);

test(
    "AC-interface-29: research Claude starts on the owner's word shows as a mark in the bar, named on hover and focus, which leads to the company page and its chip",
    RESEARCH,
    async ({ page }) => {
        await known(page, "QRNT", "Quarant Bio");
        await script(page, [{ kind: "Says", text: "Gotowe.", delayMs: 10_000 }]);

        await claudeResearches("QRNT");
        await page.goto("/");

        await researchMark(page, "QRNT").click();

        await expect(page).toHaveURL("/spolki/QRNT");
        await shownAsGoing(page, "QRNT");
        await namedOnHoverAndFocus(page, "QRNT");
        await expect(researchButton(page)).toBeDisabled();
        await expect((await historyOf(page)).filter({ hasText: "Zlecono badanie spółki" }).first()).toContainText("Ty, przez Claude'a");
        await ended(page, "QRNT");
        await shownAsEnded(page);
    },
);

test(
    "AC-interface-32: a failed research says why in Polish, offers to research again and keeps what it recorded",
    RESEARCH,
    async ({ page }) => {
        await known(page, "QRNT", "Quarant Bio");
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
        await page.goto("/spolki/QRNT");

        await researchButton(page).click();

        await expect(page.getByRole("alert")).toHaveText(
            "Badanie przerwane. Badaczowi skończył się opłacony limit pracy: gdy go doładujesz, zbadaj ponownie.",
            WHILE_RESEARCHING,
        );
        await expect(researchButton(page, "Zbadaj ponownie")).toBeEnabled();
        await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-03-02");
    },
);

test(
    "AC-interface-41: with a thesis the researcher judges the buy-back toward an assumption and opens its thread, and the finished research reaches the list",
    RESEARCH,
    async ({ page }) => {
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
        await page.goto("/spolki/HLVD");

        await researchButton(page).click();

        const thread = page.getByRole("region", { name: "Wątki", exact: true }).getByRole("article", { name: "Skup akcji", exact: true });
        await expect(thread).toContainText("wspiera", WHILE_RESEARCHING);
        await expect(thread).toContainText("Zarząd ogłosił skup akcji do 40 mln USD, finansowany z gotówki.");
        await ended(page, "HLVD");
        await page.goto("/");
        const finished = page
            .getByRole("list", { name: "Wpisy", exact: true })
            .getByRole("listitem", { name: "HLVD badanie", exact: true });
        await expect(finished).toContainText(/^.*Wiedza gotowa: \d+ fakt/u);
        await finished.getByRole("link", { name: "badanie", exact: true }).click();
        await expect(page).toHaveURL("/spolki/HLVD#badanie");
        await expect(page.getByText(/^Zbadano /u)).toBeInViewport();
    },
);
