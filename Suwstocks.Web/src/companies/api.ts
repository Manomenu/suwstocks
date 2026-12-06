import { ApiError, dataOf, refusalReader } from "@maniumek/suwfrontkit";
import { queryOptions } from "@tanstack/react-query";

import { api } from "../api/client";
import type { components } from "../api/openapi";
import type { CompanyEvent, CompanyKnowledge } from "./knowledge";

type Schemas = components["schemas"];

export type Company = Schemas["Company"];
export type JournalEntry = Schemas["JournalEntry"];

export const { codeOf } = refusalReader<Schemas["ActionRefusal"]>();

export const companiesQuery = queryOptions({
    queryKey: ["companies"],
    queryFn: () => dataOf(api.GET("/api/companies")),
});

async function fetchCompany(ticker: string): Promise<Company | null> {
    try {
        return await dataOf(api.GET("/api/companies/{ticker}", { params: { path: { ticker } } }));
    } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null;
        throw error;
    }
}

function fetchHistory(ticker: string): Promise<JournalEntry[]> {
    return dataOf(api.GET("/api/companies/{ticker}/history", { params: { path: { ticker } } }));
}

function fetchKnowledge(ticker: string, asOf: string | null): Promise<CompanyKnowledge> {
    return dataOf(api.GET("/api/companies/{ticker}/knowledge", { params: { path: { ticker }, query: asOf === null ? {} : { asOf } } }));
}

function fetchEvents(ticker: string, asOf: string | null): Promise<CompanyEvent[]> {
    return dataOf(api.GET("/api/companies/{ticker}/events", { params: { path: { ticker }, query: asOf === null ? {} : { asOf } } }));
}

async function fetchKnown(ticker: string, asOf: string | null): Promise<{ known: CompanyKnowledge; events: CompanyEvent[] }> {
    const [known, events] = await Promise.all([fetchKnowledge(ticker, asOf), fetchEvents(ticker, asOf)]);
    return { known, events };
}

export function companyQuery(ticker: string, asOf: string | null) {
    return queryOptions({
        queryKey: ["company", ticker, asOf],
        queryFn: async () => {
            const [company, history] = await Promise.all([fetchCompany(ticker), fetchHistory(ticker)]);
            if (company === null) return null;
            const [shown, now] = await Promise.all([fetchKnown(ticker, asOf), asOf === null ? null : fetchKnown(ticker, null)]);
            return {
                company,
                history,
                known: shown.known,
                events: shown.events.filter((event) => event.mergedAt === null),
                named: now ?? shown,
            };
        },
        placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[1] === ticker ? previous : undefined),
    });
}

export function startFollowing(ticker: string, name: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/start-following-company", { body: { ticker, name } }));
}

export function stopFollowing(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/stop-following-company", { body: { ticker } }));
}
