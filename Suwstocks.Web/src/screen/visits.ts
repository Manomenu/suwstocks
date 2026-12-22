import { useSyncExternalStore } from "react";

interface Visits {
    back: string | undefined;
    forward: string | undefined;
}

function pathOf(entry: NavigationHistoryEntry | undefined): string | undefined {
    return entry?.url ? new URL(entry.url).pathname : undefined;
}

function read(): Visits {
    const entries = navigation.entries();
    const at = navigation.currentEntry?.index ?? -1;
    return { back: pathOf(entries[at - 1]), forward: pathOf(entries[at + 1]) };
}

let visits = read();

function subscribe(listener: () => void) {
    const update = () => {
        visits = read();
        listener();
    };
    navigation.addEventListener("currententrychange", update);
    return () => navigation.removeEventListener("currententrychange", update);
}

export function useVisits(): Visits {
    return useSyncExternalStore(subscribe, () => visits);
}
