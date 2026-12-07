import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { historyOf, historyWithoutResearch } from "../../e2e/history";
import { OWNER, act, done, fresh } from "../../e2e/actions";
import { addCompany } from "../../e2e/research";

type Schemas = components["schemas"];
type Indicator = Schemas["Indicator"];

const DAY = "2025-10-28";
const SHARE = "Udział w przychodach · III kw. 2025";

function source(kind: Schemas["SourceKind"] = "filing", title = "Raport 10-Q"): Schemas["SourceInput"] {
    return { url: `https://example.com/${fresh(12)}`, kind, title, publishedOn: DAY };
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
    return page.getByRole("region", { name: "Wiedza", exact: true });
}

function part(page: Page, name: string): Locator {
    return knowledgeOf(page).getByRole("region", { name, exact: true });
}

function row(scope: Locator, label: string): Locator {
    return scope.getByRole("listitem", { name: label, exact: true });
}

function facts(scope: Locator): Locator {
    return scope.locator("[data-fact]");
}

test("AC-company-knowledge-1: the same indicator and period recorded from several sources is one fact", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5, source("filing", "10-Q"));
    await share(page, ticker, 34.5, source("press", "Reuters"));
    await share(page, ticker, 36, source("transcript", "Earnings call"));

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const engine = part(page, "Silniki przychodu").getByRole("region", { name: "Chmura dowodów" });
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
    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    for (const refused of [fact, happening]) {
        expect(refused.status()).toBe(422);
        expect(((await refused.json()) as { code: string }).code).toBe("source-missing");
    }
    await expect(part(page, "Kapitał i ludzie").getByRole("row", { name: /Dług netto/ })).toContainText("brak danych");
    await expect(part(page, "Zdarzenia")).toContainText("Nie ma jeszcze żadnego zdarzenia.");
    const shown = facts(knowledgeOf(page));
    await expect(shown).toHaveCount(1);
    for (const one of await shown.all()) {
        await expect(one.getByRole("link")).toHaveText([/\d{4}-\d{2}-\d{2}$/]);
    }
});

test("AC-company-knowledge-13: every source shows whether it is primary, and a forum is a non-primary source that does not outweigh a primary one", async ({
    page,
}) => {
    const kinds: Record<Schemas["SourceKind"], string> = {
        filing: "raport spółki",
        announcement: "komunikat spółki",
        transcript: "transkrypt",
        regulator: "urząd",
        court: "sąd",
        press: "prasa",
        prices: "notowania",
        other: "inne",
    };
    const ticker = await company(page);
    for (const kind of Object.keys(kinds) as Schemas["SourceKind"][]) {
        await observe(page, {
            company: ticker,
            indicator: "revenue-engine-payer",
            subject: { name: `Silnik ${kind}` },
            value: { text: "policja" },
            source: source(kind),
        });
    }
    const forum = { ...source("other", "Wpis na forum"), url: `https://www.reddit.com/r/stocks/comments/${fresh(8)}` };
    await share(page, ticker, 34.5, source("filing"));
    await share(page, ticker, 40, forum);

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    for (const [kind, label] of Object.entries(kinds)) {
        const engine = part(page, "Silniki przychodu").getByRole("region", { name: `Silnik ${kind}` });
        await expect(row(engine, "Kto płaci").getByRole("link")).toHaveText(`${label}, ${DAY}`);
    }
    const shared = facts(row(part(page, "Silniki przychodu"), SHARE));
    await expect(shared.filter({ hasText: "34,5%" })).toContainText("obowiązuje");
    const fromForum = shared.filter({ hasText: "40%" });
    await expect(fromForum).toContainText("sporna");
    await expect(fromForum.getByRole("link")).toHaveAttribute("href", forum.url);
    await expect(fromForum.getByRole("link")).toHaveText(`inne, ${DAY}`);
});

test("AC-company-knowledge-14: a value from a primary source holds even when the press reports another", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 40, source("press"));
    await share(page, ticker, 34.5, source("filing"));
    await share(page, ticker, 45, source("press"));

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const fact = facts(row(part(page, "Silniki przychodu"), SHARE));
    await expect(fact.first()).toContainText("34,5%");
    await expect(fact.first()).toContainText("obowiązuje");
    await expect(fact.filter({ hasText: "45%" })).toContainText("sporna");
});

test("AC-company-knowledge-15: an event known only from the press is unconfirmed until a primary source joins it", async ({ page }) => {
    const ticker = await company(page);
    const recorded = await event(page, ticker, "Pozew o rynek kamer", source("press", "Reuters"));
    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);
    const lawsuit = row(part(page, "Zdarzenia"), "Pozew o rynek kamer");
    await expect(lawsuit).toContainText("niepotwierdzone");

    await done(page, "record-event", { company: ticker, event: recorded.subject?.id, source: source("court", "Postanowienie sądu") });
    await page.reload();

    await expect(lawsuit).not.toContainText("niepotwierdzone");
    await expect(lawsuit.getByRole("link")).toHaveCount(2);
});

test("AC-company-knowledge-3: a new observation replaces the old one, which stays marked superseded", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5);
    await share(page, ticker, 36);

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);
    const slot = row(part(page, "Silniki przychodu"), SHARE);
    await slot.getByText("Wcześniejsze wartości: 1").click();

    await expect(facts(slot).first()).toContainText("36%");
    await expect(facts(slot).filter({ hasText: "34,5%" })).toContainText("zastąpiona");
});

test("AC-company-knowledge-10: two sources that disagree are shown side by side with the one that holds", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5, source("filing"));
    await share(page, ticker, 40, source("press"));

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const fact = facts(row(part(page, "Silniki przychodu"), SHARE));
    await expect(fact).toHaveCount(2);
    await expect(fact.filter({ hasText: "34,5%" })).toContainText("obowiązuje");
    await expect(fact.filter({ hasText: "40%" })).toContainText("sporna");
    await expect(fact.filter({ hasText: "40%" })).toBeVisible();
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

    await page.goto(`/spolki/${ticker}?zakladka=wiedza&na=${encodeURIComponent(first.at)}`);
    const fact = facts(row(part(page, "Silniki przychodu"), SHARE));
    await expect(fact).toHaveCount(1);
    await expect(fact).toContainText("34,5%");
    const listed = part(page, "Zdarzenia").getByRole("listitem");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveAttribute("href", lawsuit.url);
    await expect(listed).toContainText("niepotwierdzone");

    await page.goto(`/spolki/${ticker}?zakladka=wiedza&na=${encodeURIComponent(probe.at)}`);
    await expect(listed).toHaveCount(2);
    await expect(row(part(page, "Zdarzenia"), "Pozew o rynek kamer").getByRole("link")).toHaveCount(2);

    await page.getByLabel("Stan na dzień", { exact: true }).fill("2020-01-01");
    await expect(knowledgeOf(page)).toContainText("O tej spółce nie ma jeszcze wiedzy.");

    await page.getByRole("button", { name: "Pokaż stan obecny", exact: true }).click();
    await expect(facts(row(part(page, "Silniki przychodu"), SHARE)).first()).toContainText("36%");
    await expect(listed).toHaveCount(1);
    await expect(listed.getByRole("link")).toHaveCount(3);
});

test("AC-company-knowledge-4: a second document about a recorded event joins it as a source", async ({ page }) => {
    const ticker = await company(page);
    const first = source("press", "Reuters");
    const recorded = await event(page, ticker, "Pozew o rynek kamer", first);
    await done(page, "record-event", { company: ticker, event: recorded.subject?.id, source: source("press", "Bloomberg") });
    await event(page, ticker, "Pozew o kamery", first);

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const listed = part(page, "Zdarzenia").getByRole("listitem");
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
    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);
    const listed = part(page, "Zdarzenia").getByRole("listitem");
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
    await expect(row(part(page, "Zdarzenia"), "Pozew o rynek kamer").getByRole("link")).toHaveAttribute("href", lawsuit.url);
    await expect(row(part(page, "Zdarzenia"), "Dochodzenie urzędu").getByRole("link")).toHaveAttribute("href", probe.url);
});

test("AC-company-knowledge-19: a history entry names its fact or event after the event was merged and on a day before the entry", async ({
    page,
}) => {
    const ticker = await company(page);
    const kept = await event(page, ticker, "Pozew o rynek kamer", source("press", "Reuters"));
    await event(page, ticker, "Dochodzenie urzędu", source("press", "Bloomberg"), "regulatory").then((merged) =>
        done(page, "merge-events", { event: kept.subject?.id, merged: merged.subject?.id }),
    );
    await share(page, ticker, 34.5);
    const worded = [
        "Zapisano zdarzenie: Spór prawny: Pozew o rynek kamer",
        "Zapisano zdarzenie: Regulacje: Dochodzenie urzędu",
        "Scalono zdarzenia: Spór prawny: Pozew o rynek kamer",
        `Zapisano fakt: ${SHARE}, Chmura dowodów: 34,5%`,
    ];

    for (const shown of [`/spolki/${ticker}?zakladka=wiedza`, `/spolki/${ticker}?zakladka=wiedza&na=${encodeURIComponent(kept.at)}`]) {
        await page.goto(shown);
        const history = await historyWithoutResearch(page);
        await expect(history).toHaveCount(5);
        for (const wording of worded) await expect(history.filter({ hasText: wording })).toHaveCount(1);
    }
});

test("AC-company-knowledge-5: a revenue engine shows who pays, for what, its share, its growth, its unit, how many and the revenue of one, each empty one as no data", async ({
    page,
}) => {
    const engine: Record<Extract<Indicator, `revenue-engine-${string}`>, string> = {
        "revenue-engine-payer": "Kto płaci",
        "revenue-engine-offering": "Za co",
        "revenue-engine-share": "Udział w przychodach",
        "revenue-engine-growth": "Tempo wzrostu",
        "revenue-engine-unit": "W czym się liczy",
        "revenue-engine-units": "Liczba jednostek",
        "revenue-engine-unit-revenue": "Przychód na jednostkę",
        "revenue-engine-depends-on": "Zależy od",
    };
    const ticker = await company(page);
    const sklepy = { company: ticker, subject: { name: "Sklepy" } };
    await observe(page, { ...sklepy, indicator: "revenue-engine-payer", value: { text: "klienci w małych miastach" } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-unit", value: { text: "sklepy" } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-units", period: "2025-Q3", value: { number: 2_710 } });
    await observe(page, { ...sklepy, indicator: "revenue-engine-unit-revenue", period: "2025-Q3", value: { number: 1_750_000 } });

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const sklepyShown = part(page, "Silniki przychodu").getByRole("region", { name: "Sklepy" });
    await expect(sklepyShown.getByRole("listitem")).toHaveText(Object.values(engine).map((label) => new RegExp(`^${label}`)));
    await expect(row(sklepyShown, "W czym się liczy")).toContainText("sklepy");
    await expect(row(sklepyShown, "Liczba jednostek · III kw. 2025")).toContainText("2,7 tys.");
    await expect(row(sklepyShown, "Przychód na jednostkę · III kw. 2025")).toContainText(/1,8\smln\sUSD/);
    await expect(sklepyShown.getByText("brak danych", { exact: true })).toHaveCount(4);
});

test("AC-company-knowledge-25 AC-company-knowledge-26: a cost line shows what it is, its share and its cost per unit for every quarter, and the result its operating margin, each empty one as no data", async ({
    page,
}) => {
    const ticker = await company(page);
    const wages = { company: ticker, subject: { name: "Płace" }, indicator: "cost-line-share" as const };
    await observe(page, { ...wages, period: "2025-Q2", value: { number: 11.2 } });
    await observe(page, { ...wages, period: "2025-Q3", value: { number: 10.9 } });
    await observe(page, { company: ticker, indicator: "operating-margin", period: "2025-Q3", value: { number: 7.4 } });

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const płace = part(page, "Koszty").getByRole("region", { name: "Płace" });
    await expect(płace.getByRole("listitem")).toHaveText([
        /^Co to za koszt/,
        /^Udział w przychodach · III kw\. 2025/,
        /^Udział w przychodach · II kw\. 2025/,
        /^Koszt na jednostkę/,
        /^Zależy od/,
    ]);
    await expect(row(płace, "Udział w przychodach · III kw. 2025")).toContainText("10,9%");
    await expect(row(płace, "Udział w przychodach · II kw. 2025")).toContainText("11,2%");
    await expect(płace.getByText("brak danych", { exact: true })).toHaveCount(3);
    const result = part(page, "Wynik").getByRole("table", { name: "Wynik" });
    await expect(result.getByRole("columnheader")).toHaveText(["Wynik", "III kw. 2025"]);
    await expect(result.getByRole("row", { name: /Marża operacyjna/ })).toContainText("7,4%");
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

    await page.goto(`/spolki/${first}?zakladka=wiedza`);
    await part(page, "Konkurenci").getByRole("link", { name: rival, exact: true }).click();

    await expect(page.getByRole("heading", { level: 1, name: rival, exact: true })).toBeVisible();
    await page.getByRole("tab", { name: text.companies.tabNames.knowledge, exact: true }).click();
    const competes = part(page, "Konkurenci");
    await expect(competes.getByRole("link", { name: first, exact: true })).toHaveAttribute("href", `/spolki/${first}`);
    await expect(competes.getByRole("link", { name: second, exact: true })).toHaveAttribute("href", `/spolki/${second}`);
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

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const motorola = part(page, "Konkurenci").getByRole("region", { name: rival });
    await expect(row(motorola, "W czym konkuruje")).toContainText("kontrakty policji stanowej");
    const findings = row(motorola, "Ustalenie");
    await expect(findings.locator("[data-fact]")).toHaveCount(2);
    await expect(findings).toContainText("przejęła dostawcę dronów");
    await expect(findings).toContainText("obniżyła ceny radiotelefonów");
    await expect(findings.getByText(text.knowledge.statuses.superseded)).toHaveCount(0);
});

test("AC-company-knowledge-28: an initiative, a change inside the business too, is one entry through its whole life, with the year of each stage and what it acts on", async ({
    page,
}) => {
    const stages: Record<Schemas["InitiativeStage"], string> = {
        announced: "zapowiedziana",
        pilot: "pilotaż",
        "rolling-out": "wdrażanie",
        deployed: "wdrożona",
        "separate-revenue-line": "osobna linia przychodów",
        abandoned: "porzucona",
    };
    const ticker = await company(page);
    const kasy = { company: ticker, subject: { name: "Kasy samoobsługowe" } };
    const lived = Object.entries(stages).map(([stage, label], index) => ({ stage, label, year: String(2019 + index) }));
    for (const { stage, year } of lived) {
        await observe(page, {
            ...kasy,
            indicator: "initiative-stage",
            period: year,
            value: { stage: stage as Schemas["InitiativeStage"] },
        });
    }
    await observe(page, { ...kasy, indicator: "initiative-target", value: { text: "płace w sklepach" } });

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const shown = part(page, "Inicjatywy").getByRole("region", { name: "Kasy samoobsługowe" });
    await expect(shown).toHaveCount(1);
    for (const { label, year } of lived) {
        await expect(row(shown, year)).toContainText(label);
    }
    await expect(row(shown, "Na co działa")).toContainText("płace w sklepach");
});

test("AC-company-knowledge-16: capital shows four facts for every period, each empty one as no data", async ({ page }) => {
    const capital: Record<"shares-outstanding" | "net-debt" | "cash-returned" | "acquisition-spending", string> = {
        "shares-outstanding": "Liczba akcji",
        "net-debt": "Dług netto",
        "cash-returned": "Gotówka oddana akcjonariuszom",
        "acquisition-spending": "Wydatki na przejęcia",
    };
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "shares-outstanding", period: "2024", value: { number: 75_300_000 } });
    await observe(page, { company: ticker, indicator: "net-debt", period: "2025", value: { number: -420_000_000 } });

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const table = part(page, "Kapitał i ludzie").getByRole("table", { name: "Kapitał" });
    await expect(table.getByRole("columnheader")).toHaveText(["Kapitał", "2025", "2024"]);
    await expect(table.getByRole("rowheader")).toHaveText(Object.values(capital));
    await expect(table.getByRole("row", { name: /Liczba akcji/ })).toContainText("75,3 mln");
    await expect(table.getByRole("row", { name: /Dług netto/ })).toContainText(/-420\smln\sUSD/);
    await expect(table.getByText("brak danych", { exact: true })).toHaveCount(6);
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

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    const management = part(page, "Kapitał i ludzie").getByRole("region", { name: "Zarząd" });
    await expect(facts(row(management, "Kto kieruje")).first()).toContainText("Jane Doe");
    await expect(row(management, "Założyciel")).toContainText("tak");
    await expect(row(management, "Od kiedy")).toContainText("1993");
    await expect(row(management, "Udział zarządu w akcjach · 2025")).toContainText("3,2%");
    const change = row(part(page, "Zdarzenia"), "Jane Doe");
    await expect(change).toContainText("Zmiana w zarządzie");
});

test("AC-company-knowledge-18: management is shown only as facts with their sources, beside the initiatives and the capital, without a rating", async ({
    page,
}) => {
    const management: Record<"leader" | "leader-founder" | "leader-since" | "management-shareholding", string> = {
        leader: "Kto kieruje",
        "leader-founder": "Założyciel",
        "leader-since": "Od kiedy",
        "management-shareholding": "Udział zarządu w akcjach",
    };
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Rick Smith" } });
    await observe(page, { company: ticker, indicator: "leader-founder", value: { flag: true } });

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

    await expect(knowledgeOf(page).getByRole("heading", { level: 3 })).toHaveText([
        "Silniki przychodu",
        "Koszty",
        "Wynik",
        "Konkurenci",
        "Inicjatywy",
        "Kapitał i ludzie",
        "Zdarzenia",
    ]);
    const people = part(page, "Kapitał i ludzie").getByRole("region", { name: "Zarząd" });
    await expect(people.getByRole("listitem")).toHaveText(Object.values(management).map((label) => new RegExp(`^${label}`)));
    for (const item of await people.getByRole("listitem").all()) {
        const fact = facts(item);
        if ((await fact.count()) === 0) await expect(item).toContainText("brak danych");
        else await expect(fact.getByRole("link")).toHaveCount(1);
    }
});

test("AC-company-knowledge-8: after the value that holds changes, the company page shows the new one", async ({ page }) => {
    const ticker = await company(page);
    await share(page, ticker, 34.5);
    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);
    const fact = facts(row(part(page, "Silniki przychodu"), SHARE)).first();
    await expect(fact).toContainText("34,5%");

    await share(page, ticker, 36);
    await page.reload();

    await expect(fact).toContainText("36%");
    await expect((await historyOf(page)).first()).toContainText(`${SHARE}, Chmura dowodów: 36%`);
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

    await page.goto(`/spolki/${ticker}?zakladka=wiedza`);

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

test("AC-company-knowledge-27 AC-company-knowledge-29: every assumption of a revenue, a cost and an outside-factor thesis looks at a fact and leads to it, and an engine and a cost line each depend on several outside factors at once", async ({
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
                ["Zarabia więcej", { indicator: "operating-margin" }, "Wynik"],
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

        await page.goto(`/spolki/${ticker}`);
        const leads: [string, string][] = [];
        for (const [claim, , fact] of looks) {
            const looksAt = page.getByRole("listitem", { name: claim, exact: true }).locator(`a[href*="#fact-"]`);
            leads.push([(await looksAt.getAttribute("href"))?.split("#")[1] ?? "", fact]);
        }
        await page.goto(`/spolki/${ticker}?zakladka=wiedza`);
        for (const [anchor, fact] of leads) await expect(page.locator(`[id="${anchor}"]`)).toHaveAttribute("aria-label", fact);
    }
    for (const name of ["Silniki przychodu", "Koszty"]) {
        const miedź = part(page, name).getByRole("region", { name: "Miedź" });
        await expect(facts(row(miedź, "Zależy od"))).toHaveCount(2);
        await expect(row(miedź, "Zależy od").getByText(text.knowledge.statuses.superseded)).toHaveCount(0);
    }
});
