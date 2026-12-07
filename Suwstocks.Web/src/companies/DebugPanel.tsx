import { Button } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Bug } from "lucide-react";
import { useEffect, useState } from "react";

import { text } from "../text/text";
import { debugQuery, researchAgain } from "./api";
import { useResearch } from "./Research";

function ResearchAgain({ ticker }: { ticker: string }) {
    const client = useQueryClient();
    const running = useResearch(ticker).run?.state.kind === "running";
    const start = useMutation({
        mutationFn: () => researchAgain(ticker),
        onSettled: () => client.invalidateQueries(),
    });
    const waits = running || start.isPending;
    return (
        <li className="flex items-center gap-3">
            <Button type="button" variant="outline" disabled={waits} onClick={() => start.mutate()}>
                {text.buttons.researchAgain}
            </Button>
            <span className="max-w-xs text-sm text-muted-foreground">
                {waits ? text.debug.researching : text.debug.researchAgainHint(ticker)}
            </span>
        </li>
    );
}

export function DebugPanel({ ticker }: { ticker: string | null }) {
    const [open, setOpen] = useState(false);
    const enabled = useQuery(debugQuery).data?.enabled === true;
    useEffect(() => {
        if (!open) return;
        const close = (event: KeyboardEvent) => {
            if (event.key === "Escape") setOpen(false);
        };
        window.addEventListener("keydown", close);
        return () => window.removeEventListener("keydown", close);
    }, [open]);
    if (!enabled) return null;
    return (
        <div className="fixed right-6 bottom-6 z-50 flex flex-col items-end gap-3">
            {open && ticker !== null && (
                <ul
                    aria-label={text.debug.title}
                    className="flex flex-col gap-2 rounded-lg border border-border bg-background p-3 shadow-lg"
                >
                    <ResearchAgain ticker={ticker} />
                </ul>
            )}
            <Button
                type="button"
                aria-label={text.buttons.showDebug}
                aria-expanded={open}
                className="size-12 rounded-full shadow-lg"
                onClick={() => setOpen(!open)}
            >
                <Bug aria-hidden />
            </Button>
        </div>
    );
}
