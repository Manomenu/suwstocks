import { Alert, Button, Dialog, SegmentedControl } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { text } from "../text/text";
import {
    addCompany,
    type BudgetOption,
    budgetOptionsQuery,
    type BudgetProfile,
    companyBudgetQuery,
    researchFirst,
    setDailyBudget,
} from "./api";
import { refusalText } from "./follow";

const RECOMMENDED: BudgetProfile = "recommended";

function BudgetChoice({
    label,
    options,
    amount,
    value,
    onValueChange,
    disabled = false,
}: {
    label: string;
    options: BudgetOption[];
    amount: (option: BudgetOption) => number | string;
    value: BudgetProfile;
    onValueChange: (value: BudgetProfile) => void;
    disabled?: boolean;
}) {
    return (
        <div className="flex flex-col gap-1">
            <SegmentedControl
                label={label}
                options={options.map((option) => ({
                    value: option.profile,
                    label: text.budget.option(option.profile, amount(option)),
                }))}
                value={value}
                onValueChange={onValueChange}
                disabled={disabled}
            />
            <ul aria-label={text.budget.workers} className="flex flex-col text-xs text-muted-foreground">
                {options.map((option) => (
                    <li key={option.profile}>{text.budget.worker(option.profile, option.model, option.thinking)}</li>
                ))}
            </ul>
        </div>
    );
}

export function StartFollowing({ ticker }: { ticker: string }) {
    const [open, setOpen] = useState(false);
    const [budget, setBudget] = useState(RECOMMENDED);
    const options = useQuery(budgetOptionsQuery);
    const client = useQueryClient();
    const add = useMutation({
        mutationFn: () => addCompany(ticker, budget),
        onSuccess: () => client.invalidateQueries(),
    });

    return (
        <>
            <div>
                <Button
                    type="button"
                    onClick={() => {
                        setBudget(RECOMMENDED);
                        setOpen(true);
                    }}
                >
                    {text.buttons.follow}
                </Button>
            </div>
            <Dialog
                open={open}
                onOpenChange={setOpen}
                title={text.budget.research}
                description={text.budget.researchHint(ticker)}
                actions={
                    <>
                        <Button
                            type="button"
                            variant="outline"
                            onClick={() => {
                                setOpen(false);
                            }}
                        >
                            {text.buttons.cancel}
                        </Button>
                        <Button
                            type="button"
                            disabled={add.isPending || options.data === undefined}
                            onClick={() => {
                                add.mutate();
                            }}
                        >
                            {text.buttons.addCompany}
                        </Button>
                    </>
                }
            >
                {options.data !== undefined && (
                    <div className="flex flex-wrap items-center gap-3">
                        <BudgetChoice
                            label={text.budget.research}
                            options={options.data}
                            amount={(option) => option.first}
                            value={budget}
                            onValueChange={setBudget}
                        />
                    </div>
                )}
                {add.isError && <Alert variant="destructive">{refusalText(add.error)}</Alert>}
            </Dialog>
        </>
    );
}

export function DailyBudget({ ticker }: { ticker: string }) {
    const options = useQuery(budgetOptionsQuery);
    const budget = useQuery(companyBudgetQuery(ticker));
    const client = useQueryClient();
    const change = useMutation({
        mutationFn: (next: BudgetProfile) => setDailyBudget(ticker, next),
        onSettled: () => client.invalidateQueries({ queryKey: companyBudgetQuery(ticker).queryKey }),
    });
    if (options.data === undefined || budget.data === undefined) return null;
    const value = change.isPending ? change.variables : budget.data.daily;

    return (
        <div className="flex flex-col gap-2">
            <div className="flex flex-wrap items-start gap-3">
                <span className="text-sm leading-9 text-muted-foreground">{text.budget.daily}</span>
                <BudgetChoice
                    label={text.budget.daily}
                    options={options.data}
                    amount={(option) => option.daily}
                    value={value}
                    onValueChange={(next) => {
                        change.mutate(next);
                    }}
                    disabled={change.isPending}
                />
            </div>
            {change.isError && <Alert variant="destructive">{refusalText(change.error)}</Alert>}
        </div>
    );
}

export function ResearchFirst({ ticker }: { ticker: string }) {
    const options = useQuery(budgetOptionsQuery);
    const budget = useQuery(companyBudgetQuery(ticker));
    const client = useQueryClient();
    const start = useMutation({
        mutationFn: () => researchFirst(ticker),
        onSettled: () => client.invalidateQueries(),
    });
    const amount = options.data?.find((option) => option.profile === budget.data?.research)?.first;
    if (amount === undefined) return null;

    return (
        <>
            <span className="text-sm text-muted-foreground">{text.budget.firstAmount(amount)}</span>
            <Button
                type="button"
                disabled={start.isPending}
                onClick={() => {
                    start.mutate();
                }}
            >
                {text.buttons.researchFirst}
            </Button>
            {start.isError && <Alert variant="destructive">{refusalText(start.error)}</Alert>}
        </>
    );
}
