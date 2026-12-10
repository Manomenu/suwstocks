import { describe, expect, it } from "vitest";

import type { CompanyKnowledge } from "./knowledge";
import { editText } from "../text/text";
import { watchHref, watchText } from "./thesis";

function slot(indicator: CompanyKnowledge["result"][number]["indicator"]): CompanyKnowledge["result"][number] {
    return { id: null, indicator, kind: "money", period: null, observations: [] };
}

const KNOWN: CompanyKnowledge = {
    revenueEngines: [{ name: "Chmura", competitor: null, slots: [slot("revenue-engine-growth")] }],
    costLines: [{ name: "Chmura", competitor: null, slots: [slot("cost-line-unit-cost")] }],
    result: [],
    competitors: [{ name: null, competitor: { ticker: "MSI", name: "Motorola Solutions", followed: false }, slots: [] }],
    initiatives: [],
    capital: [{ id: null, indicator: "net-debt", kind: "money", period: null, observations: [] }],
    management: [],
    competitorOf: [],
    factors: [],
    promises: [],
};

describe("editText", () => {
    it("says every part of a change, a removed market line included", () => {
        const draft = {
            kind: "must-happen" as const,
            claim: "Chmura rośnie",
            watch: { event: "legal" as const },
            threshold: "t",
            horizon: "h",
        };
        expect(
            editText({
                sentence: "Axon sprzedaje chmurę",
                marketBlind: "",
                assumptions: [
                    { change: "add", assumption: null, replaced: null, claim: "Chmura rośnie", draft, facts: [], events: [] },
                    { change: "remove", assumption: 7, replaced: null, claim: "Drony", draft: null, facts: [], events: [] },
                ],
            }),
        ).toBe(
            "tekst tezy „Axon sprzedaje chmurę”; bez zdania, czego rynek nie widzi; nowe założenie „Chmura rośnie”; bez założenia „Drony”",
        );
    });
});

describe("what an assumption looks at", () => {
    it("names the fact and links to it when the knowledge shows it", () => {
        expect(watchText({ indicator: "revenue-engine-growth", subject: { name: "chmura" }, period: "2025-Q3" }, KNOWN)).toBe(
            "Tempo wzrostu · chmura · III kw. 2025",
        );
        expect(watchHref({ indicator: "revenue-engine-growth", subject: { name: "chmura" } }, KNOWN)).toBe(
            "?zakladka=wiedza#fact-engine-chmura",
        );
        expect(watchText({ indicator: "competitor-strength", subject: { name: "", ticker: "MSI" } }, KNOWN)).toBe(
            "Czym wygrywa · Motorola Solutions",
        );
        expect(watchHref({ indicator: "net-debt" }, KNOWN)).toBe("?zakladka=wiedza#fact-capital");
        expect(watchHref({ event: "legal" }, KNOWN)).toBe("?zakladka=wiedza#fact-events");
        expect(watchHref({ indicator: "initiative-stage", subject: { name: "Drony" } }, KNOWN)).toBeNull();
    });

    it("links to the part whose fact it looks at when an engine and a cost line share a name", () => {
        expect(watchHref({ indicator: "cost-line-unit-cost", subject: { name: "Chmura" } }, KNOWN)).toBe(
            "?zakladka=wiedza#fact-cost-chmura",
        );
    });
});
