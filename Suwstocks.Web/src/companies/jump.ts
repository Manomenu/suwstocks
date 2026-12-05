import type { Company } from "./api";

export interface JumpTarget {
    ticker: string;
    name: string | null;
    followed: boolean;
}

const UNMATCHED = Number.POSITIVE_INFINITY;

function plain(text: string): string {
    return text
        .normalize("NFD")
        .replace(/\p{M}/gu, "")
        .replace(/ł/gu, "l")
        .replace(/Ł/gu, "L")
        .toLowerCase()
        .replace(/[^\p{L}\p{N}]/gu, "");
}

function isSubsequence(letters: string, of: string): boolean {
    let next = 0;
    for (const letter of of) if (letter === letters[next]) next += 1;
    return next === letters.length;
}

export function matchRank(typed: string, company: Pick<Company, "ticker" | "name">): number {
    const letters = plain(typed);
    const ticker = plain(company.ticker);
    const name = plain(company.name);
    const ranks: [boolean, number][] = [
        [ticker === letters, 0],
        [ticker.startsWith(letters), 1],
        [name.startsWith(letters), 2],
        [ticker.includes(letters) || name.includes(letters), 3],
        [isSubsequence(letters, ticker) || isSubsequence(letters, name), 4],
    ];
    return ranks.find(([matches]) => matches)?.[1] ?? UNMATCHED;
}

export function jumpTargets(typed: string, companies: readonly Company[]): JumpTarget[] {
    const query = typed.trim();
    const ticker = query.toUpperCase();
    const followed = companies
        .filter((company) => company.followed)
        .map((company) => ({ company, rank: matchRank(query, company) }))
        .filter(({ rank }) => rank !== UNMATCHED)
        .sort((one, other) => one.rank - other.rank || one.company.ticker.localeCompare(other.company.ticker))
        .map(({ company }) => company);
    if (query === "" || /\s/u.test(query) || followed.some((company) => company.ticker === ticker)) return followed;
    const known = companies.find((company) => company.ticker === ticker);
    return [...followed, { ticker, name: known?.name ?? null, followed: false }];
}
