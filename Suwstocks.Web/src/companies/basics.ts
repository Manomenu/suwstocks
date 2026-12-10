import { text } from "../text/text";
import type { BasicsAnswer, BasicsSummary } from "./api";

const { basics } = text;

const BILLIONS = new Intl.NumberFormat(text.locale, { maximumFractionDigits: 2, minimumFractionDigits: 2 });
const PERCENT = new Intl.NumberFormat(text.locale, { maximumFractionDigits: 1, minimumFractionDigits: 1, signDisplay: "always" });
const EPS = new Intl.NumberFormat(text.locale, { maximumFractionDigits: 2, minimumFractionDigits: 2 });
const MONTH = new Intl.DateTimeFormat(text.locale, { month: "long", year: "numeric", timeZone: "UTC" });
const DAY = new Intl.DateTimeFormat(text.locale, { dateStyle: "medium", timeZone: "UTC" });

function money(dollars: number): string {
    return basics.billions(BILLIONS.format(dollars / 1_000_000_000));
}

function percent(value: number): string {
    return basics.percent(PERCENT.format(value));
}

function eps(value: number): string {
    return basics.dollars(EPS.format(value));
}

function year(iso: string | null): string {
    return (iso ?? "").slice(0, 4);
}

function day(iso: string | null): string {
    return iso === null ? "" : DAY.format(new Date(iso));
}

function month(iso: string | null): string {
    return iso === null ? "" : MONTH.format(new Date(iso));
}

export function figuresOf(answer: BasicsAnswer): string {
    if (answer.gap !== null) return basics.noData(basics.gaps[answer.gap]);
    const measured = Number(answer.measured);
    const compared = Number(answer.compared);
    switch (answer.rule) {
        case "not-microcap":
            return basics.marketCap(money(measured), day(answer.from), money(compared), month(answer.to));
        case "revenue-growing":
            return basics.revenue(percent(measured), year(answer.from), year(answer.to));
        case "forecasts-raised":
            return basics.forecasts(
                eps(compared),
                eps(measured),
                year(answer.from),
                year(answer.to),
                eps(Number(answer.earlier)),
                day(answer.earlierOn),
            );
        case "share-issuance":
            return basics.issuance(percent(measured), year(answer.from), year(answer.to), percent(compared));
    }
}

export function sourceOf(answer: BasicsAnswer): string {
    if (answer.kind === "style") return basics.yourDecision;
    const study = basics.studies[answer.rule] ?? "";
    return answer.position === null ? study : `${basics.position(Number(answer.position))} · ${study}`;
}

export function basicsSummary(summary: BasicsSummary): string {
    return `${basics.style[summary.style]} · ${basics.flags(Number(summary.flags))}`;
}
