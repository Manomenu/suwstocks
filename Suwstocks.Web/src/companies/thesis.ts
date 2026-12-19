import type { components } from "../api/openapi";
import { knowledgeHref } from "../screen/screens";
import { editText, text } from "../text/text";
import { numberText, periodText } from "../screen/numbers";
import { ANCHORS, type CompanyKnowledge, type CompanyPromise, type Fundamental, fundamentalAnchor } from "./knowledge";

type Schemas = components["schemas"];

export type CompanyThesis = Schemas["CompanyThesis"];
export type ThesisHistoryEntry = Schemas["ThesisHistoryEntry"];
export type Assumption = Schemas["Assumption"];
export type ThesisProposal = Schemas["ThesisProposal"];
type AssumptionWatch = Schemas["AssumptionWatch"];
type StateChange = Schemas["StateChange"];

const { thesis, knowledge } = text;

function isLookedAt(fundamental: Fundamental, watch: AssumptionWatch): boolean {
    const name = (watch.subject?.name ?? "").toLowerCase();
    return (fundamental.name ?? "").toLowerCase() === name && fundamental.slots.some((slot) => slot.indicator === watch.indicator);
}

function watchAnchor(watch: AssumptionWatch, known: CompanyKnowledge): string | null {
    if (watch.event != null) return ANCHORS.events;
    const ticker = watch.subject?.ticker;
    const competitor = known.competitors.find((one) => ticker != null && one.competitor?.ticker === ticker);
    if (competitor !== undefined) return fundamentalAnchor(competitor, "competitor");
    const engine = known.revenueEngines.find((one) => isLookedAt(one, watch));
    if (engine !== undefined) return fundamentalAnchor(engine, "engine");
    const cost = known.costLines.find((one) => isLookedAt(one, watch));
    if (cost !== undefined) return fundamentalAnchor(cost, "cost");
    const initiative = known.initiatives.find((one) => isLookedAt(one, watch));
    if (initiative !== undefined) return fundamentalAnchor(initiative, "initiative");
    if (known.result.some((slot) => slot.indicator === watch.indicator)) return ANCHORS.result;
    if (known.capital.some((slot) => slot.indicator === watch.indicator)) return ANCHORS.capital;
    if (known.management.some((slot) => slot.indicator === watch.indicator)) return ANCHORS.management;
    return null;
}

export function watchHref(watch: AssumptionWatch, known: CompanyKnowledge): string | null {
    const anchor = watchAnchor(watch, known);
    return anchor === null ? null : knowledgeHref(anchor);
}

function samePeriod(watch: AssumptionWatch, promise: CompanyPromise): boolean {
    return watch.period == null || promise.target.period == null || watch.period === promise.target.period;
}

export function promisesBehind(watch: AssumptionWatch, promises: CompanyPromise[]): CompanyPromise[] {
    if (watch.indicator == null) return [];
    const subject = (watch.subject?.name ?? "").toLowerCase();
    return promises.filter(
        (promise) =>
            (promise.target.subject ?? "").toLowerCase() === subject &&
            (promise.target.stage != null ? subject !== "" : promise.target.indicator === watch.indicator && samePeriod(watch, promise)),
    );
}

export function watchText(watch: AssumptionWatch, known: CompanyKnowledge): string {
    if (watch.event != null) return thesis.events(knowledge.eventKinds[watch.event]);
    const ticker = watch.subject?.ticker;
    const competitor = known.competitors.find((one) => ticker != null && one.competitor?.ticker === ticker)?.competitor?.name;
    const subject = ticker == null ? watch.subject?.name : (competitor ?? ticker);
    const parts = [watch.indicator == null ? null : knowledge.indicators[watch.indicator], subject, periodText(watch.period ?? null)];
    return parts.filter((part) => part != null && part !== "").join(" · ");
}

function valueKindOf(indicator: Schemas["Indicator"], known: CompanyKnowledge): Schemas["ValueKind"] {
    const fundamentals = [...known.revenueEngines, ...known.costLines, ...known.initiatives, ...known.competitors];
    const slots = [...known.result, ...known.capital, ...known.management, ...fundamentals.flatMap((one) => one.slots)];
    return slots.find((slot) => slot.indicator === indicator)?.kind ?? "number";
}

export function numericThresholdText(assumption: Assumption, known: CompanyKnowledge): string | null {
    const numeric = assumption.numericThreshold;
    const indicator = assumption.watch.indicator;
    if (numeric?.breaks == null || numeric.number == null || indicator == null) return null;
    return thesis.numericThreshold(thesis.sides[numeric.breaks], numberText(valueKindOf(indicator, known), numeric.number));
}

function stateText(state: StateChange): string {
    const change = thesis.stateChange(state.claim, thesis.states[state.state]);
    return state.eventTitle == null ? change : `${change} · ${thesis.causedBy(state.eventTitle)}`;
}

export function thesisWords(history: ThesisHistoryEntry[]): Map<string, string> {
    const words = new Map<string, string>();
    for (const { entry, edit, state } of history) {
        if (entry.subject === null) continue;
        const key = `${entry.subject.kind}:${String(entry.subject.id)}`;
        if (edit !== null) words.set(key, editText(edit));
        if (state !== null) words.set(key, stateText(state));
    }
    return words;
}

export function historyOfAssumption(history: ThesisHistoryEntry[], assumption: Assumption): ThesisHistoryEntry[] {
    return history.filter((one) => one.concerns.some((id) => String(id) === String(assumption.id)));
}
