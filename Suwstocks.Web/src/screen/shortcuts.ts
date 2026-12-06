import { text } from "../text/text";
import type { ScreenName } from "./screens";

type Scope = ScreenName | "everywhere";

interface Shortcut {
    key: string;
    scope: Scope;
    label: string;
}

export const SHORTCUTS = {
    "go-to-company": { key: "/", scope: "everywhere", label: text.keys.goToCompany },
    "show-keys": { key: "?", scope: "everywhere", label: text.keys.showKeys },
    "back-to-list": { key: "Escape", scope: "company", label: text.keys.backToList },
    "next-entry": { key: "j", scope: "reading-list", label: text.keys.nextEntry },
    "previous-entry": { key: "k", scope: "reading-list", label: text.keys.previousEntry },
    "open-entry": { key: "Enter", scope: "reading-list", label: text.keys.openEntry },
} as const satisfies Record<string, Shortcut>;

export type ShortcutId = keyof typeof SHORTCUTS;

export type ShortcutOf<S extends Scope> = { [Id in ShortcutId]: (typeof SHORTCUTS)[Id]["scope"] extends S ? Id : never }[ShortcutId];

const CAPS: Partial<Record<string, string>> = { Escape: "Esc" };

export function capOf(id: ShortcutId): string {
    const { key } = SHORTCUTS[id];
    return CAPS[key] ?? key;
}

export function shortcutsOf(scope: Scope): ShortcutId[] {
    return (Object.keys(SHORTCUTS) as ShortcutId[]).filter((id) => SHORTCUTS[id].scope === scope);
}

export function shortcutsOnScreen(screen: ScreenName): ShortcutId[] {
    return [...shortcutsOf("everywhere"), ...shortcutsOf(screen)];
}
