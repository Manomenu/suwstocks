import type { components } from "../api/openapi";
import { en } from "./en";

type Schemas = components["schemas"];

type Dictionary = typeof en;

export const text: Dictionary = en;

export function editText(edit: Schemas["ThesisEdit"]): string {
    const { thesis } = text;
    const parts = [
        edit.sentence == null ? null : thesis.sentence(edit.sentence),
        edit.marketBlind == null ? null : edit.marketBlind === "" ? thesis.marketBlindRemoved : thesis.marketBlindIs(edit.marketBlind),
        ...edit.assumptions.map((one) => thesis.edits[one.change](one.claim)),
        edit.state == null ? null : thesis.stateTo(edit.state.claim, thesis.states[edit.state.state]),
    ];
    return parts.filter((part) => part !== null).join("; ");
}
