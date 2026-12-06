import { expect, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import { historyOf, historyWithoutResearch } from "../../e2e/history";
import { fresh } from "../../e2e/actions";
import { addCompany, researchEnded } from "../../e2e/research";
import { text } from "../text/text";

function callTool(name: string, args: Record<string, unknown>) {
    return asClaude(MCP_DOOR, (claude) => claude.callTool({ name, arguments: args }));
}

function thesisThroughClaude(ticker: string, ownerAsked: boolean) {
    return callTool("change-thesis", {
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
    await addCompany(page, ticker, `Spółka ${ticker}`);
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
                      url: `https://example.com/${fresh()}${fresh()}`,
                      kind: "filing",
                      title: "Raport 10-Q",
                      publishedOn: "2025-10-28",
                  },
              }
            : {}),
    };
}

test("AC-ontology-actions-8: a thesis Claude writes on the owner's word holds, the company is followed, and the history says the owner did it through Claude", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    await thesisThroughClaude(ticker, true);
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByText("Spółka zamienia klientów w abonament.", { exact: true })).toBeVisible();
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    const history = await historyWithoutResearch(page);
    await expect(history).toHaveCount(2);
    await expect(history.first()).toContainText("Ty, przez Claude'a");
    await expect(history.first()).toContainText("Zmieniono tezę");
});

test("AC-ontology-actions-19: a first thesis Claude writes on the owner's word starts research automatically after the owner's decision", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    await thesisThroughClaude(ticker, true);
    await researchEnded(page, ticker);
    await page.goto(`/spolki/${ticker}`);

    const started = (await historyOf(page)).filter({ hasText: text.journal.actions["research-company"] });
    await expect(started).toHaveCount(2);
    await expect(started.first()).toContainText(text.journal.actors["owner-via-agent"]);
});

test("AC-ontology-actions-8: a thesis Claude writes without the owner's word is refused and the company is not followed", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    const result = await thesisThroughClaude(ticker, false);
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    await expect(page.getByText("Ta spółka nie ma jeszcze tezy. Wypracujesz ją z Claude'em w rozmowie.", { exact: true })).toBeVisible();
    await expect(
        page.getByText("Poznajesz tę spółkę. Śledzenie zacznie się, gdy przyjmiesz jej pierwszą tezę.", { exact: true }),
    ).toBeVisible();
    await expect(await historyWithoutResearch(page)).toHaveCount(1);
});

test("AC-ontology-actions-11: a fact Claude records is the same action as an agent's, and its history line says Claude", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);
    const byAgent = await page.request.post("/api/actions/record-observation", { data: share(ticker, 30), headers: { Actor: "agent" } });
    expect(byAgent.ok()).toBe(true);

    const byClaude = await callTool("record-observation", { input: share(ticker, 34.5) });
    await page.goto(`/spolki/${ticker}`);

    expect(byClaude.isError).not.toBe(true);
    const history = await historyWithoutResearch(page);
    await expect(history).toHaveCount(3);
    await expect(history.nth(0)).toContainText("Claude");
    await expect(history.nth(0)).not.toContainText("Ty");
    await expect(history.nth(0)).toContainText("Zapisano fakt");
    await expect(history.nth(1)).toContainText("Badacz");
    await expect(history.nth(1)).toContainText("Zapisano fakt");
});

test("AC-ontology-actions-10: a fact Claude records without a source is refused with the reason source missing and changes nothing", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    const result = await callTool("record-observation", { input: share(ticker, 34.5, false) });
    await page.goto(`/spolki/${ticker}`);

    expect(result.isError).toBe(true);
    expect(textOf(result)).toContain("source-missing");
    await expect(await historyWithoutResearch(page)).toHaveCount(1);
    await expect(page.getByRole("region", { name: "Wiedza", exact: true }).locator("[data-fact]")).toHaveCount(0);
});
