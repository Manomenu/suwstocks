import { Anchor, Button } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { Keyboard } from "lucide-react";
import { useRef, useState } from "react";

import { CompanyJump } from "./companies/CompanyJump";
import { ResearchMark } from "./companies/Research";
import { readingListQuery } from "./reading/api";
import { CheatSheet } from "./screen/CheatSheet";
import { KeyCap } from "./screen/KeyCap";
import type { ScreenName } from "./screen/screens";
import { useShortcuts } from "./screen/useShortcuts";
import { text } from "./text/text";

export function TopBar({ screen }: { screen: ScreenName }) {
    const jump = useRef<HTMLInputElement>(null);
    const [keysShown, showKeys] = useState(false);
    const unread = useQuery(readingListQuery).data?.length ?? 0;
    useShortcuts("everywhere", {
        "go-to-company": () => jump.current?.focus(),
        "show-keys": () => {
            showKeys(true);
        },
    });

    return (
        <header className="flex items-center justify-between gap-6 border-b border-border px-8 py-3">
            <Anchor href="/" className="font-semibold tabular-nums">
                {text.bar.readingList}
                {unread > 0 && text.bar.count(unread)}
            </Anchor>
            <div className="flex items-center gap-2">
                <ResearchMark />
                <CompanyJump inputRef={jump} />
                <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    aria-label={text.buttons.showKeys}
                    onClick={() => {
                        showKeys(true);
                    }}
                >
                    <Keyboard aria-hidden />
                    <KeyCap of="show-keys" />
                </Button>
            </div>
            <CheatSheet screen={screen} open={keysShown} onOpenChange={showKeys} />
        </header>
    );
}
