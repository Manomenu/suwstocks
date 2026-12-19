import { describe, expect, it } from "vitest";

import { text } from "./text";

const VERBS = new Set([
    "Start",
    "Stop",
    "Try",
    "Close",
    "Show",
    "Add",
    "Accept",
    "Reject",
    "Research",
    "Undo",
    "Connect",
    "Copy",
    "Generate",
    "Cancel",
    "Go",
    "Change",
]);

describe("the labels of the buttons", () => {
    it.each(Object.entries(text.buttons))("%s starts with a verb", (_key, label) => {
        const first = label.split(" ")[0] ?? "";

        expect([...VERBS], `"${label}" must start with a verb; when its first word is one, add it to VERBS`).toContain(first);
    });
});
