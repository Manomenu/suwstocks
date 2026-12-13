import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { AGENT, EVIDENCE, OWNER, done, fresh } from "../../e2e/actions";
import { RESEARCH } from "../../e2e/tags";

type Schemas = components["schemas"];
type Id = number | string;

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";
const SESSIONS = 250;

test.describe.configure(RESEARCH);

function daysAgo(count: number): string {
    const day = new Date();
    day.setUTCDate(day.getUTCDate() - count);
    return day.toISOString().slice(0, 10);
}

async function seedPrices(page: Page, ticker: string): Promise<void> {
    const closes = Array.from({ length: SESSIONS }, (_, index) => ({ date: daysAgo(SESSIONS - index), adjClose: 100 + (index % 20) }));
    const response = await page.request.post(`${TWIN}/tiingo/twin/prices`, { data: { ticker, closes } });
    expect(response.ok()).toBe(true);
}

function draft(claim: string): Schemas["AssumptionDraft"] {
    return { kind: "must-happen", claim, watch: { event: "results" }, threshold: "dwa kwartały wolniej", horizon: "do końca 2027" };
}

async function happened(
    page: Page,
    ticker: string,
    title: string,
    occurredOn: string,
    kind: Schemas["EventKind"] = "announcement",
): Promise<Id> {
    const entry = await done(page, "record-event", {
        company: ticker,
        kind,
        title,
        occurredOn,
        source: {
            url: `https://example.com/${fresh(12)}`,
            kind: "announcement",
            title: `Komunikat: ${title}`,
            publishedOn: occurredOn,
            evidence: EVIDENCE,
        },
    });
    return entry.subject?.id ?? 0;
}

async function threaded(
    page: Page,
    ticker: string,
    title: string,
    occurredOn: string,
    verdict: Schemas["VerdictKind"],
    assumption: Id,
): Promise<Id> {
    const event = await happened(page, ticker, title, occurredOn);
    await done(page, "assign-verdict", { event, verdict, assumption, reason: "Dotyczy założenia." });
    await done(page, "open-thread", { event, assumption, title, summary: `${title}: opis.` });
    const threads = (await (await page.request.get(`/api/companies/${ticker}/threads`)).json()) as Schemas["CompanyThreads"];
    return threads.threads.find((thread) => thread.title === title)?.id ?? 0;
}

async function story(page: Page): Promise<string> {
    const ticker = fresh();
    await seedPrices(page, ticker);
    await done(page, "add-company", { ticker }, OWNER);
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Spółka zamienia klientów w abonament.",
            assumptions: [
                { change: "add", draft: draft("Abonament rośnie szybciej niż sprzęt") },
                { change: "add", draft: draft("Rynek kamer zostaje otwarty") },
            ],
        },
        OWNER,
    );
    const thesis = (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    const [growth, cameras] = thesis.assumptions.map((one) => one.id);
    const settled = await threaded(page, ticker, "Pozew o rynek kamer", daysAgo(150), "pressures", growth ?? 0);
    await done(page, "close-thread", { thread: settled, as: "resolved", reason: "Ugoda." });
    await threaded(page, ticker, "Nowy kontrakt abonamentowy", daysAgo(30), "supports", growth ?? 0);
    await threaded(page, ticker, "Apelacja konkurentów", daysAgo(146), "pressures", growth ?? 0);
    await threaded(page, ticker, "Spór sprzed roku", daysAgo(400), "supports", growth ?? 0);
    const noise = await threaded(page, ticker, "Plotka o przejęciu", daysAgo(60), "supports", growth ?? 0);
    await done(page, "close-thread", { thread: noise, as: "noise" }, OWNER);
    await threaded(page, ticker, "Regulator kamer", daysAgo(90), "pressures", cameras ?? 0);
    await done(page, "change-thesis", { company: ticker, assumptions: [{ change: "remove", assumption: cameras }] }, OWNER);
    const move = await happened(page, ticker, "Price move", daysAgo(45), "price-move");
    await done(page, "assign-verdict", { event: move, verdict: "noise", reason: "Wyprzedaż całego sektora." }, AGENT);
    return ticker;
}

async function switchTo(page: Page, control: string, option: string): Promise<void> {
    await page.getByRole("radiogroup", { name: control, exact: true }).getByRole("radio", { name: option, exact: true }).click();
}

function markers(page: Page): Locator {
    return page.getByRole("list", { name: text.chart.markers, exact: true }).getByRole("button");
}

function tab(page: Page, name: string): Locator {
    return page.getByRole("tablist", { name: text.companies.tabs, exact: true }).getByRole("tab", { name: new RegExp(`^${name}`, "u") });
}

function chartAddress(ticker: string): string {
    return `/companies/${ticker}?tab=threads&view=chart`;
}

test("AC-thesis-threads-27 AC-thesis-threads-28 AC-thesis-threads-51 AC-thesis-threads-50 AC-thesis-threads-52: the threads tab shows the threads as a list or on the price chart over twelve months or two years, its tab and view stay in the address, a marker opens its thread, close markers merge, and what is irrelevant stays hidden until the switch is on", async ({
    page,
}) => {
    const ticker = await story(page);
    await page.goto(`/companies/${ticker}`);
    await expect(tab(page, text.companies.tabNames.overview)).toHaveAttribute("aria-selected", "true");

    await tab(page, text.companies.tabNames.threads).click();
    await page.getByRole("radio", { name: text.chart.viewNames.chart, exact: true }).click();
    await expect(page).toHaveURL(chartAddress(ticker));
    await page.reload();

    await expect(tab(page, text.companies.tabNames.threads)).toHaveAttribute("aria-selected", "true");
    await expect(page.getByText(text.chart.noPrices)).toHaveCount(0);
    await expect(page.locator("main svg path")).toBeVisible();
    await expect(markers(page).filter({ hasText: "Thesis change" })).toHaveCount(2);
    await expect(markers(page).filter({ hasText: "Pozew o rynek kamer" })).toHaveCount(1);
    await expect(markers(page).filter({ hasText: "Nowy kontrakt abonamentowy" })).toHaveCount(1);
    await expect(markers(page).filter({ hasText: "Spór sprzed roku" })).toHaveCount(0);
    await page.goBack();
    await expect(page.getByRole("radio", { name: text.chart.viewNames.list, exact: true })).toHaveAttribute("aria-checked", "true");
    await expect(page.getByRole("region", { name: text.threads.title, exact: true }).getByRole("article")).not.toHaveCount(0);
    await page.goBack();
    await expect(tab(page, text.companies.tabNames.overview)).toHaveAttribute("aria-selected", "true");
    await page.goto(`/companies/${ticker}?tab=knowledge`);
    await expect(tab(page, text.companies.tabNames.knowledge)).toHaveAttribute("aria-selected", "true");

    await page.goto(chartAddress(ticker));
    await markers(page).filter({ hasText: "Pozew o rynek kamer" }).click();
    const settled = page.getByRole("article", { name: "Pozew o rynek kamer", exact: true });
    await expect(settled).toContainText(text.chart.closedAs(text.threads.closures.resolved));
    await expect(settled.getByRole("list", { name: text.threads.timeline, exact: true }).getByRole("listitem")).toHaveCount(1);
    await expect(settled).toContainText("Pozew o rynek kamer: opis.");

    const hidden = ["Plotka o przejęciu", "Regulator kamer", text.chart.moveOf("Price move")];
    for (const title of hidden) await expect(markers(page).filter({ hasText: title })).toHaveCount(0);
    await switchTo(page, text.chart.irrelevant, text.chart.irrelevantStates.shown);
    for (const title of hidden) await expect(markers(page).filter({ hasText: title })).toHaveCount(1);
    await markers(page)
        .filter({ hasText: text.chart.moveOf("Price move") })
        .click();
    await expect(page.getByRole("article", { name: "Price move", exact: true })).toContainText("Wyprzedaż całego sektora.");
    await switchTo(page, text.chart.irrelevant, text.chart.irrelevantStates.hidden);

    await switchTo(page, text.chart.range, text.chart.ranges[2]);
    await expect(markers(page).filter({ hasText: "Spór sprzed roku" })).toHaveCount(1);
    await expect(page.getByRole("heading", { name: text.chart.price[2] })).toBeVisible();
    await page.getByRole("button", { name: text.chart.group(2, daysAgo(150)), exact: true }).click();
    const grouped = page.getByRole("list", { name: text.chart.grouped, exact: true }).getByRole("button");
    await expect(grouped).toHaveCount(2);
    await grouped.filter({ hasText: "Apelacja konkurentów" }).click();
    await expect(page.getByRole("article", { name: "Apelacja konkurentów", exact: true })).toBeVisible();
});
