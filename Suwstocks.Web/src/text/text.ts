import type { components } from "../api/openapi";

type Schemas = components["schemas"];

const pl = {
    locale: "pl-PL",
    app: {
        name: "suwstocks",
        failed: "Coś poszło nie tak",
        saveFailed: "Nie udało się zapisać. Spróbuj ponownie.",
    },
    buttons: {
        follow: "Zacznij śledzić",
        stopFollowing: "Przestań śledzić",
        retry: "Spróbuj ponownie",
        close: "Zamknij",
        showKeys: "Pokaż klawisze",
    },
    screen: {
        failed: "Nie udało się wczytać",
        failedReason: "Serwer nie odpowiada.",
        offline: (time: string) => `Brak połączenia, stan z ${time}.`,
    },
    keys: {
        title: "Klawisze",
        goToCompany: "Znajdź spółkę",
        showKeys: "Pokaż klawisze",
        backToList: "Do listy",
    },
    bar: {
        readingList: "Do przeczytania",
        count: (count: number) => ` · ${count}`,
        goToCompany: "Przejdź do spółki",
        targets: "Pasujące spółki",
        notFollowed: "nie śledzisz",
    },
    reading: {
        title: "Do przeczytania",
        empty: "Nic nie wymaga uwagi.",
    },
    companies: {
        name: "Nazwa",
        nameHint: "Np. Apple Inc.",
        unknown: "Tej spółki jeszcze tu nie ma.",
        followed: "Śledzisz tę spółkę.",
        notFollowed: "Nie śledzisz tej spółki.",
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
