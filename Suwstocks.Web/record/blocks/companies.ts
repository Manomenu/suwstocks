import { arg, type Blocks } from "./block.ts";
import { page } from "./page.ts";

export const companies: Blocks = {
    "add-company": {
        args: ["ticker", "name"],
        does: "open the company page through Przejdź do spółki, give the name, add the company and wait until its page says so",
        run: async (stage, args) => {
            await page.fill.run(stage, ["Przejdź do spółki", arg(args, 0)]);
            await page.press.run(stage, ["Enter"]);
            await page.fill.run(stage, ["Nazwa", arg(args, 1)]);
            await page.click.run(stage, ["Dodaj spółkę"]);
            await page.see.run(stage, ["Poznajesz tę spółkę. Śledzenie zacznie się, gdy przyjmiesz jej pierwszą tezę."]);
        },
    },
};
