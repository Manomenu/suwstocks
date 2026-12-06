import { expect, type Locator, type Page, test } from "@playwright/test";
import { historyOf, historyWithoutResearch } from "../../e2e/history";
import { done, fresh, readEverything } from "../../e2e/actions";
import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { addCompany, researchRead } from "../../e2e/research";
import { RESEARCH, SOLO } from "../../e2e/tags";

async function followed(page: Page, ticker: string) {
    await addCompany(page, ticker);
    const thesis = await page.request.post("/api/actions/change-thesis", {
        data: {
            company: ticker,
            sentence: "Spółka zamienia klientów w abonament.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Abonament rośnie szybciej niż sprzęt",
                        watch: { event: "results" },
                        threshold: "dwa kwartały wolniej",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
    });
    expect(thesis.ok()).toBe(true);
}

test("the reading list names itself in the tab and says that nothing needs attention", SOLO, async ({ page }) => {
    await readEverything(page);
    await page.goto("/");

    await expect(page).toHaveTitle("Do przeczytania · suwstocks");
    await expect(page.getByText("Nic nie wymaga uwagi.", { exact: true })).toBeVisible();
});

test(
    "AC-interface-3 AC-interface-11 AC-ontology-actions-20 a ticker nobody follows opens its page from the bar, and adding it there gives it its official name and records who added it",
    RESEARCH,
    async ({ page }) => {
        await page.goto("/");

        await page.getByLabel("Przejdź do spółki", { exact: true }).fill("ospr");
        await page.keyboard.press("Enter");
        await expect(page.getByText("Tej spółki jeszcze tu nie ma.", { exact: true })).toBeVisible();
        await expect(page.getByRole("textbox", { name: "Nazwa" })).toHaveCount(0);
        await page.getByRole("button", { name: "Dodaj spółkę", exact: true }).click();

        await expect(page.getByRole("heading", { level: 1, name: "Osprey Harbor Corp.", exact: true })).toBeVisible();
        await expect(
            page.getByText("Poznajesz tę spółkę. Śledzenie zacznie się, gdy przyjmiesz jej pierwszą tezę.", { exact: true }),
        ).toBeVisible();
        await expect(page.getByRole("button", { name: "Zacznij śledzić", exact: true })).toHaveCount(0);
        const added = (await historyOf(page)).filter({ hasText: "Dodano spółkę" });
        await expect(added).toHaveCount(1);
        await expect(added).toContainText("Ty");
        await researchRead(page, "OSPR");
    },
);

test("AC-ontology-actions-20 a name sent by Claude or with a competitor's fact never becomes a company's name", async ({ page }) => {
    const ticker = fresh();
    const rival = fresh();

    const added = await asClaude(MCP_DOOR, (claude) =>
        claude.callTool({ name: "add-company", arguments: { ownerAsked: true, input: { ticker, name: "xd" } } }),
    );
    expect(added.isError).not.toBe(true);
    await researchRead(page, ticker);
    await done(page, "record-observation", {
        company: ticker,
        indicator: "competitor-strength",
        subject: { name: "xd", ticker: rival },
        value: { text: "szersza oferta" },
        source: { url: `https://example.com/${fresh(12)}`, kind: "press", title: "Artykuł", publishedOn: "2026-11-02" },
    });
    await page.goto(`/spolki/${ticker}`);

    await expect(page.getByRole("heading", { level: 1, name: ticker, exact: true })).toBeVisible();
    await expect(page.getByRole("link", { name: rival, exact: true })).toBeVisible();
    await expect(page.getByText("xd", { exact: true })).toHaveCount(0);
});

test("AC-interface-53 a US company that is not here yet is found by a part of its name and its page opens from the bar", async ({
    page,
}) => {
    await page.goto("/");

    await page.getByLabel("Przejdź do spółki", { exact: true }).fill("velmora");
    const offered = page.getByRole("list", { name: "Pasujące spółki" }).getByRole("link");
    await expect(offered).toHaveText(["VLMRVelmora Foods Corp.nie śledzisz"]);
    await page.keyboard.press("Enter");

    await expect(page).toHaveURL("/spolki/VLMR");
    await expect(page.getByText("Tej spółki jeszcze tu nie ma.", { exact: true })).toBeVisible();
});

test(
    "AC-interface-53 a fragment from the middle of a name offers the followed companies first, then the listed ones",
    RESEARCH,
    async ({ page }) => {
        await followed(page, "ELMR");
        await researchRead(page, "ELMR");
        await page.goto("/");

        await page.getByLabel("Przejdź do spółki", { exact: true }).fill("lmora");
        const offered = page.getByRole("list", { name: "Pasujące spółki" }).getByRole("link");

        await expect(offered).toHaveText(["ELMRElmora Systems Corp.", "VLMRVelmora Foods Corp.nie śledzisz"]);
    },
);

test("AC-interface-55 a company's logo stands left of its name on its page and in the bar, and a company without one shows its first letter there", async ({
    page,
}) => {
    const ticker = fresh();
    await followed(page, ticker);
    const leadOf = (title: string) =>
        page.getByRole("heading", { level: 1, name: title, exact: true }).locator("xpath=preceding-sibling::*[1]");
    const firstIn = (row: Locator) => row.locator("xpath=*[1]");
    const loaded = (logo: Locator) => logo.evaluate((image: HTMLImageElement) => image.complete && image.naturalWidth > 0);
    const letterOf = (lead: Locator) => lead.evaluate((element) => getComputedStyle(element, "::before").content);
    const suggestion = (name: RegExp) => page.getByRole("list", { name: "Pasujące spółki" }).getByRole("link", { name });

    await page.goto(`/spolki/${ticker}`);
    await expect(leadOf(ticker)).toHaveAttribute("data-letter", ticker.charAt(0));
    expect(await letterOf(leadOf(ticker))).toBe(`"${ticker.charAt(0)}"`);

    await page.getByLabel("Przejdź do spółki", { exact: true }).fill(ticker.toLowerCase());
    await expect(firstIn(suggestion(new RegExp(ticker, "u")))).toHaveAttribute("data-letter", ticker.charAt(0));

    await page.getByLabel("Przejdź do spółki", { exact: true }).fill("velmora");
    const row = suggestion(/VLMR/u);
    await expect(firstIn(row)).toHaveAccessibleName("Logo VLMR");
    await expect.poll(() => loaded(row.getByRole("img", { name: "Logo VLMR" }))).toBe(true);
    await page.keyboard.press("Enter");

    await expect(leadOf("VLMR")).toHaveAccessibleName("Logo VLMR");
    await expect.poll(() => loaded(page.getByRole("img", { name: "Logo VLMR" }))).toBe(true);
});

test("a refused addition says why in Polish", async ({ page }) => {
    await page.goto("/spolki/TOOLONG");

    await page.getByRole("button", { name: "Dodaj spółkę", exact: true }).click();

    await expect(page.getByRole("alert")).toHaveText("Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B.");
});

test("stopping following shows before the server answers and is recorded first in the history", async ({ page }) => {
    const ticker = fresh();
    await followed(page, ticker);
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
    const history = await historyWithoutResearch(page);
    await expect(history).toHaveCount(3);
    await expect(history.first()).toContainText("Zakończono śledzenie spółki");
    await expect(page.getByRole("button", { name: "Zacznij śledzić", exact: true })).toBeVisible();
});

test("a follow change the server never answers goes back to what it was and says why", async ({ page }) => {
    const ticker = fresh();
    await followed(page, ticker);
    await page.goto(`/spolki/${ticker}`);
    await page.route("**/api/actions/stop-following-company", (route) => route.abort());

    await page.getByRole("button", { name: "Przestań śledzić", exact: true }).click();

    await expect(page.getByRole("alert").filter({ hasText: "Nie udało się zapisać" })).toHaveText(
        "Nie udało się zapisać. Spróbuj ponownie.",
    );
    await expect(page.getByText("Śledzisz tę spółkę.", { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: "Przestań śledzić", exact: true })).toBeVisible();
});
