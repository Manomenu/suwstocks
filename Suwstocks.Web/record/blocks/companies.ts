import { en as text } from "../../src/text/en.ts";
import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const companies: Blocks = {
    "add-company": {
        args: ["ticker"],
        does: "open the company page through the go-to-company field, follow the company, and wait until its page says so",
        run: async (stage, args) => {
            await page.fill.run(stage, [text.bar.goToCompany, arg(args, 0)]);
            await page.press.run(stage, ["Enter"]);
            await page.click.run(stage, [text.buttons.follow]);
            await page.see.run(stage, [text.companies.followed]);
        },
    },
};
