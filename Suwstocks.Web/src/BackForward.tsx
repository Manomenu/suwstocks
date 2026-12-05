import { Button, Tooltip } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { ArrowLeft, ArrowRight, type LucideIcon } from "lucide-react";
import { type DefaultParams, matchRoute, useRouter } from "wouter";

import { type Company, companiesQuery } from "./companies/api";
import { SCREENS, type ScreenName } from "./screen/screens";
import { useVisits } from "./screen/visits";
import { text } from "./text/text";

const PAGE_NAMES: Record<ScreenName, (params: DefaultParams, companies: Company[]) => string> = {
    "reading-list": () => text.bar.readingList,
    company: (params, companies) => {
        const ticker = params["ticker"] ?? "";
        return companies.find((company) => company.ticker === ticker)?.name ?? ticker;
    },
};

function usePageName(needed: boolean): (path: string) => string {
    const { parser } = useRouter();
    const companies = useQuery({ ...companiesQuery, enabled: needed }).data ?? [];
    return (path) => {
        for (const name of Object.keys(SCREENS) as ScreenName[]) {
            const [matched, params] = matchRoute(parser, SCREENS[name], path);
            if (matched) return PAGE_NAMES[name](params, companies);
        }
        return path;
    };
}

export function BackForward() {
    const { back, forward } = useVisits();
    const pageName = usePageName(back !== undefined || forward !== undefined);
    return (
        <nav aria-label={text.bar.history} className="flex items-center">
            <Step
                icon={ArrowLeft}
                label={text.bar.back}
                hint={back === undefined ? null : text.bar.backTo(pageName(back))}
                go={() => history.back()}
            />
            <Step
                icon={ArrowRight}
                label={text.bar.forward}
                hint={forward === undefined ? null : text.bar.forwardTo(pageName(forward))}
                go={() => history.forward()}
            />
        </nav>
    );
}

function Step({ icon: Icon, label, hint, go }: { icon: LucideIcon; label: string; hint: string | null; go: () => void }) {
    return (
        <Tooltip label={hint} disabled={hint === null} side="bottom">
            <Button type="button" variant="ghost" size="sm" className="px-2" aria-label={label} disabled={hint === null} onClick={go}>
                <Icon aria-hidden />
            </Button>
        </Tooltip>
    );
}
