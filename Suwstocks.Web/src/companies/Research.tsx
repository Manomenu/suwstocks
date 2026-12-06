import { Alert, Anchor, Badge, Button, cn, formatTime, Tooltip } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ScanSearch } from "lucide-react";

import { text } from "../text/text";
import { researchQuery, type ResearchRun, startResearch } from "./api";
import { refusalText } from "./follow";
import { type CompanyEvent, type CompanyKnowledge, emptyFields } from "./knowledge";
import { companyPath } from "./paths";

const { research } = text;
const ENDED = new Intl.DateTimeFormat(text.locale, { dateStyle: "medium", timeStyle: "short" });

export function useResearch(ticker: string) {
    const client = useQueryClient();
    const run = useQuery(researchQuery).data?.find((one) => one.ticker === ticker);
    const start = useMutation({
        mutationFn: () => startResearch(ticker),
        onSettled: () => client.invalidateQueries(),
    });
    return { run, start };
}

type Research = ReturnType<typeof useResearch>;

function isRunning({ run, start }: Research): boolean {
    return start.isPending || run?.state === "running";
}

function ResearchIcon({ className }: { className: string }) {
    return <ScanSearch aria-hidden className={cn("motion-safe:animate-pulse", className)} />;
}

export function ResearchMark() {
    const tickers = (useQuery(researchQuery).data ?? []).filter((run) => run.state === "running").map((run) => run.ticker);
    const [first] = tickers;
    if (first === undefined) return null;
    const label = text.bar.researching(tickers.join(", "));
    return (
        <Tooltip label={label} side="bottom">
            <Button asChild variant="ghost" size="sm" className="text-warning">
                <Anchor href={companyPath(first)} aria-label={label}>
                    <ResearchIcon className="size-4" />
                </Anchor>
            </Button>
        </Tooltip>
    );
}

export function ResearchRunning({ research: shown }: { research: Research }) {
    if (!isRunning(shown)) return null;
    const { run, start } = shown;
    const since = start.isPending || run === undefined ? new Date() : run.startedAt;
    return (
        <Badge variant="warning" className="gap-1.5 tracking-normal normal-case tabular-nums">
            <ResearchIcon className="size-3.5" />
            {research.running(formatTime(since))}
        </Badge>
    );
}

export function ResearchButton({ research: shown }: { research: Research }) {
    const researched = shown.run?.everEnded === true;
    return (
        <Button
            type="button"
            variant={researched ? "outline" : "default"}
            disabled={isRunning(shown)}
            onClick={() => {
                shown.start.mutate();
            }}
        >
            {researched ? text.buttons.researchAgain : text.buttons.research}
        </Button>
    );
}

function Ended({ run, known, events }: { run: ResearchRun; known: CompanyKnowledge; events: CompanyEvent[] }) {
    if (run.failure !== null) return <Alert variant="destructive">{research.failed(research.failures[run.failure])}</Alert>;
    return (
        <p className="text-muted-foreground tabular-nums">
            {research.finished(
                ENDED.format(new Date(run.endedAt ?? run.startedAt)),
                Number(run.facts),
                Number(run.events),
                Number(run.documents),
                emptyFields(known, events),
            )}
        </p>
    );
}

export function ResearchStatus({
    research: shown,
    known,
    events,
}: {
    research: Research;
    known: CompanyKnowledge;
    events: CompanyEvent[];
}) {
    const { run, start } = shown;
    if (start.isError) return <Alert variant="destructive">{refusalText(start.error)}</Alert>;
    if (isRunning(shown) || run === undefined) return null;
    return <Ended run={run} known={known} events={events} />;
}
