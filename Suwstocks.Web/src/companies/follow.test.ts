import { ApiError } from "@maniumek/suwfrontkit";
import { describe, expect, it } from "vitest";

import { EMPTY_NEW_COMPANY, submitNewCompany } from "./follow";

function refused(code: string) {
    return () => Promise.reject(new ApiError(422, { detail: "Refused.", code }));
}

describe("submitNewCompany", () => {
    it("empties the form once the company is followed", async () => {
        const sent: string[] = [];

        const form = await submitNewCompany("Apple", (name) => {
            sent.push(name);
            return Promise.resolve();
        });

        expect(sent).toEqual(["Apple"]);
        expect(form).toEqual(EMPTY_NEW_COMPANY);
    });

    it("asks for the name under the name field when it is missing", async () => {
        const form = await submitNewCompany("", refused("company-name-missing"));

        expect(form).toEqual({ name: "", nameMistake: "Tej spółki jeszcze nie ma: wpisz jej nazwę.", failure: null });
    });

    it("keeps the typed name and says why when the ticker is refused", async () => {
        const form = await submitNewCompany("Za długi", refused("ticker-invalid"));

        expect(form).toEqual({
            name: "Za długi",
            nameMistake: null,
            failure: "Wpisz ticker spółki notowanej w USA: od 1 do 5 liter, np. AAPL albo BRK.B.",
        });
    });

    it("says the save failed when the server did not refuse but broke", async () => {
        const form = await submitNewCompany("Apple", () => Promise.reject(new ApiError(503, { detail: "Away." })));

        expect(form.failure).toBe("Nie udało się zapisać. Spróbuj ponownie.");
    });
});
