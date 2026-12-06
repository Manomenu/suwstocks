import { Alert, Anchor, Badge, Button, cn, formatTime, Tooltip } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { ScanSearch } from "lucide-react";

import { when } from "../screen/when";
import { text } from "../text/text";
import { checksQuery, type CompanyCheck, type ResearchAnswer, researchQuery, type ResearchRun } from "./api";
import { type CompanyEvent, type CompanyKnowledge, emptyFields } from "./knowledge";
import { companyPath } from "../screen/screens";

const { research } = text;
const ENDED = new Intl.DateTimeFormat(text.locale, { dateStyle: "medium", timeStyle: "short" });

export function useResearch(ticker: string) {
    const run = useQuery(researchQuery).data?.find((one) => one.ticker === ticker);
    const check = useQuery(checksQuery).data?.find((one) => one.ticker === ticker);
    return { run, check };
}

type Research = ReturnType<typeof useResearch>;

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

export function ResearchRunning({ research: { run } }: { research: Research }) {
    if (run?.state !== "running") return null;
    return (
        <Badge variant="warning" className="gap-1.5 tracking-normal normal-case">
            <ResearchIcon className="size-3.5" />
            {research.running(formatTime(run.startedAt))}
        </Badge>
    );
}

function Failed({ run, check }: { run: ResearchRun; check: CompanyCheck | undefined }) {
    if (run.failure === null) return null;
    const reason = research.failures[run.failure];
    return (
        <Alert variant="destructive">
            {check === undefined ? research.failed(reason) : research.failedRetry(reason, when(check.nextCheckAt))}
        </Alert>
    );
}

function Ended({
    run,
    check,
    known,
    events,
}: {
    run: ResearchRun;
    check: CompanyCheck | undefined;
    known: CompanyKnowledge;
    events: CompanyEvent[];
}) {
    if (run.failure !== null) return <Failed run={run} check={check} />;
    return (
        <div className="flex flex-col gap-2 text-muted-foreground">
            <p>
                {research.finished(
                    ENDED.format(new Date(run.endedAt ?? run.startedAt)),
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

function Questions({ run }: { run: ResearchRun }) {
    if (run.questions.length === 0) return <p>{research.searches(Number(run.searches))}</p>;
    const found = run.questions.filter((question) => question.found);
    return (
        <>
            <p>
                {research.news(Number(run.news))} {research.searches(Number(run.searches))}{" "}
                {research.questions(run.questions.length, found.length)}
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
    if (run === undefined || run.state === "running") return null;
    return <Ended run={run} check={check} known={known} events={events} />;
}
