import { ApiError, dataOf, refusalReader } from "@maniumek/suwfrontkit";
import { queryOptions } from "@tanstack/react-query";

import { api } from "../api/client";
import type { components } from "../api/openapi";
import type { DailyClose } from "./chart";
import type { CompanyEvent, CompanyKnowledge } from "./knowledge";
import type { CompanyThesis, ThesisHistoryEntry } from "./thesis";
import type { CompanyThreads } from "./threads";

type Schemas = components["schemas"];

export type Company = Schemas["Company"];
export type JournalEntry = Schemas["JournalEntry"];
export type ResearchRun = Schemas["ResearchRun"];
export type ResearchFailure = Schemas["ResearchFailure"];
export type CompanyCheck = Schemas["CompanyCheck"];
export type ListedCompany = Schemas["ListedCompany"];
export type BudgetProfile = Schemas["BudgetProfile"];
export type BudgetOption = Schemas["BudgetOption"];

export const { codeOf } = refusalReader<Schemas["ActionRefusal"]>();

export const companiesQuery = queryOptions({
    queryKey: ["companies"],
    queryFn: () => dataOf(api.GET("/api/companies")),
});

export function listedCompaniesQuery(typed: string) {
    const query = typed.trim();
    return queryOptions({
        queryKey: ["listed-companies", query],
        queryFn: () => dataOf(api.GET("/api/listed-companies", { params: { query: { query } } })),
        staleTime: Number.POSITIVE_INFINITY,
    });
}

async function fetchCompany(ticker: string): Promise<Company | null> {
    try {
        return await dataOf(api.GET("/api/companies/{ticker}", { params: { path: { ticker } } }));
    } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null;
        throw error;
    }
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

function fetchThesis(ticker: string): Promise<CompanyThesis> {
    return dataOf(api.GET("/api/companies/{ticker}/thesis", { params: { path: { ticker } } }));
}

function fetchThesisHistory(ticker: string): Promise<ThesisHistoryEntry[]> {
    return dataOf(api.GET("/api/companies/{ticker}/thesis/history", { params: { path: { ticker } } }));
}

function fetchThreads(ticker: string): Promise<CompanyThreads> {
    return dataOf(api.GET("/api/companies/{ticker}/threads", { params: { path: { ticker } } }));
}

export type Transcript = Schemas["Transcript"];

export function callQuery(ticker: string, quarter: string) {
    return queryOptions({
        queryKey: ["call", ticker, quarter],
        queryFn: async (): Promise<Transcript | null> => {
            try {
                return await dataOf(api.GET("/api/companies/{ticker}/transcripts/{quarter}", { params: { path: { ticker, quarter } } }));
            } catch (error) {
                if (error instanceof ApiError && error.status === 404) return null;
                throw error;
            }
        },
    });
}

export type Consensus = Schemas["Consensus"];

export function consensusQuery(ticker: string, day: string) {
    return queryOptions({
        queryKey: ["consensus", ticker, day],
        queryFn: async (): Promise<Consensus | null> => {
            try {
                return await dataOf(api.GET("/api/companies/{ticker}/consensus/{day}", { params: { path: { ticker, day } } }));
            } catch (error) {
                if (error instanceof ApiError && error.status === 404) return null;
                throw error;
            }
        },
    });
}

export function companyQuery(ticker: string, asOf: string | null) {
    return queryOptions({
        queryKey: ["company", ticker, asOf],
        queryFn: async () => {
            const company = await fetchCompany(ticker);
            if (company === null) return null;
            const [shown, now, thesis, thesisHistory, threads] = await Promise.all([
                fetchKnown(ticker, asOf),
                asOf === null ? null : fetchKnown(ticker, null),
                fetchThesis(ticker),
                fetchThesisHistory(ticker),
                fetchThreads(ticker),
            ]);
            return {
                company,
                known: shown.known,
                events: shown.events.filter((event) => event.mergedAt === null),
                named: now ?? shown,
                thesis,
                thesisHistory,
                threads,
            };
        },
        placeholderData: (previous, previousQuery) => (previousQuery?.queryKey[1] === ticker ? previous : undefined),
    });
}

function fetchPrices(ticker: string): Promise<DailyClose[]> {
    return dataOf(api.GET("/api/companies/{ticker}/prices", { params: { path: { ticker } } }));
}

export function pricesQuery(ticker: string) {
    return queryOptions({
        queryKey: ["prices", ticker],
        queryFn: () => fetchPrices(ticker),
    });
}

export function addCompany(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/add-company", { body: { ticker } }));
}

export const budgetOptionsQuery = queryOptions({
    queryKey: ["research", "budgets"],
    queryFn: () => dataOf(api.GET("/api/research/budgets")),
    staleTime: Number.POSITIVE_INFINITY,
});

export function companyBudgetQuery(ticker: string) {
    return queryOptions({
        queryKey: ["company-budget", ticker],
        queryFn: () => dataOf(api.GET("/api/companies/{ticker}/budget", { params: { path: { ticker } } })),
    });
}

export function setDailyBudget(ticker: string, budget: BudgetProfile): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/set-daily-budget", { body: { ticker, budget } }));
}

export function startFollowing(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/start-following-company", { body: { ticker } }));
}

export function decide(proposal: number | string, accept: boolean): Promise<JournalEntry> {
    const body = { proposal };
    return dataOf(accept ? api.POST("/api/actions/accept-proposal", { body }) : api.POST("/api/actions/reject-proposal", { body }));
}

export function stopFollowing(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/stop-following-company", { body: { ticker } }));
}

export const researchQuery = queryOptions({
    queryKey: ["research"],
    queryFn: () => dataOf(api.GET("/api/research")),
});

export const checksQuery = queryOptions({
    queryKey: ["research", "checks"],
    queryFn: () => dataOf(api.GET("/api/research/checks")),
});

export function closeAsNoise(thread: number | string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/close-thread", { body: { thread, as: "noise" } }));
}

export function reopenThread(thread: number | string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/reopen-thread", { body: { thread } }));
}

export const debugQuery = queryOptions({
    queryKey: ["debug"],
    queryFn: () => dataOf(api.GET("/api/debug")),
    staleTime: Number.POSITIVE_INFINITY,
});

export type ReplayState = Schemas["ReplayState"];

export const { codeOf: replayRefusalOf } = refusalReader<Schemas["ReplayRefusal"]>();

export const replayQuery = queryOptions({
    queryKey: ["replay"],
    queryFn: () => dataOf(api.GET("/api/replay")),
});

export function startReplay(day: string): Promise<ReplayState> {
    return dataOf(api.POST("/api/replay/start", { body: { day } }));
}

export function nextDay(): Promise<ReplayState> {
    return dataOf(api.POST("/api/replay/next-day"));
}

export function goToDay(day: string): Promise<ReplayState> {
    return dataOf(api.POST("/api/replay/go-to", { body: { day } }));
}

export function researchAgain(ticker: string): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/research-company", { body: { ticker }, params: { header: { Actor: "owner-in-debug" } } }));
}

export type CompanyBasics = Schemas["CompanyBasics"];
export type BasicsAnswer = Schemas["BasicsAnswer"];
export type BasicsSummary = Schemas["BasicsSummary"];

async function fetchBasics(ticker: string): Promise<CompanyBasics | null> {
    try {
        return await dataOf(api.GET("/api/companies/{ticker}/basics", { params: { path: { ticker } } }));
    } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null;
        throw error;
    }
}

export function basicsQuery(ticker: string) {
    return queryOptions({
        queryKey: ["basics", ticker],
        queryFn: () => fetchBasics(ticker),
    });
}

export const basicsListQuery = queryOptions({
    queryKey: ["basics"],
    queryFn: () => dataOf(api.GET("/api/basics")),
});

export function researchFirst(ticker: string, budget: BudgetProfile): Promise<JournalEntry> {
    return dataOf(api.POST("/api/actions/research-company", { body: { ticker, budget } }));
}
