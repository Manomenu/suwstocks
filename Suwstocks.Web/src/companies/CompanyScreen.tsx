import { Alert, Anchor, Badge, Button, Field, Input, Page, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useActionState, useEffect } from "react";
import { useLocation, useSearchParams } from "wouter";

import { KeyCap } from "../screen/KeyCap";
import { Bone, ScreenState } from "../screen/ScreenState";
import { COMPANY_ANCHORS } from "../screen/screens";
import { useShortcuts } from "../screen/useShortcuts";
import { text } from "../text/text";
import { addCompany, type Company, companyQuery, type JournalEntry, startFollowing, stopFollowing } from "./api";
import { CompanyLogo } from "./CompanyLogo";
import { EMPTY_NEW_COMPANY, refusalText, submitNewCompany } from "./follow";
import { JournalHistory } from "./JournalHistory";
import { chartPath } from "./paths";
import { Knowledge } from "./Knowledge";
import { asOfMoment, type CompanyEvent, type CompanyKnowledge, subjectWords } from "./knowledge";
import { ResearchButton, ResearchRunning, ResearchStatus, useResearch } from "./Research";
import { Thesis } from "./Thesis";
import { type CompanyThesis, type ThesisHistoryEntry, thesisWords } from "./thesis";
import { Threads } from "./Threads";
import { type CompanyThreads, threadWords } from "./threads";

const AS_OF = "na";

interface Shown {
    company: Company;
    history: JournalEntry[];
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

function CompanyView({
    shown: { company, history, known, events, thesis, thesisHistory, threads, named },
    asOf,
    onAsOf,
}: {
    shown: Shown;
    asOf: string | null;
    onAsOf: (day: string | null) => void;
}) {
    const client = useQueryClient();
    const toggle = useMutation({
        mutationFn: (follow: boolean) => (follow ? startFollowing(company.ticker) : stopFollowing(company.ticker)),
        onSettled: () => client.invalidateQueries(),
    });
    const followed = toggle.isPending ? toggle.variables : company.followed;
    const hasThesis = thesis.sentence != null;
    const words = new Map([...subjectWords(named.known, named.events), ...thesisWords(thesisHistory), ...threadWords(threads)]);
    const research = useResearch(company.ticker);
    useEffect(() => {
        const anchor = decodeURIComponent(window.location.hash.slice(1));
        if (anchor !== "") document.getElementById(anchor)?.scrollIntoView();
    }, []);

    return (
        <Page
            title={company.name}
            width="reading"
            titleLead={<CompanyLogo key={company.ticker} ticker={company.ticker} size="large" />}
            titleAside={
                <span className="flex items-center gap-2">
                    <Badge variant="neutral">{company.ticker}</Badge>
                    {thesis.rethink && <Badge variant="danger">{text.thesis.rethink}</Badge>}
                </span>
            }
            actions={
                <div className="flex items-center gap-2">
                    <Anchor href={chartPath(company.ticker)}>{text.chart.link}</Anchor>
                    <ResearchRunning research={research} />
                    <ResearchButton research={research} />
                    {(followed || hasThesis) && (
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
                    )}
                </div>
            }
        >
            <BackToList />
            <p className="text-muted-foreground">
                {followed ? text.companies.followed : hasThesis ? text.companies.notFollowed : text.companies.known}
            </p>
            {toggle.isError && <Alert variant="destructive">{refusalText(toggle.error)}</Alert>}
            <div id={COMPANY_ANCHORS.research} className="scroll-mt-4">
                <ResearchStatus research={research} known={known} events={events} />
            </div>
            <Thesis thesis={thesis} history={thesisHistory} known={known} subjects={words} />
            {hasThesis && <Threads shown={threads} assumptions={thesis.assumptions} proposals={thesis.proposals} />}
            <Knowledge known={known} events={events} asOf={asOf} onAsOf={onAsOf} />
            <section aria-label={text.journal.title}>
                <Paper>
                    <JournalHistory
                        entries={history}
                        words={words}
                        summary={<h2 className="inline text-base font-semibold text-foreground">{text.journal.title}</h2>}
                    />
                </Paper>
            </section>
        </Page>
    );
}

function valueOf(data: FormData, name: string): string {
    const value = data.get(name);
    return typeof value === "string" ? value : "";
}

function UnknownCompany({ ticker }: { ticker: string }) {
    const client = useQueryClient();
    const [form, add, adding] = useActionState(
        (_previous: unknown, data: FormData) =>
            submitNewCompany(valueOf(data, "name"), async (name) => {
                await addCompany(ticker, name);
                await client.invalidateQueries();
            }),
        EMPTY_NEW_COMPANY,
    );

    return (
        <Page title={ticker} width="reading" titleLead={<CompanyLogo key={ticker} ticker={ticker} size="large" />}>
            <BackToList />
            <p className="text-muted-foreground">{text.companies.unknown}</p>
            <form action={add} className="flex items-end gap-3">
                <Field
                    prefix="add"
                    name="name"
                    label={text.companies.name}
                    hint={text.companies.nameHint}
                    errors={form.nameMistake === null ? [] : [form.nameMistake]}
                >
                    {(field) => <Input {...field} name="name" defaultValue={form.name} autoComplete="off" />}
                </Field>
                <Button type="submit" disabled={adding}>
                    {text.buttons.addCompany}
                </Button>
            </form>
            {form.failure !== null && <Alert variant="destructive">{form.failure}</Alert>}
        </Page>
    );
}

function CompanySkeleton() {
    return (
        <div className="flex max-w-reading flex-col gap-4">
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
    useShortcuts("company", {
        "back-to-list": () => {
            navigate("/");
        },
    });
    const [params, setParams] = useSearchParams();
    const asOf = params.get(AS_OF);
    const loaded = useQuery(companyQuery(ticker, asOfMoment(asOf)));

    return (
        <ScreenState
            query={loaded}
            skeleton={<CompanySkeleton />}
            isEmpty={(data) => data === null}
            empty={<UnknownCompany ticker={ticker} />}
        >
            {(data) => (
                <CompanyView
                    shown={data}
                    asOf={asOf}
                    onAsOf={(day) => {
                        setParams(day === null ? {} : { [AS_OF]: day });
                    }}
                />
            )}
        </ScreenState>
    );
}
