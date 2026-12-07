import { expect, test } from "@playwright/test";

import { fresh } from "../../e2e/actions";
import { historyOf } from "../../e2e/history";
import { addCompany, researchEnded } from "../../e2e/research";
import { text } from "../text/text";

test("AC-debug-mode-7: in the debug mode the button of the floating panel researches the company again", async ({ page }) => {
    const ticker = fresh();
    await addCompany(page, ticker);
    await page.goto(`/spolki/${ticker}`);

    await page.getByRole("button", { name: text.buttons.showDebug, exact: true }).click();
    const panel = page.getByRole("list", { name: text.debug.title, exact: true });
    await expect(panel.getByText(text.debug.researchAgainHint(ticker), { exact: true })).toBeVisible();
    await panel.getByRole("button", { name: text.buttons.researchAgain, exact: true }).click();
    await researchEnded(page, ticker);

    const started = (await historyOf(page)).filter({ hasText: text.journal.actions["research-company"] });
    await expect(started.filter({ hasText: text.journal.actors["owner-in-debug"] })).toHaveCount(1);
});

test("AC-debug-mode-4: without the debug mode the page shows no debug button", async ({ page }) => {
    await page.route("**/api/debug", (route) => route.fulfill({ json: { enabled: false } }));
    const ticker = fresh();
    await addCompany(page, ticker);
    const debugAnswered = page.waitForResponse("**/api/debug");
    await page.goto(`/spolki/${ticker}`);
    await debugAnswered;

    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.showDebug, exact: true })).toHaveCount(0);
});
