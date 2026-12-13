import { ApiError } from "@maniumek/suwfrontkit";
import { describe, expect, it } from "vitest";

import { refusalText } from "./follow";

describe("refusalText", () => {
    it("says why the server refused", () => {
        expect(refusalText(new ApiError(422, { detail: "Refused.", code: "ticker-invalid" }))).toBe(
            "Enter the ticker of a company listed in the US: 1 to 5 letters, such as AAPL or BRK.B.",
        );
    });

    it("says the save failed when the server did not refuse but broke", () => {
        expect(refusalText(new ApiError(503, { detail: "Away." }))).toBe("Could not save. Try again.");
    });
});
