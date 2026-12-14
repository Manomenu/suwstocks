import { Alert, Button, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { ActionLabel } from "../screen/ActionLabel";
import { COMPANY_ANCHORS } from "../screen/screens";
import { ThreadTitle } from "../screen/ThreadTitle";
import { ThreadTimeline } from "../screen/Timeline";
import { editText, text } from "../text/text";
import { closeAsNoise, reopenThread } from "./api";
import { refusalText } from "./follow";
import type { Assumption, ThesisProposal } from "./thesis";
import { type CompanyThread, type CompanyThreads, openThreads } from "./threads";

const { threads: words } = text;

function pinText(thread: CompanyThread, assumptions: Assumption[], proposals: ThesisProposal[]): string {
    const { pin } = thread;
    if (pin.kind === "assumption") {
        const assumption = assumptions.find((one) => String(one.id) === String(pin.assumption));
        return assumption === undefined ? words.proposal : words.assumption(assumption.claim, text.thesis.states[assumption.state]);
    }
    const proposal = proposals.find((one) => String(one.id) === String(pin.proposal));
    return proposal === undefined ? words.proposal : words.pinnedProposal(editText(proposal.edit));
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
            <ThreadTimeline entries={thread.timeline} />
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
