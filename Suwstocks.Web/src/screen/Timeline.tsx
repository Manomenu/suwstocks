import { cn, formatDate } from "@maniumek/suwfrontkit";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { SourceLink } from "./SourceLink";

type CompanyThread = components["schemas"]["CompanyThread"];
type Entry = CompanyThread["timeline"][number];

const { threads: words } = text;

export const VERDICT_DOT = {
    supports: "bg-success",
    pressures: "bg-warning",
    breaks: "bg-destructive",
    "outside-thesis": "bg-info",
    noise: "bg-muted-foreground",
} as const;

const VERDICT_TEXT = {
    supports: "text-success",
    pressures: "text-warning",
    breaks: "text-destructive",
    "outside-thesis": "text-info",
    noise: "text-muted-foreground",
} as const;

export function Now() {
    return (
        <span className="flex items-center gap-2 text-xs font-medium text-muted-foreground">
            <span aria-hidden className="ml-px h-0 w-0 border-x-[6px] border-b-[9px] border-x-transparent border-b-muted-foreground" />
            {words.now}
        </span>
    );
}

export function TimelineEntry({ entry, first, faded = false }: { entry: Entry; first: boolean; faded?: boolean }) {
    const verdict = entry.verdict ?? "noise";
    if (faded) {
        return (
            <li className="relative flex flex-col gap-0.5 pt-1 pl-5 text-muted-foreground">
                <span
                    aria-hidden
                    className={cn("absolute top-[11px] -left-[7px] size-3 rounded-full opacity-60 ring-4 ring-card", VERDICT_DOT[verdict])}
                />
                <span className="flex flex-wrap items-baseline gap-x-2">
                    <time className="text-sm">{formatDate(entry.occurredOn)}</time>
                    <span>{entry.title}</span>
                </span>
            </li>
        );
    }
    return (
        <li className="relative flex flex-col gap-0.5 pt-4 pl-5 first:pt-1 last:pb-1">
            <span
                aria-hidden
                className={cn(
                    "absolute -left-[7px] size-3 rounded-full ring-4 ring-card",
                    VERDICT_DOT[verdict],
                    first ? "top-[11px]" : "top-[23px]",
                )}
            />
            <span className="flex flex-wrap items-baseline gap-x-2">
                <time className="text-sm text-muted-foreground">{formatDate(entry.occurredOn)}</time>
                <span className="font-medium">{entry.title}</span>
                {entry.verdict !== null && <span className={cn("text-sm", VERDICT_TEXT[verdict])}>{words.verdicts[entry.verdict]}</span>}
            </span>
            <span className="text-sm">{entry.summary}</span>
            <span className="flex flex-wrap gap-x-3 text-sm">
                {entry.sources.map((source) => (
                    <SourceLink key={source.id} source={source} label={source.title} />
                ))}
            </span>
        </li>
    );
}

export function ThreadTimeline({ thread }: { thread: CompanyThread }) {
    return (
        <div className="flex flex-col">
            <Now />
            <ol aria-label={words.timeline} className="ml-[5px] flex flex-col border-l-2 border-muted-foreground/40">
                {thread.timeline.map((entry, index) => (
                    <TimelineEntry key={entry.id} entry={entry} first={index === 0} />
                ))}
            </ol>
        </div>
    );
}
