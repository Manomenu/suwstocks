import { type DefaultParams, matchRoute, type useRouter } from "wouter";

export const SCREENS = {
    "reading-list": "/",
    followed: "/companies",
    company: "/companies/:ticker",
    call: "/companies/:ticker/calls/:quarter",
    consensus: "/companies/:ticker/consensus/:day",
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
    thread: (id: number | string) => `thread-${String(id)}`,
    proposal: (id: number | string) => `proposal-${String(id)}`,
    research: "research",
} as const;

export const COMPANY_TABS = ["overview", "threads", "knowledge", "flags"] as const;
export type CompanyTab = (typeof COMPANY_TABS)[number];
export const THREADS_VIEWS = ["list", "chart"] as const;
type ThreadsView = (typeof THREADS_VIEWS)[number];

const TAB_PARAM = "tab";
const VIEW_PARAM = "view";

function oneOf<T extends string>(words: readonly T[], word: string | null, fallback: T): T {
    return words.find((one) => one === word) ?? fallback;
}

export function firstFilled(filled: Record<CompanyTab, boolean>): CompanyTab {
    return COMPANY_TABS.find((tab) => filled[tab]) ?? "overview";
}

export function tabOf(params: URLSearchParams, filled: Record<CompanyTab, boolean>, opened: CompanyTab): CompanyTab {
    const fallback = filled[opened] ? opened : firstFilled(filled);
    const chosen = oneOf(COMPANY_TABS, params.get(TAB_PARAM), fallback);
    return filled[chosen] ? chosen : fallback;
}

export function viewOf(params: URLSearchParams): ThreadsView {
    return oneOf(THREADS_VIEWS, params.get(VIEW_PARAM), "list");
}

export function withTab(params: URLSearchParams, tab: CompanyTab | null): URLSearchParams {
    const next = new URLSearchParams(params);
    if (tab === null) next.delete(TAB_PARAM);
    else next.set(TAB_PARAM, tab);
    return next;
}

export function withView(params: URLSearchParams, view: ThreadsView): URLSearchParams {
    const next = new URLSearchParams(params);
    if (view === "list") next.delete(VIEW_PARAM);
    else next.set(VIEW_PARAM, view);
    return next;
}

function tabQuery(tab: CompanyTab | null): string {
    const query = withTab(new URLSearchParams(), tab).toString();
    return query === "" ? "" : `?${query}`;
}

export function companyPath(ticker: string, tab: CompanyTab | null = null, anchor: string | null = null): string {
    return `/companies/${encodeURIComponent(ticker)}${tabQuery(tab)}${anchor === null ? "" : `#${anchor}`}`;
}

export function knowledgeHref(anchor: string): string {
    return `${tabQuery("knowledge")}#${anchor}`;
}

export const STATEMENT_ANCHOR = (number: number | string) => `statement-${String(number)}`;

export function callPath(ticker: string, quarter: string, number: number | string): string {
    return `/companies/${encodeURIComponent(ticker)}/calls/${encodeURIComponent(quarter)}#${STATEMENT_ANCHOR(number)}`;
}

export function consensusPath(ticker: string, day: string): string {
    return `/companies/${encodeURIComponent(ticker)}/consensus/${encodeURIComponent(day)}`;
}
