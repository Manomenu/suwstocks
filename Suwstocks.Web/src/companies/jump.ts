import type { Company } from "./api";

export interface JumpTarget {
    ticker: string;
    name: string | null;
    followed: boolean;
}

export function jumpTargets(typed: string, companies: readonly Company[]): JumpTarget[] {
    const query = typed.trim();
    const ticker = query.toUpperCase();
    const followed = companies
        .filter((company) => company.followed)
        .filter((company) => company.ticker.startsWith(ticker) || company.name.toLowerCase().includes(query.toLowerCase()))
        .sort((one, other) => one.ticker.localeCompare(other.ticker));
    if (query === "" || /\s/u.test(query) || followed.some((company) => company.ticker === ticker)) return followed;
    const known = companies.find((company) => company.ticker === ticker);
    return [...followed, { ticker, name: known?.name ?? null, followed: false }];
}
