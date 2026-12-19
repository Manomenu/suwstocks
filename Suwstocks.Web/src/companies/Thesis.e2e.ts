import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { journalWithoutResearch } from "../../e2e/history";
import { AGENT, EVIDENCE, OWNER, act, done, fresh, rejectWithReason } from "../../e2e/actions";
import { nextRefresh } from "../../e2e/live";

type Schemas = components["schemas"];
type Draft = Schemas["AssumptionDraft"];

async function refused(page: Page, action: Schemas["ActionName"], data: object, headers: Record<string, string>) {
    const response = await act(page, action, data, headers);
    expect(response.status()).toBe(422);
    return ((await response.json()) as { code: Schemas["ActionRefusal"] }).code;
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await done(page, "add-company", { ticker }, OWNER);
    return ticker;
}

async function fact(page: Page, ticker: string, engine = "Chmura dowodów"): Promise<number | string> {
    const entry = await done(
        page,
        "record-observation",
        {
            company: ticker,
            indicator: "revenue-engine-growth",
            subject: { name: engine },
            period: "2025-Q3",
            value: { number: 31 },
            source: {
                url: `https://example.com/${fresh(12)}`,
                kind: "filing",
                title: "Raport 10-Q",
                publishedOn: "2025-10-28",
                evidence: EVIDENCE,
            },
        },
        AGENT,
    );
    return entry.subject?.id ?? 0;
}

function draft(claim: string, more: Partial<Draft> = {}): Draft {
    return {
        kind: "must-happen",
        claim,
        watch: { event: "results" },
        threshold: "dwa kwartały z rzędu wolniej",
        horizon: "do końca 2027",
        ...more,
    };
}

function added(claim: string, more: Partial<Draft> = {}): Schemas["AssumptionChange"] {
    return { change: "add", draft: draft(claim, more) };
}

function owns(
    page: Page,
    ticker: string,
    assumptions: Schemas["AssumptionChange"][],
    sentence: string | null = null,
    marketBlind?: string,
) {
    return done(
        page,
        "change-thesis",
        { company: ticker, sentence, assumptions, ...(marketBlind === undefined ? {} : { marketBlind }) },
        OWNER,
    );
}

async function thesisOf(page: Page, ticker: string): Promise<Schemas["CompanyThesis"]> {
    return (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
}

function region(page: Page): Locator {
    return page.getByRole("region", { name: "Thesis", exact: true });
}

function assumption(page: Page, claim: string): Locator {
    return region(page).getByRole("list", { name: "Assumptions", exact: true }).getByRole("listitem", { name: claim, exact: true });
}

function proposals(page: Page): Locator {
    return region(page).getByRole("article", { name: "Proposal", exact: true });
}

async function open(page: Page, ticker: string) {
    await page.goto(`/companies/${ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: ticker, exact: true })).toBeVisible();
}

test("AC-living-thesis-1: a thesis is a short text of at most 500 characters and at least one assumption, with no upper limit on assumptions", async ({
    page,
}) => {
    const ticker = await company(page);
    const text = "Axon sprzedaje chmurę. Policja kupuje kamery w pakiecie z abonamentem. Abonament rośnie szybciej niż sprzęt.";
    const claims = ["Pierwsze", "Drugie", "Trzecie", "Czwarte", "Piąte", "Szóste"].map((word) => `${word} założenie`);

    expect(await refused(page, "change-thesis", { company: ticker, sentence: "Axon sprzedaje chmurę.", assumptions: [] }, OWNER)).toBe(
        "thesis-incomplete",
    );
    expect(await refused(page, "change-thesis", { company: ticker, assumptions: [added("Bez zdania")] }, OWNER)).toBe("thesis-incomplete");
    expect(
        await refused(page, "change-thesis", { company: ticker, sentence: "a".repeat(501), assumptions: [added("Za długa teza")] }, OWNER),
    ).toBe("thesis-too-long");
    await owns(
        page,
        ticker,
        claims.map((claim) => added(claim)),
        text,
    );
    await open(page, ticker);

    await expect(region(page).getByText(text, { exact: true })).toBeVisible();
    for (const claim of claims) await expect(assumption(page, claim)).toBeVisible();
});

test("AC-living-thesis-3: every assumption shows its claim, what it looks at, its breaking threshold and its horizon, and a blank one is refused", async ({
    page,
}) => {
    const ticker = await company(page);

    for (const blank of [{ claim: " " }, { threshold: "" }, { horizon: " " }, { watch: null }])
        expect(
            await refused(page, "change-thesis", { company: ticker, sentence: "Axon.", assumptions: [added("Puste", blank)] }, OWNER),
        ).toBe("assumption-incomplete");
    await owns(
        page,
        ticker,
        [added("Policja nie ma równej alternatywy", { kind: "must-stay-true", threshold: "duże miasto przechodzi do konkurenta" })],
        "Axon.",
    );
    await open(page, ticker);

    const shown = assumption(page, "Policja nie ma równej alternatywy");
    await expect(shown).toContainText(`${text.thesis.looksAt}events: Results`);
    await expect(shown).toContainText(`${text.thesis.breaksWhen}duże miasto przechodzi do konkurenta`);
    await expect(shown).toContainText(`${text.thesis.horizon}do końca 2027`);
});

test("AC-living-thesis-4: an assumption looks at a fact of the knowledge and leads to it, and one that looks at nothing knowable is refused", async ({
    page,
}) => {
    const ticker = await company(page);
    await fact(page, ticker);
    const nowhere: Schemas["AssumptionWatch"][] = [
        { indicator: "revenue-engine-growth" },
        {},
        { indicator: "net-debt", event: "legal" },
        { event: "legal", period: "2025" },
    ];

    for (const watch of nowhere)
        expect(
            await refused(page, "change-thesis", { company: ticker, sentence: "Axon.", assumptions: [added("Donikąd", { watch })] }, OWNER),
        ).toBe("watch-invalid");
    await owns(
        page,
        ticker,
        [
            added("Chmura rośnie szybciej niż sprzęt", {
                watch: { indicator: "revenue-engine-growth", subject: { name: "chmura dowodów" } },
            }),
        ],
        "Axon sprzedaje chmurę.",
    );
    await open(page, ticker);
    await assumption(page, "Chmura rośnie szybciej niż sprzęt")
        .getByRole("link", { name: "Growth rate · chmura dowodów", exact: true })
        .click();

    await expect(page.locator(":target")).toHaveAttribute("aria-label", "Chmura dowodów");
    await expect(page.getByRole("region", { name: "Knowledge", exact: true }).locator(":target")).toBeInViewport();
});

test("AC-living-thesis-5: when no falsifiable assumption can be built, the page says it sees no thesis and why", async ({ page }) => {
    const ticker = await company(page);

    expect(await refused(page, "report-no-thesis", { company: ticker, reason: " " }, AGENT)).toBe("reason-missing");
    await done(
        page,
        "report-no-thesis",
        { company: ticker, reason: "Przychody zależą od jednego kontraktu, którego warunków nie znamy." },
        AGENT,
    );
    await open(page, ticker);

    await expect(region(page)).toContainText("No thesis in sight: Przychody zależą od jednego kontraktu, którego warunków nie znamy.");
});

test("AC-living-thesis-14: the product proposes a first version and you reject it and start from your own sentence", async ({ page }) => {
    await page.clock.install();
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await done(
        page,
        "propose-thesis-change",
        { company: ticker, sentence: "Propozycja produktu.", assumptions: [{ ...added("Chmura rośnie"), facts: [basis] }] },
        AGENT,
    );
    await open(page, ticker);

    await expect(proposals(page)).toContainText(`${text.thesis.followsFrom}: Growth rate · Q3 2025, Chmura dowodów: 31%`);
    const rejected = page.waitForResponse((response) => response.url().endsWith("/api/actions/reject-proposal"));
    await rejectWithReason(proposals(page), "To marketing, nie przychód.");
    expect((await rejected).ok()).toBe(true);
    await expect(proposals(page)).toHaveCount(0);
    await owns(page, ticker, [added("Moje założenie")], "Moje własne zdanie.");
    await nextRefresh(page);

    await expect(region(page).getByText("Moje własne zdanie.", { exact: true })).toBeVisible();
    const journal = await journalWithoutResearch(page, ticker);
    expect(journal.slice(0, 3)).toMatchObject([
        { action: "change-thesis" },
        { action: "reject-proposal" },
        { action: "propose-thesis-change", actor: "agent" },
    ]);
});

test("AC-living-thesis-8: only you change the thesis and the states of its assumptions; the product shows a change as a proposal", async ({
    page,
}) => {
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await owns(page, ticker, [added("Chmura rośnie")], "Axon sprzedaje chmurę.");
    const [only] = (await thesisOf(page, ticker)).assumptions;

    expect(await refused(page, "change-thesis", { company: ticker, sentence: "Zdanie agenta." }, AGENT)).toBe("actor-not-allowed");
    expect(await refused(page, "change-assumption-state", { assumption: only?.id, state: "under-pressure" }, AGENT)).toBe(
        "actor-not-allowed",
    );
    await done(
        page,
        "propose-thesis-change",
        { company: ticker, assumptions: [{ ...added("Drony to osobna linia"), facts: [basis] }] },
        AGENT,
    );
    await open(page, ticker);

    await expect(region(page).getByText("Axon sprzedaje chmurę.", { exact: true })).toBeVisible();
    await expect(region(page).getByText("Zdanie agenta.")).toHaveCount(0);
    await expect(assumption(page, "Chmura rośnie")).toContainText(text.thesis.states.holds);
    await expect(assumption(page, "Drony to osobna linia")).toHaveCount(0);
    await expect(proposals(page)).toContainText("new assumption “Drony to osobna linia”");
});

test("AC-living-thesis-10: a company with a broken assumption is marked thesis to rethink until you change the thesis or stop following it", async ({
    page,
}) => {
    await page.clock.install();
    const ticker = await company(page);
    await owns(page, ticker, [added("Chmura rośnie")], "Axon sprzedaje chmurę.");
    const [only] = (await thesisOf(page, ticker)).assumptions;
    const mark = page.getByText(text.thesis.rethink, { exact: true });
    await open(page, ticker);
    await expect(mark).toHaveCount(0);

    await done(page, "change-assumption-state", { assumption: only?.id, state: "broken", reason: "Dwa kwartały wolniej" }, OWNER);
    await nextRefresh(page);
    await expect(mark).toBeVisible();
    await page.getByRole("button", { name: "Stop following", exact: true }).click();
    await expect(mark).toHaveCount(0);
    await page.getByRole("button", { name: "Start following", exact: true }).click();
    await expect(mark).toBeVisible();
    await owns(page, ticker, [], "Axon sprzedaje chmurę, przemyślane.");
    await nextRefresh(page);

    await expect(region(page).getByText("Axon sprzedaje chmurę, przemyślane.", { exact: true })).toBeVisible();
    await expect(mark).toHaveCount(0);
});

test("AC-living-thesis-11 AC-thesis-threads-53: every change of the thesis and of a state shows what changed, when, who did it and which event caused it", async ({
    page,
}) => {
    const ticker = await company(page);
    await owns(
        page,
        ticker,
        [added("Pakiet kamera i chmura nie zostanie zakazany", { kind: "must-not-happen" })],
        "Axon sprzedaje chmurę.",
    );
    const [only] = (await thesisOf(page, ticker)).assumptions;
    const lawsuit = await done(
        page,
        "record-event",
        {
            company: ticker,
            kind: "legal",
            title: "Sąd dopuścił pozew zbiorowy",
            occurredOn: "2025-12-05",
            source: {
                url: `https://example.com/${fresh(12)}`,
                kind: "court",
                title: "Postanowienie",
                publishedOn: "2025-12-05",
                evidence: EVIDENCE,
            },
        },
        AGENT,
    );
    await done(
        page,
        "change-assumption-state",
        { assumption: only?.id, state: "under-pressure", event: lawsuit.subject?.id, reason: "Pozew dotyczy pakietu" },
        OWNER,
    );
    await open(page, ticker);

    await region(page).getByText(text.thesis.history, { exact: true }).click();
    const history = region(page).getByRole("list", { name: text.thesis.history, exact: true }).getByRole("listitem");
    await expect(history).toHaveCount(2);
    await expect(history.nth(0)).toContainText("You");
    await expect(history.nth(0)).toContainText(
        "Changed the state of an assumption: “Pakiet kamera i chmura nie zostanie zakazany”: under pressure · event: Sąd dopuścił pozew zbiorowy",
    );
    await expect(history.nth(0)).toContainText(/\d\d:\d\d/u);
    await expect(history.nth(1)).toContainText("You");
    await expect(history.nth(1)).toContainText(
        "Changed the thesis: thesis text “Axon sprzedaje chmurę.”; new assumption “Pakiet kamera i chmura nie zostanie zakazany”",
    );
});

test("AC-living-thesis-13: rewording an assumption keeps its history and its threads, which show the new wording, and replacing it with another starts a new one", async ({
    page,
}) => {
    const ticker = await company(page);
    await owns(page, ticker, [added("Chmura rośnie"), added("Drony to opcja")], "Axon.");
    const [cloud, drones] = (await thesisOf(page, ticker)).assumptions;
    await done(page, "change-assumption-state", { assumption: cloud?.id, state: "strengthened", reason: "Mocny kwartał" }, OWNER);
    const contract = await done(
        page,
        "record-event",
        {
            company: ticker,
            kind: "announcement",
            title: "Kontrakt na chmurę",
            occurredOn: "2026-11-02",
            source: {
                url: `https://example.com/${fresh(12)}`,
                kind: "announcement",
                title: "Announcement",
                publishedOn: "2026-11-02",
                evidence: EVIDENCE,
            },
        },
        AGENT,
    );
    await done(
        page,
        "assign-verdict",
        { event: contract.subject?.id, verdict: "supports", assumption: cloud?.id, reason: "Dotyczy chmury." },
        AGENT,
    );
    await done(
        page,
        "open-thread",
        { event: contract.subject?.id, title: "Kontrakt na chmurę", summary: "Zarząd ogłosił kontrakt.", assumption: cloud?.id },
        AGENT,
    );
    await owns(page, ticker, [
        { change: "reword", assumption: cloud?.id ?? 0, draft: draft("Chmura rośnie szybciej niż sprzęt") },
        { change: "replace", assumption: drones?.id ?? 0, draft: draft("Drony to osobna linia przychodów") },
    ]);
    await open(page, ticker);

    const reworded = assumption(page, "Chmura rośnie szybciej niż sprzęt");
    await expect(reworded).toContainText("strengthened");
    await reworded.getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const kept = reworded.getByRole("list", { name: text.thesis.assumptionHistory, exact: true }).getByRole("listitem");
    await expect(kept).toHaveCount(3);
    await expect(kept.nth(0)).toContainText("assumption reworded: “Chmura rośnie szybciej niż sprzęt”");
    await expect(kept.nth(1)).toContainText("“Chmura rośnie szybciej niż sprzęt”: strengthened");
    await expect(kept.nth(2)).toContainText("new assumption “Chmura rośnie”");

    const replaced = assumption(page, "Drony to osobna linia przychodów");
    await replaced.getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const restarted = replaced.getByRole("list", { name: text.thesis.assumptionHistory, exact: true }).getByRole("listitem");
    await expect(restarted).toHaveCount(1);
    await expect(restarted.first()).toContainText("assumption replaced by “Drony to osobna linia przychodów”");
    await expect(assumption(page, "Drony to opcja")).toHaveCount(0);

    await page.goto(`/companies/${ticker}?tab=threads`);
    const thread = page
        .getByRole("region", { name: text.threads.title, exact: true })
        .getByRole("article", { name: "Kontrakt na chmurę", exact: true });
    await expect(thread).toContainText("Chmura rośnie szybciej niż sprzęt");
    await expect(thread.getByRole("list", { name: text.threads.timeline, exact: true }).getByRole("listitem")).toHaveCount(1);
});

test("a proposal accepted on the page disappears before the server answers, and one the server refuses comes back with the reason", async ({
    page,
}) => {
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await owns(page, ticker, [added("Chmura rośnie"), added("Drony to opcja")], "Axon.");
    const [, drones] = (await thesisOf(page, ticker)).assumptions;
    await done(
        page,
        "propose-thesis-change",
        {
            company: ticker,
            assumptions: [
                { change: "remove", assumption: drones?.id },
                { ...added("Policja zostaje"), facts: [basis] },
            ],
        },
        AGENT,
    );
    await owns(page, ticker, [{ change: "remove", assumption: drones?.id ?? 0 }]);
    await open(page, ticker);
    let answer: () => void = () => undefined;
    const answered = new Promise<void>((resolve) => {
        answer = resolve;
    });
    await page.route("**/api/actions/accept-proposal", async (route) => {
        await answered;
        await route.continue();
    });

    await proposals(page).getByRole("button", { name: "Accept", exact: true }).click();

    await expect(proposals(page)).toHaveCount(0);
    answer();
    await expect(region(page).getByRole("alert")).toHaveText(text.refusals["assumption-unknown"]);
    await expect(proposals(page)).toHaveCount(1);
});
