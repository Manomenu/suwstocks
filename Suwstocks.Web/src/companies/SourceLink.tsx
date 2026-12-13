import { Anchor, cn } from "@maniumek/suwfrontkit";
import { ChevronDown } from "lucide-react";
import { useState } from "react";

import { text } from "../text/text";
import type { Source } from "./knowledge";

const { knowledge } = text;

function Chevron({ open }: { open: boolean }) {
    return <ChevronDown aria-hidden className={cn("size-3.5 shrink-0 self-center transition-transform", open && "rotate-180")} />;
}

export function SourceLink({ source, label }: { source: Source; label: string }) {
    const [open, setOpen] = useState(false);
    const said = source.statement ?? null;
    const evidence = source.evidence ?? null;
    const link = (
        <Anchor href={source.url} target="_blank" rel="noreferrer" title={source.title}>
            {label}
        </Anchor>
    );
    if (evidence === null && said === null) return link;
    const toggle = () => setOpen(!open);
    return (
        <span className="flex basis-full flex-col">
            {said === null ? (
                <span className="inline-flex items-baseline gap-1">
                    {link}
                    <button
                        type="button"
                        aria-label={text.buttons.showEvidence}
                        aria-expanded={open}
                        className="cursor-pointer hover:text-foreground"
                        onClick={toggle}
                    >
                        <Chevron open={open} />
                    </button>
                </span>
            ) : (
                <button
                    type="button"
                    aria-expanded={open}
                    className="inline-flex cursor-pointer items-baseline gap-1 text-left hover:text-foreground"
                    onClick={toggle}
                >
                    {knowledge.cited(label, said.quarter, said.speaker, said.role)}
                    <Chevron open={open} />
                </button>
            )}
            {open && (
                <span className="mt-1 flex flex-col gap-1 border-l-2 border-border pl-3 text-sm text-foreground">
                    {evidence !== null &&
                        (evidence.kind === "quote" ? (
                            <blockquote>{evidence.words}</blockquote>
                        ) : (
                            <span>
                                <span className="text-muted-foreground">{knowledge.explanation}: </span>
                                <i>{evidence.words}</i>
                            </span>
                        ))}
                    {said !== null && (
                        <details>
                            <summary className="cursor-pointer text-muted-foreground">{knowledge.wholeStatement}</summary>
                            <span className="mt-1 block whitespace-pre-line">{said.words}</span>
                        </details>
                    )}
                </span>
            )}
        </span>
    );
}
