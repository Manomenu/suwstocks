import { type DefaultParams, matchRoute, type useRouter } from "wouter";

export const SCREENS = {
    "reading-list": "/",
    followed: "/spolki",
    company: "/spolki/:ticker",
    chart: "/spolki/:ticker/wykres",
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
