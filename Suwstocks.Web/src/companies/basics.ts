import { text } from "../text/text";
import type { BasicsAnswer, BasicsSummary } from "./api";

const { basics } = text;

const PERCENT = new Intl.NumberFormat(text.locale, { maximumFractionDigits: 1, minimumFractionDigits: 1, signDisplay: "always" });

export const TOP_DECILE = 90;

function percent(value: number): string {
    return basics.percent(PERCENT.format(value));
}

function year(iso: string | null): string {
    return (iso ?? "").slice(0, 4);
}

export function figuresOf(answer: BasicsAnswer): string {
    if (answer.gap !== null) return basics.noData(basics.gaps[answer.gap]);
    return basics.issuance(percent(Number(answer.measured)), year(answer.from), year(answer.to));
}

export function sourceOf(answer: BasicsAnswer): string {
    const study = basics.studies[answer.rule];
    return answer.position === null ? study : `${basics.position(Number(answer.position))} · ${study}`;
}

export function scaleOf(answer: BasicsAnswer): string {
    return basics.scale(Number(answer.position), percent(Number(answer.compared)));
}

export function basicsSummary(summary: BasicsSummary): string {
    return basics.flags(Number(summary.flags));
}
