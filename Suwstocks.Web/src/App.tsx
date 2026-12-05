import { AppTitle, ErrorBoundary, ErrorScreen, LinkProvider } from "@maniumek/suwfrontkit";
import { Redirect, Route, Switch, useLocation } from "wouter";

import { CompanyScreen } from "./companies/CompanyScreen";
import { COMPANY_ROUTE } from "./companies/paths";
import { ReadingListScreen } from "./ReadingListScreen";
import { text } from "./text/text";

export function App() {
    const [pathname, navigate] = useLocation();

    return (
        <AppTitle value={text.app.name}>
            <LinkProvider navigate={navigate}>
                <main className="p-8">
                    <ErrorBoundary
                        key={pathname}
                        fallback={({ error, retry }) => (
                            <ErrorScreen error={error} title={text.app.failed} onRetry={retry} retryLabel={text.app.retry} />
                        )}
                    >
                        <Switch>
                            <Route path="/" component={ReadingListScreen} />
                            <Route path={COMPANY_ROUTE}>{(params) => <CompanyScreen ticker={params.ticker} />}</Route>
                            <Route>
                                <Redirect to="/" replace />
                            </Route>
                        </Switch>
                    </ErrorBoundary>
                </main>
            </LinkProvider>
        </AppTitle>
    );
}
