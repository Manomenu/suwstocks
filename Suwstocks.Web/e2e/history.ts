import type { Locator, Page } from "@playwright/test";

import { text } from "../src/text/text";

export function historyToggle(within: Page | Locator, title: string = text.journal.title): Locator {
    return within.locator("summary").filter({ hasText: new RegExp(`^${title}$`, "u") });
}

export async function historyOf(within: Page | Locator, title: string = text.journal.title): Promise<Locator> {
    const toggle = historyToggle(within, title);
    const open = await toggle.locator("..").evaluate((details) => (details as HTMLDetailsElement).open);
    if (!open) await toggle.click();
    return within.getByRole("list", { name: title, exact: true }).getByRole("listitem");
}
