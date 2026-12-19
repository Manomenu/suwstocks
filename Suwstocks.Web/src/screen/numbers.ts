import type { components } from "../api/openapi";
import { text } from "../text/text";

type Schemas = components["schemas"];

export function formatted(options: Intl.NumberFormatOptions, value: number): string {
    return new Intl.NumberFormat(text.locale, { maximumFractionDigits: 1, ...options }).format(value);
}

const NUMBER_TEXT: Record<Schemas["ValueKind"], (value: number) => string> = {
    text: String,
    money: (value) =>
        formatted({ style: "currency", currency: text.knowledge.currency, notation: "compact", minimumFractionDigits: 0 }, value),
    percent: (value) => formatted({ style: "percent" }, value / 100),
    count: (value) => formatted({ notation: "compact" }, value),
    year: String,
    flag: String,
    stage: String,
    number: (value) => formatted({}, value),
};

export function numberText(kind: Schemas["ValueKind"], value: number | string): string {
    return NUMBER_TEXT[kind](Number(value));
}

export function periodText(period: string | null): string | null {
    if (period === null) return null;
    const [year = period, quarter] = period.split("-Q");
    return quarter === undefined ? year : text.knowledge.quarter(quarter, year);
}
