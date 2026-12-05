import { expect, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

function callTool(name: string, args: Record<string, unknown>) {
    return asClaude(MCP_DOOR, (claude) => claude.callTool({ name, arguments: args }));
}

function followThroughClaude(ticker: string, ownerAsked: boolean) {
    return callTool("start-following-company", { ownerAsked, input: { ticker, name: `Spółka ${ticker}` } });
}

async function follow(page: Page, ticker: string) {
    const response = await page.request.post("/api/actions/start-following-company", { data: { ticker, name: `Spółka ${ticker}` } });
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
    return page.getByRole("list", { name: "Historia" }).getByRole("listitem");
}

test("AC-ontology-actions-8: a company Claude starts following on the owner's word shows on its page with the owner, through Claude, in its history", async ({
    page,
}) => {
    const ticker = freshTicker();

    await followThroughClaude(ticker, true);
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByRole("heading", { level: 1, name: `Spółka ${ticker}` })).toBeVisible();
    await expect(historyOf(page)).toHaveCount(1);
    await expect(historyOf(page).first()).toContainText("Ty, przez Claude'a");
    await expect(historyOf(page).first()).toContainText("Rozpoczęto śledzenie spółki");
});

test("AC-ontology-actions-8: a company Claude is asked to follow without the owner's word is not followed", async ({ page }) => {
    const ticker = freshTicker();

    const result = await followThroughClaude(ticker, false);
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    await expect(page.getByText("Tej spółki jeszcze tu nie ma.", { exact: true })).toBeVisible();
});

test("AC-ontology-actions-11: a fact Claude records is the same action as an agent's, and its history line says Claude", async ({
    page,
}) => {
    const ticker = freshTicker();
    await follow(page, ticker);
    const byAgent = await page.request.post("/api/actions/record-observation", { data: share(ticker, 30), headers: { Actor: "agent" } });
    expect(byAgent.ok()).toBe(true);

    const byClaude = await callTool("record-observation", { input: share(ticker, 34.5) });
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
    await follow(page, ticker);

    const result = await callTool("record-observation", { input: share(ticker, 34.5, false) });
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    expect(textOf(result)).toContain("source-missing");
    await expect(historyOf(page)).toHaveCount(1);
    await expect(page.getByRole("region", { name: "Wiedza", exact: true }).locator("[data-fact]")).toHaveCount(0);
});
