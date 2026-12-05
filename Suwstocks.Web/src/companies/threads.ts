import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];

export type CompanyThreads = Schemas["CompanyThreads"];
export type CompanyThread = Schemas["CompanyThread"];

const { threads } = text;

export function threadAnchor(thread: Pick<CompanyThread, "id">): string {
    return `watek-${String(thread.id)}`;
}

export function openThreads(shown: CompanyThreads): CompanyThread[] {
    return shown.threads.filter((thread) => thread.closedAs === null && !thread.assumptionRemoved);
}

export function threadWords(shown: CompanyThreads): Map<string, string> {
    const words = new Map<string, string>();
    for (const thread of shown.threads) {
        words.set(`thread:${String(thread.id)}`, thread.title);
        for (const entry of thread.timeline) {
            words.set(`thread-entry:${String(entry.id)}`, `${thread.title}: ${entry.summary}`);
        }
    }
    for (const verdict of shown.verdicts) {
        words.set(`verdict:${String(verdict.id)}`, `${verdict.eventTitle}: ${threads.verdicts[verdict.kind]}`);
    }
    return words;
}
