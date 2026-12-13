const TECHNICAL_WORDS: readonly RegExp[] = [
    /OpenRouter/iu,
    /\bSEC\b/u,
    /EDGAR/iu,
    /\.env\b/iu,
    /__/u,
    /\bAPI\b/iu,
    /\bHTTP/iu,
    /\bMCP\b/iu,
    /\bserver/iu,
    /\bkey\b/iu,
    /token/iu,
    /\bmodel/iu,
    /\b[\w-]+\/[\w.:-]+/u,
];

export function technicalWordsIn(message: string): string[] {
    return TECHNICAL_WORDS.flatMap((word) => message.match(word)?.[0] ?? []);
}
