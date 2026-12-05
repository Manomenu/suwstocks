import { dataOf, refusalReader } from "@maniumek/suwfrontkit";
import { queryOptions } from "@tanstack/react-query";

import { api } from "../api/client";
import type { components } from "../api/openapi";

type Schemas = components["schemas"];

export type ReadingEntry = Schemas["ReadingEntry"];
export type JournalEntry = Schemas["JournalEntry"];

export const { codeOf } = refusalReader<Schemas["ActionRefusal"]>();

export const readingListQuery = queryOptions({
    queryKey: ["reading-list"],
    queryFn: () => dataOf(api.GET("/api/reading-list")),
});

export function markAsRead({ kind, id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/mark-as-read", { body: { kind, id } }));
}

export function markAsUnread({ kind, id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/mark-as-unread", { body: { kind, id } }));
}

export function closeAsNoise({ id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/close-thread", { body: { thread: id, as: "noise" } }));
}

export function reopen({ id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/reopen-thread", { body: { thread: id } }));
}

export function decide(proposal: number | string, accept: boolean): Promise<JournalEntry> {
    const body = { proposal };
    return dataOf(accept ? api.POST("/api/actions/accept-proposal", { body }) : api.POST("/api/actions/reject-proposal", { body }));
}
