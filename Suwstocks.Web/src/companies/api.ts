import { ApiError, dataOf, refusalReader } from "@maniumek/suwfrontkit";
import { queryOptions } from "@tanstack/react-query";

import { api } from "../api/client";
import type { components } from "../api/openapi";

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

export function companyQuery(ticker: string) {
    return queryOptions({
        queryKey: ["company", ticker],
        queryFn: async () => {
            const [company, history] = await Promise.all([fetchCompany(ticker), fetchHistory(ticker)]);
            return company === null ? null : { company, history };
        },
    });
}

export function startFollowing(ticker: string, name: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/start-following-company", { body: { ticker, name } }));
}

export function stopFollowing(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/stop-following-company", { body: { ticker } }));
}
