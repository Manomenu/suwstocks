import { Anchor, Badge, cn, formatDate, Page, Paper, SegmentedControl } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";

import { Bone, ScreenState } from "../screen/ScreenState";
import { ThreadTitle } from "../screen/ThreadTitle";
import { editText, text } from "../text/text";
import { type Company, chartQuery } from "./api";
import { clusters, type DailyClose, level, type Marker, markers, pricePath, share, type Shown, yearsBefore } from "./chart";
import { companyPath } from "./paths";
import { ThreadTimeline, VERDICT_DOT } from "./Threads";

const { chart: words } = text;
const WIDTH = 1000;
const HEIGHT = 200;
const VIEW_BOX = [0, 0, WIDTH, HEIGHT].join(" ");
const YEARS = ["1", "2"] as const;
const IRRELEVANT = ["hidden", "shown"] as const;

function Labelled({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div className="flex flex-col gap-1.5">
            <span aria-hidden className="text-xs font-medium text-muted-foreground">
                {label}
            </span>
            {children}
        </div>
    );
}

function MarkerShape({ marker }: { marker: Marker }) {
    if (marker.kind === "thesis") return <span aria-hidden className="inline-block size-2.5 rotate-45 bg-primary" />;
    if (marker.kind === "move") return <span aria-hidden className="inline-block size-3 rounded-full border-2 border-muted-foreground" />;
    const verdict = marker.entry.verdict ?? "noise";
    return <span aria-hidden className={cn("inline-block size-3 rounded-full", VERDICT_DOT[verdict])} />;
}

function MarkerLabel({ marker }: { marker: Marker }) {
    if (marker.kind === "thesis") return <>{words.thesisChangeOf(editText(marker.edit))}</>;
    if (marker.kind === "move") return <>{words.moveOf(marker.event.title)}</>;
    return (
        <>
            {marker.entry.title} <span className="text-muted-foreground">{words.inThread}</span>
            <ThreadTitle thread={marker.thread.id} unread={marker.thread.unread}>
                {marker.thread.title}
            </ThreadTitle>
        </>
    );
}

function PriceLine({ closes, from, to }: { closes: DailyClose[]; from: string; to: string }) {
    if (closes.length === 0) return <p className="text-muted-foreground">{words.noPrices}</p>;
    return (
        <svg aria-hidden viewBox={VIEW_BOX} preserveAspectRatio="none" className="absolute inset-0 h-full w-full">
            <path
                d={pricePath(closes, from, to, WIDTH, HEIGHT)}
                fill="none"
                className="stroke-foreground"
                strokeWidth={2}
                vectorEffect="non-scaling-stroke"
            />
        </svg>
    );
}

function Selected({ marker }: { marker: Marker }) {
    if (marker.kind === "signal") {
        const { thread } = marker;
        const state =
            thread.closedAs !== null
                ? words.closedAs(text.threads.closures[thread.closedAs])
                : thread.assumptionRemoved
                  ? words.removed
                  : null;
        return (
            <article aria-label={thread.title} className="flex flex-col gap-3">
                <h2 className="flex flex-wrap items-baseline gap-2">
                    <ThreadTitle thread={thread.id} unread={thread.unread}>
                        {thread.title}
                    </ThreadTitle>
                    {state !== null && <span className="text-sm text-muted-foreground">{state}</span>}
                </h2>
                <ThreadTimeline thread={thread} />
            </article>
        );
    }
    const title = marker.kind === "thesis" ? words.thesisChange : marker.event.title;
    const detail = marker.kind === "thesis" ? editText(marker.edit) : text.threads.verdicts.noise;
    const reason = marker.kind === "thesis" ? marker.entry.entry.reason : marker.verdict.reason;
    return (
        <article aria-label={title} className="flex flex-col gap-1">
            <h2 className="flex flex-wrap items-baseline gap-2">
                <time className="text-sm text-muted-foreground tabular-nums">{formatDate(marker.day)}</time>
                <span className="font-medium">{title}</span>
            </h2>
            <p className="text-sm">{detail}</p>
            {reason !== null && <p className="text-sm text-muted-foreground">{reason}</p>}
        </article>
    );
}

function MarkerList({
    label,
    list,
    picked,
    onPick,
}: {
    label: string;
    list: Marker[];
    picked: string | null;
    onPick: (key: string) => void;
}) {
    return (
        <ul aria-label={label} className="flex flex-col gap-1">
            {list.map((marker) => (
                <li key={marker.key}>
                    <button
                        type="button"
                        aria-current={marker.key === picked}
                        className={cn(
                            "flex w-full cursor-pointer items-baseline gap-3 rounded px-2 py-1 text-left hover:bg-muted",
                            marker.key === picked && "bg-muted",
                        )}
                        onClick={() => {
                            onPick(marker.key);
                        }}
                    >
                        <time className="w-24 shrink-0 text-sm text-muted-foreground tabular-nums">{formatDate(marker.day)}</time>
                        <MarkerShape marker={marker} />
                        <span>
                            <MarkerLabel marker={marker} />
                        </span>
                    </button>
                </li>
            ))}
        </ul>
    );
}

function ChartView({ shown }: { shown: Shown & { company: Company; closes: DailyClose[] } }) {
    const [irrelevant, setIrrelevant] = useState<(typeof IRRELEVANT)[number]>("hidden");
    const [picked, setPicked] = useState<string | null>(null);
    const [years, setYears] = useState<(typeof YEARS)[number]>("1");
    const withIrrelevant = irrelevant === "shown";
    const to = new Date().toISOString().slice(0, 10);
    const from = yearsBefore(to, Number(years));
    const closes = shown.closes.filter((close) => close.day >= from);
    const shownMarkers = markers(shown, from, withIrrelevant);
    const groups = clusters(shownMarkers, from, to);
    const selected = shownMarkers.find((marker) => marker.key === picked) ?? null;
    const group = groups.find((one) => one.key === picked) ?? null;
    const { company } = shown;

    return (
        <Page
            title={company.name}
            width="reading"
            titleAside={<Badge variant="neutral">{company.ticker}</Badge>}
            actions={<Anchor href={companyPath(company.ticker)}>{words.company}</Anchor>}
        >
            <Paper title={words.price[years]} className="gap-4">
                <div className="flex flex-wrap gap-6">
                    <Labelled label={words.range}>
                        <SegmentedControl
                            label={words.range}
                            options={YEARS.map((value) => ({ value, label: words.ranges[value] }))}
                            value={years}
                            onValueChange={setYears}
                        />
                    </Labelled>
                    <Labelled label={words.irrelevant}>
                        <SegmentedControl
                            label={words.irrelevant}
                            options={IRRELEVANT.map((value) => ({ value, label: words.irrelevantStates[value] }))}
                            value={irrelevant}
                            onValueChange={setIrrelevant}
                        />
                    </Labelled>
                </div>
                <div className="relative h-48 border-b border-border">
                    <PriceLine closes={closes} from={from} to={to} />
                    {groups.map((one) => {
                        const [first] = one.markers;
                        if (first === undefined) return null;
                        const single = one.markers.length === 1;
                        const active = one.key === picked || one.markers.some((marker) => marker.key === picked);
                        return (
                            <button
                                key={one.key}
                                type="button"
                                tabIndex={single ? -1 : 0}
                                aria-hidden={single}
                                aria-label={single ? undefined : words.group(one.markers.length, formatDate(first.day))}
                                className={cn(
                                    "absolute flex -translate-x-1/2 -translate-y-1/2 cursor-pointer items-center justify-center rounded-full bg-card p-0.5",
                                    !single && "size-6 border-2 border-foreground text-xs font-semibold tabular-nums",
                                    active && "ring-2 ring-primary",
                                )}
                                style={{
                                    left: `${(share(first.day, from, to) * 100).toFixed(2)}%`,
                                    top: `${((1 - level(closes, first.day)) * 100).toFixed(2)}%`,
                                }}
                                onClick={() => {
                                    setPicked(single ? first.key : one.key);
                                }}
                            >
                                {single ? <MarkerShape marker={first} /> : one.markers.length}
                            </button>
                        );
                    })}
                </div>
                <div className="flex justify-between text-sm text-muted-foreground tabular-nums">
                    <time>{formatDate(from)}</time>
                    <time>{formatDate(to)}</time>
                </div>
                {shownMarkers.length === 0 ? (
                    <p className="text-muted-foreground">{words.empty}</p>
                ) : (
                    <MarkerList label={words.markers} list={shownMarkers} picked={picked} onPick={setPicked} />
                )}
            </Paper>
            {group !== null ? (
                <Paper title={words.grouped}>
                    <MarkerList label={words.grouped} list={group.markers} picked={picked} onPick={setPicked} />
                </Paper>
            ) : selected === null ? (
                shownMarkers.length > 0 && <p className="text-muted-foreground">{words.pick}</p>
            ) : (
                <Paper>
                    <Selected marker={selected} />
                </Paper>
            )}
        </Page>
    );
}

function ChartSkeleton() {
    return (
        <div className="flex max-w-reading flex-col gap-4">
            <Bone className="h-[35px] w-72" />
            <Bone className="h-80 w-full" />
        </div>
    );
}

export function ChartScreen({ ticker }: { ticker: string }) {
    const loaded = useQuery(chartQuery(ticker));
    return (
        <ScreenState
            query={loaded}
            skeleton={<ChartSkeleton />}
            isEmpty={(data) => data === null}
            empty={<p className="text-muted-foreground">{text.companies.unknown}</p>}
        >
            {(data) => <ChartView shown={data} />}
        </ScreenState>
    );
}
