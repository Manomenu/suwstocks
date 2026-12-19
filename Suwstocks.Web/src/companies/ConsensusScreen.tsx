import { Anchor, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";

import { type Consensus, companiesQuery, consensusQuery } from "./api";
import { knowledgeNumber } from "./knowledge";
import { Bone, ScreenState } from "../screen/ScreenState";
import { companyPath } from "../screen/screens";
import { text } from "../text/text";

const { consensus } = text;

type Period = Consensus["periods"][number];

interface Column {
    label: string;
    value: (period: Period) => string;
}

const PER_SHARE = new Intl.NumberFormat(text.locale, { minimumFractionDigits: 2, maximumFractionDigits: 2 });

function shown(value: number | string | null | undefined, kind: "money" | "perShare" | "count"): string {
    if (value === null || value === undefined) return consensus.none;
    return kind === "perShare" ? PER_SHARE.format(Number(value)) : knowledgeNumber(kind, Number(value));
}

const LABEL: Column = { label: consensus.period, value: (period) => period.period };

const PERIOD: Column[] = [LABEL, { label: consensus.ends, value: (period) => period.ends }];

const REVENUE: Column[] = [
    ...PERIOD,
    { label: consensus.average, value: (period) => shown(period.revenueAverage, "money") },
    { label: consensus.lowest, value: (period) => shown(period.revenueLow, "money") },
    { label: consensus.highest, value: (period) => shown(period.revenueHigh, "money") },
    { label: consensus.analysts, value: (period) => shown(period.revenueAnalysts, "count") },
];

const EPS: Column[] = [
    ...PERIOD,
    { label: consensus.average, value: (period) => shown(period.epsAverage, "perShare") },
    { label: consensus.lowest, value: (period) => shown(period.epsLow, "perShare") },
    { label: consensus.highest, value: (period) => shown(period.epsHigh, "perShare") },
    { label: consensus.analysts, value: (period) => shown(period.epsAnalysts, "count") },
];

const MOVES: Column[] = [
    LABEL,
    { label: consensus.daysAgo(7), value: (period) => shown(period.epsAverage7DaysAgo, "perShare") },
    { label: consensus.daysAgo(30), value: (period) => shown(period.epsAverage30DaysAgo, "perShare") },
    { label: consensus.daysAgo(60), value: (period) => shown(period.epsAverage60DaysAgo, "perShare") },
    { label: consensus.daysAgo(90), value: (period) => shown(period.epsAverage90DaysAgo, "perShare") },
    { label: consensus.upIn(7), value: (period) => shown(period.epsUpLast7Days, "count") },
    { label: consensus.downIn(7), value: (period) => shown(period.epsDownLast7Days, "count") },
    { label: consensus.upIn(30), value: (period) => shown(period.epsUpLast30Days, "count") },
    { label: consensus.downIn(30), value: (period) => shown(period.epsDownLast30Days, "count") },
];

function rowKey(period: Period): string {
    return [period.horizon, period.ends].join(" ");
}

function PeriodTable({ title, columns, periods }: { title: string; columns: Column[]; periods: Period[] }): ReactNode {
    return (
        <section className="flex flex-col gap-2">
            <h2 className="font-medium">{title}</h2>
            <div className="overflow-x-auto">
                <table aria-label={title} className="w-full text-sm tabular-nums">
                    <thead>
                        <tr>
                            {columns.map((column) => (
                                <th key={column.label} scope="col" className="py-1 pr-3 text-left font-normal text-muted-foreground">
                                    {column.label}
                                </th>
                            ))}
                        </tr>
                    </thead>
                    <tbody>
                        {periods.map((period) => (
                            <tr key={rowKey(period)}>
                                {columns.map((column) => (
                                    <td key={column.label} className="py-1 pr-3">
                                        {column.value(period)}
                                    </td>
                                ))}
                            </tr>
                        ))}
                    </tbody>
                </table>
            </div>
        </section>
    );
}

export function ConsensusScreen({ ticker, day }: { ticker: string; day: string }) {
    const copy = useQuery(consensusQuery(ticker, day));
    const name = useQuery(companiesQuery).data?.find((company) => company.ticker === ticker)?.name ?? ticker;
    return (
        <Page title={consensus.title(day)} titleLead={<Anchor href={companyPath(ticker)}>{name}</Anchor>}>
            <ScreenState
                query={copy}
                skeleton={<Bone className="h-6 w-1/2" />}
                isEmpty={(read): read is null => read === null}
                empty={<p className="text-muted-foreground">{consensus.unknown}</p>}
            >
                {(read) => (
                    <div className="flex flex-col gap-6">
                        <PeriodTable title={consensus.revenue} columns={REVENUE} periods={read.periods} />
                        <PeriodTable title={consensus.eps} columns={EPS} periods={read.periods} />
                        <PeriodTable title={consensus.moves} columns={MOVES} periods={read.periods} />
                    </div>
                )}
            </ScreenState>
        </Page>
    );
}
