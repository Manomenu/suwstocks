import { Alert, Anchor, Button, cn, formatDate, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { ActionLabel } from "../screen/ActionLabel";
import { COMPANY_ANCHORS } from "../screen/screens";
import { ThreadTitle } from "../screen/ThreadTitle";
import { editText, text } from "../text/text";
import { closeAsNoise, reopenThread } from "./api";
import { refusalText } from "./follow";
import type { Assumption, ThesisProposal } from "./thesis";
import { type CompanyThread, type CompanyThreads, openThreads } from "./threads";

const { threads: words } = text;

type Entry = CompanyThread["timeline"][number];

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

function pinText(thread: CompanyThread, assumptions: Assumption[], proposals: ThesisProposal[]): string {
    const { pin } = thread;
    if (pin.kind === "assumption") {
        const assumption = assumptions.find((one) => String(one.id) === String(pin.assumption));
        return assumption === undefined ? words.proposal : words.assumption(assumption.claim, text.thesis.states[assumption.state]);
    }
    const proposal = proposals.find((one) => String(one.id) === String(pin.proposal));
    return proposal === undefined ? words.proposal : words.pinnedProposal(editText(proposal.edit));
}

function Now() {
    return (
        <span className="flex items-center gap-2 text-xs font-medium text-muted-foreground">
            <span aria-hidden className="ml-px h-0 w-0 border-x-[6px] border-b-[9px] border-x-transparent border-b-muted-foreground" />
            {words.now}
        </span>
    );
}

function TimelineEntry({ entry, first }: { entry: Entry; first: boolean }) {
    const verdict = entry.verdict ?? "noise";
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
                    <Anchor key={source.id} href={source.url} target="_blank" rel="noreferrer">
                        {source.title}
                    </Anchor>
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

function ThreadItem({
    thread,
    assumptions,
    proposals,
    onNoise,
}: {
    thread: CompanyThread;
    assumptions: Assumption[];
    proposals: ThesisProposal[];
    onNoise: () => void;
}) {
    return (
        <article id={COMPANY_ANCHORS.thread(thread.id)} aria-label={thread.title} className="flex scroll-mt-4 flex-col gap-3">
            <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="flex flex-col">
                    <h3>
                        <ThreadTitle thread={thread.id} unread={thread.unread}>
                            {thread.title}
                        </ThreadTitle>
                    </h3>
                    <span className="text-sm text-muted-foreground">{pinText(thread, assumptions, proposals)}</span>
                </div>
                <Button type="button" variant="ghost" size="sm" onClick={onNoise}>
                    <ActionLabel action="closeAsNoise" />
                </Button>
            </div>
            <ThreadTimeline thread={thread} />
        </article>
    );
}

export function Threads({
    shown,
    assumptions,
    proposals,
}: {
    shown: CompanyThreads;
    assumptions: Assumption[];
    proposals: ThesisProposal[];
}) {
    const client = useQueryClient();
    const [closed, setClosed] = useState<CompanyThread | null>(null);
    const close = useMutation({ mutationFn: closeAsNoise, onSettled: () => client.invalidateQueries() });
    const reopen = useMutation({ mutationFn: reopenThread, onSettled: () => client.invalidateQueries() });
    const open = openThreads(shown).filter((thread) => !(close.isPending && String(close.variables) === String(thread.id)));

    return (
        <Paper title={words.title} className="gap-6">
            {open.length === 0 && closed === null && <p className="text-muted-foreground">{words.empty}</p>}
            {(close.isError || reopen.isError) && <Alert variant="destructive">{refusalText(close.error ?? reopen.error)}</Alert>}
            {closed !== null && (
                <p className="flex items-center gap-3 text-sm text-muted-foreground">
                    <span>
                        {closed.title} · {words.closures.noise}
                    </span>
                    <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => {
                            setClosed(null);
                            reopen.mutate(closed.id);
                        }}
                    >
                        <ActionLabel action="undo" />
                    </Button>
                </p>
            )}
            {open.map((thread) => (
                <ThreadItem
                    key={thread.id}
                    thread={thread}
                    assumptions={assumptions}
                    proposals={proposals}
                    onNoise={() => {
                        setClosed(thread);
                        close.mutate(thread.id);
                    }}
                />
            ))}
        </Paper>
    );
}
