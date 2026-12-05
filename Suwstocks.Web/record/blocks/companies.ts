import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const companies: Blocks = {
    "follow-company": {
        args: ["ticker", "name"],
        does: "open the company page through Przejdź do spółki, give the name, start following it and wait until it says so",
        run: async (stage, args) => {
            await page.fill.run(stage, ["Przejdź do spółki", arg(args, 0)]);
            await page.press.run(stage, ["Enter"]);
            await page.fill.run(stage, ["Nazwa", arg(args, 1)]);
            await page.click.run(stage, ["Zacznij śledzić"]);
            await page.see.run(stage, ["Śledzisz tę spółkę."]);
        },
    },
};
