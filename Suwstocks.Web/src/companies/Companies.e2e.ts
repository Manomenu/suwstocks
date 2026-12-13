import { expect, test } from "@playwright/test";
import { entriesOf, journalWithoutResearch } from "../../e2e/history";
import { done, follow, fresh, readEverything } from "../../e2e/actions";
import { asClaude, MCP_DOOR } from "../../e2e/claude-desktop";
import { researchRead, startFollowingHere } from "../../e2e/research";
import { RESEARCH, SOLO } from "../../e2e/tags";
import { text } from "../text/text";

test("the reading list names itself in the tab and says that nothing needs attention", SOLO, async ({ page }) => {
    await readEverything(page);
    await page.goto("/");

    await expect(page).toHaveTitle("Do przeczytania · suwstocks");
    await expect(page.getByText("Nothing needs your attention.", { exact: true })).toBeVisible();
});

test(
    "AC-followed-companies-1 AC-followed-companies-6 a ticker nobody follows opens its page from the bar, and following it there gives it its official name and records who added it",
    RESEARCH,
    async ({ page }) => {
        await page.goto("/");

        await page.getByLabel("Go to a company", { exact: true }).fill("ospr");
        await page.keyboard.press("Enter");
        await expect(page.getByText("This company is not here yet.", { exact: true })).toBeVisible();
        await expect(page.getByRole("textbox", { name: "Nazwa" })).toHaveCount(0);
        await startFollowingHere(page);

        await expect(page.getByRole("heading", { level: 1, name: "Osprey Harbor Corp.", exact: true })).toBeVisible();
        await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
        const added = await entriesOf(page, "OSPR", "add-company");
        expect(added).toHaveLength(1);
        expect(added[0]?.actor).toBe("owner");
        await researchRead(page, "OSPR");
    },
);

test("AC-followed-companies-6 a name sent by Claude or with a competitor's fact never becomes a company's name", async ({ page }) => {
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
    await page.goto(`/companies/${ticker}`);

    await expect(page.getByRole("heading", { level: 1, name: ticker, exact: true })).toBeVisible();
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    await expect(page.getByRole("link", { name: rival, exact: true })).toBeVisible();
    await expect(page.getByText("xd", { exact: true })).toHaveCount(0);
});

test("AC-followed-companies-2 a US company that is not here yet is found by a part of its name and its page opens from the bar", async ({
    page,
}) => {
    await page.goto("/");

    await page.getByLabel("Go to a company", { exact: true }).fill("velmora");
    const offered = page.getByRole("list", { name: "Matching companies" }).getByRole("link");
    await expect(offered).toHaveText(["VLMRVelmora Foods Corp.not followed"]);
    await page.keyboard.press("Enter");

    await expect(page).toHaveURL("/companies/VLMR");
    await expect(page.getByText("This company is not here yet.", { exact: true })).toBeVisible();
});

test(
    "AC-followed-companies-2 a fragment from the middle of a name offers the followed companies first, then the listed ones",
    RESEARCH,
    async ({ page }) => {
        await follow(page, "ELMR");
        await page.goto("/");

        await page.getByLabel("Go to a company", { exact: true }).fill("lmora");
        const offered = page.getByRole("list", { name: "Matching companies" }).getByRole("link");

        await expect(offered).toHaveText(["ELMRElmora Systems Corp.", "VLMRVelmora Foods Corp.not followed"]);
    },
);

test("a refused addition says why in Polish", async ({ page }) => {
    await page.goto("/companies/TOOLONG");

    await startFollowingHere(page);

    await expect(page.getByRole("alert")).toHaveText("Enter the ticker of a company listed in the US: 1 to 5 letters, such as AAPL or BRK.B.");
});

test("stopping following shows before the server answers and is recorded last in the journal", async ({ page }) => {
    const ticker = fresh();
    await follow(page, ticker);
    await page.goto(`/companies/${ticker}`);
    await expect(page.getByText("You follow this company.", { exact: true })).toBeVisible();
    let answer: () => void = () => undefined;
    const answered = new Promise<void>((resolve) => {
        answer = resolve;
    });
    await page.route("**/api/actions/stop-following-company", async (route) => {
        await answered;
        await route.continue();
    });

    await page.getByRole("button", { name: "Stop following", exact: true }).click();

    await expect(page.getByText("You do not follow this company.", { exact: true })).toBeVisible();
    answer();
    await expect(page.getByRole("button", { name: "Start following", exact: true })).toBeVisible();
    await expect
        .poll(async () => (await journalWithoutResearch(page, ticker)).map((entry) => entry.action)[0])
        .toBe("stop-following-company");
    expect(await journalWithoutResearch(page, ticker)).toHaveLength(3);
});

test("a follow change the server never answers goes back to what it was and says why", async ({ page }) => {
    const ticker = fresh();
    await follow(page, ticker);
    await page.goto(`/companies/${ticker}`);
    await page.route("**/api/actions/stop-following-company", (route) => route.abort());

    await page.getByRole("button", { name: "Stop following", exact: true }).click();

    await expect(page.getByRole("alert").filter({ hasText: "Could not save" })).toHaveText(
        "Could not save. Try again.",
    );
    await expect(page.getByText("You follow this company.", { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: "Stop following", exact: true })).toBeVisible();
});
