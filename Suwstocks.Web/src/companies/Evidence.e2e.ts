import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { act, AGENT, done, fresh, OWNER } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";

type Schemas = components["schemas"];

const FILED = "Revenue from cloud subscriptions was 34.5 percent of total revenue in the third quarter.";
const REPORTED = "Analysts note that cloud now makes up roughly a third of the company's sales.";
const TABLE = "Segment table, third quarter of 2025: cloud subscriptions, 34.5% of revenue.";
const SAID = "We closed the acquisition of Brightline on October 1.";
const GUIDED = "We expect revenue of 2.6 to 2.7 billion dollars in 2026.";

function source(kind: Schemas["SourceKind"], evidence: Schemas["Evidence"] | null): Schemas["SourceInput"] {
    return { url: `https://example.com/${fresh(12)}`, kind, title: "Dokument", publishedOn: "2025-10-28", evidence };
}

function share(ticker: string, from: Schemas["SourceInput"]): Schemas["RecordObservationInput"] {
    return {
        company: ticker,
        indicator: "revenue-engine-share",
        subject: { name: "Chmura dowodów" },
        period: "2025-Q3",
        value: { number: 34.5 },
        source: from,
    };
}

function promise(ticker: string, from: Schemas["SourceInput"]) {
    return {
        company: ticker,
        author: { kind: "company", name: "Zarząd spółki" },
        words: "Przychód 2,6–2,7 mld $ w 2026",
        deadline: "2026-12-31",
        target: { indicator: "revenue", period: "2026", low: 2_600_000_000, high: 2_700_000_000 },
        source: from,
    };
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await addCompany(page, ticker);
    return ticker;
}

function engine(page: Page): Locator {
    return page.getByRole("region", { name: "Knowledge", exact: true }).getByRole("region", { name: "Chmura dowodów", exact: true });
}

async function threadOf(page: Page, ticker: string, title: string, from: Schemas["SourceInput"]): Promise<Locator> {
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Przejęcia poszerzają ofertę.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: "Przejęcie dochodzi do skutku",
                        watch: { event: "results" },
                        threshold: "zerwanie umowy",
                        horizon: "do końca 2026",
                    },
                },
            ],
        },
        OWNER,
    );
    const thesis = (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as { assumptions: { id: number }[] };
    const assumption = thesis.assumptions[0]?.id;
    const event = await done(
        page,
        "record-event",
        { company: ticker, kind: "announcement", title, occurredOn: "2025-10-01", source: from },
        AGENT,
    );
    await done(
        page,
        "assign-verdict",
        { event: event.subject?.id, verdict: "supports", assumption, reason: "Przejęcie domknięte." },
        AGENT,
    );
    await done(page, "open-thread", { event: event.subject?.id, title, summary: "Spółka domknęła przejęcie.", assumption }, AGENT);
    await page.goto(`/companies/${ticker}?tab=threads`);
    return page.getByRole("region", { name: text.threads.title, exact: true }).getByRole("article", { name: title, exact: true });
}

test("AC-fact-evidence-1: every source at a fact and at an event of a thread opens into its key sentences", async ({ page }) => {
    const ticker = await company(page);
    const filed = source("filing", { kind: "quote", words: FILED });
    const reported = source("press", { kind: "quote", words: REPORTED });
    await done(page, "record-observation", share(ticker, filed));
    await done(page, "record-observation", share(ticker, reported));

    await page.goto(`/companies/${ticker}?tab=knowledge`);
    const opens = engine(page).getByRole("button", { name: text.buttons.showEvidence, exact: true });
    await expect(opens).toHaveCount(2);
    await expect(engine(page).getByText(FILED)).toBeHidden();
    await opens.first().click();
    await opens.last().click();
    await expect(engine(page).getByText(FILED)).toBeVisible();
    await expect(engine(page).getByText(REPORTED)).toBeVisible();
    for (const each of [filed, reported]) await expect(engine(page).locator(`a[href="${each.url}"]`)).toBeVisible();

    await done(page, "record-promise", promise(ticker, source("announcement", { kind: "quote", words: GUIDED })));
    await page.reload();
    const promised = page.locator("[data-promise]");
    await expect(promised.getByText(GUIDED)).toBeHidden();
    await promised.getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
    await expect(promised.getByText(GUIDED)).toBeVisible();

    const announced = source("announcement", { kind: "quote", words: SAID });
    const thread = await threadOf(page, ticker, `Przejęcie ${ticker}`, announced);
    await expect(thread.getByText(SAID)).toBeHidden();
    await thread.getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();
    await expect(thread.getByText(SAID)).toBeVisible();
    await expect(thread.locator(`a[href="${announced.url}"]`)).toBeVisible();
});

test("AC-fact-evidence-2: a source with no sentence to quote shows one sentence marked as an explanation", async ({ page }) => {
    const ticker = await company(page);
    await done(page, "record-observation", share(ticker, source("filing", { kind: "explanation", words: TABLE })));

    await page.goto(`/companies/${ticker}?tab=knowledge`);
    await engine(page).getByRole("button", { name: text.buttons.showEvidence, exact: true }).click();

    const explained = engine(page).getByText(TABLE).locator("..");
    await expect(explained).toBeVisible();
    await expect(explained).toContainText(`${text.knowledge.explanation}:`);
});

test("AC-fact-evidence-4: a fact or an event whose source has neither a quote nor an explanation is refused and nothing changes", async ({
    page,
}) => {
    const ticker = await company(page);

    const fact = await act(page, "record-observation", share(ticker, source("filing", null)));
    const blank = await act(page, "record-observation", share(ticker, source("press", { kind: "quote", words: "  " })));
    const priced = await act(page, "record-observation", share(ticker, source("prices", null)));
    const happening = await act(page, "record-event", {
        company: ticker,
        kind: "legal",
        title: "Pozew",
        occurredOn: "2025-10-01",
        source: source("court", null),
    });

    const promised = await act(page, "record-promise", promise(ticker, source("announcement", null)));

    for (const refused of [fact, blank, priced, happening, promised]) {
        expect(refused.status()).toBe(422);
        expect(((await refused.json()) as { code: string }).code).toBe("evidence-missing");
    }
    const knowledge = (await (await page.request.get(`/api/companies/${ticker}/knowledge`)).json()) as Schemas["CompanyKnowledge"];
    expect(knowledge.revenueEngines).toHaveLength(0);
    const events = (await (await page.request.get(`/api/companies/${ticker}/events`)).json()) as unknown[];
    expect(events).toHaveLength(0);
    expect(knowledge.promises).toHaveLength(0);
});
