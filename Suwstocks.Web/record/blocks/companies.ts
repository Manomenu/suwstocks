import { text } from "../../src/text/text.ts";
import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const companies: Blocks = {
    "add-company": {
        args: ["ticker"],
        does: "open the company page through Przejdź do spółki, follow and add the company with its budget left as it is, and wait until its page says so",
        run: async (stage, args) => {
            await page.fill.run(stage, ["Przejdź do spółki", arg(args, 0)]);
            await page.press.run(stage, ["Enter"]);
            await page.click.run(stage, [text.buttons.follow]);
            await page.click.run(stage, [text.buttons.addCompany]);
            await page.see.run(stage, [text.companies.followed]);
        },
    },
};
