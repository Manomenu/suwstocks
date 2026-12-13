import { execFileSync } from "node:child_process";
import path from "node:path";

const DEFAULT_URL = "http://127.0.0.1:6370";
const DEFAULT_TICKERS = ["IOT", "ARM", "AXON"];
const POLL_MS = 10_000;
const LONGEST_RUN_MS = 45 * 60_000;
const ROOT = path.resolve(import.meta.dirname, "../..");

const HELP = `Usage: just quality-researcher [--url <server>] [--yes] [<ticker> ...]

Runs the measurement of the product's researcher: the same companies researched one after another in the server running
locally (just tmux-dev start, with the model to measure and the debug mode on, which researching a followed company again needs), so two versions of the prompt, the loop or the model are compared
on the same set. Each research is an ordinary one, kept in the work log like any other, and its reason in the journal says it
is a measurement and names the commit it ran on; the app's own pages show the results. It is not a test: the gate and CI never
run it, it spends real money on a real model, and only a person asks for it.

  <ticker> ...   the companies, ${DEFAULT_TICKERS.join(" ")} when none is given; a company not followed yet is added, one already
                 followed is researched again (a first research while it has no accepted thesis, a daily one after)
  --url          the server, ${DEFAULT_URL} when left out
  --yes          start the runs; without it the command only says what their budgets add up to and starts nothing`;

interface Options {
    url: string;
    yes: boolean;
    tickers: readonly string[];
}

interface Run {
    id: number;
    ticker: string;
    state: { kind: "running" | "finished" | "failed"; failure?: string };
    startedAt: string;
}

interface Budget {
    first: number;
    daily: number;
}

class Mistake extends Error {}

function parse(argv: readonly string[]): Options | undefined {
    if (argv.includes("--help") || argv.includes("-h")) {
        return undefined;
    }
    let url = DEFAULT_URL;
    let yes = false;
    const tickers: string[] = [];
    for (let index = 0; index < argv.length; index++) {
        const word = argv[index] ?? "";
        if (word === "--url") {
            url = argv[++index] ?? "";
        } else if (word === "--yes") {
            yes = true;
        } else if (/^[A-Za-z][A-Za-z0-9.]*$/.test(word)) {
            tickers.push(word.toUpperCase());
        } else {
            throw new Mistake(`"${word}" is neither a ticker nor --url, --yes or --help: just quality-researcher --help`);
        }
    }
    if (!url.startsWith("http")) {
        throw new Mistake("--url takes the server's address, such as --url http://127.0.0.1:6370");
    }
    return { url, yes, tickers: tickers.length > 0 ? tickers : DEFAULT_TICKERS };
}

async function call<T>(options: Options, route: string, body?: unknown, actor?: string): Promise<T> {
    const headers: Record<string, string> = { "Content-Type": "application/json", ...(actor === undefined ? {} : { Actor: actor }) };
    const response = await fetch(
        `${options.url}${route}`,
        body === undefined ? {} : { method: "POST", headers, body: JSON.stringify(body) },
    );
    if (!response.ok) {
        throw new Mistake(`${route} answered ${response.status}: ${await response.text()}`);
    }
    return (await response.json()) as T;
}

async function followed(options: Options, ticker: string): Promise<boolean> {
    const response = await fetch(`${options.url}/api/companies/${ticker}`);
    if (response.status === 404) {
        return false;
    }
    const company = (await response.json()) as { followed?: boolean };
    return company.followed === true;
}

async function research(options: Options, ticker: string, reason: string): Promise<Run> {
    const since = new Date(Date.now() - 1000).toISOString();
    if (await followed(options, ticker)) {
        await call(options, "/api/actions/research-company", { ticker, reason }, "owner-in-debug");
    } else {
        await call(options, "/api/actions/add-company", { ticker, reason });
    }
    const deadline = Date.now() + LONGEST_RUN_MS;
    while (Date.now() < deadline) {
        const runs = await call<Run[]>(options, "/api/research/");
        const run = runs.find((candidate) => candidate.ticker === ticker && candidate.startedAt >= since);
        if (run !== undefined && run.state.kind !== "running") {
            return run;
        }
        await new Promise((resolve) => setTimeout(resolve, POLL_MS));
    }
    throw new Mistake(`The research of ${ticker} did not end within ${LONGEST_RUN_MS / 60_000} minutes.`);
}

async function main(): Promise<void> {
    const options = parse(process.argv.slice(2));
    if (options === undefined) {
        console.log(HELP);
        return;
    }
    const budgets = await call<Budget[]>(options, "/api/research/budgets");
    const most = Math.max(...budgets.map((budget) => Math.max(budget.first, budget.daily)));
    console.log(
        `${options.tickers.join(", ")} on ${options.url}: budgets of up to $${(most * options.tickers.length).toFixed(2)} in all; each run may go over its budget by its last two replies.`,
    );
    if (!options.yes) {
        console.log("Nothing started: add --yes to run them.");
        return;
    }
    const commit = execFileSync("git", ["rev-parse", "--short", "HEAD"], { cwd: ROOT, encoding: "utf8" }).trim();
    const reason = `Pomiar jakości badacza na wersji ${commit}`;
    for (const ticker of options.tickers) {
        const run = await research(options, ticker, reason);
        console.log(
            `${ticker}: research ${run.id} ${run.state.kind === "failed" ? `failed (${run.state.failure ?? "?"})` : run.state.kind}`,
        );
    }
}

main().catch((error: unknown) => {
    console.error(error instanceof Mistake ? error.message : error);
    process.exitCode = 1;
});
