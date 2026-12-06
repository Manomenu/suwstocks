export function companyPath(ticker: string): string {
    return `/spolki/${encodeURIComponent(ticker)}`;
}

export function chartPath(ticker: string): string {
    return `${companyPath(ticker)}/wykres`;
}

export function logoPath(ticker: string): string {
    return `/api/logos/${encodeURIComponent(ticker)}`;
}
