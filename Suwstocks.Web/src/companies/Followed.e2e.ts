import { expect, test } from "@playwright/test";

import { text } from "../text/text";
import { done, follow, followNothing, fresh, OWNER } from "../../e2e/actions";
import { researchRead } from "../../e2e/research";
import { SOLO } from "../../e2e/tags";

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
    const first = { ticker: `A${run}`, name: `A${run}` };
    const second = { ticker: `B${run}`, name: `B${run}` };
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
    await expect(page.getByRole("heading", { level: 1, name: second.name, exact: true })).toBeVisible();
});

test("AC-interface-63 a company is followed from the click on start following and shows in the followed companies before it has a thesis", async ({
    page,
}) => {
    const ticker = `E${fresh(4)}`;
    await page.goto(`/spolki/${ticker}`);

    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();

    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.stopFollowing, exact: true })).toBeVisible();
    await researchRead(page, ticker);
    await page.goto("/spolki");
    await expect(page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: ticker })).toHaveText(
        `${ticker}${ticker}`,
    );
});

test("AC-interface-64 a company you just started following by mistake stops being followed with one click, before it has a thesis", async ({
    page,
}) => {
    const run = fresh(4);
    const ticker = `F${run}`;
    const kept = `G${run}`;
    await follow(page, kept);
    await page.goto(`/spolki/${ticker}`);
    await page.getByRole("button", { name: text.buttons.follow, exact: true }).click();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();

    await page.getByRole("button", { name: text.buttons.stopFollowing, exact: true }).click();

    await expect(page.getByText(text.companies.notFollowed, { exact: true })).toBeVisible();
    await expect(page.getByRole("button", { name: text.buttons.follow, exact: true })).toBeVisible();
    await researchRead(page, ticker);
    await page.reload();
    await expect(page.getByText(text.companies.notFollowed, { exact: true })).toBeVisible();
    await page.goto("/spolki");
    await expect(page.getByRole("list", { name: text.followed.title }).getByRole("listitem").filter({ hasText: run })).toHaveText(
        `${kept}${kept}`,
    );
});

test("AC-interface-62 the followed companies say so in one sentence when no company is followed", SOLO, async ({ page }) => {
    await followNothing(page);

    await page.goto("/spolki");

    await expect(page.getByText(text.followed.empty, { exact: true })).toBeVisible();
    await expect(page.getByRole("list", { name: text.followed.title })).toHaveCount(0);
});
