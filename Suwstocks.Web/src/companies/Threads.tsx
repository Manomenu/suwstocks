import { Alert, Anchor, Button, formatDate, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { ActionLabel } from "../screen/ActionLabel";
import { COMPANY_ANCHORS } from "../screen/screens";
import { text } from "../text/text";
import { closeAsNoise, reopenThread } from "./api";
import { refusalText } from "./follow";
import type { Assumption } from "./thesis";
import { type CompanyThread, type CompanyThreads, openThreads } from "./threads";

const { threads: words } = text;

function assumptionText(thread: CompanyThread, assumptions: Assumption[]): string {
    const assumption = assumptions.find((one) => String(one.id) === String(thread.assumption));
    return assumption === undefined ? words.outside : words.assumption(assumption.claim, text.thesis.states[assumption.state]);
}

function ThreadItem({ thread, assumptions, onNoise }: { thread: CompanyThread; assumptions: Assumption[]; onNoise: () => void }) {
    const newest = thread.timeline[0];
    return (
        <article
            id={COMPANY_ANCHORS.thread(thread.id)}
            aria-label={thread.title}
            className="flex scroll-mt-4 flex-col gap-2 border-l-2 border-border pl-3"
        >
            <div className="flex flex-wrap items-baseline justify-between gap-2">
                <h3 className={thread.unread ? "font-semibold" : "font-normal text-muted-foreground"}>
                    {thread.unread && (
                        <>
                            <span aria-hidden className="mr-2 inline-block size-2 rounded-full bg-primary align-middle" />
                            <span className="sr-only">{words.unread}</span>
                        </>
                    )}
                    {thread.title}
                    <span className="font-normal text-muted-foreground">
                        {" · "}
                        {assumptionText(thread, assumptions)}
                        {newest?.verdict == null ? "" : ` · ${words.verdicts[newest.verdict]}`}
                    </span>
                </h3>
                <Button type="button" variant="ghost" size="sm" onClick={onNoise}>
                    <ActionLabel action="closeAsNoise" />
                </Button>
            </div>
            <ol aria-label={words.timeline} className="flex flex-col gap-2 text-sm">
                {thread.timeline.map((entry) => (
                    <li key={entry.id} className="flex flex-col gap-1">
                        <span className="tabular-nums">
                            {formatDate(entry.occurredOn)}: {entry.title}
                            <span className="text-muted-foreground">
                                {entry.verdict === null ? "" : ` · ${words.verdicts[entry.verdict]}`} ·{" "}
                                {words.sources(entry.sources.length)}
                            </span>
                        </span>
                        <span>{entry.summary}</span>
                        <span className="flex flex-wrap gap-x-3 text-muted-foreground">
                            {entry.sources.map((source) => (
                                <Anchor key={source.id} href={source.url} target="_blank" rel="noreferrer">
                                    {source.title}
                                </Anchor>
                            ))}
                        </span>
                    </li>
                ))}
            </ol>
        </article>
    );
}

export function Threads({ shown, assumptions }: { shown: CompanyThreads; assumptions: Assumption[] }) {
    const client = useQueryClient();
    const [closed, setClosed] = useState<CompanyThread | null>(null);
    const close = useMutation({ mutationFn: closeAsNoise, onSettled: () => client.invalidateQueries() });
    const reopen = useMutation({ mutationFn: reopenThread, onSettled: () => client.invalidateQueries() });
    const open = openThreads(shown).filter((thread) => !(close.isPending && String(close.variables) === String(thread.id)));

    return (
        <Paper title={words.title} className="gap-4 tabular-nums">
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
                    onNoise={() => {
                        setClosed(thread);
                        close.mutate(thread.id);
                    }}
                />
            ))}
        </Paper>
    );
}
