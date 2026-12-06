import { ApiError } from "@maniumek/suwfrontkit";
import { describe, expect, it } from "vitest";

import { refusalText } from "./follow";

describe("refusalText", () => {
    it("says why the server refused", () => {
        expect(refusalText(new ApiError(422, { detail: "Refused.", code: "ticker-invalid" }))).toBe(
            "Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B.",
        );
    });

    it("says the save failed when the server did not refuse but broke", () => {
        expect(refusalText(new ApiError(503, { detail: "Away." }))).toBe("Nie udało się zapisać. Spróbuj ponownie.");
    });
});
