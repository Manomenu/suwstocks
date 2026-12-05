import { Button } from "@maniumek/suwfrontkit";
import { UserRound } from "lucide-react";
import { useEffect, useId, useRef, useState } from "react";

import { ClaudeDesktop } from "./ClaudeDesktop";
import { text } from "./text/text";

export function Profile() {
    const [listed, setListed] = useState(false);
    const [connecting, setConnecting] = useState(false);
    const opener = useRef<HTMLButtonElement>(null);
    const container = useRef<HTMLDivElement>(null);
    const id = useId();

    useEffect(() => {
        if (!listed) return;
        const onKey = (event: KeyboardEvent) => {
            if (event.key !== "Escape") return;
            event.preventDefault();
            setListed(false);
            opener.current?.focus();
        };
        const onPointerDown = (event: PointerEvent) => {
            if (event.target instanceof Node && !container.current?.contains(event.target)) setListed(false);
        };
        window.addEventListener("keydown", onKey, true);
        window.addEventListener("pointerdown", onPointerDown, true);
        return () => {
            window.removeEventListener("keydown", onKey, true);
            window.removeEventListener("pointerdown", onPointerDown, true);
        };
    }, [listed]);

    return (
        <div
            ref={container}
            className="relative"
            onBlur={(event) => {
                if (!event.currentTarget.contains(event.relatedTarget)) setListed(false);
            }}
        >
            <Button
                ref={opener}
                type="button"
                variant="ghost"
                size="sm"
                aria-label={text.buttons.showProfile}
                aria-expanded={listed}
                aria-controls={id}
                onClick={() => {
                    setListed(!listed);
                }}
            >
                <UserRound aria-hidden />
            </Button>
            {listed && (
                <ul
                    id={id}
                    aria-label={text.profile.options}
                    className="absolute top-full right-0 z-20 mt-2 w-56 rounded-md border border-border bg-card p-1"
                >
                    <li>
                        <Button
                            type="button"
                            variant="ghost"
                            size="sm"
                            className="w-full justify-start"
                            onClick={() => {
                                opener.current?.focus();
                                setListed(false);
                                setConnecting(true);
                            }}
                        >
                            {text.buttons.connectClaude}
                        </Button>
                    </li>
                </ul>
            )}
            <ClaudeDesktop open={connecting} onOpenChange={setConnecting} />
        </div>
    );
}
