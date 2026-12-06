import { Anchor, cn, Input } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";
import { type KeyboardEvent, type RefObject, useState } from "react";
import { useLocation } from "wouter";

import { KeyCap } from "../screen/KeyCap";
import { text } from "../text/text";
import { CompanyLogo } from "./CompanyLogo";
import { companiesQuery, listedCompaniesQuery } from "./api";
import { jumpTargets } from "./jump";
import { companyPath } from "./paths";

const MOVES: Partial<Record<string, number>> = { ArrowDown: 1, ArrowUp: -1 };

export function CompanyJump({ inputRef }: { inputRef: RefObject<HTMLInputElement | null> }) {
    const [, navigate] = useLocation();
    const [open, setOpen] = useState(false);
    const [typed, setTyped] = useState("");
    const [highlighted, setHighlighted] = useState(0);
    const companies = useQuery({ ...companiesQuery, enabled: open });
    const listed = useQuery({ ...listedCompaniesQuery(typed), enabled: open && typed.trim() !== "" });
    const targets = open ? jumpTargets(typed, companies.data ?? [], listed.data ?? []) : [];
    const current = Math.min(highlighted, targets.length - 1);

    const close = () => {
        setOpen(false);
        setTyped("");
        setHighlighted(0);
    };

    const onKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
        const move = MOVES[event.key];
        if (move !== undefined && targets.length > 0) {
            event.preventDefault();
            setHighlighted((current + move + targets.length) % targets.length);
        } else if (event.key === "Enter") {
            const target = targets[current];
            if (target === undefined) return;
            event.preventDefault();
            close();
            event.currentTarget.blur();
            navigate(companyPath(target.ticker));
        } else if (event.key === "Escape") {
            close();
            event.currentTarget.blur();
        }
    };

    return (
        <div
            className="relative w-80"
            onBlur={(event) => {
                if (!event.currentTarget.contains(event.relatedTarget)) close();
            }}
        >
            <Input
                ref={inputRef}
                aria-label={text.bar.goToCompany}
                placeholder={text.bar.goToCompany}
                value={typed}
                autoComplete="off"
                onFocus={() => {
                    setOpen(true);
                }}
                onChange={(event) => {
                    setTyped(event.target.value);
                    setHighlighted(0);
                }}
                onKeyDown={onKeyDown}
            />
            {!open && (
                <span className="pointer-events-none absolute top-1/2 right-2 flex -translate-y-1/2">
                    <KeyCap of="go-to-company" />
                </span>
            )}
            {targets.length > 0 && (
                <ul
                    aria-label={text.bar.targets}
                    className="absolute top-full right-0 z-10 mt-1 flex w-[30rem] flex-col rounded-md border border-border bg-card p-1"
                >
                    {targets.map((target, index) => (
                        <li key={target.ticker}>
                            <Anchor
                                href={companyPath(target.ticker)}
                                onClick={close}
                                className={cn(
                                    "flex items-center gap-3 rounded-sm px-2 py-1 text-foreground no-underline hover:bg-accent hover:no-underline",
                                    index === current && "bg-accent",
                                )}
                            >
                                <CompanyLogo key={target.ticker} ticker={target.ticker} size="small" />
                                <span className="w-14 shrink-0 font-mono text-sm">{target.ticker}</span>
                                <span className="truncate">{target.name}</span>
                                {!target.followed && (
                                    <span className="ml-auto shrink-0 text-xs whitespace-nowrap text-muted-foreground">
                                        {text.bar.notFollowed}
                                    </span>
                                )}
                            </Anchor>
                        </li>
                    ))}
                </ul>
            )}
        </div>
    );
}
