import type { Blocks } from "./block.ts";
import { companies } from "./companies.ts";
import { page } from "./page.ts";

export const GROUPS: readonly { title: string; blocks: Blocks }[] = [
    { title: "Any page (record/blocks/page.ts)", blocks: page },
    { title: "Companies (record/blocks/companies.ts)", blocks: companies },
];

export const BLOCKS: Blocks = Object.fromEntries(GROUPS.flatMap((group) => Object.entries(group.blocks)));
