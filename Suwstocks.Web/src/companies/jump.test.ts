import { describe, expect, it } from "vitest";

import { jumpTargets } from "./jump";

const AXON = { ticker: "AXON", name: "Axon Enterprise", followed: true };
const ASML = { ticker: "ASML", name: "ASML Holding", followed: true };
const AAPL = { ticker: "AAPL", name: "Apple Inc.", followed: false };
const COMPANIES = [AXON, ASML, AAPL];

describe("jumpTargets", () => {
    it("offers every followed company, by ticker, before anything is typed", () => {
        expect(jumpTargets("", COMPANIES)).toEqual([ASML, AXON]);
    });

    it("narrows the followed companies by the start of the ticker or a part of the name", () => {
        expect(jumpTargets("ax", COMPANIES)).toEqual([AXON, { ticker: "AX", name: null, followed: false }]);
        expect(jumpTargets("enterprise", COMPANIES).map((target) => target.ticker)).toEqual(["AXON", "ENTERPRISE"]);
    });

    it("offers no second way to a followed ticker typed in full", () => {
        expect(jumpTargets("axon", COMPANIES)).toEqual([AXON]);
    });

    it("offers a ticker nobody follows, with its name when the company is known", () => {
        expect(jumpTargets("aapl", COMPANIES)).toEqual([{ ticker: "AAPL", name: "Apple Inc.", followed: false }]);
        expect(jumpTargets("msft", COMPANIES)).toEqual([{ ticker: "MSFT", name: null, followed: false }]);
    });

    it("offers no ticker for words with spaces", () => {
        expect(jumpTargets("axon enterprise", COMPANIES)).toEqual([AXON]);
    });
});
