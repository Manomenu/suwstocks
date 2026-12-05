import { expect, type Page, test } from "@playwright/test";

function freshTicker(): string {
    return Array.from({ length: 5 }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function follow(page: Page, ticker: string, name: string) {
    const response = await page.request.post("/api/actions/start-following-company", { data: { ticker, name } });
    expect(response.ok()).toBe(true);
}

function historyOf(page: Page) {
    return page.getByRole("list", { name: "Historia" }).getByRole("listitem");
}

test("the reading list names itself in the tab and says that nothing needs attention", async ({ page }) => {
    await page.goto("/");

    await expect(page).toHaveTitle("Do przeczytania · suwstocks");
    await expect(page.getByText("Nic nie wymaga uwagi.", { exact: true })).toBeVisible();
});

test("AC-interface-3 AC-interface-11 a ticker nobody follows opens its page from the bar, and following it there records who started", async ({
    page,
}) => {
    const ticker = freshTicker();
    const name = `Spółka ${ticker}`;
    await page.goto("/");

    await page.getByLabel("Przejdź do spółki", { exact: true }).fill(ticker.toLowerCase());
    await page.keyboard.press("Enter");
    await expect(page.getByText("Tej spółki jeszcze tu nie ma.", { exact: true })).toBeVisible();
    await page.getByLabel("Nazwa", { exact: true }).fill(name);
    await page.getByRole("button", { name: "Zacznij śledzić", exact: true }).click();

    await expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    await expect(historyOf(page)).toHaveCount(1);
    await expect(historyOf(page).first()).toContainText("Ty");
    await expect(historyOf(page).first()).toContainText("Rozpoczęto śledzenie spółki");
});

test("a refused follow says why in Polish and keeps the typed name", async ({ page }) => {
    await page.goto("/spolki/TOOLONG");

    await page.getByLabel("Nazwa", { exact: true }).fill("Za długi ticker");
    await page.getByRole("button", { name: "Zacznij śledzić", exact: true }).click();

    await expect(page.getByRole("alert")).toHaveText("Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B.");
    await expect(page.getByLabel("Nazwa", { exact: true })).toHaveValue("Za długi ticker");
});

test("stopping following shows before the server answers and is recorded first in the history", async ({ page }) => {
    const ticker = freshTicker();
    await follow(page, ticker, `Spółka ${ticker}`);
    await page.goto(`/spolki/${ticker}`);
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    let answer: () => void = () => undefined;
    const answered = new Promise<void>((resolve) => {
        answer = resolve;
    });
    await page.route("**/api/actions/stop-following-company", async (route) => {
        await answered;
        await route.continue();
    });

    await page.getByRole("button", { name: "Przestań śledzić", exact: true }).click();

    await expect(page.getByText("Nie śledzisz tej spółki.", { exact: true })).toBeVisible();
    answer();
    await expect(historyOf(page)).toHaveCount(2);
    await expect(historyOf(page).first()).toContainText("Zakończono śledzenie spółki");
    await expect(page.getByRole("button", { name: "Zacznij śledzić", exact: true })).toBeVisible();
});

test("a follow change the server never answers goes back to what it was and says why", async ({ page }) => {
    const ticker = freshTicker();
    await follow(page, ticker, `Spółka ${ticker}`);
    await page.goto(`/spolki/${ticker}`);
    await page.route("**/api/actions/stop-following-company", (route) => route.abort());

    await page.getByRole("button", { name: "Przestań śledzić", exact: true }).click();

    await expect(page.getByRole("alert")).toHaveText("Nie udało się zapisać. Spróbuj ponownie.");
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: "Przestań śledzić", exact: true })).toBeVisible();
});
