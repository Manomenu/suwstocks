export const COMPANY_ROUTE = "/spolki/:ticker";

export function companyPath(ticker: string): string {
    return `/spolki/${encodeURIComponent(ticker)}`;
}
