import { Alert, Anchor, Badge, Button, Field, History, Input, Page, Paper } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useActionState } from "react";
import { useLocation, useSearchParams } from "wouter";

import { KeyCap } from "../screen/KeyCap";
import { Bone, ScreenState } from "../screen/ScreenState";
import { useShortcuts } from "../screen/useShortcuts";
import { text } from "../text/text";
import { type Company, companyQuery, type JournalEntry, startFollowing, stopFollowing } from "./api";
import { EMPTY_NEW_COMPANY, refusalText, submitNewCompany } from "./follow";
import { Knowledge } from "./Knowledge";
import { asOfMoment, type CompanyEvent, type CompanyKnowledge, subjectWords } from "./knowledge";
import { ResearchButton, ResearchStatus, useResearch } from "./Research";

const AS_OF = "na";

interface Shown {
    company: Company;
    history: JournalEntry[];
    known: CompanyKnowledge;
    events: CompanyEvent[];
}

function HistoryOf({ entries, words }: { entries: JournalEntry[]; words: Map<string, string> }) {
    const { journal } = text;
    return (
        <History
            entries={entries.map((entry) => {
                const action = journal.actions[entry.action];
                const what = entry.subject === null ? undefined : words.get(`${entry.subject.kind}:${String(entry.subject.id)}`);
                return {
                    id: String(entry.id),
                    at: entry.at,
                    who: journal.actors[entry.actor],
                    what: what === undefined ? action : journal.changed(action, what),
                    ...(entry.reason === null ? {} : { details: entry.reason }),
                };
            })}
            locale={text.locale}
            labels={{
                list: journal.title,
                empty: journal.empty,
                details: journal.reason,
                pages: journal.pages,
                previous: journal.previous,
                next: journal.next,
                loading: journal.loading,
                page: journal.page,
            }}
        />
    );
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
    shown: { company, history, known, events },
    asOf,
    onAsOf,
}: {
    shown: Shown;
    asOf: string | null;
    onAsOf: (day: string | null) => void;
}) {
    const client = useQueryClient();
    const toggle = useMutation({
        mutationFn: (follow: boolean) => (follow ? startFollowing(company.ticker, company.name) : stopFollowing(company.ticker)),
        onSettled: () => client.invalidateQueries(),
    });
    const followed = toggle.isPending ? toggle.variables : company.followed;
    const research = useResearch(company.ticker);

    return (
        <Page
            title={company.name}
            width="reading"
            titleAside={<Badge variant="neutral">{company.ticker}</Badge>}
            actions={
                <div className="flex gap-2">
                    <ResearchButton research={research} />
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
            <ResearchStatus research={research} known={known} events={events} />
            <Knowledge known={known} events={events} asOf={asOf} onAsOf={onAsOf} />
            <Paper title={text.journal.title}>
                <HistoryOf entries={history} words={subjectWords(known, events)} />
            </Paper>
        </Page>
    );
}

function valueOf(data: FormData, name: string): string {
    const value = data.get(name);
    return typeof value === "string" ? value : "";
}

function UnknownCompany({ ticker }: { ticker: string }) {
    const client = useQueryClient();
    const [form, follow, following] = useActionState(
        (_previous: unknown, data: FormData) =>
            submitNewCompany(valueOf(data, "name"), async (name) => {
                await startFollowing(ticker, name);
                await client.invalidateQueries();
            }),
        EMPTY_NEW_COMPANY,
    );

    return (
        <Page title={ticker} width="reading">
            <BackToList />
            <p className="text-muted-foreground">{text.companies.unknown}</p>
            <form action={follow} className="flex items-end gap-3">
                <Field
                    prefix="follow"
                    name="name"
                    label={text.companies.name}
                    hint={text.companies.nameHint}
                    errors={form.nameMistake === null ? [] : [form.nameMistake]}
                >
                    {(field) => <Input {...field} name="name" defaultValue={form.name} autoComplete="off" />}
                </Field>
                <Button type="submit" disabled={following}>
                    {text.buttons.follow}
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
