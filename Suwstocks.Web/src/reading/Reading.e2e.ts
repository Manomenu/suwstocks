import { expect, type Locator, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import type { components } from "../api/openapi";
import { text } from "../text/text";
import { entriesOf } from "../../e2e/history";
import { AGENT, EVIDENCE, OWNER, act, done, fresh, readEverything, rejectWithReason } from "../../e2e/actions";
import { nextRefresh } from "../../e2e/live";
import { SOLO } from "../../e2e/tags";

type Schemas = components["schemas"];
type Id = number | string;

function draft(claim: string): Schemas["AssumptionDraft"] {
    return { kind: "must-happen", claim, watch: { event: "results" }, threshold: "dwa kwartały wolniej", horizon: "do końca 2027" };
}

interface Covered {
    ticker: string;
    assumptions: Schemas["Assumption"][];
}

async function covered(page: Page): Promise<Covered> {
    const ticker = fresh();
    await done(page, "add-company", { ticker }, OWNER);
    await done(
        page,
        "change-thesis",
        {
            company: ticker,
            sentence: "Spółka zamienia klientów w abonament.",
            assumptions: [
                { change: "add", draft: draft("Abonament rośnie szybciej niż sprzęt") },
                { change: "add", draft: draft("Marża abonamentu się utrzymuje") },
            ],
        },
        OWNER,
    );
    const thesis = (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    return { ticker, assumptions: thesis.assumptions };
}

function first(covered: Covered): Id {
    return covered.assumptions[0]?.id ?? 0;
}

function second(covered: Covered): Id {
    return covered.assumptions[1]?.id ?? 0;
}

async function happened(page: Page, ticker: string, title: string, kind: Schemas["EventKind"] = "announcement"): Promise<Id> {
    const entry = await done(page, "record-event", {
        company: ticker,
        kind,
        title,
        occurredOn: "2026-11-02",
        source: {
            url: `https://example.com/${fresh(12)}`,
            kind: "announcement",
            title: `Komunikat: ${title}`,
            publishedOn: "2026-11-02",
            evidence: EVIDENCE,
        },
    });
    return entry.subject?.id ?? 0;
}

function judged(
    page: Page,
    event: Id,
    verdict: Schemas["VerdictKind"],
    assumption: Id,
    headers: Record<string, string> = AGENT,
    reason = "Dotyczy założenia.",
) {
    return done(page, "assign-verdict", { event, verdict, assumption, reason }, headers);
}

async function threadsOf(page: Page, ticker: string): Promise<Schemas["CompanyThreads"]> {
    return (await (await page.request.get(`/api/companies/${ticker}/threads`)).json()) as Schemas["CompanyThreads"];
}

async function threaded(
    page: Page,
    ticker: string,
    event: Id,
    title: string,
    summary: string,
    assumption: Id | null,
    claim = `Założenie z ${title}`,
): Promise<Id> {
    await done(page, "open-thread", { event, title, summary, ...(assumption === null ? { proposal: draft(claim) } : { assumption }) });
    return (await threadsOf(page, ticker)).threads.find((thread) => thread.title === title)?.id ?? 0;
}

interface Story extends Covered {
    thread: Id;
    title: string;
    summary: string;
}

async function story(page: Page, title: string, verdict: Schemas["VerdictKind"] = "supports"): Promise<Story> {
    const company = await covered(page);
    const event = await happened(page, company.ticker, title);
    await judged(page, event, verdict, first(company));
    const summary = `Zarząd ogłosił: ${title.toLowerCase()}.`;
    const thread = await threaded(page, company.ticker, event, title, summary, first(company));
    return { ...company, thread, title, summary };
}

function entries(page: Page): Locator {
    return page.getByRole("list", { name: text.reading.entries, exact: true }).locator(":scope > li");
}

function entry(page: Page, ticker: string, title: string): Locator {
    return page
        .getByRole("list", { name: text.reading.entries, exact: true })
        .getByRole("listitem", { name: text.reading.entryLabel(ticker, title), exact: true });
}

function barLink(page: Page): Locator {
    return page.getByRole("banner").getByRole("link", { name: new RegExp(`^${text.bar.readingList}`, "u") });
}

function counted(count: number): string {
    return count === 0 ? text.bar.readingList : `${text.bar.readingList}${text.bar.count(count)}`;
}

function threadsRegion(page: Page): Locator {
    return page.getByRole("region", { name: text.threads.title, exact: true });
}

function timelineOf(thread: Locator): Locator {
    return thread.getByRole("list", { name: text.threads.timeline, exact: true }).getByRole("listitem");
}

async function callTool<T>(name: string, args: Record<string, unknown>): Promise<T> {
    const result = await asClaude(MCP_DOOR, (claude) => claude.callTool({ name, arguments: args }));
    return JSON.parse(textOf(result)) as T;
}

test(
    "AC-thesis-threads-42 AC-thesis-threads-44 AC-thesis-threads-46 AC-thesis-with-claude-5 AC-thesis-threads-48 AC-thesis-threads-49 AC-thesis-threads-10: entries an agent adds show without a reload, j, k, Cofnij, Enter and Esc walk them, an opened entry is read and comes back when its thread grows, and a refused close brings it back",
    SOLO,
    async ({ page }) => {
        await page.clock.install();
        await readEverything(page);
        const company = await covered(page);
        await page.goto("/");
        await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();
        await expect(barLink(page)).toHaveText(counted(0));

        const threads: Id[] = [];
        for (const title of ["Pierwszy kontrakt", "Drugi kontrakt", "Trzeci kontrakt"]) {
            const event = await happened(page, company.ticker, title, "contract");
            await judged(page, event, "supports", first(company));
            threads.push(await threaded(page, company.ticker, event, title, `${title} podpisany.`, first(company)));
        }
        await nextRefresh(page);
        const one = entry(page, company.ticker, "Pierwszy kontrakt");
        const two = entry(page, company.ticker, "Drugi kontrakt");
        const three = entry(page, company.ticker, "Trzeci kontrakt");
        await expect(entries(page)).toHaveCount(3);
        await expect(one).toContainText("Pierwszy kontrakt podpisany.");
        await expect(barLink(page)).toHaveText(counted(3));
        await expect(three).toHaveAttribute("aria-current", "true");

        await page.keyboard.press("j");
        await expect(three).toHaveCount(0);
        await expect(two).toHaveAttribute("aria-current", "true");
        await page.getByRole("button", { name: text.buttons.undo, exact: true }).click();
        await expect(three).toBeVisible();
        await expect(entries(page)).toHaveCount(3);
        await page.keyboard.press("k");
        await expect(three).toHaveAttribute("aria-current", "true");
        await page.keyboard.press("j");
        await expect(two).toHaveAttribute("aria-current", "true");
        await page.keyboard.press("Enter");

        await expect(page).toHaveURL(`/companies/${company.ticker}?tab=threads#thread-${String(threads[1])}`);
        await expect(threadsRegion(page).getByRole("article", { name: "Drugi kontrakt", exact: true })).toBeVisible();
        await page.keyboard.press("Escape");
        await expect(page).toHaveURL("/");
        await expect(entries(page)).toHaveCount(1);
        await expect(barLink(page)).toHaveText(counted(1));

        await one.getByRole("link", { name: "Pierwszy kontrakt", exact: true }).click();

        await expect(page).toHaveURL(`/companies/${company.ticker}?tab=threads#thread-${String(threads[0])}`);
        await expect(threadsRegion(page).getByRole("article", { name: "Pierwszy kontrakt", exact: true })).toBeInViewport();
        await expect(barLink(page)).toHaveText(counted(0));
        await barLink(page).click();
        await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();
        await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();

        const next = await happened(page, company.ticker, "Aneks do kontraktu", "contract");
        await judged(page, next, "supports", first(company));
        await done(page, "extend-thread", { thread: threads[0] ?? 0, event: next, summary: "Kontrakt wydłużono o rok." });
        await nextRefresh(page);
        await expect(one).toContainText("Kontrakt wydłużono o rok.");
        await expect(barLink(page)).toHaveText(counted(1));

        let answer: () => void = () => undefined;
        const answered = new Promise<void>((resolve) => {
            answer = resolve;
        });
        await page.route("**/api/actions/close-thread", async (route) => {
            await answered;
            await route.fulfill({
                status: 422,
                contentType: "application/problem+json",
                body: JSON.stringify({ code: "thread-closed", message: "The thread is closed." }),
            });
        });

        await one.getByRole("button", { name: text.buttons.closeAsNoise, exact: true }).click();

        await expect(one).toHaveCount(0);
        answer();
        await expect(one.getByRole("alert")).toHaveText(text.refusals["thread-closed"]);
        await expect(barLink(page)).toHaveText(counted(1));
    },
);

test("AC-thesis-threads-43 AC-thesis-threads-45 AC-thesis-threads-47 AC-thesis-threads-12 AC-thesis-threads-19: closing as noise takes an entry off, Cofnij reopens it and later news does not, and an event important outside the thesis becomes a proposal you accept on the list", async ({
    page,
}) => {
    const told = await story(page, "Plotka o przejęciu");
    const rival = await happened(page, told.ticker, "Konkurent wchodzi w abonament", "competition");
    const claim = "Klienci nie przechodzą do konkurenta";
    await done(page, "assign-verdict", { event: rival, verdict: "outside-thesis", reason: "Żadne założenie nie obejmuje konkurencji." });
    const rivalTitle = "Konkurent wchodzi w abonament";
    await threaded(page, told.ticker, rival, rivalTitle, "Konkurent ogłosił abonament.", null, claim);
    await page.goto(`/companies/${told.ticker}`);
    const thesis = page.getByRole("region", { name: text.thesis.title, exact: true });
    const proposal = thesis.getByRole("article", { name: text.reading.proposal, exact: true });
    await expect(proposal).toContainText(claim);
    await expect(proposal.getByRole("button", { name: text.buttons.accept, exact: true })).toBeVisible();

    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    const closed = entries(page).filter({ hasText: text.reading.closedAsNoise });
    const state = async () =>
        (await threadsOf(page, told.ticker)).threads.find((thread) => String(thread.id) === String(told.thread))?.closedAs;

    await shown.getByRole("button", { name: text.buttons.closeAsNoise, exact: true }).click();
    await expect(shown).toHaveCount(0);
    await expect.poll(state).toBe("noise");
    await closed.getByRole("button", { name: text.buttons.undo, exact: true }).click();
    await expect(shown).toBeVisible();
    await expect.poll(state).toBeNull();

    await shown.getByRole("button", { name: text.buttons.closeAsNoise, exact: true }).click();
    await expect(closed).toBeVisible();
    await expect.poll(state).toBe("noise");
    const later = await happened(page, told.ticker, "Kolejna plotka o przejęciu");
    await judged(page, later, "supports", first(told));
    const refused = await act(page, "extend-thread", { thread: told.thread, event: later, summary: "Znów plotka." });
    expect(refused.status()).toBe(422);
    expect(((await refused.json()) as { code: Schemas["ActionRefusal"] }).code).toBe("thread-closed");

    const offered = entry(page, told.ticker, rivalTitle);
    await expect(offered).toContainText(claim);
    await offered.getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect(offered).toHaveCount(0);

    await page.goto(`/companies/${told.ticker}`);
    await expect(
        thesis.getByRole("list", { name: text.thesis.assumptions, exact: true }).getByRole("listitem", { name: claim, exact: true }),
    ).toBeVisible();
    await expect(proposal).toHaveCount(0);
});

test("AC-thesis-threads-19: a proposal whose thread was closed still waits on the list", async ({ page }) => {
    const company = await covered(page);
    const event = await happened(page, company.ticker, "Konkurent zamknął fabrykę", "competition");
    await done(page, "assign-verdict", { event, verdict: "outside-thesis", reason: "Żadne założenie nie obejmuje konkurencji." });
    const claim = "Konkurent traci moce produkcyjne";
    const thread = await threaded(page, company.ticker, event, "Fabryka konkurenta", "Konkurent zamknął fabrykę.", null, claim);
    await done(page, "close-thread", { thread, as: "resolved", reason: "Historia się skończyła." });

    await page.goto("/");
    await expect(entry(page, company.ticker, text.reading.proposal)).toContainText(claim);
});

test("AC-thesis-threads-37: an entry shows every event since you last read it on the thread's timeline, folds the earlier ones behind the event the thread began with, and noise brings no thread back", async ({
    page,
}) => {
    const told = await story(page, "Pozew o patent");
    await done(page, "mark-as-read", { kind: "thread", id: told.thread }, OWNER);
    const changes = ["Sąd przyjął pozew.", "Spółka złożyła odpowiedź.", "Sąd wyznaczył termin.", "Strony podjęły mediację."];
    for (const change of changes) {
        const event = await happened(page, told.ticker, change);
        await judged(page, event, "supports", first(told));
        await done(page, "extend-thread", { thread: told.thread, event, summary: change });
    }

    const outside = await happened(page, told.ticker, "Konkurent wchodzi na rynek");
    await done(page, "assign-verdict", { event: outside, verdict: "outside-thesis", reason: "Nowe zagrożenie." });
    const rival = await threaded(page, told.ticker, outside, "Konkurent", "Konkurent ogłosił wejście.", null);
    await done(page, "mark-as-read", { kind: "thread", id: rival }, OWNER);
    const rumour = await happened(page, told.ticker, "Plotka o konkurencie");
    await done(page, "assign-verdict", { event: rumour, verdict: "outside-thesis", reason: "Może zagrozić." });
    await done(page, "extend-thread", { thread: rival, event: rumour, summary: "Krąży plotka o cenach konkurenta." });
    await done(page, "assign-verdict", { event: rumour, verdict: "noise", reason: "To jednak szum." }, OWNER);

    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    for (const change of changes) await expect(shown).toContainText(change);
    await expect(shown).not.toContainText(told.summary);
    await expect(shown.getByRole("link", { name: `Komunikat: ${changes[0] ?? ""}`, exact: true })).toBeVisible();
    const opening = shown.getByRole("list", { name: text.reading.opening, exact: true });
    await expect(opening).toContainText(told.title);
    await expect(shown).toContainText(text.reading.earlier(1, (await opening.locator("time").textContent()) ?? ""));
    await expect(shown.getByRole("link", { name: text.reading.wholeThread, exact: true })).toBeVisible();
    await expect(entry(page, told.ticker, "Konkurent")).toHaveCount(0);

    const price = await happened(page, told.ticker, "Konkurent obniżył ceny");
    await done(page, "assign-verdict", { event: price, verdict: "outside-thesis", reason: "Zagraża marży." });
    await done(page, "extend-thread", { thread: rival, event: price, summary: "Konkurent obniżył ceny o 10%." });
    const launch = await happened(page, told.ticker, "Nowa linia produktów");
    await judged(page, launch, "supports", second(told));
    const unseenSummary = "Spółka pokazała nową linię produktów.";
    await threaded(page, told.ticker, launch, "Nowa linia produktów", unseenSummary, second(told));

    await page.goto("/");
    const rivalShown = entry(page, told.ticker, "Konkurent");
    await expect(rivalShown).toContainText("Konkurent obniżył ceny o 10%.");
    await expect(rivalShown).not.toContainText("Krąży plotka o cenach konkurenta.");
    await expect(rivalShown).toContainText(text.reading.earlier(1, ""));
    const lastEvent = rivalShown.getByRole("list", { name: text.reading.opening, exact: true });
    const waitingChange = rivalShown.getByText(text.reading.waitingChange, { exact: true });
    expect((await waitingChange.boundingBox())?.y ?? 0).toBeGreaterThan((await lastEvent.boundingBox())?.y ?? Infinity);
    const unseenShown = entry(page, told.ticker, "Nowa linia produktów");
    await expect(unseenShown).toContainText(unseenSummary);
    await expect(unseenShown.getByRole("list", { name: text.reading.opening, exact: true })).toHaveCount(0);
});

test("AC-thesis-threads-1: an event of an open thread grows that thread instead of opening a new one, at the top of a timeline under „teraz”", async ({
    page,
}) => {
    const told = await story(page, "Proces o patent");
    await done(page, "mark-as-read", { kind: "thread", id: told.thread }, OWNER);
    const next = await happened(page, told.ticker, "Sąd oddalił pozew");
    await judged(page, next, "supports", first(told));

    await done(page, "extend-thread", { thread: told.thread, event: next, summary: "Sąd oddalił pozew, spór się kończy." });

    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    await expect(shown).toHaveCount(1);
    await expect(shown).toContainText("Sąd oddalił pozew, spór się kończy.");
    await expect(shown).not.toContainText(told.summary);
    await page.goto(`/companies/${told.ticker}?tab=threads`);
    const threads = threadsRegion(page).getByRole("article");
    await expect(threads).toHaveCount(1);
    await expect(timelineOf(threads)).toHaveCount(2);
    await expect(timelineOf(threads).first()).toContainText("Sąd oddalił pozew");
    await expect(timelineOf(threads).last()).toContainText(told.title);
    const now = threads.getByText(text.threads.now, { exact: true });
    const top = await now.boundingBox();
    const newest = await timelineOf(threads).first().boundingBox();
    expect(top !== null && newest !== null && top.y < newest.y).toBe(true);
});

test("AC-thesis-threads-1: every verdict has its own colour, and each timeline entry's dot has the colour of its verdict", async ({
    page,
}) => {
    const company = await covered(page);
    const opened = new Map<string, Id>();
    async function add(title: string, verdict: Schemas["VerdictKind"], assumption: Id | null): Promise<Id> {
        const event = await happened(page, company.ticker, title);
        await done(page, "assign-verdict", {
            event,
            verdict,
            reason: "Dotyczy tezy.",
            ...(assumption === null ? {} : { assumption }),
        });
        const key = String(assumption);
        const thread = opened.get(key);
        if (thread === undefined) {
            await done(page, "open-thread", {
                event,
                title: `Wątek ${key}`,
                summary: `Początek: ${title}.`,
                ...(assumption === null ? { proposal: draft(`Założenie z ${title}`) } : { assumption }),
            });
            const id = (await threadsOf(page, company.ticker)).threads.find((one) => one.title === `Wątek ${key}`)?.id ?? 0;
            opened.set(key, id);
        } else {
            await done(page, "extend-thread", { thread, event, summary: `Dalej: ${title}.` });
        }
        return event;
    }
    const placed = {
        supports: (title: string) => add(title, "supports", first(company)),
        pressures: (title: string) => add(title, "pressures", first(company)),
        breaks: (title: string) => add(title, "breaks", first(company)),
        "outside-thesis": (title: string) => add(title, "outside-thesis", null),
        noise: async (title: string) => {
            const event = await add(title, "outside-thesis", null);
            await done(page, "assign-verdict", { event, verdict: "noise", reason: "To jednak szum." });
            return event;
        },
    } satisfies Record<Schemas["VerdictKind"], (title: string) => Promise<Id>>;
    const kinds = Object.keys(placed) as Schemas["VerdictKind"][];
    for (const kind of kinds) await placed[kind](`Zdarzenie ${text.threads.verdicts[kind]}`);
    const thesis = (await (await page.request.get(`/api/companies/${company.ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    for (const proposal of thesis.proposals) await done(page, "accept-proposal", { proposal: proposal.id }, OWNER);

    await page.goto(`/companies/${company.ticker}?tab=threads`);

    const colours = new Set<string>();
    for (const kind of kinds) {
        const row = threadsRegion(page)
            .getByRole("listitem")
            .filter({ hasText: `Zdarzenie ${text.threads.verdicts[kind]}` });
        const word = row.getByText(text.threads.verdicts[kind], { exact: true });
        await expect(word).toBeVisible();
        const dot = await row
            .locator("span[aria-hidden]")
            .first()
            .evaluate((element) => getComputedStyle(element).backgroundColor);
        expect(dot, kind).toBe(await word.evaluate((element) => getComputedStyle(element).color));
        colours.add(dot);
    }
    expect(colours.size).toBe(kinds.length);
});

test("AC-thesis-threads-9: what changes an assumption's state comes before the rest, even when the rest is newer", async ({ page }) => {
    const company = await covered(page);
    const blow = await happened(page, company.ticker, "Utrata kontraktu");
    await judged(page, blow, "pressures", first(company));
    await threaded(page, company.ticker, blow, "Utrata kontraktu", "Klient odszedł do konkurenta.", first(company));
    const calm = await happened(page, company.ticker, "Nowy model urządzenia");
    await judged(page, calm, "supports", second(company));
    await threaded(page, company.ticker, calm, "Nowy model urządzenia", "Spółka pokazała nowy model.", second(company));

    await page.goto("/");

    await expect(entry(page, company.ticker, "Nowy model urządzenia")).toBeVisible();
    const labels = await entries(page).evaluateAll((items) => items.map((item) => item.getAttribute("aria-label")));
    const pressing = labels.indexOf(text.reading.entryLabel(company.ticker, "Utrata kontraktu"));
    expect(pressing).toBeGreaterThanOrEqual(0);
    expect(pressing).toBeLessThan(labels.indexOf(text.reading.entryLabel(company.ticker, "Nowy model urządzenia")));
});

interface Outside extends Covered {
    thread: Id;
    title: string;
    claim: string;
    proposal: Id;
}

async function outside(page: Page, title: string): Promise<Outside> {
    const company = await covered(page);
    const event = await happened(page, company.ticker, title, "competition");
    const claim = `Klienci zostają mimo: ${title.toLowerCase()}`;
    await done(page, "assign-verdict", { event, verdict: "outside-thesis", reason: "Żadne założenie tego nie obejmuje." });
    const thread = await threaded(page, company.ticker, event, title, `Początek: ${title.toLowerCase()}.`, null, claim);
    const thesis = (await (await page.request.get(`/api/companies/${company.ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    return { ...company, thread, title, claim, proposal: thesis.proposals[0]?.id ?? 0 };
}

test("AC-thesis-threads-25: a thread says what it belongs to, an assumption or a thesis proposal, and none opens outside the thesis without its proposal", async ({
    page,
}) => {
    const told = await outside(page, "Konkurent tnie ceny");
    const event = await happened(page, told.ticker, "Spadek ceny abonamentu");
    await judged(page, event, "pressures", first(told));
    await threaded(page, told.ticker, event, "Spadek ceny abonamentu", "Spółka obniżyła cenę.", first(told));

    await page.goto(`/companies/${told.ticker}?tab=threads`);
    const pinned = threadsRegion(page).getByRole("article", { name: told.title, exact: true });
    await expect(pinned).toContainText(text.threads.pinnedProposal(text.thesis.edits.add(told.claim)));
    await expect(threadsRegion(page).getByRole("article", { name: "Spadek ceny abonamentu", exact: true })).toContainText(
        text.threads.assumption(told.assumptions[0]?.claim ?? "", text.thesis.states.holds),
    );
    await page.goto("/");
    await expect(entry(page, told.ticker, told.title)).toContainText(text.threads.proposal);

    const late = await happened(page, told.ticker, "Drugi konkurent", "competition");
    await done(page, "assign-verdict", { event: late, verdict: "outside-thesis", reason: "Poza tezą." });
    const refused = await act(page, "open-thread", { event: late, title: "Drugi konkurent", summary: "Wszedł na rynek." });
    expect(refused.status()).toBe(422);
    expect(((await refused.json()) as { code: Schemas["ActionRefusal"] }).code).toBe("thread-incomplete");
});

test("AC-thesis-threads-59: a thread outside the thesis keeps one proposal, which a later event of the story rewords instead of adding a second", async ({
    page,
}) => {
    const told = await outside(page, "Zarząd pod lupą");
    const later = await happened(page, told.ticker, "Prezes odchodzi", "competition");
    await done(page, "assign-verdict", { event: later, verdict: "outside-thesis", reason: "Poza tezą." });
    const reworded = "Odejście prezesa nie zatrzyma planu produktów";

    await done(page, "extend-thread", { thread: told.thread, event: later, summary: "Prezes odszedł.", proposal: draft(reworded) });

    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    await expect(shown).toContainText(reworded);
    await expect(shown).not.toContainText(told.claim);
    await expect(entries(page).filter({ hasText: reworded })).toHaveCount(1);
    await page.goto(`/companies/${told.ticker}`);
    const thesis = page.getByRole("region", { name: text.thesis.title, exact: true });
    await expect(thesis.getByRole("article", { name: text.reading.proposal, exact: true })).toHaveCount(1);
    await expect(thesis.getByRole("article", { name: text.reading.proposal, exact: true })).toContainText(reworded);
});

test("AC-thesis-threads-26: accepting a proposal moves its thread to the assumption it added, rejecting closes the thread as noise and Claude can reopen it", async ({
    page,
}) => {
    const accepted = await outside(page, "Konkurent wchodzi w chmurę");
    await page.goto("/");
    await entry(page, accepted.ticker, accepted.title).getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect(entry(page, accepted.ticker, accepted.title)).toHaveCount(0);
    await page.goto(`/companies/${accepted.ticker}?tab=threads`);
    await expect(threadsRegion(page).getByRole("article", { name: accepted.title, exact: true })).toContainText(
        text.threads.assumption(accepted.claim, text.thesis.states.holds),
    );

    const rejected = await outside(page, "Konkurent kupuje dostawcę");
    await page.goto("/");
    await rejectWithReason(entry(page, rejected.ticker, rejected.title), "To tylko plotka.");
    await expect(entry(page, rejected.ticker, rejected.title)).toHaveCount(0);
    await page.goto(`/companies/${rejected.ticker}?tab=threads`);
    const thread = threadsRegion(page).getByRole("article", { name: rejected.title, exact: true });
    await expect(thread).toHaveCount(0);
    expect((await threadsOf(page, rejected.ticker)).threads[0]?.closedAs).toBe("noise");

    await callTool("reopen-thread", { ownerAsked: true, input: { thread: rejected.thread } });
    await page.reload();
    await expect(thread).toContainText(text.threads.proposal);
});

test("AC-thesis-threads-57: the last shown list stays on screen when the server stops answering, with the time it is from", async ({
    page,
}) => {
    const told = await story(page, "Nowa fabryka");
    const other = await covered(page);
    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    await expect(shown).toBeVisible();
    await page.getByLabel(text.bar.goToCompany, { exact: true }).fill(other.ticker);
    await page.getByRole("list", { name: text.bar.targets }).getByRole("link").click();
    await expect(page.getByRole("heading", { level: 1, name: other.ticker, exact: true })).toBeVisible();
    await page.route(
        (url) => url.pathname.startsWith("/api/"),
        (route) => route.abort(),
    );

    await page.goBack();

    await expect(shown).toBeVisible();
    await expect(page.getByText(/^No connection, state as of \d\d:\d\d\.$/u)).toBeVisible({ timeout: 15_000 });
    await expect(shown).toBeVisible();
});

test("AC-thesis-with-claude-1: Claude reads the same threads and reading list the screens show", async ({ page }) => {
    const told = await story(page, "Kontrakt z armią");

    const threads = await callTool<Schemas["CompanyThreads"]>("company-threads", { ticker: told.ticker });
    const list = await callTool<Schemas["ReadingEntry"][]>("reading-list", {});

    const read = threads.threads[0];
    const listed = list.find((one) => one.kind === "thread" && String(one.id) === String(told.thread));
    expect(read?.title).toBe(told.title);
    expect(listed?.thread?.fresh.map((one) => one.summary)).toEqual([told.summary]);
    await page.goto("/");
    await expect(entry(page, told.ticker, listed?.thread?.title ?? "")).toContainText(told.summary);
    await page.goto(`/companies/${told.ticker}?tab=threads`);
    const shown = threadsRegion(page).getByRole("article", { name: read?.title ?? "", exact: true });
    await expect(timelineOf(shown)).toHaveCount(read?.timeline.length ?? 0);
    await expect(shown).toContainText(read?.timeline[0]?.summary ?? "");
});

test("AC-thesis-threads-16 AC-thesis-threads-17: one event has its own verdict toward each assumption, and your change of a verdict holds while the old one stays in the history", async ({
    page,
}) => {
    await page.clock.install();
    const company = await covered(page);
    const deal = await happened(page, company.ticker, "Duży kontrakt abonamentowy", "contract");
    await judged(page, deal, "supports", first(company), AGENT, "Kontrakt jest abonamentowy.");
    await judged(page, deal, "pressures", second(company), AGENT, "Kontrakt ma niską marżę.");
    await threaded(page, company.ticker, deal, "Kontrakt abonamentowy", "Klient kupił abonament na trzy lata.", first(company));
    await threaded(page, company.ticker, deal, "Marża kontraktu", "Rabat obniża marżę abonamentu.", second(company));
    await page.goto(`/companies/${company.ticker}?tab=threads`);
    const growth = threadsRegion(page).getByRole("article", { name: "Kontrakt abonamentowy", exact: true });
    const margin = threadsRegion(page).getByRole("article", { name: "Marża kontraktu", exact: true });

    await expect(timelineOf(growth)).toContainText(text.threads.verdicts.supports);
    await expect(timelineOf(margin)).toContainText(text.threads.verdicts.pressures);
    const verdicts = (await threadsOf(page, company.ticker)).verdicts.map(({ kind, reason, by }) => ({ kind, reason, by }));
    expect(verdicts).toEqual(
        expect.arrayContaining([
            { kind: "supports", reason: "Kontrakt jest abonamentowy.", by: "agent" },
            { kind: "pressures", reason: "Kontrakt ma niską marżę.", by: "agent" },
        ]),
    );

    await done(page, "change-assumption-state", { assumption: first(company), state: "strengthened", event: deal }, OWNER);
    await judged(page, deal, "breaks", first(company), OWNER, "Kontrakt okazał się jednorazowy.");
    await nextRefresh(page);

    await expect(timelineOf(growth)).toContainText(text.threads.verdicts.breaks);
    await expect(timelineOf(margin)).toContainText(text.threads.verdicts.pressures);
    const judgements = await entriesOf(page, company.ticker, "assign-verdict");
    expect(judgements.map((entry) => entry.actor)).toEqual(["owner", "agent", "agent"]);
    await page.goto(`/companies/${company.ticker}`);
    await expect(growthOf(page)).toContainText(stateOf("strengthened"));
});

function growthOf(page: Page): Locator {
    return page
        .getByRole("region", { name: text.thesis.title, exact: true })
        .getByRole("list", { name: text.thesis.assumptions, exact: true })
        .getByRole("listitem", { name: "Abonament rośnie szybciej niż sprzęt", exact: true });
}

function stateOf(state: Schemas["AssumptionState"]): RegExp {
    return new RegExp(`^Abonament rośnie szybciej niż sprzęt${text.thesis.kinds["must-happen"]}${text.thesis.states[state]}`, "u");
}

test("AC-thesis-threads-60 AC-thesis-threads-41: a verdict leaves the state, the assumption's thread proposes the new one, a later event rewords it, and accepting it changes the state as your decision", async ({
    page,
}) => {
    await page.clock.install();
    const company = await covered(page);
    const claim = "Abonament rośnie szybciej niż sprzęt";
    const slower = await happened(page, company.ticker, "Słabszy kwartał abonamentu", "results");
    await judged(page, slower, "pressures", first(company), AGENT, "Abonament rósł wolniej.");
    await done(page, "open-thread", {
        event: slower,
        title: "Abonament zwalnia",
        summary: "Abonament rósł wolniej niż sprzęt.",
        assumption: first(company),
        state: "under-pressure",
    });
    const thread = (await threadsOf(page, company.ticker)).threads[0]?.id ?? 0;
    const shown = entry(page, company.ticker, "Abonament zwalnia");
    const proposed = (state: Schemas["AssumptionState"]) => text.thesis.stateTo(claim, text.thesis.states[state]);

    await page.goto("/");
    await expect(shown).toContainText(proposed("under-pressure"));
    await page.goto(`/companies/${company.ticker}`);
    await expect(growthOf(page)).toContainText(stateOf("holds"));

    const lost = await happened(page, company.ticker, "Odejście dużego klienta", "contract");
    await judged(page, lost, "breaks", first(company), OWNER, "Klient odszedł do konkurenta.");
    await done(page, "extend-thread", { thread, event: lost, summary: "Duży klient odszedł.", state: "broken" });
    await page.goto("/");
    await expect(shown).toContainText(proposed("broken"));
    await expect(shown).not.toContainText(proposed("under-pressure"));
    await expect(shown.getByRole("button", { name: text.buttons.accept, exact: true })).toHaveCount(1);
    await page.goto(`/companies/${company.ticker}`);
    await expect(growthOf(page)).toContainText(stateOf("holds"));

    await page.goto("/");
    await shown.getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect(shown).toHaveCount(0);
    await page.goto(`/companies/${company.ticker}`);

    await expect(growthOf(page)).toContainText(stateOf("broken"));
    await expect(page.getByText(text.thesis.rethink, { exact: true })).toBeVisible();
    await growthOf(page).getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const change = growthOf(page)
        .getByRole("list", { name: text.thesis.assumptionHistory, exact: true })
        .getByRole("listitem")
        .filter({ hasText: text.journal.actions["change-assumption-state"] });
    await expect(change).toHaveCount(1);
    await expect(change).toContainText(text.journal.actors.owner);
    await expect(change).toContainText(text.thesis.causedBy("Odejście dużego klienta"));
});

test("AC-thesis-threads-60 AC-thesis-threads-61: a rejected state keeps the state and the thread open, and two threads proposing the same state are both settled by accepting one", async ({
    page,
}) => {
    await page.clock.install();
    const company = await covered(page);
    const proposing = async (title: string, state: Schemas["AssumptionState"] = "under-pressure") => {
        const event = await happened(page, company.ticker, title, "legal");
        await judged(page, event, "pressures", first(company));
        await done(page, "open-thread", { event, title, summary: `${title}.`, assumption: first(company), state });
    };
    await proposing("Pozew o abonament");
    await page.goto("/");

    await rejectWithReason(entry(page, company.ticker, "Pozew o abonament"), "Pozew bez szans.");
    await expect(entry(page, company.ticker, "Pozew o abonament")).toHaveCount(0);
    await page.goto(`/companies/${company.ticker}`);
    await expect(growthOf(page)).toContainText(stateOf("holds"));
    expect((await threadsOf(page, company.ticker)).threads.map((one) => one.closedAs)).toEqual([null]);

    await proposing("Regulator bada abonament");
    await proposing("Konkurent tnie ceny abonamentu");
    await proposing("Klient zrywa abonament", "broken");
    await page.goto("/");
    const regulator = entry(page, company.ticker, "Regulator bada abonament");
    const rival = entry(page, company.ticker, "Konkurent tnie ceny abonamentu");
    const breaking = entry(page, company.ticker, "Klient zrywa abonament");
    await expect(rival.getByRole("button", { name: text.buttons.accept, exact: true })).toBeVisible();
    await regulator.getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await nextRefresh(page);

    await expect(rival).toBeVisible();
    await expect(rival.getByRole("button", { name: text.buttons.accept, exact: true })).toHaveCount(0);
    await expect(breaking.getByRole("button", { name: text.buttons.accept, exact: true })).toBeVisible();
    await page.goto(`/companies/${company.ticker}`);
    await expect(growthOf(page)).toContainText(stateOf("under-pressure"));
    await expect(
        growthOf(page)
            .getByRole("list", { name: text.thesis.triggers, exact: true })
            .getByRole("listitem", { name: "Konkurent tnie ceny abonamentu", exact: true }),
    ).toContainText(text.thesis.outcomes.accepted(text.thesis.states["under-pressure"]));
});

test("AC-thesis-threads-62: under each assumption stand the events judged against it with what each did to its state", async ({ page }) => {
    const company = await covered(page);
    const contract = await happened(page, company.ticker, "Kontrakt abonamentowy z armią", "contract");
    await judged(page, contract, "supports", first(company));
    await threaded(page, company.ticker, contract, "Kontrakt z armią", "Armia kupiła abonament.", first(company));
    const slower = await happened(page, company.ticker, "Słabszy kwartał abonamentu", "results");
    await judged(page, slower, "pressures", first(company));
    await done(page, "open-thread", {
        event: slower,
        title: "Abonament zwalnia",
        summary: "Abonament rósł wolniej.",
        assumption: first(company),
        state: "under-pressure",
    });

    const lawsuit = await happened(page, company.ticker, "Pozew o abonament", "legal");
    await judged(page, lawsuit, "breaks", first(company));
    await done(page, "open-thread", {
        event: lawsuit,
        title: "Pozew",
        summary: "Klient pozwał spółkę.",
        assumption: first(company),
        state: "broken",
    });
    const waiting = ((await (await page.request.get(`/api/companies/${company.ticker}/thesis`)).json()) as Schemas["CompanyThesis"])
        .proposals;
    await done(
        page,
        "reject-proposal",
        { proposal: waiting.find((one) => one.edit.state?.state === "broken")?.id, reason: "Jeden kwartał to za mało." },
        OWNER,
    );

    await page.goto(`/companies/${company.ticker}`);

    const triggers = growthOf(page).getByRole("list", { name: text.thesis.triggers, exact: true });
    const pending = triggers.getByRole("listitem", { name: "Słabszy kwartał abonamentu", exact: true });
    const plain = triggers.getByRole("listitem", { name: "Kontrakt abonamentowy z armią", exact: true });
    await expect(pending).toContainText(text.threads.verdicts.pressures);
    await expect(pending).toContainText(text.thesis.outcomes.waiting(text.thesis.states["under-pressure"]));
    await expect(plain).toContainText(text.threads.verdicts.supports);
    await expect(plain).toContainText(text.thesis.outcomes.none());
    await expect(triggers.getByRole("listitem", { name: "Pozew o abonament", exact: true })).toContainText(
        text.thesis.outcomes.rejected(text.thesis.states.broken),
    );

    const proposal = (await (await page.request.get(`/api/companies/${company.ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    await done(page, "accept-proposal", { proposal: proposal.proposals[0]?.id }, OWNER);
    await page.reload();

    await expect(pending).toContainText(text.thesis.outcomes.accepted(text.thesis.states["under-pressure"]));
    await expect(plain).toContainText(text.thesis.outcomes.none());
});

test("AC-thesis-threads-30: an empty list says how many followed companies were checked and when, and one unchecked for over a day or never stands on the list", async ({
    page,
}) => {
    const now = Date.now();
    const hoursAgo = (hours: number) => new Date(now - hours * 3_600_000).toISOString();
    const nextCheckAt = new Date(now + 12 * 3_600_000).toISOString();
    const checks: Schemas["CompanyCheck"][] = [
        { ticker: "CHKD", name: "Sprawdzona", checkedAt: hoursAgo(0), overdue: false, checkedThisMorning: true, nextCheckAt },
        { ticker: "STLE", name: "Zaległa", checkedAt: hoursAgo(30), overdue: true, checkedThisMorning: false, nextCheckAt },
        { ticker: "NEVR", name: "Nowa", checkedAt: null, overdue: true, checkedThisMorning: false, nextCheckAt },
    ];
    await page.route(/\/api\/reading-list\/?$/u, (route) => route.fulfill({ json: [] }));
    await page.route(/\/api\/research\/checks$/u, (route) => route.fulfill({ json: checks }));

    await page.goto("/");

    await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();
    await expect(page.getByText(/^1 company checked today at \d\d:\d\d\.$/u)).toBeVisible();
    const unchecked = page.getByRole("list", { name: text.reading.unchecked, exact: true }).getByRole("listitem");
    await expect(unchecked).toHaveCount(2);
    await expect(unchecked.filter({ hasText: "STLE" })).toContainText(/not checked since .+ at \d\d:\d\d/u);
    await expect(unchecked.filter({ hasText: "NEVR" })).toContainText(text.reading.neverChecked);
    await unchecked.filter({ hasText: "NEVR" }).getByRole("link", { name: "Nowa", exact: true }).click();
    await expect(page).toHaveURL("/companies/NEVR");
});

test("AC-thesis-threads-40: until every followed company is checked since this morning, the list says how many are, and says nothing once all are", async ({
    page,
}) => {
    const now = new Date().toISOString();
    const check = (ticker: string, checkedThisMorning: boolean): Schemas["CompanyCheck"] => ({
        ticker,
        name: `Spółka ${ticker}`,
        checkedAt: now,
        overdue: false,
        checkedThisMorning,
        nextCheckAt: now,
    });
    let checks = [check("MRNA", true), check("MRNB", true), check("MRNC", false)];
    await page.route(/\/api\/research\/checks$/u, (route) => route.fulfill({ json: checks }));

    await page.goto("/");

    await expect(page.getByText("Since this morning 2 of 3 companies checked.", { exact: true })).toBeVisible();

    checks = [check("MRNA", true), check("MRNB", true), check("MRNC", true)];
    await page.reload();

    await expect(page.getByRole("heading", { name: text.reading.title, exact: true })).toBeVisible();
    await expect(page.getByText(/^Od rana sprawdzono/u)).toHaveCount(0);
});
