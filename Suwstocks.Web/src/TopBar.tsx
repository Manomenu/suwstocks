import { Anchor, cn } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useRef } from "react";

import { BackForward } from "./BackForward";
import { CompanyJump } from "./companies/CompanyJump";
import { ResearchMark } from "./companies/Research";
import { Profile } from "./Profile";
import { readingListQuery } from "./reading/api";
import { CheatSheet, useCheatSheet } from "./screen/CheatSheet";
import { SCREENS, type ScreenName } from "./screen/screens";
import { listenToShortcuts } from "./screen/listenToShortcuts";
import { text } from "./text/text";

function BarLink({ to, screen, children }: { to: "reading-list" | "followed"; screen: ScreenName; children: ReactNode }) {
    const current = to === screen;
    return (
        <Anchor href={SCREENS[to]} aria-current={current ? "page" : undefined} className={cn(current && "font-semibold")}>
            {children}
        </Anchor>
    );
}

export function TopBar({ screen }: { screen: ScreenName }) {
    const jump = useRef<HTMLInputElement>(null);
    const sheet = useCheatSheet();
    const unread = useQuery(readingListQuery).data?.length ?? 0;
    const shortcuts = listenToShortcuts("everywhere", {
        "go-to-company": () => jump.current?.focus(),
        "show-keys": sheet.toggle,
    });

    return (
        <header ref={shortcuts} className="flex items-center justify-between gap-6 border-b border-border px-8 py-3">
            <div className="flex items-center gap-3">
                <BackForward />
                <BarLink to="reading-list" screen={screen}>
                    {text.bar.readingList}
                    {unread > 0 && text.bar.count(unread)}
                </BarLink>
                <BarLink to="followed" screen={screen}>
                    {text.bar.followed}
                </BarLink>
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
