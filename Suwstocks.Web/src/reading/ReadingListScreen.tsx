import { Alert, Badge, Button, cn, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { useLocation } from "wouter";

import { ActionLabel } from "../screen/ActionLabel";
import { KeyCap } from "../screen/KeyCap";
import { Bone, ScreenState } from "../screen/ScreenState";
import { ThreadTitle } from "../screen/ThreadTitle";
import { useShortcuts } from "../screen/useShortcuts";
import { editText, text } from "../text/text";
import { closeAsNoise, decide, markAsRead, markAsUnread, type ReadingEntry, readingListQuery, reopen } from "./api";
import { addressOf, entryKey, type Gone, goneKey, type ListChange, refusalText, useListChange } from "./readingList";

const { reading, threads } = text;

function EntryTitle({ entry, children }: { entry: ReadingEntry; children: ReactNode }) {
    return entry.kind === "thread" ? (
        <ThreadTitle thread={entry.id} unread>
            {children}
        </ThreadTitle>
    ) : (
        <span className="font-medium">{children}</span>
    );
}

function ThreadLines({ entry }: { entry: ReadingEntry }) {
    const thread = entry.thread;
    if (thread === null) return null;
    const assumption =
        thread.claim === null || thread.state === null
            ? threads.proposal
            : threads.assumption(thread.claim, text.thesis.states[thread.state]);
    return (
        <>
            <p className="text-sm text-muted-foreground">{assumption}</p>
            <p>{thread.summary}</p>
            <p className="text-sm text-muted-foreground tabular-nums">
                {[thread.verdict === null ? null : threads.verdicts[thread.verdict], threads.sources(Number(thread.sources))]
                    .filter((part) => part !== null)
                    .join(" · ")}
            </p>
        </>
    );
}

function ResearchLine({ entry }: { entry: ReadingEntry }) {
    const run = entry.research;
    if (run === null) return null;
    return (
        <p className="tabular-nums">
            {run.failure === null
                ? reading.knowledgeReady(Number(run.facts), Number(run.documents))
                : `${reading.researchFailed}: ${text.research.failures[run.failure]}`}
        </p>
    );
}

function titleOf(entry: ReadingEntry): string {
    if (entry.thread !== null) return entry.thread.title;
    if (entry.research !== null) return reading.research;
    return reading.proposal;
}

function EntryItem({
    entry,
    selected,
    failure,
    onOpen,
    onDecide,
    onNoise,
}: {
    entry: ReadingEntry;
    selected: boolean;
    failure: string | null;
    onOpen: () => void;
    onDecide: (accept: boolean) => void;
    onNoise: () => void;
}) {
    return (
        <li
            aria-label={reading.entryLabel(entry.company, titleOf(entry))}
            aria-current={selected ? "true" : undefined}
            className={cn("flex flex-col gap-2 rounded-md border p-3", selected ? "border-primary" : "border-border")}
        >
            <div className="flex items-baseline gap-2">
                <Badge variant="neutral">{entry.company}</Badge>
                <EntryTitle entry={entry}>
                    <a
                        href={addressOf(entry)}
                        className="hover:underline"
                        onClick={(event) => {
                            event.preventDefault();
                            onOpen();
                        }}
                    >
                        {titleOf(entry)}
                    </a>
                </EntryTitle>
                {selected && (
                    <span className="ml-auto flex gap-1">
                        <KeyCap of="previous-entry" />
                        <KeyCap of="next-entry" />
                        <KeyCap of="open-entry" />
                    </span>
                )}
            </div>
            <ThreadLines entry={entry} />
            <ResearchLine entry={entry} />
            {entry.proposal !== null && (
                <p>
                    {entry.thread !== null && <span className="text-muted-foreground">{reading.proposal}: </span>}
                    {editText(entry.proposal.edit)}
                </p>
            )}
            {failure !== null && <Alert variant="destructive">{failure}</Alert>}
            {(entry.proposal !== null || entry.kind === "thread") && (
                <div className="flex gap-2">
                    {entry.proposal !== null && (
                        <>
                            <Button
                                type="button"
                                onClick={() => {
                                    onDecide(true);
                                }}
                            >
                                <ActionLabel action="accept" />
                            </Button>
                            <Button
                                type="button"
                                variant="outline"
                                onClick={() => {
                                    onDecide(false);
                                }}
                            >
                                <ActionLabel action="reject" />
                            </Button>
                        </>
                    )}
                    {entry.kind === "thread" && (
                        <Button type="button" variant="ghost" onClick={onNoise}>
                            <ActionLabel action="closeAsNoise" />
                        </Button>
                    )}
                </div>
            )}
        </li>
    );
}

function GoneItem({ gone, onUndo }: { gone: Gone; onUndo: () => void }) {
    return (
        <li className="flex items-center gap-3 rounded-md border border-dashed border-border p-3 text-sm text-muted-foreground">
            <span>
                {gone.entry.company} · {titleOf(gone.entry)} · {gone.note}
            </span>
            <Button type="button" variant="outline" size="sm" onClick={onUndo}>
                <ActionLabel action="undo" />
            </Button>
        </li>
    );
}

function EntryList({ entries, gone, setGone }: { entries: ReadingEntry[]; gone: Gone | null; setGone: (gone: Gone | null) => void }) {
    const [, navigate] = useLocation();
    const [chosen, choose] = useState<string | null>(null);
    const [failure, setFailure] = useState<{ key: string; text: string } | null>(null);
    const failed = (entry: ReadingEntry) => (error: unknown) => {
        setGone(null);
        setFailure({ key: entryKey(entry), text: refusalText(error) });
    };
    const read = useListChange(({ entry }: ListChange) => markAsRead(entry), "remove");
    const unread = useListChange(({ entry }: ListChange) => markAsUnread(entry), "restore");
    const noise = useListChange(({ entry }: ListChange) => closeAsNoise(entry), "remove");
    const reopened = useListChange(({ entry }: ListChange) => reopen(entry), "restore");
    const decided = useListChange(async ({ entry, accept }: ListChange & { accept: boolean }) => {
        await decide(entry.proposal?.id ?? 0, accept);
        if (entry.kind === "thread") await markAsRead(entry);
    }, "remove");

    const index = Math.max(
        0,
        entries.findIndex((entry) => entryKey(entry) === chosen),
    );
    const selected = entries[index];

    const leave = (entry: ReadingEntry, note: string, change: typeof unread) => {
        const at = entries.indexOf(entry);
        setFailure(null);
        setGone({
            entry,
            index: at,
            note,
            undo: (back) => {
                change.mutate({ entry: back, index: at }, { onError: failed(back) });
            },
        });
    };
    const open = (entry: ReadingEntry) => {
        read.mutate({ entry });
        navigate(addressOf(entry));
    };

    useShortcuts("reading-list", {
        "next-entry": () => {
            const next = entries[index + 1];
            if (selected === undefined || next === undefined) return;
            choose(entryKey(next));
            leave(selected, reading.read, unread);
            read.mutate({ entry: selected }, { onError: failed(selected) });
        },
        "previous-entry": () => {
            const previous = entries[index - 1];
            if (previous !== undefined) choose(entryKey(previous));
        },
        "open-entry": () => {
            if (selected !== undefined) open(selected);
        },
    });

    const shown: (ReadingEntry | Gone)[] = [...entries];
    if (gone !== null) shown.splice(Math.min(gone.index, shown.length), 0, gone);

    return (
        <>
            {entries.length === 0 && <p className="text-muted-foreground">{reading.empty}</p>}
            <ol aria-label={reading.entries} className="flex flex-col gap-3 tabular-nums">
                {shown.map((item) =>
                    "note" in item ? (
                        <GoneItem
                            key={goneKey(item)}
                            gone={item}
                            onUndo={() => {
                                setGone(null);
                                item.undo(item.entry);
                            }}
                        />
                    ) : (
                        <EntryItem
                            key={entryKey(item)}
                            entry={item}
                            selected={item === selected}
                            failure={failure?.key === entryKey(item) ? failure.text : null}
                            onOpen={() => {
                                open(item);
                            }}
                            onDecide={(accept) => {
                                setFailure(null);
                                decided.mutate({ entry: item, accept }, { onError: failed(item) });
                            }}
                            onNoise={() => {
                                leave(item, reading.closedAsNoise, reopened);
                                noise.mutate({ entry: item }, { onError: failed(item) });
                            }}
                        />
                    ),
                )}
            </ol>
        </>
    );
}

export function ReadingListScreen() {
    const entries = useQuery(readingListQuery);
    const [gone, setGone] = useState<Gone | null>(null);
    return (
        <Page title={reading.title} width="reading">
            <ScreenState
                query={entries}
                skeleton={<Bone className="h-6 w-2/3" />}
                isEmpty={(entries): entries is [] => entries.length === 0 && gone === null}
                empty={<p className="text-muted-foreground">{reading.empty}</p>}
            >
                {(entries) => <EntryList entries={entries} gone={gone} setGone={setGone} />}
            </ScreenState>
        </Page>
    );
}
