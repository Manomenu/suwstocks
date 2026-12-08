import { expect, type Page, test } from "@playwright/test";

import { fresh } from "../e2e/actions";
import { text } from "./text/text";
import { addCompany } from "../e2e/research";

async function added(page: Page): Promise<{ ticker: string; name: string }> {
    const ticker = fresh();
    await addCompany(page, ticker);
    return { ticker, name: ticker };
}

async function goToCompany(page: Page, company: { ticker: string; name: string }) {
    await page.getByLabel(text.bar.goToCompany, { exact: true }).fill(company.ticker);
    await page.keyboard.press("Enter");
    await expect(page.getByRole("heading", { level: 1, name: company.name })).toBeVisible();
}

function arrow(page: Page, label: string) {
    return page.getByRole("banner").getByRole("button", { name: label, exact: true });
}

test("AC-interface-50 the back and forward arrows of the bar return to the company the competitor was opened from and go to it again", async ({
    page,
}) => {
    const axon = await added(page);
    const motorola = await added(page);
    await page.goto("/");
    await goToCompany(page, axon);
    await goToCompany(page, motorola);

    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: axon.name })).toBeVisible();

    await arrow(page, text.bar.forward).click();
    await expect(page.getByRole("heading", { level: 1, name: motorola.name })).toBeVisible();
});

test("AC-interface-50 the back arrow still leads back after the address is typed and the page loads anew", async ({ page }) => {
    const axon = await added(page);
    await page.goto("/");
    await goToCompany(page, axon);
    await page.goto("/");
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();

    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: axon.name })).toBeVisible();
    await expect(arrow(page, text.bar.forward)).toBeEnabled();
});
