import { expect, type Page, test } from "@playwright/test";

import { text } from "../text/text";
import { OWNER, done, fresh } from "../../e2e/actions";

const REWORDINGS = 16;

async function busyCompany(page: Page): Promise<string> {
    const ticker = fresh();
    await done(page, "add-company", { ticker }, OWNER);
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Axon sprzedaje chmurę.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Chmura rośnie szybciej niż sprzęt",
                        watch: { event: "results" },
                        threshold: "dwa kwartały z rzędu wolniej",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
        OWNER,
    );
    for (let rewording = 1; rewording <= REWORDINGS; rewording++) {
        await done(
            page,
            "change-thesis",
            { company: ticker, sentence: `Axon sprzedaje chmurę ${String(rewording)}.`, assumptions: [] },
            OWNER,
        );
    }
    return ticker;
}

test("AC-interface-49: every history on the company page starts folded to its title, and unfolded shows 15 newest entries a page", async ({
    page,
}) => {
    const ticker = await busyCompany(page);
    await page.goto(`/spolki/${ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: ticker, exact: true })).toBeVisible();

    const toggles = page.locator("summary").filter({ hasText: /^Historia/u });
    await expect(toggles).toHaveCount(2);
    for (const toggle of await toggles.all()) {
        await expect(toggle.locator("..")).not.toHaveAttribute("open");
    }
    await expect(page.getByRole("list", { name: /^Historia/u })).toHaveCount(0);

    await page.getByText(text.thesis.history, { exact: true }).click();
    const entries = page.getByRole("list", { name: text.thesis.history, exact: true }).getByRole("listitem");
    await expect(entries).toHaveCount(15);
    await expect(entries.first()).toContainText(`Axon sprzedaje chmurę ${String(REWORDINGS)}.`);
    await page.getByRole("button", { name: text.journal.next, exact: true }).click();
    await expect(entries.filter({ hasText: "nowe założenie" })).toHaveCount(1);
});
