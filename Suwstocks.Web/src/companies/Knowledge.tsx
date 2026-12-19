import { Anchor, Badge, Button, formatDate, Input, Label, Paper } from "@maniumek/suwfrontkit";
import type { ReactNode } from "react";

import { text } from "../text/text";
import {
    ANCHORS,
    asOfDay,
    type CompanyEvent,
    type CompanyKnowledge,
    type Fundamental,
    fundamentalAnchor,
    isEmpty,
    type NamedPart,
    type Observation,
    type CompanyPromise,
    promiseTarget,
    type Slot,
    slotLabel,
    type Source,
    sourceText,
    valueText,
    tradeText,
} from "./knowledge";
import { periodText } from "../screen/numbers";
import { companyPath } from "../screen/screens";
import { SourceLink } from "../screen/SourceLink";

const { knowledge } = text;

function Sources({ sources }: { sources: Source[] }) {
    return (
        <span className="flex flex-wrap gap-x-2 text-xs text-muted-foreground">
            {sources.map((source) => (
                <SourceLink key={source.id} source={source} label={sourceText(source)} />
            ))}
        </span>
    );
}

function Claim({ slot, observation }: { slot: Slot; observation: Observation }) {
    return (
        <div data-fact className="flex flex-wrap items-baseline gap-x-2">
            <span>{valueText(slot, observation)}</span>
            <Sources sources={observation.sources} />
        </div>
    );
}

function Fact({ slot }: { slot: Slot }) {
    if (slot.observations.length === 0) return <span className="text-muted-foreground">{knowledge.noData}</span>;
    const disputed = slot.observations.filter((observation) => observation.status === "disputed");
    const superseded = slot.observations.filter((observation) => observation.status === "superseded").reverse();
    const current = slot.observations.filter((observation) => observation.status === "current");
    return (
        <div className="flex flex-col gap-1">
            {disputed.length > 0 && <span className="text-sm text-muted-foreground">{knowledge.sourcesDiffer}</span>}
            {[...current, ...disputed].map((observation) => (
                <Claim key={observation.id} slot={slot} observation={observation} />
            ))}
            {superseded.length > 0 && (
                <details className="text-sm text-muted-foreground">
                    <summary className="cursor-pointer">{knowledge.earlier(superseded.length)}</summary>
                    {superseded.map((observation) => (
                        <div key={observation.id} className="flex flex-wrap items-baseline gap-x-2">
                            <Claim slot={slot} observation={observation} />
                            <span className="text-xs">{knowledge.recorded(formatDate(observation.recordedAt))}</span>
                        </div>
                    ))}
                </details>
            )}
        </div>
    );
}

function Facts({ slots, label = slotLabel }: { slots: Slot[]; label?: (slot: Slot) => string }) {
    return (
        <ul className="flex flex-col gap-2">
            {slots.map((slot) => (
                <li key={[slot.indicator, slot.period].join(":")} aria-label={label(slot)} className="grid grid-cols-[16rem_1fr] gap-3">
                    <span className="text-sm text-muted-foreground">{label(slot)}</span>
                    <Fact slot={slot} />
                </li>
            ))}
        </ul>
    );
}

function Part({ title, id, children }: { title: string; id?: string; children: ReactNode }) {
    return (
        <section id={id} aria-label={title} className="flex flex-col gap-3">
            <h3 className="text-sm font-semibold">{title}</h3>
            {children}
        </section>
    );
}

function Named({ fundamental, part, label }: { fundamental: Fundamental; part: NamedPart; label: (slot: Slot) => string }) {
    const competitor = fundamental.competitor;
    const name = competitor?.name ?? fundamental.name ?? "";
    return (
        <section id={fundamentalAnchor(fundamental, part)} aria-label={name} className="flex flex-col gap-2 border-l-2 border-border pl-3">
            {competitor == null ? (
                <h4 className="font-medium">{name}</h4>
            ) : (
                <h4 className="font-medium">
                    <Anchor href={companyPath(competitor.ticker)}>{competitor.name}</Anchor>
                </h4>
            )}
            <Facts slots={fundamental.slots} label={label} />
        </section>
    );
}

function Many({
    fundamentals,
    part,
    none,
    label = slotLabel,
}: {
    fundamentals: Fundamental[];
    part: NamedPart;
    none: string;
    label?: (slot: Slot) => string;
}) {
    if (fundamentals.length === 0) return <p className="text-sm text-muted-foreground">{none}</p>;
    return fundamentals.map((fundamental) => (
        <Named key={fundamental.competitor?.ticker ?? fundamental.name ?? ""} fundamental={fundamental} part={part} label={label} />
    ));
}

function PerPeriod({ slots, title, id }: { slots: Slot[]; title: string; id: string }) {
    const periods = [...new Set(slots.map((slot) => slot.period))];
    const indicators = [...new Set(slots.map((slot) => slot.indicator))];
    return (
        <table id={id} aria-label={title} className="w-full text-sm">
            <thead>
                <tr>
                    <th className="text-left font-normal text-muted-foreground">{title}</th>
                    {periods.map((period) => (
                        <th key={period ?? ""} className="text-left font-normal text-muted-foreground">
                            {periodText(period)}
                        </th>
                    ))}
                </tr>
            </thead>
            <tbody>
                {indicators.map((indicator) => (
                    <tr key={indicator} className="align-top">
                        <th scope="row" className="py-1 pr-3 text-left font-normal">
                            {knowledge.indicators[indicator]}
                        </th>
                        {slots
                            .filter((slot) => slot.indicator === indicator)
                            .map((slot) => (
                                <td key={slot.period ?? ""} className="py-1 pr-3">
                                    <Fact slot={slot} />
                                </td>
                            ))}
                    </tr>
                ))}
            </tbody>
        </table>
    );
}

const PROMISE_BADGE: Record<CompanyPromise["state"], "neutral" | "success" | "warning"> = {
    pending: "neutral",
    delivered: "success",
    above: "neutral",
    below: "neutral",
    "not-delivered": "warning",
    overdue: "warning",
};

const SETTLED: Record<CompanyPromise["state"], boolean> = {
    pending: false,
    overdue: false,
    delivered: true,
    above: true,
    below: true,
    "not-delivered": true,
};

export function PromiseList({ promises }: { promises: CompanyPromise[] }) {
    return (
        <ul className="flex flex-col gap-3">
            {promises.map((promise) => (
                <li key={promise.id} aria-label={promise.words} data-promise className="flex flex-col gap-0.5">
                    <div className="flex flex-wrap items-baseline gap-x-2">
                        <span>{promise.words}</span>
                        <Badge variant={PROMISE_BADGE[promise.state]}>{knowledge.promiseStates[promise.state]}</Badge>
                    </div>
                    <span className="text-sm text-muted-foreground">
                        {[
                            `${promise.author.name} (${knowledge.authorKinds[promise.author.kind]})`,
                            knowledge.said(promise.saidOn),
                            promise.deadline == null ? knowledge.noDeadline : knowledge.due(promise.deadline),
                        ].join(" · ")}
                    </span>
                    <span className="text-sm">{promiseTarget(promise)}</span>
                    <Sources sources={promise.sources} />
                </li>
            ))}
        </ul>
    );
}

function Promises({ promises }: { promises: CompanyPromise[] }) {
    if (promises.length === 0) return <p className="text-sm text-muted-foreground">{knowledge.none.promises}</p>;
    const open = promises.filter((promise) => !SETTLED[promise.state]);
    const settled = promises.filter((promise) => SETTLED[promise.state]);
    return (
        <div className="flex flex-col gap-3">
            {open.length > 0 && <PromiseList promises={open} />}
            {settled.length > 0 && (
                <details>
                    <summary className="cursor-pointer text-sm text-muted-foreground">{knowledge.settledPromises(settled.length)}</summary>
                    <div className="pt-3">
                        <PromiseList promises={settled} />
                    </div>
                </details>
            )}
        </div>
    );
}

function Cause({ move, events }: { move: CompanyEvent; events: CompanyEvent[] }) {
    if (move.cause == null) return <span className="text-sm">{knowledge.noCause}</span>;
    const cause = events.find((one) => String(one.id) === String(move.cause));
    return cause === undefined ? null : <span className="text-sm">{knowledge.cause(cause.title)}</span>;
}

function InsiderTrades({ events }: { events: CompanyEvent[] }) {
    const trades = events.flatMap((event) => (event.trade != null && event.mergedAt == null ? [{ ...event, trade: event.trade }] : []));
    if (trades.length === 0) return null;
    return (
        <section aria-label={knowledge.insiderTrades} className="flex flex-col gap-1">
            <h5 className="text-sm text-muted-foreground">{knowledge.insiderTrades}</h5>
            <ul className="flex flex-col gap-1">
                {trades.map((event) => (
                    <li key={event.id} aria-label={event.title} className="grid grid-cols-[6rem_1fr] gap-3 text-sm">
                        <span className="text-muted-foreground">{event.occurredOn}</span>
                        <span>{knowledge.tradeBy(event.title, tradeText(event.trade))}</span>
                    </li>
                ))}
            </ul>
        </section>
    );
}

function Events({ events }: { events: CompanyEvent[] }) {
    if (events.length === 0) return <p className="text-sm text-muted-foreground">{knowledge.none.events}</p>;
    return (
        <ul className="flex flex-col gap-2">
            {events.map((event) => (
                <li key={event.id} aria-label={event.title} data-fact className="grid grid-cols-[6rem_1fr] gap-3">
                    <span className="text-sm text-muted-foreground">{event.occurredOn}</span>
                    <div className="flex flex-col gap-0.5">
                        <div className="flex flex-wrap items-baseline gap-x-2">
                            <span className="text-sm text-muted-foreground">{knowledge.eventKinds[event.kind]}</span>
                            <span>{event.title}</span>
                        </div>
                        {event.kind === "price-move" && <Cause move={event} events={events} />}
                        {event.trade != null && <span className="text-sm">{tradeText(event.trade)}</span>}
                        <Sources sources={event.sources} />
                    </div>
                </li>
            ))}
        </ul>
    );
}

function AsOf({ chosen, onChoose }: { chosen: string | null; onChoose: (day: string | null) => void }) {
    return (
        <div className="flex items-end gap-3">
            <div className="flex flex-col gap-1">
                <Label htmlFor="knowledge-as-of">{knowledge.asOf}</Label>
                <Input
                    id="knowledge-as-of"
                    type="date"
                    className="w-44"
                    value={asOfDay(chosen)}
                    onChange={(event) => {
                        onChoose(event.target.value === "" ? null : event.target.value);
                    }}
                />
            </div>
            {chosen !== null && (
                <Button
                    variant="outline"
                    onClick={() => {
                        onChoose(null);
                    }}
                >
                    {text.buttons.showNow}
                </Button>
            )}
        </div>
    );
}

export function Knowledge({
    known,
    events,
    asOf,
    onAsOf,
}: {
    known: CompanyKnowledge;
    events: CompanyEvent[];
    asOf: string | null;
    onAsOf: (day: string | null) => void;
}) {
    return (
        <Paper title={knowledge.title} className="gap-5">
            {isEmpty(known, events) ? (
                <p className="text-muted-foreground">{knowledge.empty}</p>
            ) : (
                <>
                    <Part title={knowledge.parts.engines}>
                        <Many fundamentals={known.revenueEngines} part="engine" none={knowledge.none.engines} />
                    </Part>
                    <Part title={knowledge.parts.costLines}>
                        <Many fundamentals={known.costLines} part="cost" none={knowledge.none.costLines} />
                    </Part>
                    <Part title={knowledge.parts.result}>
                        <PerPeriod slots={known.result} title={knowledge.parts.result} id={ANCHORS.result} />
                    </Part>
                    <Part title={knowledge.parts.competitors}>
                        <Many fundamentals={known.competitors} part="competitor" none={knowledge.none.competitors} />
                        {known.competitorOf.length > 0 && (
                            <p className="flex flex-wrap gap-x-2 text-sm">
                                <span className="text-muted-foreground">{knowledge.competitorOf}</span>
                                {known.competitorOf.map((company) => (
                                    <Anchor key={company.ticker} href={companyPath(company.ticker)}>
                                        {company.name}
                                    </Anchor>
                                ))}
                            </p>
                        )}
                    </Part>
                    <Part title={knowledge.parts.initiatives}>
                        <Many
                            fundamentals={known.initiatives}
                            part="initiative"
                            none={knowledge.none.initiatives}
                            label={(slot) => (slot.indicator === "initiative-stage" ? (periodText(slot.period) ?? "") : slotLabel(slot))}
                        />
                    </Part>
                    <Part title={knowledge.parts.promises} id={ANCHORS.promises}>
                        <Promises promises={known.promises} />
                    </Part>
                    {known.factors.length > 0 && (
                        <Part title={knowledge.parts.factors}>
                            <Many fundamentals={known.factors} part="factor" none="" />
                        </Part>
                    )}
                    <Part title={knowledge.parts.capitalAndPeople}>
                        <PerPeriod slots={known.capital} title={knowledge.capital} id={ANCHORS.capital} />
                        <section id={ANCHORS.management} aria-label={knowledge.management} className="flex flex-col gap-2">
                            <h4 className="font-medium">{knowledge.management}</h4>
                            <Facts slots={known.management} />
                            <InsiderTrades events={events} />
                        </section>
                    </Part>
                    <Part title={knowledge.parts.events} id={ANCHORS.events}>
                        <Events events={events} />
                    </Part>
                </>
            )}
            <AsOf chosen={asOf} onChoose={onAsOf} />
        </Paper>
    );
}
