import { Alert, Anchor, Badge, Button, cn, formatTime, Tooltip } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { ScanSearch } from "lucide-react";

import { useNow } from "../api/clock";
import { when } from "../screen/when";
import { text } from "../text/text";
import { checksQuery, type CompanyCheck, type ResearchAnswer, type ResearchFailure, researchQuery, type ResearchRun } from "./api";
import { type CompanyEvent, type CompanyKnowledge, emptyFields } from "./knowledge";
import { companyPath } from "../screen/screens";

const { research } = text;
const ENDED = new Intl.DateTimeFormat(text.locale, { dateStyle: "medium", timeStyle: "short" });

export function useResearch(ticker: string) {
    const runs = useQuery(researchQuery).data;
    const check = useQuery(checksQuery).data?.find((one) => one.ticker === ticker);
    return { run: runs?.find((one) => one.ticker === ticker), runsKnown: runs !== undefined, check };
}

type Research = ReturnType<typeof useResearch>;

function ResearchIcon({ className }: { className: string }) {
    return <ScanSearch aria-hidden className={cn("motion-safe:animate-pulse", className)} />;
}

export function ResearchMark() {
    const tickers = (useQuery(researchQuery).data ?? []).filter((run) => run.state.kind === "running").map((run) => run.ticker);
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

export function ResearchRunning({ research: { run } }: { research: Research }) {
    if (run?.state.kind !== "running") return null;
    return (
        <Badge variant="warning" className="gap-1.5 tracking-normal normal-case">
            <ResearchIcon className="size-3.5" />
            {research.running(formatTime(run.startedAt))}
        </Badge>
    );
}

function Failed({ failure, check }: { failure: ResearchFailure; check: CompanyCheck | undefined }) {
    const reason = research.failures[failure];
    const now = useNow();
    if (check === undefined) return <Alert variant="destructive">{research.failed(reason)}</Alert>;
    if (now === undefined) return null;
    return <Alert variant="destructive">{research.failedRetry(reason, when(check.nextCheckAt, now))}</Alert>;
}

function Finished({ run, endedAt, known, events }: { run: ResearchRun; endedAt: string; known: CompanyKnowledge; events: CompanyEvent[] }) {
    return (
        <div className="flex flex-col gap-2 text-muted-foreground">
            <p>
                {research.finished(
                    ENDED.format(new Date(endedAt)),
                    Number(run.facts),
                    Number(run.events),
                    Number(run.documents),
                    emptyFields(known, events),
                )}
            </p>
            <Questions run={run} />
        </div>
    );
}

function asked(question: ResearchAnswer): string {
    return research.questionKinds[question.kind](question.subject ?? "");
}

function searched(run: ResearchRun): string {
    return run.searchUnavailable ? research.searchUnavailable(Number(run.searches)) : research.searches(Number(run.searches));
}

function Questions({ run }: { run: ResearchRun }) {
    if (run.questions.length === 0) return <p>{searched(run)}</p>;
    const found = run.questions.filter((question) => question.found);
    return (
        <>
            <p>
                {research.news(Number(run.news))} {searched(run)} {research.questions(run.questions.length, found.length)}
            </p>
            {found.length > 0 && (
                <ul aria-label={research.questions(run.questions.length, found.length)} className="flex flex-col gap-1">
                    {found.map((question, index) => (
                        <li key={index}>
                            <span className="text-foreground">{asked(question)}</span> {question.answer}
                        </li>
                    ))}
                </ul>
            )}
            <details className="text-sm">
                <summary className="cursor-pointer">{research.allQuestions}</summary>
                <ul aria-label={research.allQuestions} className="mt-1 flex flex-col gap-1">
                    {run.questions.map((question, index) => (
                        <li key={index} className="flex flex-wrap items-baseline gap-x-2">
                            <Badge variant={question.found ? "warning" : "neutral"}>
                                {question.found ? research.foundMark : research.nothingMark}
                            </Badge>
                            <span>{asked(question)}</span>
                            {question.answer !== null && <span>{question.answer}</span>}
                        </li>
                    ))}
                </ul>
            </details>
        </>
    );
}

export function ResearchStatus({
    research: { run, check },
    known,
    events,
}: {
    research: Research;
    known: CompanyKnowledge;
    events: CompanyEvent[];
}) {
    switch (run?.state.kind) {
        case undefined:
        case "running":
            return null;
        case "failed":
            return <Failed failure={run.state.failure} check={check} />;
        case "finished":
            return <Finished run={run} endedAt={run.state.endedAt} known={known} events={events} />;
    }
}
