import { Check, type LucideIcon, Undo2, VolumeX, X } from "lucide-react";

import { text } from "../text/text";

const ICONS = {
    accept: Check,
    reject: X,
    closeAsNoise: VolumeX,
    undo: Undo2,
} satisfies Partial<Record<keyof typeof text.buttons, LucideIcon>>;

export function ActionLabel({ action }: { action: keyof typeof ICONS }) {
    const Icon = ICONS[action];
    return (
        <>
            <Icon aria-hidden />
            {text.buttons[action]}
        </>
    );
}
