import type { components } from "../api/openapi";
import { text } from "../text/text";
import { codeOf } from "./api";

type Field = "ticker" | "name";

const FIELD_OF: Partial<Record<components["schemas"]["ActionRefusal"], Field>> = {
    "ticker-invalid": "ticker",
    "company-already-followed": "ticker",
    "company-name-missing": "name",
};

export interface FollowForm {
    ticker: string;
    name: string;
    mistakes: Partial<Record<Field, string>>;
    failure: string | null;
}

export const EMPTY_FOLLOW_FORM: FollowForm = { ticker: "", name: "", mistakes: {}, failure: null };

export function refusalText(error: unknown): string {
    const code = codeOf(error);
    return code === null ? text.app.saveFailed : text.refusals[code];
}

export async function submitFollow(
    ticker: string,
    name: string,
    save: (ticker: string, name: string) => Promise<unknown>,
): Promise<FollowForm> {
    try {
        await save(ticker, name);
        return EMPTY_FOLLOW_FORM;
    } catch (error) {
        const code = codeOf(error);
        const field = code === null ? undefined : FIELD_OF[code];
        if (field === undefined) return { ticker, name, mistakes: {}, failure: refusalText(error) };
        return { ticker, name, mistakes: { [field]: refusalText(error) }, failure: null };
    }
}
