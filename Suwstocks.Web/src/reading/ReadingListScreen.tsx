import { Alert, Anchor, Badge, Button, cn, formatDate, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { useLocation } from "wouter";

import { useNow } from "../api/clock";
import { companyPath } from "../screen/screens";
import { ActionLabel } from "../screen/ActionLabel";
import { KeyCap } from "../screen/KeyCap";
import { Bone, ScreenState } from "../screen/ScreenState";
import { ThreadTitle } from "../screen/ThreadTitle";
import { Now, TimelineEntry } from "../screen/Timeline";
import { useShortcuts } from "../screen/useShortcuts";
import { when } from "../screen/when";
import { editText, text } from "../text/text";
import {
    checksQuery,
    closeAsNoise,
    type CompanyCheck,
    decide,
    markAsRead,
    markAsUnread,
    type ReadingEntry,
    readingListQuery,
    reopen,
} from "./api";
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

function pinText(entry: ReadingEntry): string | null {
    const thread = entry.thread;
    if (thread === null) return null;
    return thread.pin.kind === "assumption" ? threads.assumption(thread.pin.claim, text.thesis.states[thread.pin.state]) : threads.proposal;
}

function ThreadLines({ entry, onOpen }: { entry: ReadingEntry; onOpen: () => void }) {
    const thread = entry.thread;
    if (thread === null) return null;
    const opening = thread.opening;
    return (
        <div className="flex flex-col">
            <Now />
            <ol aria-label={threads.timeline} className="ml-[5px] flex flex-col border-l-2 border-muted-foreground/40">
                {thread.fresh.map((one, index) => (
                    <TimelineEntry key={one.id} entry={one} first={index === 0} />
                ))}
            </ol>
            {opening !== null && (
                <>
                    <p className="ml-[5px] border-l-2 border-dashed border-muted-foreground/40 py-3 pl-5 text-sm text-muted-foreground">
                        {reading.earlier(Number(thread.earlier), formatDate(opening.occurredOn))} ·{" "}
                        <a
                            href={addressOf(entry)}
                            className="underline"
                            onClick={(event) => {
                                event.preventDefault();
                                onOpen();
                            }}
                        >
                            {reading.wholeThread}
                        </a>
                    </p>
                    <ol aria-label={reading.opening} className="ml-[5px] flex flex-col">
                        <TimelineEntry entry={opening} first={false} faded />
                    </ol>
                </>
            )}
        </div>
    );
}

function ResearchLine({ entry }: { entry: ReadingEntry }) {
    const run = entry.research;
    if (run === null || run.state.kind === "running") return null;
    const shown =
        run.state.kind === "failed"
            ? `${reading.researchFailed}: ${text.research.failures[run.state.failure]}`
            : reading.knowledgeReady(Number(run.facts), Number(run.documents));
    const back = run.state.kind === "finished" ? run.state.lookedBack : null;
    return (
        <>
            <p>{shown}</p>
            {back === null ? null : (
                <p className="text-sm text-muted-foreground">
                    {reading.lookedBack(Number(back.days), Number(back.openThreads), Number(back.closedThreads))}
                </p>
            )}
        </>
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
    const pin = pinText(entry);
    return (
        <li
            aria-label={reading.entryLabel(entry.company, titleOf(entry))}
            aria-current={selected ? "true" : undefined}
            className={cn("flex flex-col gap-2 rounded-md border p-3", selected ? "border-primary" : "border-border")}
        >
            <div className="flex flex-wrap items-baseline gap-2">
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
                <span className="ml-auto flex items-center gap-1">
                    {selected && (
                        <>
                            <KeyCap of="previous-entry" />
                            <KeyCap of="next-entry" />
                            <KeyCap of="open-entry" />
                        </>
                    )}
                    {entry.kind === "thread" && (
                        <Button type="button" variant="ghost" size="sm" onClick={onNoise}>
                            <ActionLabel action="closeAsNoise" />
                        </Button>
                    )}
                </span>
            </div>
            {pin !== null && <p className="-mt-2 text-sm text-muted-foreground">{pin}</p>}
            <ThreadLines entry={entry} onOpen={onOpen} />
            <ResearchLine entry={entry} />
            {entry.proposal !== null && (
                <div className={cn("flex flex-col gap-1", entry.thread !== null && "border-t border-border pt-3")}>
                    {entry.thread !== null && <p className="text-sm text-muted-foreground">{reading.waitingChange}</p>}
                    <p>{editText(entry.proposal.edit)}</p>
                </div>
            )}
            {failure !== null && <Alert variant="destructive">{failure}</Alert>}
            {entry.proposal !== null && (
                <div className="flex gap-2">
                    {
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
                    }
                </div>
            )}
        </li>
    );
}

function MorningProgress({ checks }: { checks: CompanyCheck[] }) {
    const checked = checks.filter((check) => check.checkedThisMorning).length;
    if (checked === checks.length) return null;
    return <p className="text-muted-foreground">{reading.checkedThisMorning(checked, checks.length)}</p>;
}

function Unchecked({ checks }: { checks: CompanyCheck[] }) {
    const overdue = checks.filter((check) => check.overdue);
    const now = useNow();
    if (overdue.length === 0) return null;
    return (
        <ul aria-label={reading.unchecked} className="flex flex-col gap-3">
            {overdue.map((check) => (
                <li key={check.ticker} className="flex items-baseline gap-2 rounded-md border border-warning p-3">
                    <Badge variant="neutral">{check.ticker}</Badge>
                    <Anchor href={companyPath(check.ticker)} className="font-medium hover:underline">
                        {check.name}
                    </Anchor>
                    <span className="text-muted-foreground">
                        {check.checkedAt === null
                            ? reading.neverChecked
                            : now !== undefined && reading.uncheckedSince(when(check.checkedAt, now))}
                    </span>
                </li>
            ))}
        </ul>
    );
}

function Quiet({ checks }: { checks: CompanyCheck[] }) {
    const fresh = checks.filter((check) => !check.overdue && check.checkedAt !== null);
    const latest = fresh
        .map((check) => String(check.checkedAt))
        .sort()
        .at(-1);
    const now = useNow();
    return (
        <div className="flex flex-col gap-1 text-muted-foreground">
            <p>{reading.empty}</p>
            {latest !== undefined && now !== undefined && <p>{reading.checked(fresh.length, when(latest, now))}</p>}
        </div>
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

function EntryList({
    entries,
    checks,
    gone,
    setGone,
}: {
    entries: ReadingEntry[];
    checks: CompanyCheck[];
    gone: Gone | null;
    setGone: (gone: Gone | null) => void;
}) {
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
            {entries.length === 0 && <Quiet checks={checks} />}
            <ol aria-label={reading.entries} className="flex flex-col gap-3">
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
    const checks = useQuery(checksQuery).data ?? [];
    const [gone, setGone] = useState<Gone | null>(null);
    return (
        <Page title={reading.title}>
            <MorningProgress checks={checks} />
            <Unchecked checks={checks} />
            <ScreenState
                query={entries}
                skeleton={<Bone className="h-6 w-2/3" />}
                isEmpty={(entries): entries is [] => entries.length === 0 && gone === null}
                empty={<Quiet checks={checks} />}
            >
                {(entries) => <EntryList entries={entries} checks={checks} gone={gone} setGone={setGone} />}
            </ScreenState>
        </Page>
    );
}
