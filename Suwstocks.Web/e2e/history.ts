import type { Locator, Page } from "@playwright/test";

import { text } from "../src/text/text";

export async function historyOf(page: Page): Promise<Locator> {
    await page
        .getByRole("tablist", { name: text.companies.tabs, exact: true })
        .getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true })
        .click();
    const toggle = page.locator("summary").filter({ has: page.getByText(text.journal.title, { exact: true }) });
    if (!(await toggle.locator("..").evaluate((details) => (details as HTMLDetailsElement).open))) await toggle.click();
    return page.getByRole("list", { name: text.journal.title, exact: true }).getByRole("listitem");
}

export async function historyWithoutResearch(page: Page): Promise<Locator> {
    const research = new RegExp(
        [text.journal.actions["research-company"], text.journal.actions["finish-research"], text.journal.actions["mark-as-read"]].join("|"),
        "u",
    );
    return (await historyOf(page)).filter({ hasNotText: research });
}
