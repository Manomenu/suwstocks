import { request } from "node:http";
import { Readable } from "node:stream";

import { type CallToolResult, Client, type FetchLike, StreamableHTTPClientTransport } from "@modelcontextprotocol/client";

export const SERVER = process.env["SUWGATE_STACK_URL"] ?? `http://127.0.0.1:${process.env["E2E_SERVER_PORT"] ?? "6371"}`;
export const MCP_DOOR = `${SERVER}/mcp`;

function resolvingTo(server: URL): FetchLike {
    return (url, init = {}) =>
        new Promise((resolve, reject) => {
            const address = new URL(url);
            const outgoing = request(
                {
                    host: server.hostname,
                    port: server.port,
                    path: address.pathname + address.search,
                    method: init.method ?? "GET",
                    headers: { ...Object.fromEntries(new Headers(init.headers)), host: address.host },
                    signal: init.signal ?? undefined,
                },
                (incoming) => {
                    const headers = new Headers();
                    for (const [name, value] of Object.entries(incoming.headers)) headers.set(name, String(value));
                    resolve(new Response(Readable.toWeb(incoming) as ReadableStream, { status: incoming.statusCode ?? 0, headers }));
                },
            );
            outgoing.on("error", reject);
            outgoing.end(typeof init.body === "string" ? init.body : undefined);
        });
}

export async function asClaude<T>(address: string, work: (claude: Client) => Promise<T>, hostResolvesTo?: string): Promise<T> {
    const claude = new Client({ name: "claude-desktop-twin", version: "1.0.0" });
    const transport = new StreamableHTTPClientTransport(
        new URL(address),
        hostResolvesTo ? { fetch: resolvingTo(new URL(hostResolvesTo)) } : {},
    );
    await claude.connect(transport);
    try {
        return await work(claude);
    } finally {
        await claude.close();
    }
}

export function textOf(result: CallToolResult): string {
    return result.content.flatMap((block) => (block.type === "text" ? [block.text] : [])).join("");
}
