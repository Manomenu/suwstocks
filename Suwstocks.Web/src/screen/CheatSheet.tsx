import { Button } from "@maniumek/suwfrontkit";
import { ArrowDown, ArrowUp, CornerDownLeft, CornerUpLeft, Keyboard, type LucideIcon, Search } from "lucide-react";
import { useId, useState } from "react";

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

function closeOnEscape(close: () => void) {
    return () => {
        const onKey = (event: KeyboardEvent) => {
            if (event.key !== "Escape") return;
            event.preventDefault();
            close();
        };
        window.addEventListener("keydown", onKey, true);
        return () => {
            window.removeEventListener("keydown", onKey, true);
        };
    };
}

export function useCheatSheet() {
    const [pinned, setPinned] = useState(false);
    const [hovered, setHovered] = useState(false);
    const [focused, setFocused] = useState(false);
    const shown = pinned || hovered || focused;

    const close = () => {
        setPinned(false);
        setHovered(false);
        setFocused(false);
    };

    const toggle = () => {
        setPinned(!shown);
        if (shown) {
            setHovered(false);
            setFocused(false);
        }
    };
    return { shown, pinned, setPinned, setHovered, setFocused, toggle, close };
}

type Sheet = ReturnType<typeof useCheatSheet>;

export function CheatSheet({ screen, sheet }: { screen: ScreenName; sheet: Sheet }) {
    const id = useId();
    return (
        <div
            className="relative"
            onPointerEnter={(event) => {
                if (event.pointerType === "mouse") sheet.setHovered(true);
            }}
            onPointerLeave={(event) => {
                if (event.pointerType === "mouse") sheet.setHovered(false);
            }}
        >
            <Button
                type="button"
                variant="ghost"
                size="sm"
                aria-label={text.buttons.showKeys}
                aria-expanded={sheet.shown}
                aria-controls={id}
                onClick={() => {
                    sheet.setPinned(!sheet.pinned);
                }}
                onFocus={(event) => {
                    if (event.currentTarget.matches(":focus-visible")) sheet.setFocused(true);
                }}
                onBlur={() => {
                    sheet.setFocused(false);
                }}
            >
                <Keyboard aria-hidden />
                <KeyCap of="show-keys" />
            </Button>
            {sheet.shown && (
                <dialog
                    ref={closeOnEscape(sheet.close)}
                    open
                    id={id}
                    aria-label={text.keys.title}
                    className="absolute top-full right-0 left-auto z-20 m-0 bg-transparent pt-2 text-foreground"
                >
                    <div className="flex w-64 flex-col gap-3 rounded-md border border-border bg-card p-4">
                        <p className="font-semibold">{text.keys.title}</p>
                        <ul aria-label={text.keys.title} className="flex flex-col gap-2">
                            {shortcutsOnScreen(screen).map((shortcut) => {
                                const Icon = ICONS[shortcut];
                                return (
                                    <li key={shortcut} className="grid grid-cols-[1.25rem_3rem_1fr] items-center gap-3">
                                        <Icon aria-hidden className="size-4 text-muted-foreground" />
                                        <KeyCap of={shortcut} />
                                        <span>{SHORTCUTS[shortcut].label}</span>
                                    </li>
                                );
                            })}
                        </ul>
                    </div>
                </dialog>
            )}
        </div>
    );
}
