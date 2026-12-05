import { ApiError } from "@maniumek/suwfrontkit";
import { describe, expect, it } from "vitest";

import { EMPTY_FOLLOW_FORM, submitFollow } from "./follow";

function refused(code: string) {
    return () => Promise.reject(new ApiError(422, { detail: "Refused.", code }));
}

describe("submitFollow", () => {
    it("empties the form once the company is followed", async () => {
        const sent: string[][] = [];

        const form = await submitFollow("AAPL", "Apple", (ticker, name) => {
            sent.push([ticker, name]);
            return Promise.resolve();
        });

        expect(sent).toEqual([["AAPL", "Apple"]]);
        expect(form).toEqual(EMPTY_FOLLOW_FORM);
    });

    it("puts a refused ticker under the ticker field and keeps what was typed", async () => {
        const form = await submitFollow("TOOLONG", "Acme", refused("ticker-invalid"));

        expect(form).toEqual({
            ticker: "TOOLONG",
            name: "Acme",
            mistakes: { ticker: "Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B." },
            failure: null,
        });
    });

    it("asks for the name under the name field when the company is new", async () => {
        const form = await submitFollow("NEWCO", "", refused("company-name-missing"));

        expect(form.mistakes).toEqual({ name: "Tej spółki jeszcze nie ma: wpisz jej nazwę." });
    });

    it("shows a refusal that belongs to no field above the form", async () => {
        const form = await submitFollow("AAPL", "Apple", refused("actor-not-allowed"));

        expect(form).toEqual({ ticker: "AAPL", name: "Apple", mistakes: {}, failure: "Tej akcji nie możesz tu wykonać." });
    });

    it("says the save failed when the server did not refuse but broke", async () => {
        const form = await submitFollow("AAPL", "Apple", () => Promise.reject(new ApiError(503, { detail: "Away." })));

        expect(form.failure).toBe("Nie udało się zapisać. Spróbuj ponownie.");
    });
});
