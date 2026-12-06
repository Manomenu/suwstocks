import type { Locator, Page } from "@playwright/test";

import { text } from "../src/text/text";

export async function historyOf(page: Page): Promise<Locator> {
    const toggle = page.locator("summary").filter({ has: page.getByText(text.journal.title, { exact: true }) });
    if (!(await toggle.locator("..").evaluate((details) => (details as HTMLDetailsElement).open))) await toggle.click();
    return page.getByRole("list", { name: text.journal.title, exact: true }).getByRole("listitem");
}
