import { readFileSync } from "node:fs";
import path from "node:path";

import { expect, type Locator, type Page, type Route, test } from "@playwright/test";

import { SCREENS, type ScreenName } from "./screen/screens";
import { technicalWordsIn } from "./text/technicalWords";
import { text } from "./text/text";
import { journalWithoutResearch } from "../e2e/history";
import { EVIDENCE, follow, followNothing, readEverything } from "../e2e/actions";
import { nextRefresh } from "../e2e/live";
import { RESEARCH, SOLO } from "../e2e/tags";

const SCREEN_NAMES = Object.keys(SCREENS) as ScreenName[];

function letters(length: number, from = "A", to = "Z"): string {
    const first = from.charCodeAt(0);
    const span = to.charCodeAt(0) - first + 1;
    return Array.from({ length }, () => String.fromCharCode(first + Math.floor(Math.random() * span))).join("");
}

function freshTicker(): string {
    return letters(5);
}

async function agent(page: Page, action: string, data: object): Promise<number | string> {
    const response = await page.request.post(`/api/actions/${action}`, { data, headers: { Actor: "agent" } });
    expect(response.ok(), await response.text()).toBe(true);
    return ((await response.json()) as { subject: { id: number | string } | null }).subject?.id ?? 0;
}

async function withEntry(page: Page): Promise<string> {
    const { ticker } = await followed(page);
    const thesis = (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as { assumptions: { id: number | string }[] };
    const assumption = thesis.assumptions[0]?.id ?? 0;
    const event = await agent(page, "record-event", {
        company: ticker,
        kind: "contract",
        title: "Kontrakt na 12 mln USD",
        occurredOn: "2026-11-02",
        source: {
            url: `https://example.com/${freshTicker()}`,
            kind: "announcement",
            title: "Announcement",
            publishedOn: "2026-11-02",
            evidence: EVIDENCE,
        },
    });
    await agent(page, "assign-verdict", { event, verdict: "supports", assumption, reason: "Kontrakt jest abonamentowy." });
    await agent(page, "open-thread", { event, assumption, title: "Kontrakt na 12 mln USD", summary: "Klient kupił abonament na 3 lata." });
    return ticker;
}

async function followed(page: Page, ticker = freshTicker(), name = ticker): Promise<{ ticker: string; name: string }> {
    await follow(page, ticker);
    return { ticker, name };
}

interface Opened {
    path: string;
    readsServer: boolean;
    ready: (page: Page) => Locator;
}

const WITH_DATA: Record<ScreenName, (page: Page) => Promise<Opened>> = {
    "reading-list": async (page) => {
        await withEntry(page);
        return { path: "/", readsServer: true, ready: (shown) => shown.getByRole("list", { name: text.reading.entries, exact: true }) };
    },
    followed: async (page) => {
        const { name } = await followed(page);
        return { path: "/companies", readsServer: true, ready: (shown) => shown.getByRole("link", { name: new RegExp(name, "u") }) };
    },
    company: async (page) => {
        const { ticker, name } = await followed(page);
        return { path: `/companies/${ticker}`, readsServer: true, ready: (shown) => shown.getByRole("heading", { level: 1, name }) };
    },
    call: async (page) => {
        const { ticker } = await followed(page);
        await agent(page, "keep-transcript", {
            company: ticker,
            quarter: "2026Q3",
            url: `https://example.com/${freshTicker()}`,
            statements: [{ speaker: "Ingrid Halvard", role: "CEO", words: "Calibration software grew to a third of our revenue." }],
        });
        return {
            path: `/companies/${ticker}/calls/2026Q3`,
            readsServer: true,
            ready: (shown) => shown.getByRole("list", { name: text.call.statements, exact: true }),
        };
    },
    consensus: async (page) => {
        const { ticker } = await followed(page);
        await agent(page, "keep-consensus", {
            company: ticker,
            readOn: "2026-12-18",
            url: `https://example.com/${freshTicker()}`,
            periods: [{ period: "2027", ends: "2027-12-31", horizon: "fiscal-year", revenueAverage: 512400000, revenueAnalysts: 9 }],
        });
        return {
            path: `/companies/${ticker}/consensus/2026-12-18`,
            readsServer: true,
            ready: (shown) => shown.getByRole("table", { name: text.consensus.revenue, exact: true }),
        };
    },
};

const EMPTY: Record<ScreenName, (page: Page) => Promise<{ path: string; sentence: string }>> = {
    "reading-list": async (page) => {
        await readEverything(page);
        return { path: "/", sentence: text.reading.empty };
    },
    followed: async (page) => {
        await followNothing(page);
        return { path: "/companies", sentence: text.followed.empty };
    },
    company: () => Promise.resolve({ path: `/companies/${freshTicker()}`, sentence: text.companies.unknown }),
    call: () => Promise.resolve({ path: `/companies/${freshTicker()}/calls/2026Q3`, sentence: text.call.unknown }),
    consensus: () => Promise.resolve({ path: `/companies/${freshTicker()}/consensus/2026-12-18`, sentence: text.consensus.unknown }),
};

async function open(page: Page, screen: ScreenName): Promise<Opened> {
    const opened = await WITH_DATA[screen](page);
    await page.goto(opened.path);
    await expect(opened.ready(page)).toBeVisible();
    return opened;
}

function isApi(url: URL): boolean {
    return url.pathname.startsWith("/api/");
}

function isScreenRead(url: string): boolean {
    return new URL(url).pathname !== "/api/research";
}

async function apiCalls(page: Page, handle: (route: Route) => Promise<void>): Promise<string[]> {
    const asked: string[] = [];
    await page.route(isApi, async (route) => {
        asked.push(route.request().url());
        await handle(route);
    });
    return asked;
}

async function holdApi(page: Page): Promise<{ asked: string[]; release: () => void }> {
    let release: () => void = () => undefined;
    const released = new Promise<void>((resolve) => {
        release = resolve;
    });
    const asked = await apiCalls(page, async (route) => {
        await released;
        await route.continue();
    });
    return { asked, release };
}

function contractWords(): string[] {
    const contract = JSON.parse(readFileSync(path.join(import.meta.dirname, "../../contract/openapi.json"), "utf8")) as {
        components: { schemas: Record<string, { enum?: string[] }> };
    };
    const labels = new Set(labelsOf(text).flatMap((label) => label.match(/[\p{L}-]+/gu) ?? []));
    return Object.values(contract.components.schemas)
        .flatMap((schema) => schema.enum ?? [])
        .filter((word) => !labels.has(word));
}

function labelsOf(value: unknown): string[] {
    if (typeof value === "string") return [value];
    if (typeof value === "object" && value !== null) return Object.values(value).flatMap(labelsOf);
    return [];
}

for (const screen of SCREEN_NAMES) {
    test(`AC-thesis-threads-55 ${screen} shows its shape while the server is slow, and says what failed with a retry when it fails`, async ({
        page,
    }) => {
        const opened = await WITH_DATA[screen](page);
        const { asked, release } = await holdApi(page);
        await page.goto(opened.path);
        if (!opened.readsServer) {
            await expect(opened.ready(page)).toBeVisible();
            expect(
                asked.filter(isScreenRead),
                `${screen} now reads the server: set readsServer and let this test prove its loading and error states`,
            ).toEqual([]);
            return;
        }
        await expect.poll(() => asked.length).toBeGreaterThan(0);
        await expect(page.locator("main [aria-busy=true]")).toBeVisible();
        await expect(page.getByRole("status")).toHaveCount(0);
        release();
        await expect(opened.ready(page)).toBeVisible();
        await page.unrouteAll({ behavior: "ignoreErrors" });

        let failing = true;
        await apiCalls(page, async (route) => {
            await (failing ? route.fulfill({ status: 500 }) : route.continue());
        });
        await page.reload();
        await expect(page.getByRole("alert")).toContainText(text.screen.failedReason, { timeout: 15_000 });
        expect(technicalWordsIn(await page.getByRole("alert").innerText())).toEqual([]);
        failing = false;
        await page.getByRole("button", { name: text.buttons.retry }).click();
        await expect(opened.ready(page)).toBeVisible();
    });

    test(`AC-thesis-threads-55 ${screen} says in one sentence what is missing when it is empty`, SOLO, async ({ page }) => {
        const empty = await EMPTY[screen](page);
        await page.goto(empty.path);

        await expect(page.getByText(empty.sentence, { exact: true })).toBeVisible();
    });

    test(`AC-thesis-threads-56 nothing on ${screen} moves when the system asks for reduced motion`, async ({ page }) => {
        await page.emulateMedia({ reducedMotion: "reduce" });
        await open(page, screen);
        await page.keyboard.press("/");
        await page.keyboard.press("Escape");
        await page.keyboard.press("?");
        await expect(page.getByRole("dialog", { name: text.keys.title })).toBeVisible();

        const moving = await page.evaluate(
            () =>
                [...document.querySelectorAll("*")]
                    .map((element) => getComputedStyle(element))
                    .filter(
                        (style) =>
                            style.animationName !== "none" ||
                            style.transitionDuration.split(",").some((duration) => Number.parseFloat(duration) > 0),
                    ).length,
        );
        expect(moving).toBe(0);
    });

    test(`AC-thesis-threads-53 ${screen} shows no raw value of the contract's enums`, async ({ page }) => {
        await open(page, screen);
        const shown = await page.locator("body").innerText();

        for (const word of contractWords()) expect(shown).not.toMatch(new RegExp(`(^|[^\\p{L}-])${word}([^\\p{L}-]|$)`, "u"));
    });
}

test("the last shown company stays on screen when the server stops answering, with the time it is from", SOLO, async ({ page }) => {
    const { name } = await followed(page);
    await readEverything(page);
    await page.goto("/");
    await page.getByLabel(text.bar.goToCompany, { exact: true }).fill(name);
    await page.getByRole("list", { name: text.bar.targets }).getByRole("link").click();
    await expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
    await page.getByRole("link", { name: text.bar.readingList }).click();
    await expect(page.getByText(text.reading.empty, { exact: true })).toBeVisible();
    await page.route(isApi, (route) => route.abort());

    await page.goBack();

    await expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
    await expect(page.getByText(/^No connection, state as of \d\d:\d\d\.$/u)).toBeVisible({ timeout: 15_000 });
    await expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
});

test("a change made elsewhere shows on the open company page without a reload", async ({ page }) => {
    await page.clock.install();
    const { ticker } = await followed(page);
    await page.goto(`/companies/${ticker}`);
    await expect(page.getByText(text.companies.followed, { exact: true })).toBeVisible();

    const response = await page.request.post("/api/actions/stop-following-company", { data: { ticker } });
    expect(response.ok()).toBe(true);
    await nextRefresh(page);

    await expect(page.getByText(text.companies.notFollowed, { exact: true })).toBeVisible();
    expect(await journalWithoutResearch(page, ticker)).toHaveLength(3);
});

test(
    "AC-followed-companies-1 the company field opens with a click or /, finds a company by letters with a gap or a missing letter, and puts an exact ticker first",
    RESEARCH,
    async ({ page }) => {
        const word = "Pellam";
        const gapped = await followed(page, "PLLM", "Pellam Signal Corp.");
        const exact = await followed(page, letters(4, "N", "Z"));
        const looser = await followed(page, `A${exact.ticker}`);
        await page.goto("/");
        const field = page.getByLabel(text.bar.goToCompany, { exact: true });
        const offered = page.getByRole("list", { name: text.bar.targets }).getByRole("link");
        const heading = (name: string) => page.getByRole("heading", { level: 1, name });

        await field.click();
        await expect(offered.filter({ hasText: gapped.ticker })).toBeVisible();
        await page.keyboard.type(`${gapped.ticker.slice(0, 2)}${gapped.ticker.slice(3)}`);
        const found = offered.filter({ hasText: `${gapped.ticker}${gapped.name}` });
        await expect(found).toBeVisible();
        await found.click();
        await expect(heading(gapped.name)).toBeVisible();

        await page.keyboard.press("/");
        await expect(field).toBeFocused();
        await page.keyboard.type(`${word.slice(0, 3)}${word.slice(4)}`.toLowerCase());
        await expect(offered.first()).toHaveText(`${gapped.ticker}${gapped.name}`);
        await page.keyboard.press("Escape");

        await page.keyboard.press("/");
        await page.keyboard.type(exact.ticker.toLowerCase());
        await expect(offered.first()).toHaveText(`${exact.ticker}${exact.name}`);
        await expect(offered.filter({ hasText: looser.ticker })).toBeVisible();
        await page.keyboard.press("Enter");
        await expect(heading(exact.name)).toBeVisible();
    },
);

test("Esc on a company page goes back to the reading list", async ({ page }) => {
    await open(page, "company");

    await page.keyboard.press("Escape");

    await expect(page).toHaveURL("/");
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();
});
