import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { EVIDENCE, OWNER, act, done, fresh } from "../../e2e/actions";
import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import { addCompany } from "../../e2e/research";

type Schemas = components["schemas"];
type Target = Schemas["PromiseTargetInput"];

function source(kind: Schemas["SourceKind"] = "filing", publishedOn = "2026-02-24"): Schemas["SourceInput"] {
    return { url: `https://example.com/${fresh(12)}`, kind, title: "Komunikat wynikowy", publishedOn, evidence: EVIDENCE };
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await addCompany(page, ticker);
    return ticker;
}

const REVENUE_2026: Target = { indicator: "revenue", period: "2026", low: 2_600_000_000, high: 2_700_000_000 };

function promise(ticker: string, target: Target, rest: Partial<Schemas["RecordPromiseInput"]> = {}) {
    return {
        company: ticker,
        author: { kind: "company", name: "Zarząd spółki" },
        words: "Przychód 2,6–2,7 mld $ w 2026",
        deadline: "2026-12-31",
        target,
        source: source(),
        ...rest,
    };
}

function revenue(page: Page, ticker: string, number: number, kind: Schemas["SourceKind"] = "filing", period = "2026") {
    return done(page, "record-observation", {
        company: ticker,
        indicator: "revenue",
        period,
        value: { number },
        source: source(kind, "2027-02-20"),
    });
}

function promisesOf(page: Page): Locator {
    return page.getByRole("region", { name: "Knowledge", exact: true }).getByRole("region", { name: "Promises", exact: true });
}

function shown(page: Page, words: string): Locator {
    return promisesOf(page).getByRole("listitem", { name: words, exact: true });
}

const OPEN = ["pending", "past due"];
const SETTLED_LINE = /^Settled: \d+$/u;

function fold(page: Page): Locator {
    return promisesOf(page)
        .locator("details")
        .filter({ has: page.getByText(SETTLED_LINE) });
}

async function unfold(page: Page, count: number): Promise<void> {
    const summary = fold(page).getByText(SETTLED_LINE);
    await expect(summary).toHaveText(`Settled: ${String(count)}`);
    await expect(fold(page).getByRole("listitem").first()).toBeHidden();
    await summary.click();
}

async function expectState(page: Page, words: string, state: string): Promise<void> {
    await expect(fold(page).getByRole("listitem", { name: words, exact: true })).toHaveCount(OPEN.includes(state) ? 0 : 1);
    await expect(shown(page, words).getByText(state, { exact: true })).toBeVisible();
}

async function expectAboveFold(page: Page, words: string): Promise<void> {
    const item = await shown(page, words).boundingBox();
    const summary = await fold(page).getByText(SETTLED_LINE).boundingBox();
    expect(item?.y ?? Infinity).toBeLessThan(summary?.y ?? -Infinity);
}

async function knowledgeOf(page: Page, ticker: string): Promise<void> {
    await page.goto(`/companies/${ticker}?tab=knowledge`);
}

test("AC-company-promises-1: a promise names its author, its deadline and what it points at, and the same promise from several documents is one", async ({
    page,
}) => {
    const ticker = await company(page);
    const rollout = "Kasy samoobsługowe w całej sieci";
    await done(page, "record-promise", promise(ticker, REVENUE_2026));
    await done(page, "record-promise", promise(ticker, REVENUE_2026, { source: source("announcement", "2026-02-25") }));
    await done(
        page,
        "record-promise",
        promise(
            ticker,
            { indicator: "initiative-stage", subject: { name: "Kasy samoobsługowe" }, stage: "deployed" },
            { words: rollout, author: { kind: "regulator", name: "Urząd miasta" }, deadline: null },
        ),
    );
    const pointless = await act(
        page,
        "record-promise",
        promise(ticker, { indicator: "revenue-engine-payer", subject: { name: "Sklepy" } }),
    );
    const unsaid = await act(page, "record-promise", promise(ticker, REVENUE_2026, { words: " " }));

    await knowledgeOf(page, ticker);

    expect(((await pointless.json()) as { code: string }).code).toBe("promise-target-invalid");
    expect(((await unsaid.json()) as { code: string }).code).toBe("promise-incomplete");
    await expect(promisesOf(page).getByRole("listitem")).toHaveCount(2);
    const guidance = shown(page, "Przychód 2,6–2,7 mld $ w 2026");
    await expect(guidance).toContainText("Zarząd spółki (company) · said 2026-02-24 · by 2026-12-31");
    await expect(guidance).toContainText("Revenue · 2026: $2.6B–$2.7B");
    await expect(guidance.getByRole("link")).toHaveCount(2);
    await expect(shown(page, rollout)).toContainText("Urząd miasta (regulator) · said 2026-02-24 · no deadline");
    await expect(shown(page, rollout)).toContainText("Kasy samoobsługowe · Stage: deployed");
});

test("AC-company-promises-8: a factor is recorded once, and its facts and promises show on every company that depends on it and are found by a search", async ({
    page,
}) => {
    const miner = await company(page);
    const smelter = await company(page);
    const copper = `Cena miedzi ${fresh()} (USD za funt)`;
    const forecast = "Miedź średnio 4,50 $ za funt w 2027";
    const level = (ticker: string, number: number) =>
        done(page, "record-observation", {
            company: ticker,
            indicator: "factor-level",
            subject: { name: copper },
            period: "2027",
            value: { number },
            source: source("filing", "2028-01-15"),
        });
    await done(page, "record-observation", {
        company: miner,
        indicator: "revenue-engine-depends-on",
        subject: { name: "Miedź" },
        value: { text: copper },
        source: source(),
    });
    await done(page, "record-observation", {
        company: smelter,
        indicator: "cost-line-depends-on",
        subject: { name: "Koncentrat" },
        value: { text: copper.toUpperCase() },
        source: source(),
    });
    const unknown = await act(page, "record-observation", {
        company: miner,
        indicator: "factor-level",
        subject: { name: `Cena niklu ${fresh()}` },
        period: "2027",
        value: { number: 8 },
        source: source(),
    });
    await done(
        page,
        "record-promise",
        promise(
            miner,
            { indicator: "factor-level", subject: { name: copper }, period: "2027", low: 4.5, high: 4.5 },
            {
                words: forecast,
                author: { kind: "bank", name: "Bank inwestycyjny" },
                deadline: "2027-12-31",
            },
        ),
    );
    const recorded = await level(miner, 4.2);
    const bystander = await company(page);
    const foreign = await act(page, "record-observation", {
        company: bystander,
        indicator: "factor-level",
        subject: { name: copper },
        period: "2027",
        value: { number: 9 },
        source: source(),
    });
    await done(page, "propose-thesis-change", {
        company: smelter,
        sentence: "Huta zarabia na taniej miedzi.",
        assumptions: [
            {
                change: "add",
                draft: {
                    kind: "must-happen",
                    claim: "Miedź tanieje",
                    watch: { event: "results" },
                    threshold: "cena powyżej 5 $",
                    horizon: "do końca 2027",
                },
                facts: [recorded.subject?.id ?? 0],
            },
        ],
    });

    await knowledgeOf(page, smelter);

    expect(((await unknown.json()) as { code: string }).code).toBe("factor-unknown");
    expect(((await foreign.json()) as { code: string }).code).toBe("factor-unknown");
    const factor = page.getByRole("region", { name: "External factors", exact: true }).getByRole("region", { name: copper });
    await expect(factor).toContainText("4.2");
    await unfold(page, 1);
    await expectState(page, forecast, "below");

    await level(smelter, 4.6);
    await knowledgeOf(page, miner);

    await expect(page.getByRole("region", { name: "External factors", exact: true }).getByRole("region")).toHaveCount(1);
    await expect(page.getByRole("region", { name: copper })).toContainText("4.6");
    await unfold(page, 1);
    await expectState(page, forecast, "above");

    const searched = await asClaude(MCP_DOOR, (claude) => claude.callTool({ name: "search-knowledge", arguments: { text: copper } }));
    const found = JSON.parse(textOf(searched)) as Schemas["KnowledgeFound"];
    expect(
        found.facts
            .filter((fact) => fact.slot.indicator === "factor-level")
            .map((fact) => fact.company.ticker)
            .sort(),
    ).toEqual([miner, smelter].sort());
});

test("AC-company-promises-4: a promise settles itself from the fact it points at, and a stage reached stays delivered after the initiative is abandoned; open promises stay on top and settled ones fold under one line", async ({
    page,
}) => {
    const ticker = await company(page);
    const guidance = "Przychód 2,6–2,7 mld $ w 2026";
    const rollout = "Kasy samoobsługowe w całej sieci do końca 2027";
    const pilot = "Pilotaż dostaw dronami w 2027";
    const robots = "Roboty w każdym magazynie";
    const shop = "Sklep internetowy w całym kraju";
    const warehouse = "Nowy magazyn w Teksasie";
    await done(page, "record-promise", promise(ticker, REVENUE_2026, { words: guidance }));
    for (const [words, name] of [
        [rollout, "Kasy samoobsługowe"],
        [pilot, "Dostawy dronami"],
        [robots, "Roboty magazynowe"],
        [shop, "Sklep internetowy"],
        [warehouse, "Magazyn w Teksasie"],
    ] as const) {
        await done(
            page,
            "record-promise",
            promise(ticker, { indicator: "initiative-stage", subject: { name }, stage: "deployed" }, { words, deadline: "2099-12-31" }),
        );
    }
    const stage = (name: string, value: Schemas["InitiativeStage"], period: string) =>
        done(page, "record-observation", {
            company: ticker,
            indicator: "initiative-stage",
            subject: { name },
            period,
            value: { stage: value },
            source: source("filing", "2027-02-20"),
        });

    await revenue(page, ticker, 2_900_000_000, "press");
    await revenue(page, ticker, 2_650_000_000, "filing", "2025");
    await stage("Roboty magazynowe", "pilot", "2027");
    await knowledgeOf(page, ticker);
    await expectState(page, guidance, "pending");
    await expectState(page, robots, "pending");

    await revenue(page, ticker, 2_650_000_000);
    await stage("Kasy samoobsługowe", "pilot", "2026");
    await stage("Kasy samoobsługowe", "deployed", "2027");
    await stage("Dostawy dronami", "pilot", "2026");
    await stage("Dostawy dronami", "abandoned", "2027");
    await stage("Roboty magazynowe", "deployed", "2028");
    await stage("Roboty magazynowe", "abandoned", "2029");
    await stage("Sklep internetowy", "deployed", "2028");
    await stage("Sklep internetowy", "abandoned", "2028");
    await page.reload();

    await unfold(page, 5);
    await expectState(page, warehouse, "pending");
    await expectAboveFold(page, warehouse);
    await expectState(page, guidance, "delivered");
    await expectState(page, rollout, "delivered");
    await expectState(page, pilot, "not delivered");
    await expectState(page, robots, "delivered");
    await expectState(page, shop, "delivered");

    await revenue(page, ticker, 2_750_000_000);
    await page.reload();
    await unfold(page, 5);
    await expectState(page, guidance, "above");

    await revenue(page, ticker, 2_500_000_000);
    await page.reload();
    await unfold(page, 5);
    await expectState(page, guidance, "below");
});

test("AC-company-promises-5: a promise past its deadline without the fact it points at says so", async ({ page }) => {
    const ticker = await company(page);
    await done(page, "record-promise", promise(ticker, REVENUE_2026, { words: "Minęło", deadline: "2020-12-31" }));
    await done(page, "record-promise", promise(ticker, REVENUE_2026, { words: "Przed nami", deadline: "2099-12-31" }));
    await done(page, "record-promise", promise(ticker, REVENUE_2026, { words: "Kiedyś", deadline: null }));

    await knowledgeOf(page, ticker);

    await expectState(page, "Minęło", "past due");
    await expectState(page, "Przed nami", "pending");
    await expectState(page, "Kiedyś", "pending");
});

test("AC-company-promises-9: an assumption shows the promises of the slot or the initiative it looks at, with their source, and a later one appears by itself", async ({
    page,
}) => {
    const ticker = await company(page);
    const kasy = "Kasy samoobsługowe";
    await done(page, "record-promise", promise(ticker, REVENUE_2026));
    await done(page, "record-promise", promise(ticker, { ...REVENUE_2026, period: "2027" }, { words: "Przychód za 2027" }));
    await done(
        page,
        "record-promise",
        promise(ticker, { indicator: "initiative-stage", subject: { name: kasy }, stage: "deployed" }, { words: "Kasy w całej sieci" }),
    );
    const assumption = (claim: string, watch: Schemas["AssumptionWatch"]) => ({
        change: "add",
        draft: { kind: "must-happen", claim, watch, threshold: "poniżej 2,6 mld $", horizon: "do końca 2026" },
    });
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Spółka dowozi zapowiedzi.",
            assumptions: [
                assumption("Przychód rośnie zgodnie z prognozą", { indicator: "revenue", period: "2026" }),
                assumption("Kasy wchodzą do całej sieci", { indicator: "initiative-stage", subject: { name: kasy } }),
            ],
        },
        OWNER,
    );
    await done(
        page,
        "record-promise",
        promise(ticker, REVENUE_2026, { words: "Konsensus banku na 2026", author: { kind: "bank", name: "Bank" } }),
    );

    await page.goto(`/companies/${ticker}`);

    const behind = (claim: string) =>
        page.getByRole("listitem", { name: claim, exact: true }).getByRole("region", { name: "Promises it rests on", exact: true });
    const revenueBehind = behind("Przychód rośnie zgodnie z prognozą");
    await expect(revenueBehind.getByRole("listitem")).toHaveCount(2);
    const guidance = revenueBehind.getByRole("listitem", { name: "Przychód 2,6–2,7 mld $ w 2026", exact: true });
    await expect(guidance).toContainText("Zarząd spółki (company) · said 2026-02-24 · by 2026-12-31");
    await expect(guidance).toContainText("pending");
    await expect(guidance.getByRole("link")).toHaveCount(1);
    await expect(revenueBehind.getByRole("listitem", { name: "Konsensus banku na 2026", exact: true })).toContainText("Bank (bank)");
    await expect(behind("Kasy wchodzą do całej sieci").getByRole("listitem")).toHaveText([/^Kasy w całej sieci/u]);
});
