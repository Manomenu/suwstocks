import { useMutation, useQueryClient } from "@tanstack/react-query";

import { COMPANY_ANCHORS, type CompanyTab, companyPath } from "../screen/screens";
import { text } from "../text/text";
import { codeOf, type ReadingEntry, readingListQuery } from "./api";

export interface Gone {
    entry: ReadingEntry;
    index: number;
    note: string;
    undo: (entry: ReadingEntry) => void;
}

export interface ListChange {
    entry: ReadingEntry;
    index?: number;
}

export function entryKey(entry: ReadingEntry): string {
    return `${entry.kind}:${String(entry.id)}`;
}

export function goneKey(gone: Gone): string {
    return `gone:${entryKey(gone.entry)}`;
}

const PLACES: Record<ReadingEntry["kind"], (id: ReadingEntry["id"]) => { tab: CompanyTab | null; anchor: string }> = {
    thread: (id) => ({ tab: "threads", anchor: COMPANY_ANCHORS.thread(id) }),
    proposal: (id) => ({ tab: "overview", anchor: COMPANY_ANCHORS.proposal(id) }),
    research: () => ({ tab: null, anchor: COMPANY_ANCHORS.research }),
};

export function addressOf(entry: ReadingEntry): string {
    const { tab, anchor } = PLACES[entry.kind](entry.id);
    return companyPath(entry.company, tab, anchor);
}

export function refusalText(error: unknown): string {
    const code = codeOf(error);
    return code === null ? text.app.saveFailed : text.refusals[code];
}

function changedList(list: ReadingEntry[], { entry, index }: ListChange, how: "remove" | "restore"): ReadingEntry[] {
    const without = list.filter((one) => entryKey(one) !== entryKey(entry));
    if (how === "remove") return without;
    return [...without.slice(0, index ?? 0), entry, ...without.slice(index ?? 0)];
}

export function useListChange<I extends ListChange>(run: (input: I) => Promise<unknown>, how: "remove" | "restore") {
    const client = useQueryClient();
    const { queryKey } = readingListQuery;
    return useMutation({
        mutationFn: run,
        onMutate: async (input: I) => {
            await client.cancelQueries({ queryKey });
            const before = client.getQueryData(queryKey);
            client.setQueryData(queryKey, (list) => (list === undefined ? list : changedList(list, input, how)));
            return { before };
        },
        onError: (_error, _input, context) => {
            client.setQueryData(queryKey, context?.before);
        },
        onSettled: () => client.invalidateQueries(),
    });
}
