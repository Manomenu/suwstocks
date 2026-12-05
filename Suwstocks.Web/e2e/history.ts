import type { Locator, Page } from "@playwright/test";

import { text } from "../src/text/text";

export async function historyOf(page: Page): Promise<Locator> {
    const toggle = page.locator("summary").filter({ hasText: new RegExp(`^${text.journal.title}$`, "u") });
    if (!(await toggle.locator("..").evaluate((details) => (details as HTMLDetailsElement).open))) await toggle.click();
    return page.getByRole("list", { name: text.journal.title, exact: true }).getByRole("listitem");
}
