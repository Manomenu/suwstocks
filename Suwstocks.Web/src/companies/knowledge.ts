import { formatDate } from "@maniumek/suwfrontkit";

import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];

export type CompanyKnowledge = Schemas["CompanyKnowledge"];
export type CompanyEvent = Schemas["CompanyEvent"];
export type Fundamental = Schemas["Fundamental"];
export type Slot = Schemas["Slot"];
export type Observation = Schemas["Observation"];
export type Source = Schemas["Source"];
type ObservationValue = Schemas["ObservationValue"];

const { knowledge } = text;

export type NamedPart = "engine" | "cost" | "initiative" | "competitor";

export const ANCHORS = { result: "fact-result", capital: "fact-capital", management: "fact-management", events: "fact-events" };

export function fundamentalAnchor(fundamental: Fundamental, part: NamedPart): string {
    const competitor = fundamental.competitor;
    return competitor == null
        ? `fact-${part}-${(fundamental.name ?? "").toLowerCase().replace(/\s+/gu, "-")}`
        : `fact-competitor-${competitor.ticker}`;
}

const QUARTERS = ["I", "II", "III", "IV"];
const DAY = /^(\d{4})-(\d{2})-(\d{2})$/;

function formatted(options: Intl.NumberFormatOptions, value: number): string {
    return new Intl.NumberFormat(text.locale, { maximumFractionDigits: 1, ...options }).format(value);
}

const NUMBER_TEXT: Record<Schemas["ValueKind"], (value: number) => string> = {
    text: String,
    money: (value) => formatted({ style: "currency", currency: knowledge.currency, notation: "compact" }, value),
    percent: (value) => formatted({ style: "percent" }, value / 100),
    count: (value) => formatted({ notation: "compact" }, value),
    year: String,
    flag: String,
    stage: String,
};

function shownValue(kind: Schemas["ValueKind"], value: ObservationValue): string {
    switch (value.kind) {
        case "text":
            return value.text;
        case "number":
            return NUMBER_TEXT[kind](Number(value.number));
        case "flag":
            return value.flag ? knowledge.yes : knowledge.no;
        case "stage":
            return knowledge.stages[value.stage];
    }
}

export function tradeText(trade: Schemas["InsiderTrade"]): string {
    return knowledge.trade(
        trade.officerTitle ?? knowledge.insiderRoles[trade.role],
        knowledge.tradeDirections[trade.direction],
        formatted({ maximumFractionDigits: 0 }, Number(trade.shares)),
        trade.price == null
            ? null
            : formatted({ style: "currency", currency: knowledge.currency, maximumFractionDigits: 2 }, Number(trade.price)),
    );
}

export function valueText(slot: Slot, observation: Observation): string {
    return shownValue(slot.kind, observation.value);
}

export function periodText(period: string | null): string | null {
    if (period === null) return null;
    const [year = period, quarter] = period.split("-Q");
    return quarter === undefined ? year : knowledge.quarter(QUARTERS[Number(quarter) - 1] ?? quarter, year);
}

export function slotLabel(slot: Slot): string {
    const period = periodText(slot.period);
    const indicator = knowledge.indicators[slot.indicator];
    return period === null ? indicator : `${indicator} · ${period}`;
}

export function sourceText(source: Source): string {
    return knowledge.source(knowledge.sourceKinds[source.kind], source.publishedOn);
}

export function asOfMoment(chosen: string | null): string | null {
    if (chosen === null || chosen === "") return null;
    const day = DAY.exec(chosen);
    if (day !== null) return new Date(Number(day[1]), Number(day[2]) - 1, Number(day[3]), 23, 59, 59, 999).toISOString();
    return Number.isNaN(Date.parse(chosen)) ? null : chosen;
}

export function asOfDay(chosen: string | null): string {
    if (chosen === null || asOfMoment(chosen) === null) return "";
    return DAY.test(chosen) ? chosen : formatDate(chosen);
}

export function isEmpty(known: CompanyKnowledge, events: CompanyEvent[]): boolean {
    return (
        [known.revenueEngines, known.costLines, known.competitors, known.initiatives, known.competitorOf, events].every(
            (part) => part.length === 0,
        ) && unnamed(known).every((slot) => slot.observations.length === 0)
    );
}

function unnamed(known: CompanyKnowledge): Slot[] {
    return [...known.result, ...known.capital, ...known.management];
}

function allSlots(known: CompanyKnowledge): { slot: Slot; of: string | null }[] {
    const named = [...known.revenueEngines, ...known.costLines, ...known.competitors, ...known.initiatives].flatMap((fundamental) =>
        fundamental.slots.map((slot) => ({ slot, of: fundamental.name ?? fundamental.competitor?.name ?? null })),
    );
    return [...named, ...unnamed(known).map((slot) => ({ slot, of: null }))];
}

export function emptyFields(known: CompanyKnowledge, events: CompanyEvent[]): number {
    if (isEmpty(known, events)) return 0;
    return allSlots(known).filter(({ slot }) => slot.observations.length === 0).length;
}

export function subjectWords(known: CompanyKnowledge, events: CompanyEvent[]): Map<string, string> {
    const words = new Map<string, string>();
    for (const { slot, of } of allSlots(known)) {
        const label = of === null ? slotLabel(slot) : `${slotLabel(slot)}, ${of}`;
        for (const observation of slot.observations) {
            words.set(`observation:${String(observation.id)}`, `${label}: ${valueText(slot, observation)}`);
        }
    }
    for (const event of events) {
        words.set(`event:${String(event.id)}`, `${knowledge.eventKinds[event.kind]}: ${event.title}`);
    }
    return words;
}
