import { expect, type Locator, type Page, test } from "@playwright/test";

const TWIN = process.env["E2E_TWIN_URL"] ?? "";
const MCP = `http://127.0.0.1:${process.env["E2E_SERVER_PORT"] ?? "6371"}/mcp`;
const WHILE_RESEARCHING = { timeout: 20_000 };

test.describe.configure({ mode: "serial" });

interface Run {
    ticker: string;
    state: "running" | "finished" | "failed";
}

async function known(page: Page, ticker: string, name: string): Promise<void> {
    const response = await page.request.post("/api/actions/start-following-company", { data: { ticker, name } });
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

async function claudeResearches(page: Page, ticker: string): Promise<void> {
    const response = await page.request.post(MCP, {
        headers: { Accept: "application/json, text/event-stream" },
        data: {
            jsonrpc: "2.0",
            id: 1,
            method: "tools/call",
            params: { name: "research-company", arguments: { ownerAsked: true, input: { ticker } } },
        },
    });
    expect(response.ok()).toBe(true);
    expect(await response.text()).not.toContain('"isError":true');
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

function historyOf(page: Page): Locator {
    return page.getByRole("list", { name: "Historia" }).getByRole("listitem");
}

function researchButton(page: Page, name = "Zbadaj spółkę"): Locator {
    return page.getByRole("button", { name, exact: true });
}

test("AC-interface-29 AC-interface-30 AC-interface-31: one button starts the research, the bar and the page say it goes, and its end says what it found", async ({
    page,
}) => {
    await known(page, "HLVD", "Halvard Instruments");
    await page.goto("/spolki/HLVD");

    await researchButton(page).click();

    await expect(page.getByRole("banner").getByText("Badam HLVD…", { exact: true })).toBeVisible();
    await expect(page.getByText(/^Badanie trwa od \d\d:\d\d\.$/u)).toBeVisible();
    await expect(researchButton(page)).toBeDisabled();
    await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-02-24", WHILE_RESEARCHING);
    const summary = page.getByText(/^Zbadano .+: 3 fakty i 1 zdarzenie z 2 dokumentów, \d+ (pole|pola|pól) bez danych\.$/u);
    await expect(summary).toBeVisible(WHILE_RESEARCHING);
    const empty = await knowledgeOf(page).getByText("brak danych", { exact: true }).count();
    await expect(summary).toContainText(`dokumentów, ${empty} `);
    await expect(page.getByRole("banner").getByText(/^Badam/u)).toHaveCount(0);
    await expect(researchButton(page)).toBeEnabled();
});

test("AC-ontology-actions-12: the researcher records knowledge as the agent on the owner's request, and a correction in the conversation is Claude's", async ({
    page,
}) => {
    await known(page, "HLVD", "Halvard Instruments");
    await page.goto("/spolki/HLVD");
    const started = page.waitForResponse("**/api/actions/research-company");
    await researchButton(page).click();
    expect((await started).ok()).toBe(true);
    await ended(page, "HLVD");

    const correction = await page.request.post(MCP, {
        headers: { Accept: "application/json, text/event-stream" },
        data: {
            jsonrpc: "2.0",
            id: 1,
            method: "tools/call",
            params: {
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
            },
        },
    });
    expect(correction.ok()).toBe(true);

    await expect(historyOf(page).first()).toContainText("Claude", WHILE_RESEARCHING);
    await expect(historyOf(page).first()).toContainText("Zapisano fakt");
    const research = historyOf(page).filter({ hasText: "Zlecono badanie spółki" }).first();
    await expect(research).toContainText("Ty");
    await expect(historyOf(page).filter({ hasText: "Agent" }).filter({ hasText: "Zapisano fakt" }).first()).toBeVisible();
    await expect(historyOf(page).filter({ hasText: "Agent" }).filter({ hasText: "Zapisano zdarzenie" }).first()).toBeVisible();
});

test("AC-interface-29: research Claude starts on the owner's word shows in the bar and on the page", async ({ page }) => {
    await known(page, "QRNT", "Quarant Bio");
    await script(page, [{ kind: "Says", text: "Gotowe.", delayMs: 6000 }]);

    await claudeResearches(page, "QRNT");
    await page.goto("/spolki/QRNT");

    await expect(page.getByRole("banner").getByText("Badam QRNT…", { exact: true })).toBeVisible();
    await expect(page.getByText(/^Badanie trwa od \d\d:\d\d\.$/u)).toBeVisible();
    await expect(researchButton(page)).toBeDisabled();
    await expect(historyOf(page).filter({ hasText: "Zlecono badanie spółki" }).first()).toContainText("Ty, przez Claude'a");
    await ended(page, "QRNT");
});

test("AC-interface-32: a failed research says why in Polish, offers to research again and keeps what it recorded", async ({ page }) => {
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
        "Badanie przerwane. Na koncie OpenRouter skończyły się środki: doładuj je i zbadaj ponownie.",
        WHILE_RESEARCHING,
    );
    await expect(researchButton(page, "Zbadaj ponownie")).toBeEnabled();
    await expect(capital(page, "Liczba akcji")).toContainText("raport spółki, 2026-03-02");
});
