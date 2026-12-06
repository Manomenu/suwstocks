import { expect, type Locator, type Page, test } from "@playwright/test";

import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import type { components } from "../api/openapi";
import { type ScreenName, SCREENS } from "../screen/screens";
import { text } from "../text/text";
import { historyOf } from "../../e2e/history";
import { AGENT, OWNER, act, done, fresh, readEverything } from "../../e2e/actions";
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
        source: { url: `https://example.com/${fresh(12)}`, kind: "announcement", title: `Komunikat: ${title}`, publishedOn: "2026-11-02" },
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

async function threaded(page: Page, ticker: string, event: Id, title: string, summary: string, assumption: Id | null): Promise<Id> {
    await done(page, "open-thread", { event, title, summary, ...(assumption === null ? {} : { assumption }) });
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

async function unread(page: Page): Promise<Schemas["ReadingEntry"][]> {
    return (await (await page.request.get("/api/reading-list")).json()) as Schemas["ReadingEntry"][];
}

function entries(page: Page): Locator {
    return page.getByRole("list", { name: text.reading.entries, exact: true }).getByRole("listitem");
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
    "AC-interface-33 AC-interface-34 AC-thesis-threads-10: an entry opens its thread, is read after it, comes back when the thread grows, and an empty list says so",
    SOLO,
    async ({ page }) => {
        await page.clock.install();
        const told = await story(page, "Skup akcji");
        await page.goto("/");
        const shown = entry(page, told.ticker, told.title);
        await expect(shown).toContainText(told.summary);
        const before = (await unread(page)).length;
        await expect(barLink(page)).toHaveText(counted(before));

        await shown.getByRole("link", { name: told.title, exact: true }).click();

        await expect(page).toHaveURL(`/spolki/${told.ticker}?zakladka=watki#watek-${String(told.thread)}`);
        await expect(threadsRegion(page).getByRole("article", { name: told.title, exact: true })).toBeInViewport();
        await expect(barLink(page)).toHaveText(counted(before - 1));
        await barLink(page).click();
        await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();
        await expect(shown).toHaveCount(0);

        const next = await happened(page, told.ticker, "Druga transza skupu");
        await judged(page, next, "supports", first(told));
        await done(page, "extend-thread", { thread: told.thread, event: next, summary: "Spółka skupiła połowę planu." });
        await nextRefresh(page);
        await expect(shown).toContainText("Spółka skupiła połowę planu.");

        await readEverything(page);
        await nextRefresh(page);
        await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();
        await expect(barLink(page)).toHaveText(counted(0));
    },
);

test("AC-thesis-threads-37: an entry tells every change since you last read it, the three newest at most, and noise brings no thread back", async ({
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
    await done(page, "assign-verdict", {
        event: outside,
        verdict: "outside-thesis",
        reason: "Nowe zagrożenie.",
        proposal: draft("Konkurent nie przejmie klientów"),
    });
    const rival = await threaded(page, told.ticker, outside, "Konkurent", "Konkurent ogłosił wejście.", null);
    await done(page, "mark-as-read", { kind: "thread", id: rival }, OWNER);
    const rumour = await happened(page, told.ticker, "Plotka o konkurencie");
    await done(page, "assign-verdict", {
        event: rumour,
        verdict: "outside-thesis",
        reason: "Może zagrozić.",
        proposal: draft("Konkurent nie obniży cen"),
    });
    await done(page, "extend-thread", { thread: rival, event: rumour, summary: "Krąży plotka o cenach konkurenta." });
    await done(page, "assign-verdict", { event: rumour, verdict: "noise", reason: "To jednak szum." }, OWNER);

    await page.goto("/");
    const shown = entry(page, told.ticker, told.title);
    await expect(shown).toContainText(`${text.reading.sinceRead} ${changes.slice(1).join(" ")}`);
    await expect(shown).not.toContainText(changes[0] ?? "");
    await expect(shown).not.toContainText(told.summary);
    await expect(shown).toContainText(text.reading.earlierChanges(1));
    await expect(entry(page, told.ticker, "Konkurent")).toHaveCount(0);

    const price = await happened(page, told.ticker, "Konkurent obniżył ceny");
    await done(page, "assign-verdict", {
        event: price,
        verdict: "outside-thesis",
        reason: "Zagraża marży.",
        proposal: draft("Marża przetrwa obniżkę konkurenta"),
    });
    await done(page, "extend-thread", { thread: rival, event: price, summary: "Konkurent obniżył ceny o 10%." });
    const launch = await happened(page, told.ticker, "Nowa linia produktów");
    await judged(page, launch, "supports", second(told));
    const unseenSummary = "Spółka pokazała nową linię produktów.";
    await threaded(page, told.ticker, launch, "Nowa linia produktów", unseenSummary, second(told));

    await page.goto("/");
    const rivalShown = entry(page, told.ticker, "Konkurent");
    await expect(rivalShown).toContainText(`${text.reading.sinceRead} Konkurent obniżył ceny o 10%.`);
    await expect(rivalShown).not.toContainText("Krąży plotka o cenach konkurenta.");
    const unseenShown = entry(page, told.ticker, "Nowa linia produktów");
    await expect(unseenShown).toContainText(unseenSummary);
    await expect(unseenShown).not.toContainText(text.reading.sinceRead);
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
    await page.goto(`/spolki/${told.ticker}?zakladka=watki`);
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
            ...(verdict === "outside-thesis" ? { proposal: draft(`Założenie z ${title}`) } : {}),
        });
        const key = String(assumption);
        const thread = opened.get(key);
        if (thread === undefined) {
            await done(page, "open-thread", {
                event,
                title: `Wątek ${key}`,
                summary: `Początek: ${title}.`,
                ...(assumption === null ? {} : { assumption }),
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

    await page.goto(`/spolki/${company.ticker}?zakladka=watki`);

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

test("AC-thesis-threads-19 AC-living-thesis-18 AC-interface-39 AC-interface-35: an event important outside the thesis becomes a proposal you accept on the list, and the entry goes", async ({
    page,
}) => {
    const company = await covered(page);
    const rival = await happened(page, company.ticker, "Konkurent wchodzi w abonament", "competition");
    const claim = "Klienci nie przechodzą do konkurenta";
    await done(page, "assign-verdict", {
        event: rival,
        verdict: "outside-thesis",
        proposal: draft(claim),
        reason: "Żadne założenie nie obejmuje konkurencji.",
    });
    await page.goto(`/spolki/${company.ticker}`);
    const thesis = page.getByRole("region", { name: text.thesis.title, exact: true });
    const proposal = thesis.getByRole("article", { name: text.reading.proposal, exact: true });
    await expect(proposal).toContainText(claim);
    await expect(proposal.getByRole("button", { name: text.buttons.accept, exact: true })).toBeVisible();

    await page.goto("/");
    const shown = entry(page, company.ticker, text.reading.proposal);
    await expect(shown).toContainText(claim);
    await shown.getByRole("button", { name: text.buttons.accept, exact: true }).click();

    await expect(shown).toHaveCount(0);
    await page.goto(`/spolki/${company.ticker}`);
    await expect(
        thesis.getByRole("list", { name: text.thesis.assumptions, exact: true }).getByRole("listitem", { name: claim, exact: true }),
    ).toBeVisible();
    await expect(proposal).toHaveCount(0);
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
    await done(page, "assign-verdict", {
        event,
        verdict: "outside-thesis",
        proposal: draft(claim),
        reason: "Żadne założenie tego nie obejmuje.",
    });
    const thread = await threaded(page, company.ticker, event, title, `Początek: ${title.toLowerCase()}.`, null);
    const thesis = (await (await page.request.get(`/api/companies/${company.ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    return { ...company, thread, title, claim, proposal: thesis.proposals[0]?.id ?? 0 };
}

test("AC-thesis-threads-25: a thread says what it belongs to, an assumption or a thesis proposal, and none opens outside the thesis without a waiting proposal", async ({
    page,
}) => {
    const told = await outside(page, "Konkurent tnie ceny");
    const event = await happened(page, told.ticker, "Spadek ceny abonamentu");
    await judged(page, event, "pressures", first(told));
    await threaded(page, told.ticker, event, "Spadek ceny abonamentu", "Spółka obniżyła cenę.", first(told));

    await page.goto(`/spolki/${told.ticker}?zakladka=watki`);
    const pinned = threadsRegion(page).getByRole("article", { name: told.title, exact: true });
    await expect(pinned).toContainText(text.threads.pinnedProposal(text.thesis.edits.add(told.claim)));
    await expect(threadsRegion(page).getByRole("article", { name: "Spadek ceny abonamentu", exact: true })).toContainText(
        text.threads.assumption(told.assumptions[0]?.claim ?? "", text.thesis.states["under-pressure"]),
    );
    await page.goto("/");
    await expect(entry(page, told.ticker, told.title)).toContainText(text.threads.proposal);

    const late = await happened(page, told.ticker, "Drugi konkurent", "competition");
    await done(page, "assign-verdict", { event: late, verdict: "outside-thesis", proposal: draft("Inne założenie"), reason: "Poza tezą." });
    const thesis = (await (await page.request.get(`/api/companies/${told.ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
    const second = thesis.proposals.find((one) => String(one.id) !== String(told.proposal))?.id ?? 0;
    await done(page, "reject-proposal", { proposal: second }, OWNER);
    const refused = await act(page, "open-thread", { event: late, title: "Drugi konkurent", summary: "Wszedł na rynek." });
    expect(refused.status()).toBe(422);
    expect(((await refused.json()) as { code: Schemas["ActionRefusal"] }).code).toBe("proposal-unknown");
});

test("AC-thesis-threads-26: accepting a proposal moves its thread to the assumption it added, rejecting closes the thread as noise and Claude can reopen it", async ({
    page,
}) => {
    const accepted = await outside(page, "Konkurent wchodzi w chmurę");
    await page.goto("/");
    await entry(page, accepted.ticker, accepted.title).getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect(entry(page, accepted.ticker, accepted.title)).toHaveCount(0);
    await page.goto(`/spolki/${accepted.ticker}?zakladka=watki`);
    await expect(threadsRegion(page).getByRole("article", { name: accepted.title, exact: true })).toContainText(
        text.threads.assumption(accepted.claim, text.thesis.states.holds),
    );

    const rejected = await outside(page, "Konkurent kupuje dostawcę");
    await page.goto("/");
    await entry(page, rejected.ticker, rejected.title).getByRole("button", { name: text.buttons.reject, exact: true }).click();
    await expect(entry(page, rejected.ticker, rejected.title)).toHaveCount(0);
    await page.goto(`/spolki/${rejected.ticker}?zakladka=watki`);
    const thread = threadsRegion(page).getByRole("article", { name: rejected.title, exact: true });
    await expect(thread).toHaveCount(0);
    expect((await threadsOf(page, rejected.ticker)).threads[0]?.closedAs).toBe("noise");

    await callTool("reopen-thread", { ownerAsked: true, input: { thread: rejected.thread } });
    await page.reload();
    await expect(thread).toContainText(text.threads.proposal);
});

test(
    "AC-interface-36 AC-interface-38: j moves on and marks the entry read, Cofnij puts it back, k goes up, Enter opens and Esc returns",
    SOLO,
    async ({ page }) => {
        await readEverything(page);
        const company = await covered(page);
        for (const title of ["Pierwszy kontrakt", "Drugi kontrakt", "Trzeci kontrakt"]) {
            const event = await happened(page, company.ticker, title, "contract");
            await judged(page, event, "supports", first(company));
            await threaded(page, company.ticker, event, title, `${title} podpisany.`, first(company));
        }
        await page.goto("/");
        const one = entry(page, company.ticker, "Pierwszy kontrakt");
        const two = entry(page, company.ticker, "Drugi kontrakt");
        const three = entry(page, company.ticker, "Trzeci kontrakt");
        await expect(entries(page)).toHaveCount(3);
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

        await expect(page).toHaveURL(new RegExp(`/spolki/${company.ticker}\\?zakladka=watki#watek-\\d+$`, "u"));
        await expect(threadsRegion(page).getByRole("article", { name: "Drugi kontrakt", exact: true })).toBeVisible();
        await page.keyboard.press("Escape");
        await expect(page).toHaveURL("/");
        await expect(one).toBeVisible();
        await expect(entries(page)).toHaveCount(1);
    },
);

test("AC-interface-37 AC-thesis-threads-12 AC-interface-35: closing as noise takes the entry off, Cofnij in its place reopens it, and later news does not reopen it", async ({
    page,
}) => {
    const told = await story(page, "Plotka o przejęciu");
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
    await page.goto(`/spolki/${told.ticker}?zakladka=watki`);
    await expect(threadsRegion(page)).toContainText(text.threads.empty);
});

test("AC-interface-40: the company page has three tabs under a fixed header, opens on the overview, counts the unread threads, and an empty part says in one sentence what is missing", async ({
    page,
}) => {
    const company = await covered(page);
    const told = await story(page, "Nowy dostawca chipów");

    await page.goto(`/spolki/${company.ticker}`);

    const tabs = page.getByRole("tablist", { name: text.companies.tabs, exact: true }).getByRole("tab");
    await expect(tabs).toHaveText([text.companies.tabNames.overview, text.companies.tabNames.threads, text.companies.tabNames.knowledge]);
    await expect(tabs.first()).toHaveAttribute("aria-selected", "true");
    await expect(page.getByRole("heading", { level: 1, name: company.ticker, exact: true })).toBeVisible();
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();
    await expect(page.getByRole("tabpanel").getByRole("heading", { name: text.thesis.title, exact: true })).toBeVisible();
    await tabs.nth(1).click();
    await expect(threadsRegion(page).getByText(text.threads.empty, { exact: true })).toBeVisible();
    await tabs.nth(2).click();
    await expect(page.getByRole("tabpanel").getByRole("heading", { name: "Wiedza", exact: true })).toBeVisible();
    await expect(page.getByRole("tabpanel").getByRole("heading", { name: text.journal.title, exact: true })).toBeVisible();
    await expect(page.getByRole("heading", { level: 1, name: company.ticker })).toBeVisible();

    const seen = await happened(page, told.ticker, "Nowa fabryka");
    await judged(page, seen, "supports", first(told));
    const read = await threaded(page, told.ticker, seen, "Nowa fabryka", "Zarząd ogłosił budowę fabryki.", first(told));
    await done(page, "mark-as-read", { kind: "thread", id: read }, OWNER);
    await page.goto(`/spolki/${told.ticker}`);
    await expect(page.getByRole("tablist", { name: text.companies.tabs, exact: true }).getByRole("tab").nth(1)).toHaveText(
        `${text.companies.tabNames.threads}1`,
    );
});

test("AC-interface-43: an entry an agent adds shows on the open list and in the bar without a reload", SOLO, async ({ page }) => {
    await page.clock.install();
    await readEverything(page);
    const company = await covered(page);
    await page.goto("/");
    await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();

    const event = await happened(page, company.ticker, "Nowy kontrakt rządowy", "contract");
    await judged(page, event, "supports", first(company));
    await threaded(page, company.ticker, event, "Nowy kontrakt rządowy", "Rząd podpisał umowę na pięć lat.", first(company));
    await nextRefresh(page);

    await expect(entry(page, company.ticker, "Nowy kontrakt rządowy")).toBeVisible();
    await expect(barLink(page)).toHaveText(counted(1));
});

test(
    "AC-interface-44 AC-interface-45: an entry goes before the server answers, and a refusal brings it back with the reason and the same count",
    SOLO,
    async ({ page }) => {
        const told = await story(page, "Zmiana dostawcy");
        await page.goto("/");
        const shown = entry(page, told.ticker, told.title);
        await expect(shown).toBeVisible();
        const before = await barLink(page).textContent();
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

        await shown.getByRole("button", { name: text.buttons.closeAsNoise, exact: true }).click();

        await expect(shown).toHaveCount(0);
        answer();
        await expect(shown.getByRole("alert")).toHaveText(text.refusals["thread-closed"]);
        await expect(barLink(page)).toHaveText(before ?? "");
    },
);

test("AC-interface-46: the last shown list stays on screen when the server stops answering, with the time it is from", async ({ page }) => {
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
    await expect(page.getByText(/^Brak połączenia, stan z \d\d:\d\d\.$/u)).toBeVisible({ timeout: 15_000 });
    await expect(shown).toBeVisible();
});

test("AC-ontology-actions-13: Claude reads the same threads and reading list the screens show", async ({ page }) => {
    const told = await story(page, "Kontrakt z armią");

    const threads = await callTool<Schemas["CompanyThreads"]>("company-threads", { ticker: told.ticker });
    const list = await callTool<Schemas["ReadingEntry"][]>("reading-list", {});

    const read = threads.threads[0];
    const listed = list.find((one) => one.kind === "thread" && String(one.id) === String(told.thread));
    expect(read?.title).toBe(told.title);
    expect(listed?.thread?.changes).toEqual([told.summary]);
    await page.goto("/");
    await expect(entry(page, told.ticker, listed?.thread?.title ?? "")).toContainText(listed?.thread?.changes.join(" ") ?? "");
    await page.goto(`/spolki/${told.ticker}?zakladka=watki`);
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
    await page.goto(`/spolki/${company.ticker}?zakladka=watki`);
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

    await judged(page, deal, "breaks", first(company), OWNER, "Kontrakt okazał się jednorazowy.");
    await nextRefresh(page);

    await expect(timelineOf(growth)).toContainText(text.threads.verdicts.breaks);
    await expect(timelineOf(margin)).toContainText(text.threads.verdicts.pressures);
    const judgements = (await historyOf(page)).filter({ hasText: text.journal.actions["assign-verdict"] });
    await expect(judgements).toHaveCount(3);
    await expect(judgements.first()).toContainText(text.journal.actors.owner);
});

test("AC-thesis-threads-17: your correction of a verdict takes back what the old one did to the assumption and the rethink mark, and the history shows both steps", async ({
    page,
}) => {
    await page.clock.install();
    const company = await covered(page);
    const slower = await happened(page, company.ticker, "Słabszy kwartał abonamentu", "results");
    const lost = await happened(page, company.ticker, "Odejście dużego klienta", "contract");
    await judged(page, slower, "pressures", first(company), AGENT, "Abonament rósł wolniej.");
    await judged(page, lost, "breaks", first(company), AGENT, "Klient odszedł do konkurenta.");
    await page.goto(`/spolki/${company.ticker}`);
    const thesis = page.getByRole("region", { name: text.thesis.title, exact: true });
    const growth = thesis
        .getByRole("list", { name: text.thesis.assumptions, exact: true })
        .getByRole("listitem", { name: "Abonament rośnie szybciej niż sprzęt", exact: true });
    const mark = page.getByText(text.thesis.rethink, { exact: true });
    const stateOf = (state: Schemas["AssumptionState"]) =>
        new RegExp(`^Abonament rośnie szybciej niż sprzęt${text.thesis.kinds["must-happen"]}${text.thesis.states[state]}`, "u");
    await expect(growth).toContainText(stateOf("broken"));
    await expect(mark).toBeVisible();

    await judged(page, lost, "supports", first(company), OWNER, "Klient tylko zmienił umowę na abonament.");
    await nextRefresh(page);

    await expect(growth).toContainText(stateOf("under-pressure"));
    await expect(mark).toHaveCount(0);
    const judgements = (await historyOf(page)).filter({ hasText: text.journal.actions["assign-verdict"] });
    await expect(judgements).toHaveCount(3);
    const wording = (verdict: Schemas["VerdictKind"]) =>
        text.journal.changed(text.journal.actions["assign-verdict"], `Odejście dużego klienta: ${text.threads.verdicts[verdict]}`);
    await expect(judgements.first()).toContainText(text.journal.actors.owner);
    await expect(judgements.first()).toContainText(wording("supports"));
    await expect(judgements.nth(1)).toContainText(text.journal.actors.agent);
    await expect(judgements.nth(1)).toContainText(wording("breaks"));
});

const WHERE_THREADS_ARE: Record<ScreenName, string> = { "reading-list": "", followed: "", company: "?zakladka=watki" };

test("AC-interface-48: on every screen that lists threads, an unread thread has the dot and a bold title and a read one a normal, muted title", async ({
    page,
}) => {
    const told = await story(page, "Nowa fabryka");
    const other = await happened(page, told.ticker, "Druga fabryka");
    await judged(page, other, "supports", second(told));
    const read = await threaded(page, told.ticker, other, "Druga fabryka", "Zarząd ogłosił drugą fabrykę.", second(told));
    await done(page, "mark-as-read", { kind: "thread", id: read }, OWNER);
    const unread = new Map((await threadsOf(page, told.ticker)).threads.map((thread) => [String(thread.id), thread.unread]));
    const seen = new Set<boolean>();

    const listsNoThreads: ScreenName[] = ["followed"];
    const listingThreads = (Object.keys(SCREENS) as ScreenName[]).filter((screen) => !listsNoThreads.includes(screen));

    for (const screen of listingThreads) {
        await page.goto(`${SCREENS[screen].replace(":ticker", told.ticker)}${WHERE_THREADS_ARE[screen]}`);
        const listed = page.locator("[data-thread]");
        await expect(listed.first()).toBeVisible();
        let checked = 0;
        for (const shown of await listed.all()) {
            const isUnread = unread.get((await shown.getAttribute("data-thread")) ?? "");
            if (isUnread === undefined) continue;
            checked += 1;
            seen.add(isUnread);
            await expect(shown.getByText(text.threads.unread, { exact: true })).toHaveCount(isUnread ? 1 : 0);
            await expect(shown).toHaveCSS("font-weight", isUnread ? "600" : "400");
        }
        expect(checked, screen).toBeGreaterThan(0);
    }
    expect([...seen].sort()).toEqual([false, true]);
});

test("AC-ontology-actions-17: the state change your breaking verdict causes is carried out on your behalf, beside your own verdict in the history", async ({
    page,
}) => {
    const company = await covered(page);
    const lost = await happened(page, company.ticker, "Utrata kontraktu rządowego", "contract");

    await judged(page, lost, "breaks", first(company), OWNER, "Rząd zerwał umowę abonamentową.");
    await page.goto(`/spolki/${company.ticker}`);

    const growth = page
        .getByRole("region", { name: text.thesis.title, exact: true })
        .getByRole("list", { name: text.thesis.assumptions, exact: true })
        .getByRole("listitem", { name: "Abonament rośnie szybciej niż sprzęt", exact: true });
    await expect(growth).toContainText(
        new RegExp(`^Abonament rośnie szybciej niż sprzęt${text.thesis.kinds["must-happen"]}${text.thesis.states.broken}`, "u"),
    );
    const history = await historyOf(page);
    const verdict = history.filter({ hasText: text.journal.actions["assign-verdict"] });
    const state = history.filter({ hasText: text.journal.actions["change-assumption-state"] });
    await expect(verdict).toHaveCount(1);
    await expect(verdict).toContainText(text.journal.actors.owner);
    await expect(state).toHaveCount(1);
    await expect(state).toContainText(text.journal.actors["owner-via-agent"]);
    await expect(state).not.toContainText(text.journal.actors.owner);
});

test("AC-living-thesis-17: rewording an assumption keeps its threads, which show the new wording", async ({ page }) => {
    const told = await story(page, "Wzrost abonamentu");

    await done(
        page,
        "change-thesis",
        {
            company: told.ticker,
            assumptions: [{ change: "reword", assumption: first(told), draft: draft("Abonament rośnie dwa razy szybciej") }],
        },
        OWNER,
    );

    await page.goto(`/spolki/${told.ticker}?zakladka=watki`);
    const thread = threadsRegion(page).getByRole("article", { name: told.title, exact: true });
    await expect(thread).toContainText("Abonament rośnie dwa razy szybciej");
    await expect(timelineOf(thread)).toHaveCount(1);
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
    await expect(page.getByText(/^1 spółka sprawdzona dziś o \d\d:\d\d\.$/u)).toBeVisible();
    const unchecked = page.getByRole("list", { name: text.reading.unchecked, exact: true }).getByRole("listitem");
    await expect(unchecked).toHaveCount(2);
    await expect(unchecked.filter({ hasText: "STLE" })).toContainText(/niesprawdzona od .+ o \d\d:\d\d/u);
    await expect(unchecked.filter({ hasText: "NEVR" })).toContainText(text.reading.neverChecked);
    await unchecked.filter({ hasText: "NEVR" }).getByRole("link", { name: "Nowa", exact: true }).click();
    await expect(page).toHaveURL("/spolki/NEVR");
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

    await expect(page.getByText("Od rana sprawdzono 2 z 3 spółek.", { exact: true })).toBeVisible();

    checks = [check("MRNA", true), check("MRNB", true), check("MRNC", true)];
    await page.reload();

    await expect(page.getByRole("heading", { name: text.reading.title, exact: true })).toBeVisible();
    await expect(page.getByText(/^Od rana sprawdzono/u)).toHaveCount(0);
});
