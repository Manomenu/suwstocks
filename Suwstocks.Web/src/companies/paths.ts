export function companyPath(ticker: string): string {
    return `/spolki/${encodeURIComponent(ticker)}`;
}
