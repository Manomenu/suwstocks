import { Badge, formatDate } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";

import { text } from "../text/text";
import { type BasicsAnswer, basicsListQuery, basicsQuery, type BasicsSummary, type CompanyBasics } from "./api";
import { basicsSummary, figuresOf, scaleOf, sourceOf } from "./basics";

const { basics } = text;

function verdictVariant(verdict: BasicsAnswer["verdict"]): "neutral" | "warning" | "danger" {
    switch (verdict) {
        case "no-flag":
            return "neutral";
        case "no-data":
            return "warning";
        case "flag":
            return "danger";
    }
}

function Scale({ answer }: { answer: BasicsAnswer }) {
    if (answer.position === null) return null;
    const position = Number(answer.position);
    return (
        <>
            <span aria-hidden className="relative inline-block h-2 w-32 rounded-full bg-muted">
                <span
                    className="absolute inset-y-0 right-0 rounded-r-full bg-destructive/30"
                    style={{ left: `${Number(answer.flagFrom)}%` }}
                />
                <span
                    className="absolute top-1/2 size-3 -translate-x-1/2 -translate-y-1/2 rounded-full bg-foreground"
                    style={{ left: `${position}%` }}
                />
            </span>
            <meter className="sr-only" min={0} max={100} value={position} aria-label={scaleOf(answer)} />
        </>
    );
}

function Answer({ answer }: { answer: BasicsAnswer }) {
    const label = basics.rules[answer.rule];
    return (
        <li aria-label={label} className="flex flex-wrap items-baseline gap-x-3 gap-y-1 border-b border-border py-2 last:border-b-0">
            <span className="w-40 font-medium">{label}</span>
            <Badge variant={verdictVariant(answer.verdict)}>{basics.verdicts[answer.verdict]}</Badge>
            <span>{figuresOf(answer)}</span>
            <Scale answer={answer} />
            <span className="text-sm text-muted-foreground">{sourceOf(answer)}</span>
            {answer.previous !== null && (
                <span className="text-sm text-muted-foreground">{basics.previous(basics.verdicts[answer.previous])}</span>
            )}
        </li>
    );
}

function Checked({ ticker, shown }: { ticker: string; shown: CompanyBasics }) {
    const summary = useQuery(basicsListQuery).data?.find((one) => one.ticker === ticker);
    return (
        <>
            <p className="text-muted-foreground">
                {summary !== undefined && `${basicsSummary(summary)} · `}
                {shown.filing === null
                    ? basics.noReport
                    : basics.afterReport(basics.reportForms[shown.filing.form], formatDate(shown.filing.filedOn))}
            </p>
            <ul aria-label={basics.title} className="flex flex-col">
                {shown.answers.map((answer) => (
                    <Answer key={answer.rule} answer={answer} />
                ))}
            </ul>
        </>
    );
}

export function Basics({ ticker }: { ticker: string }) {
    const shown = useQuery(basicsQuery(ticker)).data;
    if (shown === undefined) return null;
    return (
        <section aria-label={basics.title} className="flex flex-col gap-2">
            <h2 className="text-lg font-semibold">{basics.title}</h2>
            {shown === null ? <p className="text-muted-foreground">{basics.pending}</p> : <Checked ticker={ticker} shown={shown} />}
        </section>
    );
}

export function BasicsMark({ summary }: { summary: BasicsSummary | undefined }) {
    if (summary === undefined) return null;
    return <span className="text-sm text-muted-foreground">{basicsSummary(summary)}</span>;
}
