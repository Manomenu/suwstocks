import type { Page } from "@playwright/test";

import { LIVE_REFRESH_MS } from "../src/live";

export function nextRefresh(page: Page): Promise<void> {
    return page.clock.runFor(LIVE_REFRESH_MS);
}
