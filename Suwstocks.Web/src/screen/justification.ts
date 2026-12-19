import { formatDate } from "@maniumek/suwfrontkit";

import type { components } from "../api/openapi";
import { text } from "../text/text";
import { numberText, periodText } from "./numbers";

type Schemas = components["schemas"];

export function crossingText(crossing: Schemas["ThresholdCrossing"]): string {
    const { thesis, knowledge } = text;
    const fact = [knowledge.indicators[crossing.indicator], periodText(crossing.period ?? null)].filter((part) => part !== null).join(" ");
    const { breaks, number } = crossing.threshold;
    return thesis.crossing(
        fact,
        numberText(crossing.kind, crossing.value),
        breaks == null ? "" : thesis.sides[breaks],
        number == null ? "" : numberText(crossing.kind, number),
        `${knowledge.sourceKinds[crossing.documentKind]} “${crossing.document}”`,
        formatDate(crossing.publishedOn),
        formatDate(crossing.recordedAt),
    );
}

export function justificationOf(proposal: Schemas["ThesisProposal"]): string | null {
    const crossing = proposal.edit.state?.crossing;
    return crossing == null ? (proposal.reason ?? null) : crossingText(crossing);
}
