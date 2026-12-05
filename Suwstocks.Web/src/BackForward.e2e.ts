import { expect, type Page, test } from "@playwright/test";

import { text } from "./text/text";

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function followed(page: Page): Promise<{ ticker: string; name: string }> {
    const ticker = freshTicker();
    const name = `Spółka ${ticker}`;
    const response = await page.request.post("/api/actions/start-following-company", { data: { ticker, name } });
    expect(response.ok()).toBe(true);
    return { ticker, name };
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
    const axon = await followed(page);
    const motorola = await followed(page);
    await page.goto("/");
    await goToCompany(page, axon);
    await goToCompany(page, motorola);

    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: axon.name })).toBeVisible();

    await arrow(page, text.bar.forward).click();
    await expect(page.getByRole("heading", { level: 1, name: motorola.name })).toBeVisible();
});

test("AC-interface-50 the back arrow still leads back after the address is typed and the page loads anew", async ({ page }) => {
    const axon = await followed(page);
    await page.goto("/");
    await goToCompany(page, axon);
    await page.goto("/");
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();

    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: axon.name })).toBeVisible();
    await expect(arrow(page, text.bar.forward)).toBeEnabled();
});

test("AC-interface-51 an arrow names the page it leads to when pointed at or focused, before it is clicked", async ({ page }) => {
    const axon = await followed(page);
    const motorola = await followed(page);
    await page.goto("/");
    await goToCompany(page, axon);

    await arrow(page, text.bar.back).hover();
    await expect(page.getByRole("tooltip")).toHaveText(text.bar.backTo(text.bar.readingList));

    await goToCompany(page, motorola);
    await arrow(page, text.bar.back).hover();
    await expect(page.getByRole("tooltip")).toHaveText(text.bar.backTo(axon.name));

    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: axon.name })).toBeVisible();
    await page.mouse.move(0, 400);
    await arrow(page, text.bar.forward).focus();
    await expect(page.getByRole("tooltip")).toHaveText(text.bar.forwardTo(motorola.name));
});

test("AC-interface-52 an arrow with nowhere to go is disabled and shows nothing when pointed at", async ({ page }) => {
    await page.goto("/");
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();

    for (const label of [text.bar.back, text.bar.forward]) {
        await expect(arrow(page, label)).toBeDisabled();
        await arrow(page, label).hover({ force: true });
        await expect(page.getByRole("tooltip")).toHaveCount(0);
    }
});

test("AC-interface-52 the forward arrow is disabled after going back and then opening another page", async ({ page }) => {
    const axon = await followed(page);
    const motorola = await followed(page);
    await page.goto("/");
    await goToCompany(page, axon);
    await arrow(page, text.bar.back).click();
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();
    await goToCompany(page, motorola);

    await expect(arrow(page, text.bar.forward)).toBeDisabled();
});
