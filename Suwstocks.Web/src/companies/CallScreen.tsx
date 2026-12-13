import { Anchor, Badge, cn, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";

import { callQuery, companiesQuery } from "./api";
import { Bone, ScreenState } from "../screen/ScreenState";
import { companyPath, STATEMENT_ANCHOR } from "../screen/screens";
import { text } from "../text/text";

const { call } = text;

function useAnchor(): string {
    const [anchor, setAnchor] = useState(() => window.location.hash.slice(1));
    useEffect(() => {
        const follow = () => setAnchor(window.location.hash.slice(1));
        window.addEventListener("hashchange", follow);
        return () => window.removeEventListener("hashchange", follow);
    }, []);
    return anchor;
}

export function CallScreen({ ticker, quarter }: { ticker: string; quarter: string }) {
    const transcript = useQuery(callQuery(ticker, quarter));
    const name = useQuery(companiesQuery).data?.find((company) => company.ticker === ticker)?.name ?? ticker;
    const anchor = useAnchor();
    const loaded = transcript.data !== undefined && transcript.data !== null;
    useEffect(() => {
        if (loaded && anchor !== "") document.getElementById(anchor)?.scrollIntoView({ block: "center" });
    }, [loaded, anchor]);
    return (
        <Page title={call.title(quarter)} titleLead={<Anchor href={companyPath(ticker)}>{name}</Anchor>}>
            <ScreenState
                query={transcript}
                skeleton={<Bone className="h-6 w-1/2" />}
                isEmpty={(shown): shown is null => shown === null}
                empty={<p className="text-muted-foreground">{call.unknown}</p>}
            >
                {(shown) => (
                    <ol aria-label={call.statements} className="flex flex-col gap-5">
                        {shown.statements.map((statement) => {
                            const id = STATEMENT_ANCHOR(statement.number);
                            const cited = id === anchor;
                            return (
                                <li
                                    key={id}
                                    id={id}
                                    aria-current={cited ? "true" : undefined}
                                    className={cn(
                                        "flex flex-col gap-1 border-l-2 py-1 pl-4",
                                        cited ? "rounded-r-md border-primary bg-accent/40 py-3" : "border-transparent",
                                    )}
                                >
                                    <span className="flex flex-wrap items-baseline gap-x-2 text-sm">
                                        <span className="font-medium">{statement.speaker}</span>
                                        {statement.role !== "" && statement.role !== statement.speaker && (
                                            <span className="text-muted-foreground">{statement.role}</span>
                                        )}
                                        {cited && <Badge variant="primary">{call.cited}</Badge>}
                                    </span>
                                    <span className="leading-relaxed whitespace-pre-line">{statement.words}</span>
                                </li>
                            );
                        })}
                    </ol>
                )}
            </ScreenState>
        </Page>
    );
}
