import { expect, type Page, test } from "@playwright/test";

import { text } from "../text/text";
import { done, followNothing, fresh, OWNER } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";
import { SOLO } from "../../e2e/tags";

async function follow(page: Page, ticker: string, name: string): Promise<void> {
    await addCompany(page, ticker, name);
    await done(
        page,
        "change-thesis",
        {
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
        OWNER,
    );
}

test("AC-interface-61 the bar moves between the reading list and the followed companies in one click, and marks the open one", async ({
    page,
}) => {
    await page.goto("/");
    const bar = page.getByRole("banner");
    const readingList = bar.getByRole("link", { name: new RegExp(`^${text.bar.readingList}`, "u") });
    const followed = bar.getByRole("link", { name: text.bar.followed, exact: true });

    await followed.click();
    await expect(page).toHaveURL("/spolki");
    await expect(page.getByRole("heading", { level: 1, name: text.followed.title })).toBeVisible();
    await expect(followed).toHaveAttribute("aria-current", "page");
    await expect(followed).toHaveCSS("font-weight", "600");
    await expect(readingList).not.toHaveAttribute("aria-current");
    await expect(readingList).toHaveCSS("font-weight", "400");

    await readingList.click();
    await expect(page).toHaveURL("/");
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();
    await expect(readingList).toHaveAttribute("aria-current", "page");
    await expect(readingList).toHaveCSS("font-weight", "600");
    await expect(followed).not.toHaveAttribute("aria-current");
    await expect(followed).toHaveCSS("font-weight", "400");
});

test("AC-interface-62 the followed companies show each followed company once by name with its logo and ticker, and no other", async ({
    page,
}) => {
    const run = fresh(4);
    const first = { ticker: `B${run}`, name: `Aaa ${run}` };
    const second = { ticker: `A${run}`, name: `Aab ${run}` };
    const known = { ticker: `C${run}`, name: `Aac ${run}` };
    const stopped = { ticker: `D${run}`, name: `Aad ${run}` };
    await follow(page, first.ticker, first.name);
    await follow(page, second.ticker, second.name);
    await addCompany(page, known.ticker, known.name);
    await follow(page, stopped.ticker, stopped.name);
    await done(page, "stop-following-company", { ticker: stopped.ticker }, OWNER);

    await page.goto("/spolki");
    const rows = page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: run });

    await expect(rows).toHaveText([`${first.name}${first.ticker}`, `${second.name}${second.ticker}`]);
    for (const company of [first, second]) {
        const row = rows.filter({ hasText: company.ticker });
        await expect(
            row.locator(`img[alt="${text.companies.logo(company.ticker)}"], [data-letter="${company.ticker.charAt(0)}"]`),
        ).toHaveCount(1);
    }

    await rows.filter({ hasText: second.ticker }).getByRole("link").click();
    await expect(page).toHaveURL(`/spolki/${second.ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: second.name })).toBeVisible();
});

test("AC-interface-62 the followed companies say so in one sentence when no company is followed", SOLO, async ({ page }) => {
    await followNothing(page);

    await page.goto("/spolki");

    await expect(page.getByText(text.followed.empty, { exact: true })).toBeVisible();
    await expect(page.getByRole("list", { name: text.followed.title })).toHaveCount(0);
});
