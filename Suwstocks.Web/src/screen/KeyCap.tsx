import { capOf, type ShortcutId } from "./shortcuts";

export function KeyCap({ of }: { of: ShortcutId }) {
    return (
        <kbd className="inline-flex h-5 min-w-5 items-center justify-center rounded-sm border border-border bg-secondary px-1 font-mono text-xs text-muted-foreground">
            {capOf(of)}
        </kbd>
    );
}
