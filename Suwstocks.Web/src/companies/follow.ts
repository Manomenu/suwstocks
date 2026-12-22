import { text } from "../text/text";
import { codeOf } from "./api";

export function refusalText(error: unknown): string {
    const code = codeOf(error);
    return code === null ? text.app.saveFailed : text.refusals[code];
}
