import { useEffect } from "react";

import type { ScreenName } from "./screens";
import { SHORTCUTS, type ShortcutId, type ShortcutOf, shortcutsOf } from "./shortcuts";

function belongsElsewhere(event: KeyboardEvent): boolean {
    if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.altKey) return true;
    const target = event.target;
    if (!(target instanceof HTMLElement)) return false;
    return target.isContentEditable || target.closest("input, textarea, select, [role=dialog], [role=alertdialog]") !== null;
}

export function useShortcuts<S extends ScreenName | "everywhere">(scope: S, handlers: Record<ShortcutOf<S>, () => void>) {
    useEffect(() => {
        const ids = shortcutsOf(scope);
        const handled = handlers as Partial<Record<ShortcutId, () => void>>;
        const onKey = (event: KeyboardEvent) => {
            if (belongsElsewhere(event)) return;
            const id = ids.find((one) => SHORTCUTS[one].key === event.key);
            const run = id === undefined ? undefined : handled[id];
            if (run === undefined) return;
            event.preventDefault();
            run();
        };
        window.addEventListener("keydown", onKey);
        return () => {
            window.removeEventListener("keydown", onKey);
        };
    }, [scope, handlers]);
}
