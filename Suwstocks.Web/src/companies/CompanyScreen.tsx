import { Alert, Anchor, Badge, Button, History, Page, Paper, Spinner } from "@maniumek/suwfrontkit";
import { startTransition, Suspense, use, useActionState, useState } from "react";

import { text } from "../text/text";
import { type Company, fetchCompany, fetchHistory, type JournalEntry, startFollowing, stopFollowing } from "./api";
import { refusalText } from "./follow";

interface Loaded {
    company: Company | null;
    history: JournalEntry[];
}

async function load(ticker: string): Promise<Loaded> {
    const [company, history] = await Promise.all([fetchCompany(ticker), fetchHistory(ticker)]);
    return { company, history };
}

function HistoryOf({ entries }: { entries: JournalEntry[] }) {
    const { journal } = text;
    return (
        <History
            entries={entries.map((entry) => ({
                id: String(entry.id),
                at: entry.at,
                who: journal.actors[entry.actor],
                what: entry.change === null ? journal.actions[entry.action] : journal.changed(journal.actions[entry.action], entry.change),
                ...(entry.reason === null ? {} : { details: entry.reason }),
            }))}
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

function CompanyView({ ticker, loaded, onChange }: { ticker: string; loaded: Promise<Loaded>; onChange: () => void }) {
    const { company, history } = use(loaded);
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
            <Paper title={text.journal.title}>
                <HistoryOf entries={history} />
            </Paper>
        </Page>
    );
}

export function CompanyScreen({ ticker }: { ticker: string }) {
    const [loaded, setLoaded] = useState(() => load(ticker));
    const reload = () => {
        startTransition(() => {
            setLoaded(load(ticker));
        });
    };

    return (
        <Suspense fallback={<Spinner label={text.companies.loadingCompany} size="sm" />}>
            <CompanyView ticker={ticker} loaded={loaded} onChange={reload} />
        </Suspense>
    );
}
