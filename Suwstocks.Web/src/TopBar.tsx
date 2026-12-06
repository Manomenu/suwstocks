import { Anchor } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { useRef } from "react";

import { BackForward } from "./BackForward";
import { CompanyJump } from "./companies/CompanyJump";
import { ResearchMark } from "./companies/Research";
import { Profile } from "./Profile";
import { readingListQuery } from "./reading/api";
import { CheatSheet, useCheatSheet } from "./screen/CheatSheet";
import type { ScreenName } from "./screen/screens";
import { useShortcuts } from "./screen/useShortcuts";
import { text } from "./text/text";

export function TopBar({ screen }: { screen: ScreenName }) {
    const jump = useRef<HTMLInputElement>(null);
    const sheet = useCheatSheet();
    const unread = useQuery(readingListQuery).data?.length ?? 0;
    useShortcuts("everywhere", {
        "go-to-company": () => jump.current?.focus(),
        "show-keys": sheet.toggle,
    });

    return (
        <header className="flex items-center justify-between gap-6 border-b border-border px-8 py-3">
            <div className="flex items-center gap-3">
                <BackForward />
                <Anchor href="/" className="font-semibold tabular-nums">
                    {text.bar.readingList}
                    {unread > 0 && text.bar.count(unread)}
                </Anchor>
            </div>
            <div className="flex items-center gap-2">
                <ResearchMark />
                <CompanyJump inputRef={jump} />
                <CheatSheet screen={screen} sheet={sheet} />
                <Profile />
            </div>
        </header>
    );
}
