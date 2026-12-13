import { type DefaultParams, matchRoute, type useRouter } from "wouter";

export const SCREENS = {
    "reading-list": "/",
    followed: "/spolki",
    company: "/spolki/:ticker",
} as const;

export type ScreenName = keyof typeof SCREENS;

export function openScreen(
    parser: ReturnType<typeof useRouter>["parser"],
    pathname: string,
): { name: ScreenName; params: DefaultParams } | null {
    for (const name of Object.keys(SCREENS) as ScreenName[]) {
        const [matched, params] = matchRoute(parser, SCREENS[name], pathname);
        if (matched) return { name, params };
    }
    return null;
}

export const COMPANY_ANCHORS = {
    thread: (id: number | string) => `watek-${String(id)}`,
    proposal: (id: number | string) => `propozycja-${String(id)}`,
    research: "badanie",
} as const;

export const COMPANY_TABS = ["overview", "threads", "knowledge", "flags"] as const;
export type CompanyTab = (typeof COMPANY_TABS)[number];
export const THREADS_VIEWS = ["list", "chart"] as const;
type ThreadsView = (typeof THREADS_VIEWS)[number];

const TAB_PARAM = "zakladka";
const VIEW_PARAM = "widok";

const TAB_WORDS: Record<CompanyTab, string> = { overview: "przeglad", threads: "watki", knowledge: "wiedza", flags: "flagi" };
const VIEW_WORDS: Record<ThreadsView, string> = { list: "lista", chart: "wykres" };

function fromWord<T extends string>(words: Record<T, string>, word: string | null, fallback: T): T {
    const found = (Object.keys(words) as T[]).find((key) => words[key] === word);
    return found ?? fallback;
}

export function firstFilled(filled: Record<CompanyTab, boolean>): CompanyTab {
    return COMPANY_TABS.find((tab) => filled[tab]) ?? "overview";
}

export function tabOf(params: URLSearchParams, filled: Record<CompanyTab, boolean>, opened: CompanyTab): CompanyTab {
    const fallback = filled[opened] ? opened : firstFilled(filled);
    const chosen = fromWord(TAB_WORDS, params.get(TAB_PARAM), fallback);
    return filled[chosen] ? chosen : fallback;
}

export function viewOf(params: URLSearchParams): ThreadsView {
    return fromWord(VIEW_WORDS, params.get(VIEW_PARAM), "list");
}

export function withTab(params: URLSearchParams, tab: CompanyTab | null): URLSearchParams {
    const next = new URLSearchParams(params);
    if (tab === null) next.delete(TAB_PARAM);
    else next.set(TAB_PARAM, TAB_WORDS[tab]);
    return next;
}

export function withView(params: URLSearchParams, view: ThreadsView): URLSearchParams {
    const next = new URLSearchParams(params);
    if (view === "list") next.delete(VIEW_PARAM);
    else next.set(VIEW_PARAM, VIEW_WORDS[view]);
    return next;
}

function tabQuery(tab: CompanyTab | null): string {
    const query = withTab(new URLSearchParams(), tab).toString();
    return query === "" ? "" : `?${query}`;
}

export function companyPath(ticker: string, tab: CompanyTab | null = null, anchor: string | null = null): string {
    return `/spolki/${encodeURIComponent(ticker)}${tabQuery(tab)}${anchor === null ? "" : `#${anchor}`}`;
}

export function knowledgeHref(anchor: string): string {
    return `${tabQuery("knowledge")}#${anchor}`;
}
