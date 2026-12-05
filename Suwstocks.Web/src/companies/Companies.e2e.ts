import { expect, type Page, test } from "@playwright/test";

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function follow(page: Page, ticker: string, name: string) {
    const response = await page.request.post("/api/actions/start-following-company", { data: { ticker, name } });
    expect(response.ok()).toBe(true);
}

test("the reading list names itself in the tab and says that nothing needs attention", async ({ page }) => {
    await page.goto("/");

    await expect(page).toHaveTitle("Do przeczytania · suwstocks");
    await expect(page.getByText("Nic nie wymaga uwagi.", { exact: true })).toBeVisible();
});

test("a company added on the reading list is followed, linked from the list, and its page shows who started following it", async ({
    page,
}) => {
    const ticker = freshTicker();
    const name = `Spółka ${ticker}`;
    await page.goto("/");

    await page.getByLabel("Ticker", { exact: true }).fill(ticker.toLowerCase());
    await page.getByLabel("Nazwa", { exact: true }).fill(name);
    await page.getByRole("button", { name: "Zacznij śledzić", exact: true }).click();
    await page.getByRole("link", { name, exact: true }).click();

    await expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    const history = page.getByRole("list", { name: "Historia" }).getByRole("listitem");
    await expect(history).toHaveCount(1);
    await expect(history.first()).toContainText("Ty");
    await expect(history.first()).toContainText("Rozpoczęto śledzenie spółki");
});

test("a ticker that is not a US ticker is refused under its field and nothing is added", async ({ page }) => {
    await page.goto("/");

    await page.getByLabel("Ticker", { exact: true }).fill("TOOLONG");
    await page.getByLabel("Nazwa", { exact: true }).fill("Za długi ticker");
    await page.getByRole("button", { name: "Zacznij śledzić", exact: true }).click();

    await expect(page.getByLabel("Ticker", { exact: true })).toHaveAccessibleDescription(
        /Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np\. AAPL albo BRK\.B\./,
    );
    await expect(page.getByRole("link", { name: "Za długi ticker", exact: true })).toHaveCount(0);
});

test("stopping following on the company page is recorded first in its history and takes it off the reading list", async ({ page }) => {
    const ticker = freshTicker();
    const name = `Spółka ${ticker}`;
    await follow(page, ticker, name);
    await page.goto(`/spolki/${ticker}`);

    await page.getByRole("button", { name: "Przestań śledzić", exact: true }).click();

    await expect(page.getByText("Nie śledzisz tej spółki.", { exact: true })).toBeVisible();
    const history = page.getByRole("list", { name: "Historia" }).getByRole("listitem");
    await expect(history).toHaveCount(2);
    await expect(history.first()).toContainText("Zakończono śledzenie spółki");
    await expect(history.last()).toContainText("Rozpoczęto śledzenie spółki");
    await page.getByRole("link", { name: "Wróć do listy", exact: true }).click();
    await expect(page.getByText("Nic nie wymaga uwagi.", { exact: true })).toBeVisible();
    await expect(page.getByRole("link", { name, exact: true })).toHaveCount(0);
});

test("a company page for a ticker nobody follows says there is no such company", async ({ page }) => {
    await page.goto(`/spolki/${freshTicker()}`);

    await expect(page.getByRole("heading", { level: 1, name: "Nie ma takiej spółki" })).toBeVisible();
});
