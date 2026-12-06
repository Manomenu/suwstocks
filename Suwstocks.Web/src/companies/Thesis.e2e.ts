import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];
type Draft = Schemas["AssumptionDraft"];

const AGENT = { Actor: "agent" };
const OWNER = {};
const KNOWN = "Poznajesz tę spółkę. Śledzenie zacznie się, gdy przyjmiesz jej pierwszą tezę.";
const FOLLOWED = "Śledzisz tę spółkę.";

function fresh(length = 5): string {
    return Array.from({ length }, () => String.fromCharCode(65 + Math.floor(Math.random() * 26))).join("");
}

async function act(page: Page, action: Schemas["ActionName"], data: object, headers: Record<string, string>) {
    return page.request.post(`/api/actions/${action}`, { data, headers });
}

async function done(page: Page, action: Schemas["ActionName"], data: object, headers: Record<string, string>) {
    const response = await act(page, action, data, headers);
    expect(response.ok(), await response.text()).toBe(true);
    return (await response.json()) as Schemas["JournalEntry"];
}

async function refused(page: Page, action: Schemas["ActionName"], data: object, headers: Record<string, string>) {
    const response = await act(page, action, data, headers);
    expect(response.status()).toBe(422);
    return ((await response.json()) as { code: Schemas["ActionRefusal"] }).code;
}

async function company(page: Page): Promise<string> {
    const ticker = fresh();
    await done(page, "add-company", { ticker, name: `Spółka ${ticker}` }, OWNER);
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
            source: { url: `https://example.com/${fresh(12)}`, kind: "filing", title: "Raport 10-Q", publishedOn: "2025-10-28" },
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
    return page.getByRole("region", { name: "Teza", exact: true });
}

function assumption(page: Page, claim: string): Locator {
    return region(page).getByRole("list", { name: "Założenia", exact: true }).getByRole("listitem", { name: claim, exact: true });
}

function proposals(page: Page): Locator {
    return region(page).getByRole("article", { name: "Propozycja", exact: true });
}

async function open(page: Page, ticker: string) {
    await page.goto(`/spolki/${ticker}`);
    await expect(page.getByRole("heading", { level: 1, name: `Spółka ${ticker}` })).toBeVisible();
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

test("AC-living-thesis-16: the line on what the market does not see is optional, and the thesis is complete without it", async ({
    page,
}) => {
    const ticker = await company(page);
    await owns(page, ticker, [added("Chmura rośnie szybciej niż sprzęt")], "Axon sprzedaje chmurę.");
    await open(page, ticker);

    await expect(page.getByText(FOLLOWED, { exact: true })).toBeVisible();
    await expect(region(page).getByText(text.thesis.marketBlind)).toHaveCount(0);

    await owns(page, ticker, [], null, "chmura dowodów wiąże klienta na lata.");

    await expect(region(page)).toContainText(`${text.thesis.marketBlind} chmura dowodów wiąże klienta na lata.`);
});

test("AC-living-thesis-2: every assumption is one of the four kinds, and one without a kind is refused", async ({ page }) => {
    const ticker = await company(page);
    const kinds = Object.entries(text.thesis.kinds) as [Schemas["AssumptionKind"], string][];

    expect(
        await refused(
            page,
            "change-thesis",
            { company: ticker, sentence: "Axon.", assumptions: [{ change: "add", draft: { ...draft("Bez rodzaju"), kind: null } }] },
            OWNER,
        ),
    ).toBe("assumption-incomplete");
    await owns(
        page,
        ticker,
        kinds.map(([kind, label]) => added(`Założenie: ${label}`, { kind })),
        "Axon.",
    );
    await open(page, ticker);

    for (const [, label] of kinds) await expect(assumption(page, `Założenie: ${label}`)).toContainText(label);
    expect(kinds).toHaveLength(4);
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
    await expect(shown).toContainText(`${text.thesis.looksAt}zdarzenia: Wyniki`);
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
        .getByRole("link", { name: "Tempo wzrostu · chmura dowodów", exact: true })
        .click();

    await expect(page.locator(":target")).toHaveAttribute("aria-label", "Chmura dowodów");
    await expect(page.getByRole("region", { name: "Wiedza", exact: true }).locator(":target")).toBeInViewport();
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

    await expect(region(page)).toContainText("Nie widzę tezy: Przychody zależą od jednego kontraktu, którego warunków nie znamy.");
});

test("AC-living-thesis-6: the thesis holds from your acceptance, you can change its sentence and every assumption, and the company is followed only after accepting", async ({
    page,
}) => {
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await done(
        page,
        "propose-thesis-change",
        {
            company: ticker,
            sentence: "Axon sprzedaje chmurę.",
            assumptions: [{ ...added("Chmura rośnie szybciej niż sprzęt"), facts: [basis] }],
        },
        AGENT,
    );
    await open(page, ticker);

    await expect(page.getByText(KNOWN, { exact: true })).toBeVisible();
    await expect(region(page).getByText(text.thesis.empty, { exact: true })).toBeVisible();
    await expect(proposals(page)).toContainText("tekst tezy „Axon sprzedaje chmurę.”; nowe założenie „Chmura rośnie szybciej niż sprzęt”");
    await proposals(page).getByRole("button", { name: "Przyjmij", exact: true }).click();

    await expect(region(page).getByText("Axon sprzedaje chmurę.", { exact: true })).toBeVisible();
    await expect(page.getByText(FOLLOWED, { exact: true })).toBeVisible();
    await expect(proposals(page)).toHaveCount(0);

    const [only] = (await thesisOf(page, ticker)).assumptions;
    await owns(
        page,
        ticker,
        [{ change: "reword", assumption: only?.id ?? 0, draft: draft("Chmura rośnie dwa razy szybciej") }],
        "Axon wiąże policję chmurą.",
    );

    await expect(region(page).getByText("Axon wiąże policję chmurą.", { exact: true })).toBeVisible();
    await expect(assumption(page, "Chmura rośnie dwa razy szybciej")).toBeVisible();
});

test("AC-living-thesis-14: the product proposes a first version and you reject it and start from your own sentence", async ({ page }) => {
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await done(
        page,
        "propose-thesis-change",
        { company: ticker, sentence: "Propozycja produktu.", assumptions: [{ ...added("Chmura rośnie"), facts: [basis] }] },
        AGENT,
    );
    await open(page, ticker);

    await expect(proposals(page)).toContainText(`${text.thesis.followsFrom}: Tempo wzrostu · III kw. 2025, Chmura dowodów: 31%`);
    await proposals(page).getByRole("button", { name: "Odrzuć", exact: true }).click();
    await expect(proposals(page)).toHaveCount(0);
    await owns(page, ticker, [added("Moje założenie")], "Moje własne zdanie.");

    await expect(region(page).getByText("Moje własne zdanie.", { exact: true })).toBeVisible();
    const history = page.getByRole("list", { name: "Historia", exact: true }).getByRole("listitem");
    await expect(history.nth(0)).toContainText("Zmieniono tezę");
    await expect(history.nth(1)).toContainText("Odrzucono propozycję");
    await expect(history.nth(2)).toContainText("Zaproponowano zmianę tezy");
    await expect(history.nth(2)).toContainText("Badacz");
});

test("AC-living-thesis-7: every assumption has one of the four states, set by the product", async ({ page }) => {
    const ticker = await company(page);
    const states = Object.entries(text.thesis.states) as [Schemas["AssumptionState"], string][];
    await owns(
        page,
        ticker,
        states.map(([state]) => added(`Stan ${state}`)),
        "Axon.",
    );
    const ids = (await thesisOf(page, ticker)).assumptions.map((one) => one.id);
    for (const [index, [state]] of states.entries())
        if (state !== "holds")
            await done(page, "change-assumption-state", { assumption: ids[index], state, reason: "Wyniki kwartału" }, AGENT);
    await open(page, ticker);

    for (const [state, label] of states) await expect(assumption(page, `Stan ${state}`)).toContainText(label);
    expect(states).toHaveLength(4);
});

test("AC-living-thesis-8: only you change the content of the thesis; the product changes only states and shows content as a proposal", async ({
    page,
}) => {
    const ticker = await company(page);
    const basis = await fact(page, ticker);
    await owns(page, ticker, [added("Chmura rośnie")], "Axon sprzedaje chmurę.");
    const [only] = (await thesisOf(page, ticker)).assumptions;

    expect(await refused(page, "change-thesis", { company: ticker, sentence: "Zdanie agenta." }, AGENT)).toBe("actor-not-allowed");
    await done(page, "change-assumption-state", { assumption: only?.id, state: "under-pressure", reason: "Wolniejszy kwartał" }, AGENT);
    await done(
        page,
        "propose-thesis-change",
        { company: ticker, assumptions: [{ ...added("Drony to osobna linia"), facts: [basis] }] },
        AGENT,
    );
    await open(page, ticker);

    await expect(region(page).getByText("Axon sprzedaje chmurę.", { exact: true })).toBeVisible();
    await expect(region(page).getByText("Zdanie agenta.")).toHaveCount(0);
    await expect(assumption(page, "Chmura rośnie")).toContainText("pod presją");
    await expect(assumption(page, "Drony to osobna linia")).toHaveCount(0);
    await expect(proposals(page)).toContainText("nowe założenie „Drony to osobna linia”");
});

test("AC-living-thesis-10: a company with a broken assumption is marked thesis to rethink until you change the thesis or stop following it", async ({
    page,
}) => {
    const ticker = await company(page);
    await owns(page, ticker, [added("Chmura rośnie")], "Axon sprzedaje chmurę.");
    const [only] = (await thesisOf(page, ticker)).assumptions;
    const mark = page.getByText(text.thesis.rethink, { exact: true });
    await open(page, ticker);
    await expect(mark).toHaveCount(0);

    await done(page, "change-assumption-state", { assumption: only?.id, state: "broken", reason: "Dwa kwartały wolniej" }, AGENT);
    await expect(mark).toBeVisible();
    await page.getByRole("button", { name: "Przestań śledzić", exact: true }).click();
    await expect(mark).toHaveCount(0);
    await page.getByRole("button", { name: "Zacznij śledzić", exact: true }).click();
    await expect(mark).toBeVisible();
    await owns(page, ticker, [], "Axon sprzedaje chmurę, przemyślane.");

    await expect(region(page).getByText("Axon sprzedaje chmurę, przemyślane.", { exact: true })).toBeVisible();
    await expect(mark).toHaveCount(0);
});

test("AC-living-thesis-11: every change of the thesis and of a state shows what changed, when, who did it and which event caused it", async ({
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
            source: { url: `https://example.com/${fresh(12)}`, kind: "court", title: "Postanowienie", publishedOn: "2025-12-05" },
        },
        AGENT,
    );
    await done(
        page,
        "change-assumption-state",
        { assumption: only?.id, state: "under-pressure", event: lawsuit.subject?.id, reason: "Pozew dotyczy pakietu" },
        AGENT,
    );
    await open(page, ticker);

    await region(page).getByText(text.thesis.history, { exact: true }).click();
    const history = region(page).getByRole("list", { name: text.thesis.history, exact: true }).getByRole("listitem");
    await expect(history).toHaveCount(2);
    await expect(history.nth(0)).toContainText("Badacz");
    await expect(history.nth(0)).toContainText(
        "Zmieniono stan założenia: „Pakiet kamera i chmura nie zostanie zakazany”: pod presją · zdarzenie: Sąd dopuścił pozew zbiorowy",
    );
    await expect(history.nth(0)).toContainText(/\d\d:\d\d/u);
    await expect(history.nth(1)).toContainText("Ty");
    await expect(history.nth(1)).toContainText(
        "Zmieniono tezę: tekst tezy „Axon sprzedaje chmurę.”; nowe założenie „Pakiet kamera i chmura nie zostanie zakazany”",
    );
});

test("AC-living-thesis-13: rewording an assumption keeps its history and replacing it with another starts a new one", async ({ page }) => {
    const ticker = await company(page);
    await owns(page, ticker, [added("Chmura rośnie"), added("Drony to opcja")], "Axon.");
    const [cloud, drones] = (await thesisOf(page, ticker)).assumptions;
    await done(page, "change-assumption-state", { assumption: cloud?.id, state: "strengthened", reason: "Mocny kwartał" }, AGENT);
    await owns(page, ticker, [
        { change: "reword", assumption: cloud?.id ?? 0, draft: draft("Chmura rośnie szybciej niż sprzęt") },
        { change: "replace", assumption: drones?.id ?? 0, draft: draft("Drony to osobna linia przychodów") },
    ]);
    await open(page, ticker);

    const reworded = assumption(page, "Chmura rośnie szybciej niż sprzęt");
    await expect(reworded).toContainText("wzmocnione");
    await reworded.getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const kept = reworded.getByRole("list", { name: text.thesis.assumptionHistory, exact: true }).getByRole("listitem");
    await expect(kept).toHaveCount(3);
    await expect(kept.nth(0)).toContainText("nowe brzmienie założenia: „Chmura rośnie szybciej niż sprzęt”");
    await expect(kept.nth(1)).toContainText("„Chmura rośnie szybciej niż sprzęt”: wzmocnione");
    await expect(kept.nth(2)).toContainText("nowe założenie „Chmura rośnie”");

    const replaced = assumption(page, "Drony to osobna linia przychodów");
    await replaced.getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const fresh = replaced.getByRole("list", { name: text.thesis.assumptionHistory, exact: true }).getByRole("listitem");
    await expect(fresh).toHaveCount(1);
    await expect(fresh.first()).toContainText("założenie zastąpione przez „Drony to osobna linia przychodów”");
    await expect(assumption(page, "Drony to opcja")).toHaveCount(0);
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

    await proposals(page).getByRole("button", { name: "Przyjmij", exact: true }).click();

    await expect(proposals(page)).toHaveCount(0);
    answer();
    await expect(region(page).getByRole("alert")).toHaveText(text.refusals["assumption-unknown"]);
    await expect(proposals(page)).toHaveCount(1);
});
