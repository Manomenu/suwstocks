export function logoPath(ticker: string): string {
    return `/api/logos/${encodeURIComponent(ticker)}`;
}
