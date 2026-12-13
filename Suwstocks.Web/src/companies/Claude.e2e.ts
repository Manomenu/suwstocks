import { expect, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { journalWithoutResearch } from "../../e2e/history";
import { EVIDENCE, fresh } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";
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
    await addCompany(page, ticker);
}

function share(ticker: string, number: number) {
    return {
        company: ticker,
        indicator: "revenue-engine-share",
        subject: { name: "Chmura dowodów" },
        period: "2025-Q3",
        value: { number },
        source: {
            url: `https://example.com/${fresh()}${fresh()}`,
            kind: "filing",
            title: "Raport 10-Q",
            publishedOn: "2025-10-28",
            evidence: EVIDENCE,
        },
    };
}

test("AC-thesis-with-claude-3: a thesis Claude writes on the owner's word holds, the company is followed, and the journal records the owner through Claude", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    await thesisThroughClaude(ticker, true);
    await page.goto(`/companies/${ticker}`);

    await expect(page.getByText("Spółka zamienia klientów w abonament.", { exact: true })).toBeVisible();
    await expect(page.getByText("You follow this company.", { exact: true })).toBeVisible();
    const journal = await journalWithoutResearch(page, ticker);
    expect(journal).toHaveLength(2);
    expect(journal[0]).toMatchObject({ actor: "owner-via-claude", action: "change-thesis" });
});

test("AC-thesis-with-claude-3: a thesis Claude writes without the owner's word is refused and the company has no thesis", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);

    const result = await thesisThroughClaude(ticker, false);
    await page.goto(`/companies/${ticker}`);

    expect(result.isError).toBe(true);
    await expect(page.getByRole("tab", { name: text.companies.tabNames.overview, exact: true })).toBeDisabled();
    expect(await journalWithoutResearch(page, ticker)).toHaveLength(1);
});

test("AC-thesis-with-claude-2: a fact Claude records is the same action as an agent's, and the journal records Claude", async ({
    page,
}) => {
    const ticker = fresh();
    await add(page, ticker);
    const byAgent = await page.request.post("/api/actions/record-observation", { data: share(ticker, 30), headers: { Actor: "agent" } });
    expect(byAgent.ok()).toBe(true);

    const byClaude = await callTool("record-observation", { input: share(ticker, 34.5) });

    expect(byClaude.isError).not.toBe(true);
    const journal = await journalWithoutResearch(page, ticker);
    expect(journal).toHaveLength(3);
    expect(journal[0]).toMatchObject({ actor: "claude", action: "record-observation" });
    expect(journal[1]).toMatchObject({ actor: "agent", action: "record-observation" });
});
