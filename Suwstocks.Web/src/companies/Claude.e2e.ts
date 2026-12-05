import { expect, type Page, test } from "@playwright/test";

const MCP = `http://127.0.0.1:${process.env["E2E_SERVER_PORT"] ?? "6371"}/mcp`;

interface ToolResult {
    isError?: boolean;
    content: { text: string }[];
}

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function callTool(page: Page, name: string, args: object): Promise<ToolResult> {
    const response = await page.request.post(MCP, {
        headers: { Accept: "application/json, text/event-stream" },
        data: { jsonrpc: "2.0", id: 1, method: "tools/call", params: { name, arguments: args } },
    });
    expect(response.ok()).toBe(true);
    const data = (await response.text()).split("\n").find((line) => line.startsWith("data:")) ?? "";
    return (JSON.parse(data.slice("data:".length)) as { result: ToolResult }).result;
}

function thesisThroughClaude(page: Page, ticker: string, ownerAsked: boolean) {
    return callTool(page, "change-thesis", {
        ownerAsked,
        input: {
            company: ticker,
            sentence: "Spółka zamienia klientów w abonament.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Abonament rośnie szybciej niż sprzęt",
                        watch: { event: "results" },
                        threshold: "dwa kwartały wolniej",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
    });
}

async function add(page: Page, ticker: string) {
    const response = await page.request.post("/api/actions/add-company", { data: { ticker, name: `Spółka ${ticker}` } });
    expect(response.ok()).toBe(true);
}

function share(ticker: string, number: number, withSource = true) {
    return {
        company: ticker,
        indicator: "revenue-engine-share",
        subject: { name: "Chmura dowodów" },
        period: "2025-Q3",
        value: { number },
        ...(withSource
            ? {
                  source: {
                      url: `https://example.com/${freshTicker()}${freshTicker()}`,
                      kind: "filing",
                      title: "Raport 10-Q",
                      publishedOn: "2025-10-28",
                  },
              }
            : {}),
    };
}

function historyOf(page: Page) {
    return page.getByRole("list", { name: "Historia", exact: true }).getByRole("listitem");
}

test("AC-ontology-actions-8: a thesis Claude writes on the owner's word holds, the company is followed, and the history says the owner did it through Claude", async ({
    page,
}) => {
    const ticker = freshTicker();
    await add(page, ticker);

    await thesisThroughClaude(page, ticker, true);
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByText("Spółka zamienia klientów w abonament.", { exact: true })).toBeVisible();
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    await expect(historyOf(page)).toHaveCount(2);
    await expect(historyOf(page).first()).toContainText("Ty, przez Claude'a");
    await expect(historyOf(page).first()).toContainText("Zmieniono tezę");
});

test("AC-ontology-actions-8: a thesis Claude writes without the owner's word is refused and the company is not followed", async ({
    page,
}) => {
    const ticker = freshTicker();
    await add(page, ticker);

    const result = await thesisThroughClaude(page, ticker, false);
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    await expect(page.getByText("Ta spółka nie ma jeszcze tezy. Wypracujesz ją z Claude'em w rozmowie.", { exact: true })).toBeVisible();
    await expect(
        page.getByText("Poznajesz tę spółkę. Śledzenie zacznie się, gdy przyjmiesz jej pierwszą tezę.", { exact: true }),
    ).toBeVisible();
    await expect(historyOf(page)).toHaveCount(1);
});

test("AC-ontology-actions-11: a fact Claude records is the same action as an agent's, and its history line says Claude", async ({
    page,
}) => {
    const ticker = freshTicker();
    await add(page, ticker);
    const byAgent = await page.request.post("/api/actions/record-observation", { data: share(ticker, 30), headers: { Actor: "agent" } });
    expect(byAgent.ok()).toBe(true);

    const byClaude = await callTool(page, "record-observation", { input: share(ticker, 34.5) });
    await page.goto(`/spolki/${ticker}`);

    expect(byClaude.isError).not.toBe(true);
    await expect(historyOf(page)).toHaveCount(3);
    await expect(historyOf(page).nth(0)).toContainText("Claude");
    await expect(historyOf(page).nth(0)).not.toContainText("Ty");
    await expect(historyOf(page).nth(0)).toContainText("Zapisano fakt");
    await expect(historyOf(page).nth(1)).toContainText("Agent");
    await expect(historyOf(page).nth(1)).toContainText("Zapisano fakt");
});

test("AC-ontology-actions-10: a fact Claude records without a source is refused with the reason source missing and changes nothing", async ({
    page,
}) => {
    const ticker = freshTicker();
    await add(page, ticker);

    const result = await callTool(page, "record-observation", { input: share(ticker, 34.5, false) });
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    expect(result.content[0]?.text).toContain("source-missing");
    await expect(historyOf(page)).toHaveCount(1);
    await expect(page.getByRole("region", { name: "Wiedza", exact: true }).locator("[data-fact]")).toHaveCount(0);
});
