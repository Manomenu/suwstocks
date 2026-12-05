import { expect, type Page, test } from "@playwright/test";

import { historyOf } from "../../e2e/history";
import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];

const AGENT = { Actor: "agent" };
const OWNER = {};
const QUARTERS = ["2022", "2023", "2024", "2025"].flatMap((year) => ["Q1", "Q2", "Q3", "Q4"].map((quarter) => `${year}-${quarter}`));

function fresh(length = 5): string {
    return Array.from({ length }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function done(page: Page, action: Schemas["ActionName"], data: object, headers: Record<string, string>) {
    const response = await page.request.post(`/api/actions/${action}`, { data, headers });
    expect(response.ok(), await response.text()).toBe(true);
}

async function busyCompany(page: Page): Promise<string> {
    const ticker = fresh();
    await done(page, "add-company", { ticker, name: `Spółka ${ticker}` }, OWNER);
    for (const period of QUARTERS) {
        await done(
            page,
            "record-observation",
            {
                company: ticker,
                indicator: "revenue-engine-growth",
                subject: { name: "Chmura dowodów" },
                period,
                value: { number: 31 },
                source: { url: `https://example.com/${fresh(12)}`, kind: "filing", title: "Raport 10-Q", publishedOn: "2025-10-28" },
            },
            AGENT,
        );
    }
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Axon sprzedaje chmurę.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Chmura rośnie szybciej niż sprzęt",
                        watch: { event: "results" },
                        threshold: "dwa kwartały z rzędu wolniej",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
        OWNER,
    );
    return ticker;
}

test("AC-interface-49: every history on the company page starts folded to its title, and unfolded shows 15 newest entries a page", async ({
    page,
}) => {
    const ticker = await busyCompany(page);
    await page.goto(`/spolki/${ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: `Spółka ${ticker}` })).toBeVisible();

    const toggles = page.locator("summary").filter({ hasText: /^Historia/u });
    await expect(toggles).toHaveCount(3);
    for (const toggle of await toggles.all()) {
        await expect(toggle.locator("..")).not.toHaveAttribute("open");
    }
    await expect(page.getByRole("list", { name: /^Historia/u })).toHaveCount(0);

    const entries = await historyOf(page);
    await expect(entries).toHaveCount(15);
    await expect(entries.first()).toContainText(text.journal.actions["change-thesis"]);
    await page.getByRole("button", { name: text.journal.next, exact: true }).click();
    await expect(entries.last()).toContainText(text.journal.actions["add-company"]);
});
