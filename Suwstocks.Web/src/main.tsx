import "./index.css";

import { createQueryClient } from "@maniumek/suwfrontkit/query";
import { QueryClientProvider } from "@tanstack/react-query";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";

import { App } from "./App";
import { LIVE_REFRESH_MS } from "./live";

const root = document.getElementById("root");
if (!root) throw new Error("index.html has no #root element");

function logTo(kind: string) {
    return (error: unknown, info: { componentStack?: string | undefined }) => {
        console.error(kind, error, info.componentStack);
    };
}

const queryClient = createQueryClient();
queryClient.setDefaultOptions({ queries: { ...queryClient.getDefaultOptions().queries, refetchInterval: LIVE_REFRESH_MS } });

createRoot(root, {
    onCaughtError: logTo("A screen failed and shows its error:"),
    onUncaughtError: logTo("The app failed outside every error boundary:"),
}).render(
    <StrictMode>
        <QueryClientProvider client={queryClient}>
            <App />
        </QueryClientProvider>
    </StrictMode>,
);
