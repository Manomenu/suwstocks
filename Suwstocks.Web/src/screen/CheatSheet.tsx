import { Dialog } from "@maniumek/suwfrontkit";
import { ArrowDown, ArrowUp, CornerDownLeft, CornerUpLeft, Keyboard, type LucideIcon, Search } from "lucide-react";

import { text } from "../text/text";
import { KeyCap } from "./KeyCap";
import type { ScreenName } from "./screens";
import { SHORTCUTS, type ShortcutId, shortcutsOnScreen } from "./shortcuts";

const ICONS: Record<ShortcutId, LucideIcon> = {
    "go-to-company": Search,
    "show-keys": Keyboard,
    "back-to-list": CornerUpLeft,
    "next-entry": ArrowDown,
    "previous-entry": ArrowUp,
    "open-entry": CornerDownLeft,
};

export function CheatSheet({ screen, open, onOpenChange }: { screen: ScreenName; open: boolean; onOpenChange: (open: boolean) => void }) {
    return (
        <Dialog open={open} onOpenChange={onOpenChange} title={text.keys.title} closable closeLabel={text.buttons.close}>
            <ul aria-label={text.keys.title} className="flex flex-col gap-2">
                {shortcutsOnScreen(screen).map((id) => {
                    const Icon = ICONS[id];
                    return (
                        <li key={id} className="grid grid-cols-[1.25rem_3rem_1fr] items-center gap-3">
                            <Icon aria-hidden className="size-4 text-muted-foreground" />
                            <KeyCap of={id} />
                            <span>{SHORTCUTS[id].label}</span>
                        </li>
                    );
                })}
            </ul>
        </Dialog>
    );
}
