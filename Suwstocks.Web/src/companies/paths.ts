export function companyPath(ticker: string): string {
    return `/spolki/${encodeURIComponent(ticker)}`;
}

export function logoPath(ticker: string): string {
    return `/api/logos/${encodeURIComponent(ticker)}`;
}
