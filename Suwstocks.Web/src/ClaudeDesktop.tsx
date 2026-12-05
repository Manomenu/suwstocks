import { CopyButton, dataOf, Dialog } from "@maniumek/suwfrontkit";
import { queryOptions, useQuery } from "@tanstack/react-query";

import { api } from "./api/client";
import type { components } from "./api/openapi";
import { text } from "./text/text";

type Installation = components["schemas"]["Installation"];

const MCP_REMOTE = "mcp-remote@0.17.4";

const CODE: Record<Installation, (address: string) => string> = {
    "self-hosted": (address) =>
        JSON.stringify({ mcpServers: { [text.app.name]: { command: "npx", args: ["-y", MCP_REMOTE, address] } } }, null, 2),
    deployed: (address) => address,
};

const connectionQuery = queryOptions({
    queryKey: ["connection"],
    queryFn: () => dataOf(api.GET("/api/connection")),
});

export function ClaudeDesktop({ open, onOpenChange }: { open: boolean; onOpenChange: (open: boolean) => void }) {
    const connection = useQuery({ ...connectionQuery, enabled: open });
    return (
        <Dialog open={open} onOpenChange={onOpenChange} title={text.connection.title} closable closeLabel={text.buttons.close} width="wide">
            {connection.data === undefined ? (
                <p aria-busy={!connection.isError}>{connection.isError ? text.screen.failedReason : text.connection.loading}</p>
            ) : (
                <Guide installation={connection.data.installation} address={connection.data.mcpAddress} />
            )}
        </Dialog>
    );
}

function Guide({ installation, address }: { installation: Installation; address: string }) {
    const guide = text.connection.guides[installation];
    const code = CODE[installation](address);
    return (
        <>
            <p>{guide.intro}</p>
            <ol className="flex list-decimal flex-col gap-1 pl-5">
                {guide.steps.map((step) => (
                    <li key={step}>{step}</li>
                ))}
            </ol>
            <figure className="flex flex-col gap-2">
                <figcaption className="flex items-center justify-between text-sm text-muted-foreground">
                    <span>{guide.code}</span>
                    <CopyButton value={code} label={text.buttons.copy} copiedLabel={text.connection.copied} />
                </figcaption>
                <pre className="overflow-x-auto rounded-md border border-border bg-secondary p-3 font-mono text-sm select-all">
                    <code>{code}</code>
                </pre>
            </figure>
        </>
    );
}
