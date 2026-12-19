import { expect, type Locator, type Page } from "@playwright/test";

import type { components } from "../src/api/openapi";
import { text } from "../src/text/text";
import { addCompany, ownerResearches, researchRead, researchStartedBy } from "./research";

type Schemas = components["schemas"];
type Headers = Record<string, string>;

export const AGENT: Headers = { Actor: "agent" };
export const OWNER: Headers = {};

export function fresh(length = 5): string {
    return Array.from({ length }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

export function act(page: Page, action: Schemas["ActionName"], data: object, headers: Headers = AGENT) {
    return page.request.post(`/api/actions/${action}`, { data, headers });
}

export async function done(
    page: Page,
    action: Schemas["ActionName"],
    data: object,
    headers: Headers = AGENT,
): Promise<Schemas["JournalEntry"]> {
    const response = await act(page, action, data, headers);
    expect(response.ok(), await response.text()).toBe(true);
    const entry = (await response.json()) as Schemas["JournalEntry"];
    const startsResearch = action === "change-thesis" || action === "accept-proposal";
    if (action === "add-company") await ownerResearches(page, entry.company);
    if (action === "add-company" || (startsResearch && (await researchStartedBy(page, entry)))) await researchRead(page, entry.company);
    return entry;
}

export async function readEverything(page: Page): Promise<void> {
    const entries = (await (await page.request.get("/api/reading-list")).json()) as Schemas["ReadingEntry"][];
    for (const { kind, id } of entries) await done(page, "mark-as-read", { kind, id }, OWNER);
}

export async function followNothing(page: Page): Promise<void> {
    const companies = (await (await page.request.get("/api/companies")).json()) as Schemas["Company"][];
    for (const { ticker, followed } of companies) if (followed) await done(page, "stop-following-company", { ticker }, OWNER);
}

export async function follow(page: Page, ticker: string): Promise<void> {
    await addCompany(page, ticker);
    await done(
        page,
        "change-thesis",
        {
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
        OWNER,
    );
}

export const EVIDENCE = { kind: "quote", words: "The company reported the figure in its quarterly report." } as const;

export async function rejectWithReason(proposal: Locator, reason: string): Promise<void> {
    const reject = proposal.getByRole("button", { name: text.buttons.reject, exact: true });
    const field = proposal.getByRole("textbox", { name: text.thesis.rejectReason, exact: true });
    if (!(await field.isVisible())) await reject.click();
    await field.fill(reason);
    await reject.click();
}
