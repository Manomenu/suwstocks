import { describe, expect, it } from "vitest";

import { text } from "./text";
import { technicalWordsIn } from "./technicalWords";

const SETUP_INSTRUCTION = "connection";

function messagesOf(value: unknown, path: string): [string, string][] {
    if (typeof value === "string") return [[path, value]];
    if (typeof value === "function") {
        const written = value as (...words: string[]) => unknown;
        return [[path, String(written(...Array.from({ length: written.length }, () => "x")))]];
    }
    if (Array.isArray(value)) return value.flatMap((item, index) => messagesOf(item, `${path}.${index}`));
    if (typeof value === "object" && value !== null) {
        return Object.entries(value).flatMap(([key, item]) => messagesOf(item, path === "" ? key : `${path}.${key}`));
    }
    return [];
}

const MESSAGES = Object.entries(text)
    .filter(([group]) => group !== SETUP_INSTRUCTION)
    .flatMap(([group, value]) => messagesOf(value, group));

describe("every message the user reads", () => {
    it("covers the errors and refusals", () => {
        const paths = MESSAGES.map(([path]) => path);

        expect(paths).toEqual(expect.arrayContaining(Object.keys(text.refusals).map((code) => `refusals.${code}`)));
        expect(paths).toEqual(expect.arrayContaining(Object.keys(text.research.failures).map((code) => `research.failures.${code}`)));
    });

    it.each(MESSAGES)("%s names no service, setting or file", (path, message) => {
        expect(
            technicalWordsIn(message),
            `"${message}" (${path}) is written for a developer: say in the user's words what happened and what he can do, call the model "the researcher" and the SEC "the registry of US company filings", and leave the service, setting or file to the server log`,
        ).toEqual([]);
    });
});

describe("the dictionary", () => {
    it.each(Object.entries(text).flatMap(([group, value]) => messagesOf(value, group)))("%s is in English", (path, message) => {
        expect(
            message.match(/[ąćęłńóśźż]/giu) ?? [],
            `"${message}" (${path}) is Polish: the interface speaks English, so write it in English; Polish waits in "Na później"`,
        ).toEqual([]);
    });
});

describe("the actors of the history", () => {
    it("tells every actor apart by its own label", () => {
        const labels = Object.values(text.journal.actors);

        expect(new Set(labels).size, `two actors share a label in ${JSON.stringify(text.journal.actors)}: give each its own`).toBe(
            labels.length,
        );
    });
});
