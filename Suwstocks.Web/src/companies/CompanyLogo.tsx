import { cn } from "@maniumek/suwfrontkit";
import { useState } from "react";

import { text } from "../text/text";
import { logoPath } from "./paths";

const SIZES = { small: "size-5 text-[11px]", large: "size-8 text-base" } as const;

export function CompanyLogo({ ticker, size }: { ticker: string; size: keyof typeof SIZES }) {
    const [missing, setMissing] = useState(false);
    const box = cn("flex shrink-0 items-center justify-center rounded-md", SIZES[size]);
    if (missing) {
        return (
            <span
                aria-hidden
                data-letter={ticker.charAt(0)}
                className={cn(box, "bg-muted font-semibold text-muted-foreground before:content-[attr(data-letter)]")}
            />
        );
    }
    return (
        <img
            alt={text.companies.logo(ticker)}
            src={logoPath(ticker)}
            onError={() => {
                setMissing(true);
            }}
            className={cn(box, "bg-white object-contain p-0.5")}
        />
    );
}
