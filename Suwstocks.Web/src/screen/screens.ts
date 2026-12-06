export const SCREENS = {
    "reading-list": "/",
    company: "/spolki/:ticker",
} as const;

export type ScreenName = keyof typeof SCREENS;

export const COMPANY_ANCHORS = {
    thread: (id: number | string) => `watek-${String(id)}`,
    proposal: (id: number | string) => `propozycja-${String(id)}`,
    research: "badanie",
} as const;
