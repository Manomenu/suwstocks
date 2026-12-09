import { expect, test } from "@playwright/test";

import { text } from "../text/text";
import { done, follow, followNothing, fresh, OWNER } from "../../e2e/actions";
import { researchRead } from "../../e2e/research";
import { SOLO } from "../../e2e/tags";

test("AC-followed-companies-3 AC-followed-companies-4 AC-followed-companies-5 the followed companies show each followed company once by name with its logo and ticker, one followed from the click on start following before it has a thesis, and none stopped by mistake with one click", async ({
    page,
}) => {
    const run = fresh(4);
    const first = { ticker: `A${run}`, name: `A${run}` };
    const second = { ticker: `B${run}`, name: `B${run}` };
    const clicked = { ticker: `E${run}`, name: `E${run}` };
    const mistaken = `F${run}`;
    const competitor = { ticker: `C${run}` };
    const stopped = { ticker: `D${run}` };
    await follow(page, first.ticker);
    await follow(page, second.ticker);
    await done(page, "record-observation", {
        company: first.ticker,
        indicator: "competitor-strength",
        subject: { name: competitor.ticker, ticker: competitor.ticker },
        value: { text: "szersza oferta" },
        source: { url: `https://example.com/${fresh(12)}`, kind: "press", title: "Artykuł", publishedOn: "2026-11-02" },
    });
    await follow(page, stopped.ticker);
    await done(page, "stop-following-company", { ticker: stopped.ticker }, OWNER);

    await page.goto(`/spolki/${clicked.ticker}`);
    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.stopFollowing, exact: true })).toBeVisible();
    await researchRead(page, clicked.ticker);

    await page.goto(`/spolki/${mistaken}`);
    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await page.getByRole("button", { name: text.buttons.stopFollowing, exact: true }).click();
    await expect(page.getByText(text.companies.notFollowed, { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.follow, exact: true })).toBeVisible();
    await researchRead(page, mistaken);
    await page.reload();
    await expect(page.getByText(text.companies.notFollowed, { exact: true })).toBeVisible();

    await page.goto("/spolki");
    const rows = page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: run });

    await expect(rows).toHaveText([first, second, clicked].map((company) => `${company.name}${company.ticker}`));
    for (const company of [first, second]) {
        const row = rows.filter({ hasText: company.ticker });
        await expect(
            row.locator(`img[alt="${text.companies.logo(company.ticker)}"], [data-letter="${company.ticker.charAt(0)}"]`),
        ).toHaveCount(1);
    }

    await rows.filter({ hasText: second.ticker }).getByRole("link").click();
    await expect(page).toHaveURL(`/spolki/${second.ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: second.name, exact: true })).toBeVisible();
});

test("AC-followed-companies-3 the followed companies say so in one sentence when no company is followed", SOLO, async ({ page }) => {
    await followNothing(page);

    await page.goto("/spolki");

    await expect(page.getByText(text.followed.empty, { exact: true })).toBeVisible();
    await expect(page.getByRole("list", { name: text.followed.title })).toHaveCount(0);
});
