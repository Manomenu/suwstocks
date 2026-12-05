import type { Blocks } from "./block.ts";
import { notes } from "./notes.ts";
import { page } from "./page.ts";

export const GROUPS: readonly { title: string; blocks: Blocks }[] = [
    { title: "Any page (record/blocks/page.ts)", blocks: page },
    { title: "Notes (record/blocks/notes.ts)", blocks: notes },
];

export const BLOCKS: Blocks = Object.fromEntries(GROUPS.flatMap((group) => Object.entries(group.blocks)));
