import type { components } from "../api/openapi";

type Schemas = components["schemas"];

const pl = {
    locale: "pl-PL",
    app: {
        name: "suwstocks",
        failed: "Coś poszło nie tak",
        retry: "Spróbuj ponownie",
        saveFailed: "Nie udało się zapisać. Spróbuj ponownie.",
    },
    reading: {
        title: "Do przeczytania",
        empty: "Nic nie wymaga uwagi.",
    },
    companies: {
        followedTitle: "Śledzone spółki",
        noneFollowed: "Nie śledzisz jeszcze żadnej spółki.",
        loading: "Wczytuję spółki…",
        ticker: "Ticker",
        tickerHint: "Spółka notowana w USA, np. AAPL albo BRK.B.",
        name: "Nazwa",
        nameHint: "Potrzebna, gdy spółki jeszcze nie ma, np. Apple Inc.",
        follow: "Zacznij śledzić",
        stopFollowing: "Przestań śledzić",
        followed: "Śledzisz tę spółkę.",
        notFollowed: "Nie śledzisz tej spółki.",
        loadingCompany: "Wczytuję spółkę…",
        notFoundTitle: "Nie ma takiej spółki",
        notFound: (ticker: string) => `Żadna spółka nie ma tickera ${ticker}.`,
        back: "Wróć do listy",
    },
    journal: {
        title: "Historia",
        empty: "Nic się jeszcze nie wydarzyło.",
        reason: "Dlaczego",
        changed: (action: string, change: string) => `${action}: ${change}`,
        pages: "Strony",
        previous: "Poprzednia",
        next: "Następna",
        loading: "Wczytuję…",
        page: (page: number, pages: number | null) => (pages === null ? `Strona ${page}` : `Strona ${page} z ${pages}`),
        actors: {
            owner: "Ty",
            agent: "Agent",
            claude: "Claude",
            "owner-via-claude": "Ty, przez Claude'a",
        } satisfies Record<Schemas["Actor"], string>,
        actions: {
            "start-following-company": "Rozpoczęto śledzenie spółki",
            "stop-following-company": "Zakończono śledzenie spółki",
        } satisfies Record<Schemas["ActionName"], string>,
    },
    refusals: {
        "actor-not-allowed": "Tej akcji nie możesz tu wykonać.",
        "ticker-invalid": "Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B.",
        "company-name-missing": "Tej spółki jeszcze nie ma: wpisz jej nazwę.",
        "company-unknown": "Nie ma spółki o tym tickerze.",
        "company-already-followed": "Już śledzisz tę spółkę.",
        "company-not-followed": "Nie śledzisz tej spółki.",
    } satisfies Record<Schemas["ActionRefusal"], string>,
};

export const text = pl;
