import { expect, type Locator, type Page } from "@playwright/test";

import type { components } from "../src/api/openapi";
import { text } from "../src/text/text";
import { TWIN } from "./research";

type Schemas = components["schemas"];

export const LAST_YEAR = new Date().getUTCFullYear() - 1;
export const BASICS_CHECKED = { timeout: 20_000 };

export interface Filing {
    form: "10-K" | "10-Q";
    filingDate: string;
}

export interface Figures {
    revenue?: Record<number, number>;
    shares?: number;
    diluted?: Record<number, number>;
    filings: Filing[];
}

export function daysAgo(days: number): string {
    const day = new Date();
    day.setUTCDate(day.getUTCDate() - days);
    return day.toISOString().slice(0, 10);
}

function annual(concept: Record<number, number>, unit: string, filings: Filing[]) {
    const tenKs = filings.filter((filing) => filing.form === "10-K");
    return {
        units: {
            [unit]: tenKs.flatMap((filing, index) => {
                const fiscal = Number(filing.filingDate.slice(0, 4)) - 1;
                return [fiscal, fiscal - 1, fiscal - 2]
                    .filter((year) => concept[year] !== undefined)
                    .map((year) => ({
                        start: `${year}-01-01`,
                        end: `${year}-12-31`,
                        val: concept[year],
                        accn: `0009100000-${String(fiscal).slice(2)}-${String(index).padStart(6, "0")}`,
                        fy: fiscal,
                        fp: "FY",
                        form: "10-K",
                        filed: filing.filingDate,
                    }));
            }),
        },
    };
}

function factsOf(figures: Figures) {
    const latest = [...figures.filings].sort((left, right) => right.filingDate.localeCompare(left.filingDate))[0];
    return {
        cik: 0,
        entityName: "Twin company",
        facts: {
            ...(figures.shares === undefined || latest === undefined
                ? {}
                : {
                      dei: {
                          EntityCommonStockSharesOutstanding: {
                              units: {
                                  shares: [
                                      {
                                          end: latest.filingDate,
                                          val: figures.shares,
                                          accn: "0009100000-00-000099",
                                          fy: LAST_YEAR,
                                          fp: "Q3",
                                          form: latest.form,
                                          filed: latest.filingDate,
                                      },
                                  ],
                              },
                          },
                      },
                  }),
            "us-gaap": {
                ...(figures.revenue === undefined ? {} : { Revenues: annual(figures.revenue, "USD", figures.filings) }),
                ...(figures.diluted === undefined
                    ? {}
                    : { WeightedAverageNumberOfDilutedSharesOutstanding: annual(figures.diluted, "shares", figures.filings) }),
            },
        },
    };
}

export async function seedReports(page: Page, ticker: string, figures: Figures): Promise<void> {
    const response = await page.request.post(`${TWIN}/sec/twin/companies`, {
        data: {
            ticker,
            title: `${ticker} Corp.`,
            filings: figures.filings.map((filing, index) => ({
                accessionNumber: `0009100000-${filing.filingDate.replaceAll("-", "").slice(2)}-${String(index).padStart(6, "0")}`,
                form: filing.form,
                filingDate: filing.filingDate,
                reportDate: null,
            })),
            facts: factsOf(figures),
        },
    });
    expect(response.ok(), await response.text()).toBe(true);
}

export async function seedPrice(page: Page, ticker: string, close: number): Promise<void> {
    const closes = [1, 2, 3, 4, 5, 6, 7].map((back) => ({ date: daysAgo(back), adjClose: close }));
    const response = await page.request.post(`${TWIN}/tiingo/twin/prices`, { data: { ticker, closes } });
    expect(response.ok(), await response.text()).toBe(true);
}

export async function seedForecasts(page: Page, ticker: string, current: number, next: number, nextBefore: number): Promise<void> {
    const year = new Date().getUTCFullYear();
    const estimate = (date: string, average: number, before: number) => ({
        date,
        horizon: "fiscal year",
        eps_estimate_average: average.toFixed(4),
        eps_estimate_average_90_days_ago: before.toFixed(4),
        eps_estimate_analyst_count: "12.0000",
    });
    const response = await page.request.post(`${TWIN}/alphavantage/twin/estimates`, {
        data: { symbol: ticker, estimates: [estimate(`${year + 1}-12-31`, next, nextBefore), estimate(`${year}-12-31`, current, current)] },
    });
    expect(response.ok(), await response.text()).toBe(true);
}

export async function basicsOf(page: Page, ticker: string): Promise<Schemas["CompanyBasics"]> {
    let found: Schemas["CompanyBasics"] | undefined;
    await expect
        .poll(async () => {
            const response = await page.request.get(`/api/companies/${ticker}/basics`);
            if (!response.ok()) return false;
            found = (await response.json()) as Schemas["CompanyBasics"];
            return true;
        }, BASICS_CHECKED)
        .toBe(true);
    if (found === undefined) throw new Error(`${ticker} was never checked`);
    return found;
}

export function screen(page: Page): Locator {
    return page.getByRole("region", { name: text.basics.title, exact: true });
}

export function row(page: Page, rule: Schemas["BasicsRule"]): Locator {
    return screen(page).getByRole("listitem", { name: text.basics.rules[rule], exact: true });
}

export const RULES = Object.keys(text.basics.rules) as Schemas["BasicsRule"][];
