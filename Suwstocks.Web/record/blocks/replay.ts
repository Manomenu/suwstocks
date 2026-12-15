import type { Page } from "@playwright/test";

import { en as text } from "../../src/text/en.ts";
import type { Blocks } from "./block.ts";
import { page } from "./page.ts";

const POLL_MS = 3000;
const LONGEST_MORNING_MS = 30 * 60_000;

interface Entry {
    kind: "thread" | "proposal" | "research";
    id: number;
    proposal: { id: number } | null;
}

async function markShownAsRead(on: Page): Promise<void> {
    const entries = (await (await on.request.get("/api/reading-list")).json()) as Entry[];
    for (const { kind, id, proposal } of entries) {
        await on.request.post("/api/actions/mark-as-read", { data: { kind, id } });
        if (kind === "thread" && proposal !== null) {
            await on.request.post("/api/actions/mark-as-read", { data: { kind: "proposal", id: proposal.id } });
        }
    }
}

async function researchEnded(on: Page): Promise<void> {
    const deadline = Date.now() + LONGEST_MORNING_MS;
    while (Date.now() < deadline) {
        const runs = (await (await on.request.get("/api/research/")).json()) as { state: { kind: string } }[];
        if (runs.every((run) => run.state.kind !== "running")) return;
        await on.waitForTimeout(POLL_MS);
    }
    throw new Error(`the morning research did not end within ${LONGEST_MORNING_MS / 60_000} minutes`);
}

export const replay: Blocks = {
    "next-replay-day": {
        args: [],
        does: "take what the reading list shows as read, move the history replay one day on in the debug panel, wait until that morning's research ends (sped up in the video) and open the reading list of the new day",
        run: async (stage) => {
            await markShownAsRead(stage.page);
            await page.open.run(stage, ["/"]);
            await page.click.run(stage, [text.buttons.showDebug]);
            await page.click.run(stage, [text.buttons.nextDay]);
            await stage.waiting(async () => {
                await stage.page.waitForTimeout(POLL_MS);
                await researchEnded(stage.page);
            });
            await page.open.run(stage, ["/"]);
            await page.see.run(stage, [text.reading.title]);
        },
    },
};
