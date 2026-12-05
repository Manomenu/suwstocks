export const SCREENS = {
    "reading-list": "/",
    company: "/spolki/:ticker",
} as const;

export type ScreenName = keyof typeof SCREENS;
