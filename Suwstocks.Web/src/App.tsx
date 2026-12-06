import { AppTitle, ErrorBoundary, ErrorScreen, LinkProvider } from "@maniumek/suwfrontkit";
import type { ReactNode } from "react";
import { type DefaultParams, matchRoute, Redirect, useLocation, useRouter } from "wouter";

import { CompanyScreen } from "./companies/CompanyScreen";
import { ReadingListScreen } from "./reading/ReadingListScreen";
import { SCREENS, type ScreenName } from "./screen/screens";
import { text } from "./text/text";
import { TopBar } from "./TopBar";

const VIEWS: Record<ScreenName, (params: DefaultParams) => ReactNode> = {
    "reading-list": () => <ReadingListScreen />,
    company: (params) => <CompanyScreen ticker={params["ticker"] ?? ""} />,
};

function openScreen(parser: ReturnType<typeof useRouter>["parser"], pathname: string) {
    for (const name of Object.keys(SCREENS) as ScreenName[]) {
        const [matched, params] = matchRoute(parser, SCREENS[name], pathname);
        if (matched) return { name, params };
    }
    return null;
}

export function App() {
    const [pathname, navigate] = useLocation();
    const open = openScreen(useRouter().parser, pathname);
    if (open === null) return <Redirect to="/" replace />;

    return (
        <AppTitle value={text.app.name}>
            <LinkProvider navigate={navigate}>
                <TopBar screen={open.name} />
                <main className="p-8">
                    <ErrorBoundary
                        key={pathname}
                        fallback={({ retry }) => (
                            <ErrorScreen error={text.app.crashed} title={text.app.failed} onRetry={retry} retryLabel={text.buttons.retry} />
                        )}
                    >
                        {VIEWS[open.name](open.params)}
                    </ErrorBoundary>
                </main>
            </LinkProvider>
        </AppTitle>
    );
}
