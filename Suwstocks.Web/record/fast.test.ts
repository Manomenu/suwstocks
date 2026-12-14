import { describe, expect, it } from "vitest";

import { segments } from "./fast.ts";

describe("segments", () => {
    it("squeezes each long wait to two seconds and keeps the rest at its own pace", () => {
        expect(segments([{ from: 10, to: 70 }], 80)).toEqual([
            { from: 0, to: 10, factor: 1 },
            { from: 10, to: 70, factor: 2 / 60 },
            { from: 70, to: 80, factor: 1 },
        ]);
    });

    it("leaves a short wait as it is", () => {
        expect(segments([{ from: 3, to: 4 }], 10)).toEqual([{ from: 0, to: 10, factor: 1 }]);
    });
});
