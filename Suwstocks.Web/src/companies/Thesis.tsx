import { Alert, Anchor, Badge, Button, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import type { ReactNode } from "react";

import { ActionLabel } from "../screen/ActionLabel";
import { COMPANY_ANCHORS } from "../screen/screens";
import { editText, text } from "../text/text";
import { decide } from "./api";
import { refusalText } from "./follow";
import { JournalHistory } from "./JournalHistory";
import type { CompanyKnowledge } from "./knowledge";
import { type Assumption, type CompanyThesis, historyOfAssumption, type ThesisHistoryEntry, watchHref, watchText } from "./thesis";

const { thesis: words } = text;

type Proposal = CompanyThesis["proposals"][number];

const STATE_LOOK: Record<Assumption["state"], "neutral" | "success" | "warning" | "danger"> = {
    holds: "neutral",
    strengthened: "success",
    "under-pressure": "warning",
    broken: "danger",
};

function Line({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div className="grid grid-cols-[9rem_1fr] gap-3 text-sm">
            <dt className="text-muted-foreground">{label}</dt>
            <dd>{children}</dd>
        </div>
    );
}

function AssumptionItem({
    assumption,
    known,
    history,
    subjects,
}: {
    assumption: Assumption;
    known: CompanyKnowledge;
    history: ThesisHistoryEntry[];
    subjects: Map<string, string>;
}) {
    const href = watchHref(assumption.watch, known);
    const looksAt = watchText(assumption.watch, known);
    return (
        <li aria-label={assumption.claim} className="flex flex-col gap-2 border-l-2 border-border pl-3">
            <div className="flex flex-wrap items-baseline gap-x-2">
                <span className="font-medium">{assumption.claim}</span>
                <span className="text-sm text-muted-foreground">{words.kinds[assumption.kind]}</span>
                <Badge variant={STATE_LOOK[assumption.state]}>{words.states[assumption.state]}</Badge>
            </div>
            <dl className="flex flex-col gap-1">
                <Line label={words.looksAt}>{href === null ? looksAt : <Anchor href={href}>{looksAt}</Anchor>}</Line>
                <Line label={words.breaksWhen}>{assumption.threshold}</Line>
                <Line label={words.horizon}>{assumption.horizon}</Line>
            </dl>
            <details className="text-sm">
                <summary className="cursor-pointer text-muted-foreground">{words.assumptionHistory}</summary>
                <JournalHistory
                    entries={historyOfAssumption(history, assumption).map((one) => one.entry)}
                    words={subjects}
                    title={words.assumptionHistory}
                />
            </details>
        </li>
    );
}

function ProposalItem({
    proposal,
    facts,
    onDecide,
    deciding,
}: {
    proposal: Proposal;
    facts: Map<string, string>;
    onDecide: (accept: boolean) => void;
    deciding: boolean;
}) {
    const basis = [
        ...new Set(
            proposal.edit.assumptions.flatMap((one) => [
                ...one.facts.map((id) => facts.get(`observation:${String(id)}`)),
                ...one.events.map((id) => facts.get(`event:${String(id)}`)),
            ]),
        ),
    ].filter((one) => one !== undefined);
    return (
        <article
            id={COMPANY_ANCHORS.proposal(proposal.id)}
            aria-label={words.proposal}
            className="flex scroll-mt-4 flex-col gap-2 rounded-md border border-border p-3"
        >
            <p>
                <span className="text-muted-foreground">{words.proposal}: </span>
                {editText(proposal.edit)}
            </p>
            {basis.length > 0 && (
                <p className="text-sm text-muted-foreground">
                    {words.followsFrom}: {basis.join("; ")}
                </p>
            )}
            <div className="flex gap-2">
                <Button
                    type="button"
                    disabled={deciding}
                    onClick={() => {
                        onDecide(true);
                    }}
                >
                    <ActionLabel action="accept" />
                </Button>
                <Button
                    type="button"
                    variant="outline"
                    disabled={deciding}
                    onClick={() => {
                        onDecide(false);
                    }}
                >
                    <ActionLabel action="reject" />
                </Button>
            </div>
        </article>
    );
}

export function Thesis({
    thesis,
    history,
    known,
    subjects,
}: {
    thesis: CompanyThesis;
    history: ThesisHistoryEntry[];
    known: CompanyKnowledge;
    subjects: Map<string, string>;
}) {
    const client = useQueryClient();
    const decision = useMutation({
        mutationFn: ({ proposal, accept }: { proposal: Proposal["id"]; accept: boolean }) => decide(proposal, accept),
        onSettled: () => client.invalidateQueries(),
    });
    const waiting = thesis.proposals.filter((one) => !(decision.isPending && String(decision.variables.proposal) === String(one.id)));

    return (
        <Paper title={words.title} className="gap-4">
            {thesis.sentence == null ? (
                thesis.noThesis == null ? (
                    <p className="text-muted-foreground">{words.empty}</p>
                ) : (
                    <p>
                        <span className="font-medium">{words.noThesis}: </span>
                        {thesis.noThesis}
                    </p>
                )
            ) : (
                <>
                    <p className="text-lg">{thesis.sentence}</p>
                    {thesis.marketBlind != null && (
                        <p>
                            <span className="text-muted-foreground">{words.marketBlind} </span>
                            {thesis.marketBlind}
                        </p>
                    )}
                    <ol aria-label={words.assumptions} className="flex list-decimal flex-col gap-4 pl-5">
                        {thesis.assumptions.map((assumption) => (
                            <AssumptionItem
                                key={assumption.id}
                                assumption={assumption}
                                known={known}
                                history={history}
                                subjects={subjects}
                            />
                        ))}
                    </ol>
                </>
            )}
            {decision.isError && <Alert variant="destructive">{refusalText(decision.error)}</Alert>}
            {waiting.length > 0 && (
                <section aria-label={words.proposals} className="flex flex-col gap-3">
                    <h3 className="text-sm font-semibold">{words.proposals}</h3>
                    {waiting.map((proposal) => (
                        <ProposalItem
                            key={proposal.id}
                            proposal={proposal}
                            facts={subjects}
                            deciding={decision.isPending}
                            onDecide={(accept) => {
                                decision.mutate({ proposal: proposal.id, accept });
                            }}
                        />
                    ))}
                </section>
            )}
            {history.length > 0 && (
                <details className="text-sm">
                    <summary className="cursor-pointer text-muted-foreground">{words.history}</summary>
                    <JournalHistory entries={history.map((one) => one.entry)} words={subjects} title={words.history} />
                </details>
            )}
        </Paper>
    );
}
