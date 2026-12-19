import { describe, expect, it } from "vitest";

import { periodText } from "../screen/numbers";
import { asOfMoment, type Slot, valueText } from "./knowledge";

function slot(kind: Slot["kind"]): Slot {
    return { id: 1, indicator: "net-debt", kind, period: null, observations: [] };
}

function shown(kind: Slot["kind"], value: Slot["observations"][number]["value"]): string {
    return valueText(slot(kind), { id: 1, value, status: "current", recordedAt: "2025-10-28T10:00:00Z", sources: [] }).replace(/\s/g, " ");
}

describe("periodText", () => {
    it("writes a quarter as Q and year and leaves a year as it is", () => {
        expect(periodText("2025-Q3")).toBe("Q3 2025");
        expect(periodText("2024")).toBe("2024");
        expect(periodText(null)).toBeNull();
    });
});

describe("valueText", () => {
    it("writes each kind of value in English", () => {
        expect(shown("money", { kind: "number", number: -420_000_000 })).toBe("-$420M");
        expect(shown("percent", { kind: "number", number: 34.5 })).toBe("34.5%");
        expect(shown("count", { kind: "number", number: "75300000" })).toBe("75.3M");
        expect(shown("year", { kind: "number", number: 1993 })).toBe("1993");
        expect(shown("flag", { kind: "flag", flag: false })).toBe("no");
        expect(shown("stage", { kind: "stage", stage: "separate-revenue-line" })).toBe("separate revenue line");
        expect(shown("text", { kind: "text", text: "policja" })).toBe("policja");
    });
});

describe("asOfMoment", () => {
    it("reads a chosen day as its last moment and keeps an exact moment as it was sent", () => {
        expect(asOfMoment("2025-10-28")).toBe(new Date(2025, 9, 28, 23, 59, 59, 999).toISOString());
        expect(asOfMoment("2025-10-28T10:00:00.123456+00:00")).toBe("2025-10-28T10:00:00.123456+00:00");
    });

    it("ignores what is not a moment", () => {
        expect(asOfMoment("yesterday")).toBeNull();
        expect(asOfMoment("")).toBeNull();
        expect(asOfMoment(null)).toBeNull();
    });
});
