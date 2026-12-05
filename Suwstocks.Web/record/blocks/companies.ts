import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const companies: Blocks = {
    "follow-company": {
        args: ["ticker", "name"],
        does: "on /: type a ticker and a name, start following the company and wait until the list links to it",
        run: async (stage, args) => {
            const name = arg(args, 1);
            await page.fill.run(stage, ["Ticker", arg(args, 0)]);
            await page.fill.run(stage, ["Nazwa", name]);
            await page.click.run(stage, ["Zacznij śledzić"]);
            await stage.page
                .getByRole("link", { name, exact: true })
                .waitFor({ state: "visible" })
                .catch(() => {
                    throw new Error(`the followed company "${name}" is not in the list`);
                });
        },
    },
};
