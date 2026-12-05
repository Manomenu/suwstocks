import type { components } from "../api/openapi";
import { text } from "../text/text";
import { ANCHORS, type CompanyKnowledge, type Fundamental, fundamentalAnchor, periodText } from "./knowledge";

type Schemas = components["schemas"];

export type CompanyThesis = Schemas["CompanyThesis"];
export type ThesisHistoryEntry = Schemas["ThesisHistoryEntry"];
export type Assumption = Schemas["Assumption"];
type AssumptionWatch = Schemas["AssumptionWatch"];
type ThesisEdit = Schemas["ThesisEdit"];
type StateChange = Schemas["StateChange"];

const { thesis, knowledge } = text;

function sameName(fundamental: Fundamental, name: string): boolean {
    return (fundamental.name ?? "").toLowerCase() === name.toLowerCase();
}

function watchAnchor(watch: AssumptionWatch, known: CompanyKnowledge): string | null {
    if (watch.event != null) return ANCHORS.events;
    const ticker = watch.subject?.ticker;
    const competitor = known.competitors.find((one) => ticker != null && one.competitor?.ticker === ticker);
    if (competitor !== undefined) return fundamentalAnchor(competitor, "competitor");
    const name = watch.subject?.name ?? "";
    const engine = known.revenueEngines.find((one) => sameName(one, name));
    if (engine !== undefined) return fundamentalAnchor(engine, "engine");
    const initiative = known.initiatives.find((one) => sameName(one, name));
    if (initiative !== undefined) return fundamentalAnchor(initiative, "initiative");
    if (known.capital.some((slot) => slot.indicator === watch.indicator)) return ANCHORS.capital;
    if (known.management.some((slot) => slot.indicator === watch.indicator)) return ANCHORS.management;
    return null;
}

export function watchHref(watch: AssumptionWatch, known: CompanyKnowledge): string | null {
    const anchor = watchAnchor(watch, known);
    return anchor === null ? null : `#${anchor}`;
}

export function watchText(watch: AssumptionWatch, known: CompanyKnowledge): string {
    if (watch.event != null) return thesis.events(knowledge.eventKinds[watch.event]);
    const ticker = watch.subject?.ticker;
    const competitor = known.competitors.find((one) => ticker != null && one.competitor?.ticker === ticker)?.competitor?.name;
    const subject = ticker == null ? watch.subject?.name : (competitor ?? ticker);
    const parts = [watch.indicator == null ? null : knowledge.indicators[watch.indicator], subject, periodText(watch.period ?? null)];
    return parts.filter((part) => part != null && part !== "").join(" · ");
}

export function editText(edit: ThesisEdit): string {
    const parts = [
        edit.sentence == null ? null : thesis.sentence(edit.sentence),
        edit.marketBlind == null ? null : edit.marketBlind === "" ? thesis.marketBlindRemoved : thesis.marketBlindIs(edit.marketBlind),
        ...edit.assumptions.map((one) => thesis.edits[one.change](one.claim)),
    ];
    return parts.filter((part) => part !== null).join("; ");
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
