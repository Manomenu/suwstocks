import type { components } from "../api/openapi";
import type { CompanyEvent } from "./knowledge";
import type { ThesisHistoryEntry } from "./thesis";
import { assumptionRemoved, type CompanyThread, type CompanyThreads } from "./threads";

type Schemas = components["schemas"];

export type DailyClose = Schemas["DailyClose"];
type Verdict = Schemas["Verdict"];
type ThesisEdit = Schemas["ThesisEdit"];
type TimelineEntry = CompanyThread["timeline"][number];

const THESIS_CHANGES: readonly Schemas["ActionName"][] = ["change-thesis", "accept-proposal"];

export type Marker =
    | { kind: "thesis"; key: string; day: string; irrelevant: false; entry: ThesisHistoryEntry; edit: ThesisEdit }
    | { kind: "signal"; key: string; day: string; irrelevant: boolean; thread: CompanyThread; entry: TimelineEntry }
    | { kind: "move"; key: string; day: string; irrelevant: true; event: CompanyEvent; verdict: Verdict };

export interface Shown {
    thesisHistory: ThesisHistoryEntry[];
    threads: CompanyThreads;
    events: CompanyEvent[];
}

export function yearsBefore(today: string, years: number): string {
    const day = new Date(`${today}T00:00:00Z`);
    day.setUTCFullYear(day.getUTCFullYear() - years);
    return day.toISOString().slice(0, 10);
}

function thesisMarkers(history: ThesisHistoryEntry[]): Marker[] {
    return history.flatMap((entry) =>
        entry.edit !== null && THESIS_CHANGES.includes(entry.entry.action)
            ? [
                  {
                      kind: "thesis",
                      key: `thesis:${String(entry.entry.id)}`,
                      day: entry.entry.at.slice(0, 10),
                      irrelevant: false,
                      entry,
                      edit: entry.edit,
                  },
              ]
            : [],
    );
}

function signalMarkers(threads: CompanyThread[]): Marker[] {
    return threads.flatMap((thread) =>
        thread.timeline.map((entry) => ({
            kind: "signal" as const,
            key: `entry:${String(entry.id)}`,
            day: entry.occurredOn,
            irrelevant: thread.closedAs === "noise" || assumptionRemoved(thread),
            thread,
            entry,
        })),
    );
}

function noiseMoves({ threads, events }: Shown): Marker[] {
    const threaded = new Set(threads.threads.flatMap((thread) => thread.timeline.map((entry) => String(entry.event))));
    return events.flatMap((event) => {
        if (event.kind !== "price-move" || threaded.has(String(event.id))) return [];
        const current = threads.verdicts.filter((verdict) => String(verdict.event) === String(event.id) && verdict.replacedAt === null);
        const [verdict] = current;
        if (verdict === undefined || current.some((one) => one.kind !== "noise")) return [];
        return [{ kind: "move", key: `move:${String(event.id)}`, day: event.occurredOn, irrelevant: true, event, verdict }];
    });
}

export function markers(shown: Shown, from: string, withIrrelevant: boolean): Marker[] {
    return [...thesisMarkers(shown.thesisHistory), ...signalMarkers(shown.threads.threads), ...noiseMoves(shown)]
        .filter((marker) => marker.day >= from && (withIrrelevant || !marker.irrelevant))
        .sort((one, other) => other.day.localeCompare(one.day));
}

export function share(day: string, from: string, to: string): number {
    return Math.min(1, Math.max(0, (Date.parse(day) - Date.parse(from)) / (Date.parse(to) - Date.parse(from))));
}

export function pricePath(closes: DailyClose[], from: string, to: string, width: number, height: number): string {
    const values = closes.map((close) => Number(close.adjClose));
    const low = Math.min(...values);
    const high = Math.max(...values);
    const range = high - low || 1;
    return closes
        .map((close, index) => {
            const x = share(close.day, from, to) * width;
            const y = height - ((Number(close.adjClose) - low) / range) * height;
            return `${index === 0 ? "M" : "L"}${x.toFixed(1)},${y.toFixed(1)}`;
        })
        .join(" ");
}

export function level(closes: DailyClose[], day: string): number {
    const values = closes.map((close) => Number(close.adjClose));
    const low = Math.min(...values);
    const range = Math.max(...values) - low || 1;
    const at = closes.filter((close) => close.day <= day).at(-1) ?? closes[0];
    return at === undefined ? 0 : (Number(at.adjClose) - low) / range;
}

const NEAR = 0.015;

export interface Cluster {
    key: string;
    markers: Marker[];
}

export function clusters(list: Marker[], from: string, to: string): Cluster[] {
    const groups: { at: number; markers: Marker[] }[] = [];
    for (const marker of [...list].reverse()) {
        const at = share(marker.day, from, to);
        const last = groups.at(-1);
        if (last !== undefined && at - last.at < NEAR) last.markers.push(marker);
        else groups.push({ at, markers: [marker] });
    }
    return groups.map((one) => ({ key: `group:${one.markers.map((marker) => marker.key).join(",")}`, markers: one.markers }));
}
