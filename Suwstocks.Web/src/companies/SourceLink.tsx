import { Anchor } from "@maniumek/suwfrontkit";

import { text } from "../text/text";
import type { Source } from "./knowledge";

export function SourceLink({ source, label }: { source: Source; label: string }) {
    const { statement } = source;
    if (statement === undefined || statement === null) {
        return (
            <Anchor href={source.url} target="_blank" rel="noreferrer" title={source.title}>
                {label}
            </Anchor>
        );
    }
    return (
        <details className="basis-full">
            <summary className="cursor-pointer">
                {label} · {text.knowledge.statement(statement.quarter, statement.speaker, statement.role)}
            </summary>
            <blockquote className="mt-1 border-l-2 border-border pl-3 text-sm whitespace-pre-line text-foreground">
                {statement.words}
            </blockquote>
        </details>
    );
}
