import { AppTitle, ErrorBoundary, ErrorScreen, LinkProvider } from "@maniumek/suwfrontkit";
import type { ReactNode } from "react";
import { type DefaultParams, Redirect, useLocation, useRouter } from "wouter";

import { CallScreen } from "./companies/CallScreen";
import { CompanyScreen } from "./companies/CompanyScreen";
import { ConsensusScreen } from "./companies/ConsensusScreen";
import { DebugPanel } from "./companies/DebugPanel";
import { FollowedScreen } from "./companies/FollowedScreen";
import { ReadingListScreen } from "./reading/ReadingListScreen";
import { openScreen, type ScreenName } from "./screen/screens";
import { text } from "./text/text";
import { TopBar } from "./TopBar";

const VIEWS: Record<ScreenName, (params: DefaultParams) => ReactNode> = {
    "reading-list": () => <ReadingListScreen />,
    followed: () => <FollowedScreen />,
    company: (params) => <CompanyScreen ticker={params["ticker"] ?? ""} />,
    call: (params) => <CallScreen ticker={params["ticker"] ?? ""} quarter={params["quarter"] ?? ""} />,
    consensus: (params) => <ConsensusScreen ticker={params["ticker"] ?? ""} day={params["day"] ?? ""} />,
};

export function App() {
    const [pathname, navigate] = useLocation();
    const open = openScreen(useRouter().parser, pathname);
    if (open === null) return <Redirect to="/" replace />;

    return (
        <AppTitle value={text.app.name}>
            <LinkProvider navigate={navigate}>
                <TopBar screen={open.name} />
                <main className="mx-auto box-content max-w-reading p-8">
                    <ErrorBoundary
                        key={pathname}
                        fallback={({ retry }) => (
                            <ErrorScreen error={text.app.crashed} title={text.app.failed} onRetry={retry} retryLabel={text.buttons.retry} />
                        )}
                    >
                        {VIEWS[open.name](open.params)}
                    </ErrorBoundary>
                </main>
                <DebugPanel
                    key={open.params["ticker"] ?? open.name}
                    ticker={open.name === "company" ? (open.params["ticker"] ?? "") : null}
                />
            </LinkProvider>
        </AppTitle>
    );
}
