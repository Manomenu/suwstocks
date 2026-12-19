import { dataOf, refusalReader } from "@maniumek/suwfrontkit";
import { queryOptions } from "@tanstack/react-query";

import { api } from "../api/client";
import type { components } from "../api/openapi";

type Schemas = components["schemas"];

export type ReadingEntry = Schemas["ReadingEntry"];
export type JournalEntry = Schemas["JournalEntry"];
export type CompanyCheck = Schemas["CompanyCheck"];

export const { codeOf } = refusalReader<Schemas["ActionRefusal"]>();

export const readingListQuery = queryOptions({
    queryKey: ["reading-list"],
    queryFn: () => dataOf(api.GET("/api/reading-list")),
});

export const checksQuery = queryOptions({
    queryKey: ["research", "checks"],
    queryFn: () => dataOf(api.GET("/api/research/checks")),
});

type Mark = "/api/actions/mark-as-read" | "/api/actions/mark-as-unread";

async function markWhole(path: Mark, { kind, id, proposal }: ReadingEntry): Promise<void> {
    await dataOf(api.POST(path, { body: { kind, id } }));
    if (kind === "thread" && proposal !== null) await dataOf(api.POST(path, { body: { kind: "proposal", id: proposal.id } }));
}

export function markAsRead(entry: ReadingEntry): Promise<void> {
    return markWhole("/api/actions/mark-as-read", entry);
}

export function markAsUnread(entry: ReadingEntry): Promise<void> {
    return markWhole("/api/actions/mark-as-unread", entry);
}

export function closeAsNoise({ id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/close-thread", { body: { thread: id, as: "noise" } }));
}

export function reopen({ id }: ReadingEntry): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/reopen-thread", { body: { thread: id } }));
}

export function decide(proposal: number | string, accept: boolean, reason: string | null): Promise<JournalEntry> {
    const body = { proposal, reason };
    return dataOf(accept ? api.POST("/api/actions/accept-proposal", { body }) : api.POST("/api/actions/reject-proposal", { body }));
}
