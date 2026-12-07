import { expect, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import { done, fresh, OWNER } from "../../e2e/actions";

type Schemas = components["schemas"];

function valueTextOf(observation: Schemas["Observation"]): string | null {
    return observation.value.kind === "text" ? observation.value.text : null;
}

function source(): Schemas["SourceInput"] {
    return { url: `https://example.com/${fresh(12)}`, kind: "filing", title: "Raport 10-Q", publishedOn: "2025-10-28" };
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await done(page, "add-company", { ticker }, OWNER);
    return ticker;
}

function observe(page: Page, data: Omit<Schemas["RecordObservationInput"], "source">) {
    return done(page, "record-observation", { source: source(), ...data });
}

async function read<T>(name: string, args: Record<string, unknown>): Promise<T> {
    const result = await asClaude(MCP_DOOR, (claude) => claude.callTool({ name, arguments: args }));
    expect(result.isError, textOf(result)).not.toBe(true);
    return JSON.parse(textOf(result)) as T;
}

function sourcesOf(slots: Schemas["Slot"][]): string[] {
    return slots.flatMap((slot) => slot.observations.flatMap((observation) => observation.sources.map((one) => one.url)));
}

test("AC-company-knowledge-20: Claude reads every fact of one company in one read, with its observations, sources and the one that holds", async ({
    page,
}) => {
    const ticker = await company(page);
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Rick Smith" } });
    await observe(page, { company: ticker, indicator: "leader", value: { text: "Brittany Bagley" } });
    await observe(page, { company: ticker, indicator: "revenue-engine-payer", subject: { name: "Kamery" }, value: { text: "policja" } });
    await observe(page, {
        company: ticker,
        indicator: "competitor-strength",
        subject: { name: "Motorola Solutions", ticker: fresh() },
        value: { text: "szersza oferta radiowa" },
    });
    await observe(page, {
        company: ticker,
        indicator: "initiative-stage",
        subject: { name: "Drony" },
        period: "2025",
        value: { stage: "in-progress" },
    });
    await observe(page, { company: ticker, indicator: "net-debt", period: "2025", value: { number: -420_000_000 } });

    const known = await read<Schemas["CompanyKnowledge"]>("company-knowledge", { ticker });

    const leader = known.management.find((slot) => slot.indicator === "leader");
    expect(leader?.observations.map((observation) => [valueTextOf(observation), observation.status])).toEqual([
        ["Rick Smith", "superseded"],
        ["Brittany Bagley", "current"],
    ]);
    const parts: Record<string, Schemas["Slot"][]> = {
        revenueEngines: known.revenueEngines.flatMap((fundamental) => fundamental.slots),
        competitors: known.competitors.flatMap((fundamental) => fundamental.slots),
        initiatives: known.initiatives.flatMap((fundamental) => fundamental.slots),
        capital: known.capital,
        management: known.management,
    };
    expect(Object.fromEntries(Object.entries(parts).map(([part, slots]) => [part, sourcesOf(slots).length]))).toEqual({
        revenueEngines: 1,
        competitors: 1,
        initiatives: 1,
        capital: 1,
        management: 2,
    });
});

test("AC-company-knowledge-21: Claude reads the relation facts that point at a company, with who recorded them, before it is researched and without their own facts", async ({
    page,
}) => {
    const first = await company(page);
    const second = await company(page);
    const rival = fresh();
    await observe(page, {
        company: first,
        indicator: "competitor-strength",
        subject: { name: "Motorola Solutions", ticker: rival },
        value: { text: "szersza oferta radiowa" },
    });
    await observe(page, {
        company: first,
        indicator: "competitor-strength",
        subject: { name: "Wrap Technologies", ticker: fresh() },
        value: { text: "tańsze paralizatory" },
    });
    await observe(page, { company: first, indicator: "leader", value: { text: "Rick Smith" } });
    await observe(page, {
        company: second,
        indicator: "competitor-weakness",
        subject: { name: "Motorola Solutions", ticker: rival },
        value: { text: "słabsza chmura" },
    });

    const relations = await read<Schemas["Relation"][]>("company-relations", { ticker: rival });

    expect(relations.map((one) => one.recordedBy.ticker).sort()).toEqual([first, second].sort());
    const texts = relations.flatMap((one) => one.slots.flatMap((slot) => slot.observations.map((observation) => valueTextOf(observation))));
    expect(texts.sort()).toEqual(["słabsza chmura", "szersza oferta radiowa"].sort());
    expect(sourcesOf(relations.flatMap((one) => one.slots))).toHaveLength(2);
});

test("AC-company-knowledge-22: Claude finds facts and events of every company by a word in another form, the best match first, each with its company and source", async ({
    page,
}) => {
    const stem = fresh(9).toLowerCase();
    const first = await company(page);
    const second = await company(page);
    await observe(page, {
        company: first,
        indicator: "revenue-engine-offering",
        subject: { name: "Licencja" },
        value: { text: `licencja na ${stem}a` },
    });
    await observe(page, {
        company: first,
        indicator: "revenue-engine-offering",
        subject: { name: "Abonament" },
        value: { text: `abonament na ${stem}y dowodów` },
    });
    await done(page, "record-event", {
        company: second,
        kind: "contract",
        title: `Przetarg na ${stem}a`,
        occurredOn: "2025-09-01",
        source: source(),
    });
    await done(page, "record-event", {
        company: second,
        kind: "contract",
        title: `Kontrakt na ${stem}ę dla policji`,
        occurredOn: "2025-10-01",
        source: source(),
    });

    const found = await read<Schemas["KnowledgeFound"]>("search-knowledge", { text: `${stem}a` });

    expect(found.facts.map((fact) => [fact.company.ticker, fact.subject])).toEqual([
        [first, "Licencja"],
        [first, "Abonament"],
    ]);
    expect(sourcesOf(found.facts.map((fact) => fact.slot))).toHaveLength(2);
    expect(found.events.map((one) => [one.company.ticker, one.event.title])).toEqual([
        [second, `Przetarg na ${stem}a`],
        [second, `Kontrakt na ${stem}ę dla policji`],
    ]);
    expect(found.events.map((one) => one.event.sources.length)).toEqual([1, 1]);
});
