import { History } from "@maniumek/suwfrontkit";

import { text } from "../text/text";
import type { JournalEntry } from "./api";

export function JournalHistory({
    entries,
    words,
    title = text.journal.title,
}: {
    entries: JournalEntry[];
    words: Map<string, string>;
    title?: string;
}) {
    const { journal } = text;
    return (
        <History
            entries={entries.map((entry) => {
                const action = journal.actions[entry.action];
                const what = entry.subject === null ? undefined : words.get(`${entry.subject.kind}:${String(entry.subject.id)}`);
                return {
                    id: String(entry.id),
                    at: entry.at,
                    who: journal.actors[entry.actor],
                    what: what === undefined ? action : journal.changed(action, what),
                    ...(entry.reason === null ? {} : { details: entry.reason }),
                };
            })}
            locale={text.locale}
            labels={{
                list: title,
                empty: journal.empty,
                details: journal.reason,
                pages: journal.pages,
                previous: journal.previous,
                next: journal.next,
                loading: journal.loading,
                page: journal.page,
            }}
        />
    );
}
