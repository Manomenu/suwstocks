import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { EVIDENCE, OWNER, act, done, fresh } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";

type Schemas = components["schemas"];
type Indicator = Schemas["Indicator"];

const DAY = "2025-10-28";
const SHARE = "Share of revenue · Q3 2025";

function source(kind: Schemas["SourceKind"] = "filing", title = "Raport 10-Q"): Schemas["SourceInput"] {
    return { url: `https://example.com/${fresh(12)}`, kind, title, publishedOn: DAY, evidence: EVIDENCE };
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await addCompany(page, ticker);
    return ticker;
}

function observe(page: Page, data: Omit<Schemas["RecordObservationInput"], "source"> & { source?: Schemas["SourceInput"] }) {
    return done(page, "record-observation", { source: source(), ...data });
}

function share(page: Page, ticker: string, number: number, from: Schemas["SourceInput"] = source()) {
    return observe(page, {
        company: ticker,
        indicator: "revenue-engine-share",
        subject: { name: "Chmura dowodów" },
        period: "2025-Q3",
        value: { number },
        source: from,
    });
}

function event(page: Page, ticker: string, title: string, from: Schemas["SourceInput"], kind: Schemas["EventKind"] = "legal") {
    return done(page, "record-event", { company: ticker, kind, title, occurredOn: "2025-10-01", source: from });
}

async function events(page: Page, ticker: string): Promise<Schemas["CompanyEvent"][]> {
    const every = (await (await page.request.get(`/api/companies/${ticker}/events`)).json()) as Schemas["CompanyEvent"][];
    return every.filter((event) => event.mergedAt === null);
}

function knowledgeOf(page: Page): Locator {
    return page.getByRole("region", { name: "Knowledge", exact: true });
}

function part(page: Page, name: string): Locator {
    return knowledgeOf(page).getByRole("region", { name, exact: true });
}

function row(scope: Locator, label: string): Locator {
    return scope.getByRole("listitem", { name: label, exact: true });
}

async function showsOnlyItsKindTitleAndSources(event: Locator, title: string): Promise<void> {
    const sources = (await event.getByRole("link").allTextContents()).join("");
    await expect(event).toHaveText(`2025-10-01${text.knowledge.eventKinds.legal}${title}${sources}`);
}

function facts(scope: Locator): Locator {
    return scope.locator("[data-fact]");
}

test("AC-company-knowledge-1: the same indicator and period recorded from several sources is one fact", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5, source("filing", "10-Q"));
    await share(page, ticker, 34.5, source("press", "Reuters"));
    await share(page, ticker, 36, source("announcement", "Earnings release"));

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const engine = part(page, "Revenue engines").getByRole("region", { name: "Chmura dowodów" });
    await expect(row(engine, SHARE)).toHaveCount(1);
    await expect(facts(row(engine, SHARE)).first()).toContainText("36%");
});

test("AC-company-knowledge-2: a fact or an event without a source is refused, and every fact shown has a dated source", async ({
    page,
}) => {
    const ticker = await company(page);

    const fact = await act(page, "record-observation", {
        company: ticker,
        indicator: "net-debt",
        period: "2025",
        value: { number: 1000 },
    });
    const happening = await act(page, "record-event", { company: ticker, kind: "legal", title: "Pozew", occurredOn: "2025-10-01" });
    await share(page, ticker, 34.5);
    await page.goto(`/companies/${ticker}?tab=knowledge`);

    for (const refused of [fact, happening]) {
        expect(refused.status()).toBe(422);
        expect(((await refused.json()) as { code: string }).code).toBe("source-missing");
    }
    await expect(part(page, "Capital and people").getByRole("row", { name: /Net debt/ })).toContainText("no data");
    await expect(part(page, "Events")).toContainText("There is no event yet.");
    const shown = facts(knowledgeOf(page));
    await expect(shown).toHaveCount(1);
    for (const one of await shown.all()) {
        await expect(one.getByRole("link")).toHaveText([/\d{4}-\d{2}-\d{2}$/]);
    }
});

test("AC-company-knowledge-14: a value from a primary source stands first even when the press reports another", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 40, source("press"));
    await share(page, ticker, 34.5, source("filing"));
    await share(page, ticker, 45, source("press"));

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const fact = facts(row(part(page, "Revenue engines"), SHARE));
    await expect(fact.first()).toContainText("34.5%");
    await expect(fact.filter({ hasText: "45%" })).toBeVisible();
});

test("AC-company-knowledge-15: an event from the press shows the source kind and no mark of certainty", async ({ page }) => {
    const ticker = await company(page);
    const recorded = await event(page, ticker, "Pozew o rynek kamer", source("press", "Reuters"));
    await page.goto(`/companies/${ticker}?tab=knowledge`);
    const lawsuit = row(part(page, "Events"), "Pozew o rynek kamer");
    await expect(lawsuit.getByRole("link")).toHaveText([/^press, /]);
    await showsOnlyItsKindTitleAndSources(lawsuit, "Pozew o rynek kamer");

    await done(page, "record-event", { company: ticker, event: recorded.subject?.id, source: source("court", "Postanowienie sądu") });
    await page.reload();

    await expect(lawsuit.getByRole("link")).toHaveText([/^press, /, /^court, /]);
    await showsOnlyItsKindTitleAndSources(lawsuit, "Pozew o rynek kamer");
});

test("AC-company-knowledge-10: two sources that disagree are shown side by side with their source kinds and no mark", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5, source("filing"));
    const shares = row(part(page, "Revenue engines"), SHARE);
    await page.goto(`/companies/${ticker}?tab=knowledge`);
    await expect(facts(shares)).toHaveText([/^34.5%\s*company filing, \d{4}-\d{2}-\d{2}$/]);
    await expect(shares).not.toContainText("The sources differ");

    await share(page, ticker, 40, source("press"));
    await page.reload();

    await expect(shares).toContainText("The sources differ");
    await expect(facts(shares)).toHaveText([/^34.5%\s*company filing, \d{4}-\d{2}-\d{2}$/, /^40%\s*press, \d{4}-\d{2}-\d{2}$/]);
});

test("AC-company-knowledge-10: the press value read before the company's report still stands beside it", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 40, source("press"));
    await share(page, ticker, 34.5, source("filing"));

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const shares = row(part(page, "Revenue engines"), SHARE);
    await expect(shares).toContainText("The sources differ");
    await expect(shares).not.toContainText("Earlier values");
    await expect(facts(shares)).toHaveText([/^34.5%\s*company filing, \d{4}-\d{2}-\d{2}$/, /^40%\s*press, \d{4}-\d{2}-\d{2}$/]);
});

test("AC-company-knowledge-11: the page shows the facts and the events as they were known at a chosen time", async ({ page }) => {
    const ticker = await company(page);
    const lawsuit = source("press", "Reuters");
    const kept = await event(page, ticker, "Pozew o rynek kamer", lawsuit);
    const first = await share(page, ticker, 34.5);
    await share(page, ticker, 36);
    await done(page, "record-event", { company: ticker, event: kept.subject?.id, source: source("court", "Postanowienie sądu") });
    const probe = await event(page, ticker, "Dochodzenie urzędu", source("regulator", "Pismo urzędu"), "regulatory");
    await done(page, "merge-events", { event: kept.subject?.id, merged: probe.subject?.id });

    await page.goto(`/companies/${ticker}?tab=knowledge&asOf=${encodeURIComponent(first.at)}`);
    const fact = facts(row(part(page, "Revenue engines"), SHARE));
    await expect(fact).toHaveCount(1);
    await expect(fact).toContainText("34.5%");
    const listed = part(page, "Events").getByRole("listitem");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveAttribute("href", lawsuit.url);

    await page.goto(`/companies/${ticker}?tab=knowledge&asOf=${encodeURIComponent(probe.at)}`);
    await expect(listed).toHaveCount(2);
    await expect(row(part(page, "Events"), "Pozew o rynek kamer").getByRole("link")).toHaveCount(2);

    await page.getByLabel("As of", { exact: true }).fill("2020-01-01");
    await expect(knowledgeOf(page)).toContainText("There is no knowledge about this company yet.");

    await page.getByRole("button", { name: "Show the current state", exact: true }).click();
    await expect(facts(row(part(page, "Revenue engines"), SHARE)).first()).toContainText("36%");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveCount(3);
});

test("AC-company-knowledge-4: a second document about a recorded event joins it as a source", async ({ page }) => {
    const ticker = await company(page);
    const first = source("press", "Reuters");
    const recorded = await event(page, ticker, "Pozew o rynek kamer", first);
    await done(page, "record-event", { company: ticker, event: recorded.subject?.id, source: source("press", "Bloomberg") });
    await event(page, ticker, "Pozew o kamery", first);

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const listed = part(page, "Events").getByRole("listitem");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveCount(2);
});

test("AC-company-knowledge-12: two events can be merged and one split, and their sources follow", async ({ page }) => {
    const ticker = await company(page);
    const lawsuit = source("press", "Reuters");
    const probe = source("press", "Bloomberg");
    const kept = await event(page, ticker, "Pozew o rynek kamer", lawsuit);
    const merged = await event(page, ticker, "Dochodzenie urzędu", probe, "regulatory");

    await done(page, "merge-events", { event: kept.subject?.id, merged: merged.subject?.id });
    await page.goto(`/companies/${ticker}?tab=knowledge`);
    const listed = part(page, "Events").getByRole("listitem");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveCount(2);

    const moving = (await events(page, ticker))[0]?.sources.find((one) => one.url === probe.url)?.id;
    await done(page, "split-event", {
        event: kept.subject?.id,
        sources: [moving],
        kind: "regulatory",
        title: "Dochodzenie urzędu",
        occurredOn: "2025-11-02",
    });
    await page.reload();

    await expect(listed).toHaveCount(2);
    await expect(row(part(page, "Events"), "Pozew o rynek kamer").getByRole("link")).toHaveAttribute("href", lawsuit.url);
    await expect(row(part(page, "Events"), "Dochodzenie urzędu").getByRole("link")).toHaveAttribute("href", probe.url);
});

test("AC-company-knowledge-5: a revenue engine shows who pays, for what, its share and its growth, beside its other facts, each empty one as no data", async ({
    page,
}) => {
    const engine: Record<Extract<Indicator, `revenue-engine-${string}`>, string> = {
        "revenue-engine-payer": "Who pays",
        "revenue-engine-offering": "For what",
        "revenue-engine-share": "Share of revenue",
        "revenue-engine-growth": "Growth rate",
        "revenue-engine-unit": "Counted in",
        "revenue-engine-units": "Number of units",
        "revenue-engine-unit-revenue": "Revenue per unit",
        "revenue-engine-depends-on": "Depends on",
    };
    const ticker = await company(page);
    const sklepy = { company: ticker, subject: { name: "Sklepy" } };
    await observe(page, { ...sklepy, indicator: "revenue-engine-payer", value: { text: "klienci w małych miastach" } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-unit", value: { text: "sklepy" } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-units", period: "2025-Q3", value: { number: 2_710 } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-unit-revenue", period: "2025-Q3", value: { number: 1_750_000 } });

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const sklepyShown = part(page, "Revenue engines").getByRole("region", { name: "Sklepy" });
    await expect(sklepyShown.getByRole("listitem")).toHaveText(Object.values(engine).map((label) => new RegExp(`^${label}`)));
    await expect(row(sklepyShown, "Counted in")).toContainText("sklepy");
    await expect(row(sklepyShown, "Number of units · Q3 2025")).toContainText("2.7K");
    await expect(row(sklepyShown, "Revenue per unit · Q3 2025")).toContainText(/\$1\.8M/);
    await expect(sklepyShown.getByText("no data", { exact: true })).toHaveCount(4);
});

test("AC-company-knowledge-6: a competitor is another company, the same one for two followed companies", async ({ page }) => {
    const first = await company(page);
    const second = await company(page);
    const rival = fresh();
    for (const ticker of [first, second]) {
        await observe(page, {
            company: ticker,
            indicator: "competitor-strength",
            subject: { name: "Motorola Solutions", ticker: rival },
            value: { text: "szersza oferta radiowa" },
        });
    }

    await page.goto(`/companies/${first}?tab=knowledge`);
    await part(page, "Competitors").getByRole("link", { name: rival, exact: true }).click();

    await expect(page.getByRole("heading", { level: 1, name: rival, exact: true })).toBeVisible();
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    const competes = part(page, "Competitors");
    await expect(competes.getByRole("link", { name: first, exact: true })).toHaveAttribute("href", `/companies/${first}`);
    await expect(competes.getByRole("link", { name: second, exact: true })).toHaveAttribute("href", `/companies/${second}`);
});

test("AC-company-knowledge-23: a competitor also has what it competes in and any number of findings, each holding beside the others", async ({
    page,
}) => {
    const ticker = await company(page);
    const rival = fresh();
    const subject = { name: "Motorola Solutions", ticker: rival };
    await observe(page, { company: ticker, indicator: "competitor-arena", subject, value: { text: "kontrakty policji stanowej" } });
    await observe(page, { company: ticker, indicator: "competitor-finding", subject, value: { text: "przejęła dostawcę dronów" } });
    await observe(page, { company: ticker, indicator: "competitor-finding", subject, value: { text: "obniżyła ceny radiotelefonów" } });

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const motorola = part(page, "Competitors").getByRole("region", { name: rival });
    await expect(row(motorola, "Where it competes")).toContainText("kontrakty policji stanowej");
    const findings = row(motorola, "Finding");
    await expect(findings.locator("[data-fact]")).toHaveCount(2);
    await expect(findings).toContainText("przejęła dostawcę dronów");
    await expect(findings).toContainText("obniżyła ceny radiotelefonów");
    await expect(findings).not.toContainText(text.knowledge.earlier(1));
});

test("AC-company-knowledge-16: capital shows six facts for every period, each empty one as no data", async ({ page }) => {
    const capital: Record<
        "shares-outstanding" | "net-debt" | "cash-returned" | "acquisition-spending" | "research-spending" | "capital-spending",
        string
    > = {
        "shares-outstanding": "Shares outstanding",
        "net-debt": "Net debt",
        "cash-returned": "Cash returned to shareholders",
        "acquisition-spending": "Spending on acquisitions",
        "research-spending": "Spending on research and development",
        "capital-spending": "Capital spending",
    };
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "shares-outstanding", period: "2024", value: { number: 75_300_000 } });
    await observe(page, { company: ticker, indicator: "net-debt", period: "2025", value: { number: -420_000_000 } });

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const table = part(page, "Capital and people").getByRole("table", { name: "Capital" });
    await expect(table.getByRole("columnheader")).toHaveText(["Capital", "2025", "2024"]);
    await expect(table.getByRole("rowheader")).toHaveText(Object.values(capital));
    await expect(table.getByRole("row", { name: /Shares outstanding/ })).toContainText("75.3M");
    await expect(table.getByRole("row", { name: /Net debt/ })).toContainText(/-\$420M/);
    await expect(table.getByText("no data", { exact: true })).toHaveCount(10);
});

test("AC-company-knowledge-17: the page says who runs the company, whether a founder, since when and the management's stake, and a new leader is an event", async ({
    page,
}) => {
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Rick Smith" } });
    await observe(page, { company: ticker, indicator: "leader-founder", value: { flag: true } });
    await observe(page, { company: ticker, indicator: "leader-since", value: { number: 1993 } });
    await observe(page, { company: ticker, indicator: "management-shareholding", period: "2025", value: { number: 3.2 } });
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Jane Doe" }, source: source("announcement", "8-K") });

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const management = part(page, "Capital and people").getByRole("region", { name: "Management" });
    await expect(facts(row(management, "Who leads")).first()).toContainText("Jane Doe");
    await expect(row(management, "Founder")).toContainText("yes");
    await expect(row(management, "Since when")).toContainText("1993");
    await expect(row(management, "Management's share of the stock · 2025")).toContainText("3.2%");
    const change = row(part(page, "Events"), "Jane Doe");
    await expect(change).toContainText("Management change");
});

test("AC-company-knowledge-17: management is shown only as facts with their sources, beside the initiatives and the capital, without a rating", async ({
    page,
}) => {
    const management: Record<"leader" | "leader-founder" | "leader-since" | "management-shareholding", string> = {
        leader: "Who leads",
        "leader-founder": "Founder",
        "leader-since": "Since when",
        "management-shareholding": "Management's share of the stock",
    };
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Rick Smith" } });
    await observe(page, { company: ticker, indicator: "leader-founder", value: { flag: true } });

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    await expect(knowledgeOf(page).getByRole("heading", { level: 3 })).toHaveText([
        "Revenue engines",
        "Costs",
        "Result",
        "Competitors",
        "Initiatives",
        "Promises",
        "Capital and people",
        "Events",
    ]);
    const people = part(page, "Capital and people").getByRole("region", { name: "Management" });
    await expect(people.getByRole("listitem")).toHaveText(Object.values(management).map((label) => new RegExp(`^${label}`)));
    for (const item of await people.getByRole("listitem").all()) {
        const fact = facts(item);
        if ((await fact.count()) === 0) await expect(item).toContainText("no data");
        else await expect(fact.getByRole("link")).toHaveCount(1);
    }
});

test("AC-company-knowledge-8: after the value that holds changes, the company page shows the new one", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5);
    await page.goto(`/companies/${ticker}?tab=knowledge`);
    const fact = facts(row(part(page, "Revenue engines"), SHARE)).first();
    await expect(fact).toContainText("34.5%");

    await share(page, ticker, 36);
    await page.reload();

    await expect(fact).toContainText("36%");
});

test("AC-company-knowledge-9: every fact and every event shown links to its source document", async ({ page }) => {
    const ticker = await company(page);
    const rival = fresh();
    await share(page, ticker, 34.5, source("filing"));
    await share(page, ticker, 36, source("filing"));
    await share(page, ticker, 40, source("press"));
    await observe(page, {
        company: ticker,
        indicator: "revenue-engine-payer",
        subject: { name: "Chmura dowodów" },
        value: { text: "policja" },
    });
    await observe(page, {
        company: ticker,
        indicator: "competitor-weakness",
        subject: { name: "Motorola Solutions", ticker: rival },
        value: { text: "słabsza chmura" },
    });
    await observe(page, {
        company: ticker,
        indicator: "initiative-stage",
        subject: { name: "Drony" },
        period: "2023",
        value: { stage: "rolling-out" },
    });
    await observe(page, {
        company: ticker,
        indicator: "cost-line-share",
        subject: { name: "Płace" },
        period: "2025-Q3",
        value: { number: 10.9 },
    });
    await observe(page, { company: ticker, indicator: "operating-margin", period: "2025-Q3", value: { number: 7.4 } });
    await observe(page, { company: ticker, indicator: "cash-returned", period: "2025", value: { number: 120_000_000 } });
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Rick Smith" } });
    await event(page, ticker, "Pozew o rynek kamer", source("press"));
    const known = (await (await page.request.get(`/api/companies/${ticker}/knowledge`)).json()) as Schemas["CompanyKnowledge"];
    const slots = Object.values(known)
        .flat()
        .flatMap((item) => ("slots" in item ? item.slots : "observations" in item ? [item] : []));
    const recorded = slots.flatMap((slot) => slot.observations).length + (await events(page, ticker)).length;

    await page.goto(`/companies/${ticker}?tab=knowledge`);

    const shown = facts(knowledgeOf(page));
    await expect(shown).toHaveCount(recorded);
    for (const fact of await shown.all()) {
        const links = fact.locator("a");
        expect(await links.count()).toBeGreaterThan(0);
        for (const link of await links.all()) {
            await expect(link).toHaveAttribute("href", /^https:\/\/example\.com\//);
        }
    }
});

test("AC-company-knowledge-29: every assumption of a revenue, a cost and an outside-factor thesis looks at a fact and leads to it, and an engine and a cost line each depend on several outside factors at once", async ({
    page,
}) => {
    const theses: {
        sentence: string;
        facts: Omit<Schemas["RecordObservationInput"], "company" | "source">[];
        looks: [string, Schemas["AssumptionWatch"], string][];
    }[] = [
        {
            sentence: "Axon zarobi więcej, bo chmura rośnie szybciej niż sprzęt.",
            facts: [{ indicator: "revenue-engine-growth", subject: { name: "Chmura" }, period: "2025-Q3", value: { number: 31 } }],
            looks: [["Chmura rośnie szybciej niż sprzęt", { indicator: "revenue-engine-growth", subject: { name: "Chmura" } }, "Chmura"]],
        },
        {
            sentence: "Dino zarobi więcej na każdym sklepie, bo kasy samoobsługowe obniżą udział płac.",
            facts: [
                { indicator: "cost-line-share", subject: { name: "Płace" }, period: "2025-Q3", value: { number: 10.9 } },
                { indicator: "initiative-stage", subject: { name: "Kasy samoobsługowe" }, period: "2025", value: { stage: "pilot" } },
                { indicator: "operating-margin", period: "2025-Q3", value: { number: 7.4 } },
            ],
            looks: [
                ["Płace to duża część kosztów", { indicator: "cost-line-share", subject: { name: "Płace" } }, "Płace"],
                [
                    "Kasy wchodzą do całej sieci",
                    { indicator: "initiative-stage", subject: { name: "Kasy samoobsługowe" } },
                    "Kasy samoobsługowe",
                ],
                [
                    "Udział płac spada w III i IV kwartale 2027",
                    { indicator: "cost-line-share", subject: { name: "Płace" }, period: "2027-Q3" },
                    "Płace",
                ],
                ["Zarabia więcej", { indicator: "operating-margin" }, "Result"],
            ],
        },
        {
            sentence: "Freeport zarobi więcej, bo miedź drożeje, a koszt funta stoi.",
            facts: [
                { indicator: "revenue-engine-share", subject: { name: "Miedź" }, period: "2025-Q3", value: { number: 74 } },
                { indicator: "revenue-engine-unit-revenue", subject: { name: "Miedź" }, period: "2025-Q3", value: { number: 4.43 } },
                {
                    indicator: "revenue-engine-depends-on",
                    subject: { name: "Miedź" },
                    value: { text: "cena miedzi: każde 10 centów na funcie to 420 mln USD EBITDA" },
                },
                {
                    indicator: "revenue-engine-depends-on",
                    subject: { name: "Miedź" },
                    value: { text: "cena złota: każde 100 USD na uncji to 160 mln USD EBITDA" },
                },
                { indicator: "cost-line-unit-cost", subject: { name: "Miedź" }, period: "2025-Q3", value: { number: 1.5 } },
                { indicator: "cost-line-depends-on", subject: { name: "Miedź" }, value: { text: "cena energii" } },
                { indicator: "cost-line-depends-on", subject: { name: "Miedź" }, value: { text: "cena kwasu siarkowego" } },
            ],
            looks: [
                ["Miedź to większość przychodu", { indicator: "revenue-engine-share", subject: { name: "Miedź" } }, "Miedź"],
                ["Przychód na funt rośnie", { indicator: "revenue-engine-unit-revenue", subject: { name: "Miedź" } }, "Miedź"],
                ["Koszt funta stoi", { indicator: "cost-line-unit-cost", subject: { name: "Miedź" } }, "Miedź"],
            ],
        },
    ];

    for (const { sentence, facts: known, looks } of theses) {
        const ticker = await company(page);
        for (const fact of known) await observe(page, { company: ticker, ...fact });
        const assumptions = looks.map(([claim, watch]) => ({
            change: "add",
            draft: { kind: "must-happen", claim, watch, threshold: "odwrócenie trendu", horizon: "do końca 2027" },
        }));
        await done(page, "change-thesis", { company: ticker, sentence, assumptions }, OWNER);

        await page.goto(`/companies/${ticker}`);
        const leads: [string, string][] = [];
        for (const [claim, , fact] of looks) {
            const looksAt = page.getByRole("listitem", { name: claim, exact: true }).locator(`a[href*="#fact-"]`);
            leads.push([(await looksAt.getAttribute("href"))?.split("#")[1] ?? "", fact]);
        }
        await page.goto(`/companies/${ticker}?tab=knowledge`);
        for (const [anchor, fact] of leads) await expect(page.locator(`[id="${anchor}"]`)).toHaveAttribute("aria-label", fact);
    }
    for (const name of ["Revenue engines", "Costs"]) {
        const miedź = part(page, name).getByRole("region", { name: "Miedź" });
        await expect(facts(row(miedź, "Depends on"))).toHaveCount(2);
        await expect(row(miedź, "Depends on")).not.toContainText(text.knowledge.earlier(1));
    }
});
