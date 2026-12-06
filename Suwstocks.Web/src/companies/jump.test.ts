import { describe, expect, it } from "vitest";

import { jumpTargets, matchRank } from "./jump";

const AXON = { ticker: "AXON", name: "Axon Enterprise", followed: true };
const ASML = { ticker: "ASML", name: "ASML Holding", followed: true };
const AAPL = { ticker: "AAPL", name: "Apple Inc.", followed: false };
const NVDA = { ticker: "NVDA", name: "NVIDIA Corp.", followed: true };
const NV = { ticker: "NV", name: "Nowa Wieś Łódzka", followed: true };
const COMPANIES = [AXON, ASML, AAPL, NVDA, NV];

function tickers(typed: string): string[] {
    return jumpTargets(typed, COMPANIES, []).map((target) => target.ticker);
}

describe("matchRank", () => {
    it.each([
        ["nvda", 0],
        ["nvd", 1],
        ["nvidia", 2],
        ["vid", 3],
        ["nvia", 4],
        ["nda", 4],
    ])("ranks %s against NVIDIA as %i", (typed, rank) => {
        expect(matchRank(typed, NVDA)).toBe(rank);
    });

    it("ignores case, spaces and Polish letters", () => {
        expect(matchRank("NOWA wies lodz", NV)).toBe(2);
    });

    it("does not match letters out of order", () => {
        expect(matchRank("adn", NVDA)).toBe(Number.POSITIVE_INFINITY);
    });
});

describe("jumpTargets", () => {
    it("offers every followed company, by ticker, before anything is typed", () => {
        expect(tickers("")).toEqual(["ASML", "AXON", "NV", "NVDA"]);
    });

    it("puts an exact ticker first, then the looser matches", () => {
        expect(tickers("nv")).toEqual(["NV", "NVDA"]);
        expect(tickers("nvda")).toEqual(["NVDA"]);
    });

    it("finds a company by letters with a gap or a missing letter", () => {
        expect(tickers("nvia")).toEqual(["NVDA", "NVIA"]);
        expect(tickers("axn")).toEqual(["AXON", "AXN"]);
    });

    it("offers a ticker nobody follows, with its name when the company is known", () => {
        expect(jumpTargets("aapl", COMPANIES, [])).toEqual([{ ticker: "AAPL", name: "Apple Inc.", followed: false }]);
        expect(jumpTargets("msft", COMPANIES, [])).toEqual([{ ticker: "MSFT", name: null, followed: false }]);
    });

    it("offers no ticker for words with spaces", () => {
        expect(tickers("axon enterprise")).toEqual(["AXON"]);
    });

    it("adds the listed companies after the followed ones, and puts a listed exact ticker first", () => {
        const listed = [
            { ticker: "NV", name: "Nowa Wieś Łódzka" },
            { ticker: "NVDA", name: "NVIDIA Corp." },
            { ticker: "NVT", name: "nVent Electric" },
        ];
        expect(jumpTargets("nv", [AXON], listed).map((target) => target.ticker)).toEqual(["NV", "NVDA", "NVT"]);
        expect(jumpTargets("nv", COMPANIES, listed).map((target) => target.ticker)).toEqual(["NV", "NVDA", "NVT"]);
        expect(
            jumpTargets("ms", [{ ticker: "MSFT", name: "Microsoft", followed: true }], [{ ticker: "MS", name: "Morgan Stanley" }]),
        ).toEqual([
            { ticker: "MS", name: "Morgan Stanley", followed: false },
            { ticker: "MSFT", name: "Microsoft", followed: true },
        ]);
    });

    it("offers the typed ticker only when no listed company matches", () => {
        expect(jumpTargets("nvidia", [], [{ ticker: "NVDA", name: "NVIDIA Corp." }])).toEqual([
            { ticker: "NVDA", name: "NVIDIA Corp.", followed: false },
        ]);
    });
});
