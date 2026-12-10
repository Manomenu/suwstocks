import { expect, type Page } from "@playwright/test";

import type { components } from "../src/api/openapi";

export type JournalEntry = components["schemas"]["JournalEntry"];

const RESEARCH: ReadonlySet<JournalEntry["action"]> = new Set(["research-company", "finish-research", "mark-as-read", "record-basics"]);

export async function journalOf(page: Page, ticker: string): Promise<JournalEntry[]> {
    const response = await page.request.get(`/api/companies/${ticker}/history`);
    expect(response.ok()).toBe(true);
    return (await response.json()) as JournalEntry[];
}

export async function journalWithoutResearch(page: Page, ticker: string): Promise<JournalEntry[]> {
    return (await journalOf(page, ticker)).filter((entry) => !RESEARCH.has(entry.action));
}

export async function entriesOf(page: Page, ticker: string, action: JournalEntry["action"]): Promise<JournalEntry[]> {
    return (await journalOf(page, ticker)).filter((entry) => entry.action === action);
}
