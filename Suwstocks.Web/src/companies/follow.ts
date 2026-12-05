import { text } from "../text/text";
import { codeOf } from "./api";

export interface NewCompanyForm {
    name: string;
    nameMistake: string | null;
    failure: string | null;
}

export const EMPTY_NEW_COMPANY: NewCompanyForm = { name: "", nameMistake: null, failure: null };

export function refusalText(error: unknown): string {
    const code = codeOf(error);
    return code === null ? text.app.saveFailed : text.refusals[code];
}

export async function submitNewCompany(name: string, save: (name: string) => Promise<unknown>): Promise<NewCompanyForm> {
    try {
        await save(name);
        return EMPTY_NEW_COMPANY;
    } catch (error) {
        if (codeOf(error) === "company-name-missing") return { name, nameMistake: refusalText(error), failure: null };
        return { name, nameMistake: null, failure: refusalText(error) };
    }
}
