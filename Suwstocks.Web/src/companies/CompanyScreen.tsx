import { Alert, Anchor, Badge, Button, History, Page, Paper, Spinner } from "@maniumek/suwfrontkit";
import { startTransition, Suspense, use, useActionState, useState } from "react";
import { useSearchParams } from "wouter";

import { text } from "../text/text";
import {
    type Company,
    fetchCompany,
    fetchEvents,
    fetchHistory,
    fetchKnowledge,
    type JournalEntry,
    startFollowing,
    stopFollowing,
} from "./api";
import { refusalText } from "./follow";
import { Knowledge } from "./Knowledge";
import { asOfMoment, type CompanyEvent, type CompanyKnowledge, subjectWords } from "./knowledge";

const AS_OF = "na";

interface Loaded {
    company: Company | null;
    history: JournalEntry[];
    known: CompanyKnowledge;
    events: CompanyEvent[];
}

async function load(ticker: string, asOf: string | null): Promise<Loaded> {
    const moment = asOfMoment(asOf);
    const [company, history, known, events] = await Promise.all([
        fetchCompany(ticker),
        fetchHistory(ticker),
        fetchKnowledge(ticker, moment),
        fetchEvents(ticker, moment),
    ]);
    return { company, history, known, events };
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

function CompanyView({
    ticker,
    loaded,
    asOf,
    onAsOf,
    onChange,
}: {
    ticker: string;
    loaded: Promise<Loaded>;
    asOf: string | null;
    onAsOf: (day: string | null) => void;
    onChange: () => void;
}) {
    const { company, history, known, events } = use(loaded);
    const [failure, toggle, toggling] = useActionState(async () => {
        if (company === null) return null;
        try {
            await (company.followed ? stopFollowing(company.ticker) : startFollowing(company.ticker, company.name));
            onChange();
            return null;
        } catch (error) {
            return refusalText(error);
        }
    }, null);

    if (company === null) {
        return (
            <Page title={text.companies.notFoundTitle} width="reading">
                <p className="text-muted-foreground">{text.companies.notFound(ticker)}</p>
                <Anchor href="/">{text.companies.back}</Anchor>
            </Page>
        );
    }
    return (
        <Page
            title={company.name}
            width="reading"
            titleAside={<Badge variant="neutral">{company.ticker}</Badge>}
            actions={
                <form action={toggle}>
                    <Button type="submit" variant={company.followed ? "outline" : "default"} disabled={toggling}>
                        {company.followed ? text.companies.stopFollowing : text.companies.follow}
                    </Button>
                </form>
            }
        >
            <Anchor href="/" className="self-start text-sm">
                {text.companies.back}
            </Anchor>
            <p className="text-muted-foreground">{company.followed ? text.companies.followed : text.companies.notFollowed}</p>
            {failure !== null && <Alert variant="destructive">{failure}</Alert>}
            <Knowledge known={known} events={events} asOf={asOf} onAsOf={onAsOf} />
            <Paper title={text.journal.title}>
                <HistoryOf entries={history} words={subjectWords(known, events)} />
            </Paper>
        </Page>
    );
}

export function CompanyScreen({ ticker }: { ticker: string }) {
    const [params, setParams] = useSearchParams();
    const [loaded, setLoaded] = useState(() => {
        const asOf = params.get(AS_OF);
        return { asOf, promise: load(ticker, asOf) };
    });
    const show = (asOf: string | null) => {
        startTransition(() => {
            setLoaded({ asOf, promise: load(ticker, asOf) });
        });
    };
    const choose = (day: string | null) => {
        setParams(day === null ? {} : { [AS_OF]: day });
        show(day);
    };

    return (
        <Suspense fallback={<Spinner label={text.companies.loadingCompany} size="sm" />}>
            <CompanyView
                ticker={ticker}
                loaded={loaded.promise}
                asOf={loaded.asOf}
                onAsOf={choose}
                onChange={() => {
                    show(loaded.asOf);
                }}
            />
        </Suspense>
    );
}
