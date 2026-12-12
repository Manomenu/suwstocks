import { Anchor } from "@maniumek/suwfrontkit";

import { text } from "../text/text";
import type { Source } from "./knowledge";

const { knowledge } = text;

export function SourceLink({ source, label }: { source: Source; label: string }) {
    const said = source.statement ?? null;
    const evidence = source.evidence ?? null;
    const link = (
        <Anchor href={source.url} target="_blank" rel="noreferrer" title={source.title}>
            {label}
        </Anchor>
    );
    if (evidence === null && said === null) return link;
    return (
        <span className="flex basis-full flex-wrap items-baseline gap-x-2">
            {said === null && link}
            <details className="basis-full">
                <summary className="cursor-pointer">
                    {said === null ? knowledge.evidence : `${label} · ${knowledge.statement(said.quarter, said.speaker, said.role)}`}
                </summary>
                <div className="mt-1 flex flex-col gap-1 border-l-2 border-border pl-3 text-sm text-foreground">
                    {evidence !== null &&
                        (evidence.kind === "quote" ? (
                            <blockquote>{evidence.words}</blockquote>
                        ) : (
                            <p>
                                <span className="text-muted-foreground">{knowledge.explanation}: </span>
                                <i>{evidence.words}</i>
                            </p>
                        ))}
                    {said !== null && (
                        <>
                            <details>
                                <summary className="cursor-pointer text-muted-foreground">{knowledge.wholeStatement}</summary>
                                <p className="mt-1 whitespace-pre-line">{said.words}</p>
                            </details>
                            <Anchor href={source.url} target="_blank" rel="noreferrer" title={source.title}>
                                {knowledge.sourceLink}
                            </Anchor>
                        </>
                    )}
                </div>
            </details>
        </span>
    );
}
