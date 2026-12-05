import { createQueryClient } from "@maniumek/suwfrontkit/query";

const LIVE_REFRESH_MS = 3000;

export function createLiveQueryClient() {
    const client = createQueryClient();
    client.setDefaultOptions({ queries: { ...client.getDefaultOptions().queries, refetchInterval: LIVE_REFRESH_MS } });
    return client;
}
