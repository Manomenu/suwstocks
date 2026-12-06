import { History } from "@maniumek/suwfrontkit";
import type { ReactNode } from "react";

import { text } from "../text/text";
import type { JournalEntry } from "./api";

const PAGE_SIZE = 15;

export function JournalHistory({
    entries,
    words,
    title = text.journal.title,
    summary = title,
}: {
    entries: JournalEntry[];
    words: Map<string, string>;
    title?: string;
    summary?: ReactNode;
}) {
    const { journal } = text;
    return (
        <details className="text-sm">
            <summary className="cursor-pointer text-muted-foreground hover:text-foreground">{summary}</summary>
            <History
                className="pt-2"
                pageSize={PAGE_SIZE}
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
        </details>
    );
}
