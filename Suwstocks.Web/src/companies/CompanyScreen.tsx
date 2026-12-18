import { Alert, Anchor, Badge, Button, Page, SegmentedControl, Tabs } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useLocation, useSearchParams } from "wouter";

import { KeyCap } from "../screen/KeyCap";
import { Bone, ScreenState } from "../screen/ScreenState";
import {
    COMPANY_ANCHORS,
    COMPANY_TABS,
    type CompanyTab,
    firstFilled,
    tabOf,
    THREADS_VIEWS,
    viewOf,
    withTab,
    withView,
} from "../screen/screens";
import { listenToShortcuts } from "../screen/listenToShortcuts";
import { text } from "../text/text";
import { type Company, companyQuery, startFollowing, stopFollowing } from "./api";
import { Basics } from "./Basics";
import { DailyBudget, ResearchFirst, StartFollowing } from "./Budget";
import { CompanyLogo } from "./CompanyLogo";
import { refusalText } from "./follow";
import { Knowledge } from "./Knowledge";
import { asOfMoment, type CompanyEvent, type CompanyKnowledge, isEmpty, subjectWords } from "./knowledge";
import { ResearchRunning, ResearchStatus, useResearch } from "./Research";
import { Thesis } from "./Thesis";
import { type CompanyThesis, type ThesisHistoryEntry, thesisWords } from "./thesis";
import { Threads } from "./Threads";
import { ThreadsChart } from "./ThreadsChart";
import { type CompanyThreads, openThreads, threadWords } from "./threads";

const AS_OF = "asOf";

interface Shown {
    company: Company;
    known: CompanyKnowledge;
    events: CompanyEvent[];
    thesis: CompanyThesis;
    thesisHistory: ThesisHistoryEntry[];
    threads: CompanyThreads;
    named: { known: CompanyKnowledge; events: CompanyEvent[] };
}

function BackToList() {
    return (
        <span className="flex items-center gap-2 self-start text-sm">
            <Anchor href="/">{text.companies.back}</Anchor>
            <KeyCap of="back-to-list" />
        </span>
    );
}

function scrollToAnchor(tabContent: HTMLDivElement | null) {
    const anchor = decodeURIComponent(window.location.hash.slice(1));
    const target = tabContent === null || anchor === "" ? null : document.getElementById(anchor);
    if (target === null) return;
    if (document.querySelector(":target") !== target) window.location.replace(window.location.hash);
    target.scrollIntoView();
}

function CompanyView({
    shown: { company, known, events, thesis, thesisHistory, threads, named },
    asOf,
    onAsOf,
}: {
    shown: Shown;
    asOf: string | null;
    onAsOf: (day: string | null) => void;
}) {
    const [params, setParams] = useSearchParams();
    const client = useQueryClient();
    const toggle = useMutation({
        mutationFn: (follow: boolean) => (follow ? startFollowing(company.ticker) : stopFollowing(company.ticker)),
        onSettled: () => client.invalidateQueries(),
    });
    const followed = toggle.isPending ? toggle.variables : company.followed;
    const filled: Record<CompanyTab, boolean> = {
        overview: thesis.status.kind !== "none" || thesis.proposals.length > 0 || thesisHistory.length > 0,
        threads: threads.threads.length > 0,
        knowledge: !isEmpty(named.known, named.events),
        flags: followed,
    };
    const [opened] = useState(() => firstFilled(filled));
    const tab = tabOf(params, filled, opened);
    const view = viewOf(params);
    const words = new Map([...subjectWords(named.known, named.events), ...thesisWords(thesisHistory), ...threadWords(threads)]);
    const research = useResearch(company.ticker);
    const unread = openThreads(threads).filter((thread) => thread.unread).length;

    return (
        <Page
            title={company.name}
            titleLead={<CompanyLogo key={company.ticker} ticker={company.ticker} size="large" />}
            titleAside={
                <span className="flex items-center gap-2">
                    <Badge variant="neutral">{company.ticker}</Badge>
                    {thesis.rethink && <Badge variant="danger">{text.thesis.rethink}</Badge>}
                </span>
            }
            actions={
                <div className="flex items-center gap-2">
                    <ResearchRunning research={research} />
                    {followed && research.runsKnown && research.run === undefined && <ResearchFirst ticker={company.ticker} />}
                    <Button
                        type="button"
                        variant={followed ? "outline" : "default"}
                        disabled={toggle.isPending}
                        onClick={() => {
                            toggle.mutate(!followed);
                        }}
                    >
                        {followed ? text.buttons.stopFollowing : text.buttons.follow}
                    </Button>
                </div>
            }
        >
            <BackToList />
            <p className="text-muted-foreground">{followed ? text.companies.followed : text.companies.notFollowed}</p>
            {toggle.isError && <Alert variant="destructive">{refusalText(toggle.error)}</Alert>}
            {followed && <DailyBudget ticker={company.ticker} />}
            <div id={COMPANY_ANCHORS.research} className="scroll-mt-4">
                <ResearchStatus research={research} />
            </div>
            <Tabs
                label={text.companies.tabs}
                tabs={COMPANY_TABS.map((value) => ({
                    value,
                    label: text.companies.tabNames[value],
                    disabled: !filled[value],
                    aside: value === "threads" && unread > 0 ? <Badge variant="neutral">{unread}</Badge> : undefined,
                }))}
                value={tab}
                onValueChange={(next) => {
                    if (tabOf(new URLSearchParams(window.location.search), filled, opened) !== next) setParams(withTab(params, next));
                }}
            >
                <div key={tab} ref={scrollToAnchor} className="contents">
                    {tab === "overview" && (
                        <Thesis thesis={thesis} history={thesisHistory} triggers={threads.triggers} known={known} subjects={words} />
                    )}
                    {tab === "threads" && (
                        <>
                            <SegmentedControl
                                label={text.chart.views}
                                options={THREADS_VIEWS.map((value) => ({ value, label: text.chart.viewNames[value] }))}
                                value={view}
                                onValueChange={(next) => {
                                    setParams(withView(params, next));
                                }}
                            />
                            {view === "list" ? (
                                <Threads shown={threads} assumptions={thesis.assumptions} proposals={thesis.proposals} />
                            ) : (
                                <ThreadsChart
                                    ticker={company.ticker}
                                    shown={{ thesisHistory, threads, events: named.events.filter((event) => event.mergedAt === null) }}
                                />
                            )}
                        </>
                    )}
                    {tab === "flags" && <Basics ticker={company.ticker} />}
                    {tab === "knowledge" && <Knowledge known={known} events={events} asOf={asOf} onAsOf={onAsOf} />}
                </div>
            </Tabs>
        </Page>
    );
}

function UnknownCompany({ ticker }: { ticker: string }) {
    return (
        <Page title={ticker} titleLead={<CompanyLogo key={ticker} ticker={ticker} size="large" />}>
            <BackToList />
            <p className="text-muted-foreground">{text.companies.unknown}</p>
            <StartFollowing ticker={ticker} />
        </Page>
    );
}

function CompanySkeleton() {
    return (
        <div className="flex flex-col gap-4">
            <div className="flex items-center justify-between gap-4">
                <Bone className="h-[35px] w-72" />
                <Bone className="h-9 w-36" />
            </div>
            <Bone className="h-5 w-32" />
            <Bone className="h-6 w-48" />
            <Bone className="h-40 w-full" />
        </div>
    );
}

export function CompanyScreen({ ticker }: { ticker: string }) {
    const [, navigate] = useLocation();
    const shortcuts = listenToShortcuts("company", {
        "back-to-list": () => {
            navigate("/");
        },
    });
    const [params, setParams] = useSearchParams();
    const asOf = params.get(AS_OF);
    const loaded = useQuery(companyQuery(ticker, asOfMoment(asOf)));

    return (
        <div ref={shortcuts} className="contents">
            <ScreenState
                query={loaded}
                skeleton={<CompanySkeleton />}
                isEmpty={(data) => data === null}
                empty={<UnknownCompany ticker={ticker} />}
            >
                {(data) => (
                    <CompanyView
                        key={data.company.ticker}
                        shown={data}
                        asOf={asOf}
                        onAsOf={(day) => {
                            const next = new URLSearchParams(params);
                            if (day === null) next.delete(AS_OF);
                            else next.set(AS_OF, day);
                            setParams(next);
                        }}
                    />
                )}
            </ScreenState>
        </div>
    );
}
