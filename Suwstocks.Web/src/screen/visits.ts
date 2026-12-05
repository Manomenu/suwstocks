import { useSyncExternalStore } from "react";

interface Visits {
    paths: string[];
    at: number;
}

interface Stamp {
    visit: number;
    visits: string[];
}

const listeners = new Set<() => void>();
let visits: Visits = { paths: [], at: -1 };

function stampOf(state: unknown): Stamp | null {
    if (typeof state !== "object" || state === null || !("visit" in state) || !("visits" in state)) return null;
    const { visit, visits: paths } = state;
    return typeof visit === "number" && Array.isArray(paths) ? { visit, visits: paths.map(String) } : null;
}

function record(replaced: boolean) {
    const state: unknown = history.state;
    const stamp = stampOf(state);
    if (stamp !== null) {
        visits = { paths: visits.paths.length > 0 ? visits.paths : stamp.visits, at: stamp.visit };
    } else {
        const at = replaced ? Math.max(visits.at, 0) : visits.at + 1;
        visits = { paths: [...visits.paths.slice(0, at), window.location.pathname], at };
    }
    if (stamp?.visit !== visits.at || stamp.visits.join("\n") !== visits.paths.join("\n")) {
        history.replaceState({ ...(typeof state === "object" ? state : {}), visit: visits.at, visits: visits.paths }, "");
    }
    listeners.forEach((listener) => {
        listener();
    });
}

for (const type of ["popstate", "pushState", "hashchange"]) window.addEventListener(type, () => record(false));
window.addEventListener("replaceState", () => record(true));
record(false);

function subscribe(listener: () => void) {
    listeners.add(listener);
    return () => listeners.delete(listener);
}

export function useVisits(): { back: string | undefined; forward: string | undefined } {
    const now = useSyncExternalStore(subscribe, () => visits);
    return { back: now.paths[now.at - 1], forward: now.paths[now.at + 1] };
}
