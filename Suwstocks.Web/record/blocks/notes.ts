import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const notes: Blocks = {
    "add-note": {
        args: ["text"],
        does: "on /notes: type a note, send it with Enter and wait until the list shows it",
        run: async (stage, args) => {
            const text = arg(args, 0);
            const notesWithText = stage.page.getByText(text, { exact: true });
            const leftByEarlierRuns = await notesWithText.count();
            await page.fill.run(stage, ["New note", text]);
            await page.press.run(stage, ["Enter"]);
            await notesWithText
                .nth(leftByEarlierRuns)
                .waitFor({ state: "visible" })
                .catch(() => {
                    throw new Error(`the new note "${text}" is not on the screen`);
                });
        },
    },
};
