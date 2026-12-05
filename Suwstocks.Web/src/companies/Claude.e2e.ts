import { expect, type Page, test } from "@playwright/test";

const MCP = `http://127.0.0.1:${process.env["E2E_SERVER_PORT"] ?? "6371"}/mcp`;

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function followThroughClaude(page: Page, ticker: string, ownerAsked: boolean) {
    const response = await page.request.post(MCP, {
        headers: { Accept: "application/json, text/event-stream" },
        data: {
            jsonrpc: "2.0",
            id: 1,
            method: "tools/call",
            params: { name: "start-following-company", arguments: { ownerAsked, input: { ticker, name: `Spółka ${ticker}` } } },
        },
    });
    expect(response.ok()).toBe(true);
}

test("AC-ontology-actions-8: a company Claude starts following on the owner's word shows on its page with the owner, through Claude, in its history", async ({
    page,
}) => {
    const ticker = freshTicker();

    await followThroughClaude(page, ticker, true);
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByRole("heading", { level: 1, name: `Spółka ${ticker}` })).toBeVisible();
    const history = page.getByRole("list", { name: "Historia" }).getByRole("listitem");
    await expect(history).toHaveCount(1);
    await expect(history.first()).toContainText("Ty, przez Claude'a");
    await expect(history.first()).toContainText("Rozpoczęto śledzenie spółki");
});

test("AC-ontology-actions-8: a company Claude is asked to follow without the owner's word is not followed", async ({ page }) => {
    const ticker = freshTicker();

    await followThroughClaude(page, ticker, false);
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByRole("heading", { level: 1, name: "Nie ma takiej spółki" })).toBeVisible();
});
