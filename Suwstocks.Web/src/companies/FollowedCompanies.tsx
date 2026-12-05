import { Alert, Anchor, Button, Field, Input, Paper, Spinner } from "@maniumek/suwfrontkit";
import { startTransition, Suspense, use, useActionState, useState } from "react";

import { text } from "../text/text";
import { type Company, fetchCompanies, startFollowing } from "./api";
import { EMPTY_FOLLOW_FORM, type FollowForm, submitFollow } from "./follow";
import { companyPath } from "./paths";

function FollowedList({ companies }: { companies: Promise<Company[]> }) {
    const followed = use(companies).filter((company) => company.followed);
    if (followed.length === 0) return <p className="text-muted-foreground">{text.companies.noneFollowed}</p>;
    return (
        <ul className="flex flex-col gap-1">
            {followed.map((company) => (
                <li key={company.ticker} className="flex items-baseline gap-3">
                    <span className="w-16 font-mono text-sm text-muted-foreground">{company.ticker}</span>
                    <Anchor href={companyPath(company.ticker)}>{company.name}</Anchor>
                </li>
            ))}
        </ul>
    );
}

function valueOf(data: FormData, name: string): string {
    const value = data.get(name);
    return typeof value === "string" ? value : "";
}

export function FollowedCompanies() {
    const [companies, setCompanies] = useState(fetchCompanies);
    const [form, follow, following] = useActionState(
        async (_previous: FollowForm, data: FormData) =>
            submitFollow(valueOf(data, "ticker"), valueOf(data, "name"), async (ticker, name) => {
                await startFollowing(ticker, name);
                startTransition(() => {
                    setCompanies(fetchCompanies());
                });
            }),
        EMPTY_FOLLOW_FORM,
    );

    return (
        <Paper title={text.companies.followedTitle} className="flex flex-col gap-4">
            <Suspense fallback={<Spinner label={text.companies.loading} size="sm" />}>
                <FollowedList companies={companies} />
            </Suspense>
            <form action={follow} className="flex flex-col gap-3">
                <div className="grid grid-cols-[10rem_1fr] gap-3">
                    <Field
                        prefix="follow"
                        name="ticker"
                        label={text.companies.ticker}
                        hint={text.companies.tickerHint}
                        errors={form.mistakes.ticker === undefined ? [] : [form.mistakes.ticker]}
                    >
                        {(field) => <Input {...field} name="ticker" defaultValue={form.ticker} autoComplete="off" />}
                    </Field>
                    <Field
                        prefix="follow"
                        name="name"
                        label={text.companies.name}
                        hint={text.companies.nameHint}
                        errors={form.mistakes.name === undefined ? [] : [form.mistakes.name]}
                    >
                        {(field) => <Input {...field} name="name" defaultValue={form.name} autoComplete="off" />}
                    </Field>
                </div>
                <Button type="submit" className="self-start" disabled={following}>
                    {text.companies.follow}
                </Button>
                {form.failure !== null && <Alert variant="destructive">{form.failure}</Alert>}
            </form>
        </Paper>
    );
}
