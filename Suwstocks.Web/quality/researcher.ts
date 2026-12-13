import { execFileSync } from "node:child_process";
import { mkdir, writeFile } from "node:fs/promises";
import path from "node:path";

const DEFAULT_URL = "http://127.0.0.1:6370";
const DEFAULT_TICKERS = ["IOT", "ARM", "AXON"];
const POLL_MS = 10_000;
const LONGEST_RUN_MS = 45 * 60_000;
const ROOT = path.resolve(import.meta.dirname, "../..");
const FOLDER = ".artifacts/quality";

const HELP = `Usage: just quality-researcher [--url <server>] [--yes] [<ticker> ...]

Measures the product's researcher on real companies, for a person comparing two versions of the prompt, the loop or the model:
it researches each company in the server running locally (just tmux-dev start, with the model to measure) one after another,
waits for each run to end and reads from the work log what it cost and how it ended. It is not a test: the gate and CI never
run it, it spends real money on a real model, and only a person asks for it.

  <ticker> ...   the companies, ${DEFAULT_TICKERS.join(" ")} when none is given; a company not followed yet is added, one already
                 followed is researched again (a first research while it has no accepted thesis, a daily one after)
  --url          the server, ${DEFAULT_URL} when left out
  --yes          start the runs; without it the command only says what their budgets add up to and starts nothing

For each company it prints and saves: how the run ended, dollars spent, turns (requests to the model), minutes, facts and
documents recorded, the facts named not found, and the tool calls refused. The numbers of a run go to
${FOLDER}/<time>.json with the commit they ran on, so two versions are compared side by side.`;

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
    facts: number;
    documents: number;
}

interface Budget {
    first: number;
    daily: number;
}

interface Measured {
    ticker: string;
    run: number;
    outcome: string;
    dollars: number;
    turns: number | string;
    minutes: number;
    facts: number;
    documents: number;
    notFound: readonly string[];
    refused: number | string;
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

async function call<T>(options: Options, route: string, body?: unknown): Promise<T> {
    const response = await fetch(
        `${options.url}${route}`,
        body === undefined ? {} : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) },
    );
    if (!response.ok) {
        throw new Mistake(`${route} answered ${response.status}: ${await response.text()}`);
    }
    return (await response.json()) as T;
}

interface Totals {
    dollars: number | string;
    turns: number | string;
    minutes: number | string | null;
    refused: number | string;
}

interface Finish {
    not_found: unknown;
}

async function rows<T>(options: Options, sql: string): Promise<T[]> {
    return call(options, `/api/work-log?sql=${encodeURIComponent(sql)}`);
}

async function followed(options: Options, ticker: string): Promise<boolean> {
    const response = await fetch(`${options.url}/api/companies/${ticker}`);
    if (response.status === 404) {
        return false;
    }
    const company = (await response.json()) as { followed?: boolean };
    return company.followed === true;
}

async function latest(options: Options, ticker: string, since: string): Promise<Run | undefined> {
    const runs = await call<Run[]>(options, "/api/research/");
    return runs.find((run) => run.ticker === ticker && run.startedAt >= since);
}

async function research(options: Options, ticker: string): Promise<Run> {
    const since = new Date(Date.now() - 1000).toISOString();
    const action = (await followed(options, ticker)) ? "research-company" : "add-company";
    await call(options, `/api/actions/${action}`, { ticker });
    const deadline = Date.now() + LONGEST_RUN_MS;
    while (Date.now() < deadline) {
        const run = await latest(options, ticker, since);
        if (run !== undefined && run.state.kind !== "running") {
            return run;
        }
        await new Promise((resolve) => setTimeout(resolve, POLL_MS));
    }
    throw new Mistake(`The research of ${ticker} did not end within ${LONGEST_RUN_MS / 60_000} minutes.`);
}

async function measured(options: Options, run: Run): Promise<Measured> {
    const [totals] = await rows<Totals>(
        options,
        `select coalesce(sum(cost_usd), 0) as dollars, count(*) filter (where step = 'model-call') as turns, ` +
            `extract(epoch from max(at) - min(at)) / 60 as minutes, count(*) filter (where refusal is not null) as refused ` +
            `from work_log where run = ${run.id}`,
    );
    const [finish] = await rows<Finish>(
        options,
        `select input -> 'notFound' as not_found from work_log where run = ${run.id} and tool = 'finish' and refusal is null order by at desc limit 1`,
    );
    const notFound = finish?.not_found;
    return {
        ticker: run.ticker,
        run: run.id,
        outcome: run.state.kind === "failed" ? `failed: ${run.state.failure ?? "?"}` : run.state.kind,
        dollars: Number(totals?.dollars ?? 0),
        turns: Number(totals?.turns ?? 0),
        minutes: Number(totals?.minutes ?? 0),
        facts: run.facts,
        documents: run.documents,
        notFound: Array.isArray(notFound) ? notFound.map(String) : [],
        refused: Number(totals?.refused ?? 0),
    };
}

function table(results: readonly Measured[]): string {
    const header = ["company", "outcome", "$", "turns", "min", "facts", "documents", "not found", "refused"];
    const lines = results.map((result) => [
        result.ticker,
        result.outcome,
        result.dollars.toFixed(4),
        String(result.turns),
        result.minutes.toFixed(1),
        String(result.facts),
        String(result.documents),
        String(result.notFound.length),
        String(result.refused),
    ]);
    const widths = header.map((title, column) => Math.max(title.length, ...lines.map((line) => (line[column] ?? "").length)));
    return [header, ...lines].map((line) => line.map((cell, column) => cell.padEnd(widths[column] ?? 0)).join("  ")).join("\n");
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
    const results: Measured[] = [];
    for (const ticker of options.tickers) {
        console.log(`Researching ${ticker}...`);
        results.push(await measured(options, await research(options, ticker)));
    }
    console.log(table(results));
    const commit = execFileSync("git", ["rev-parse", "--short", "HEAD"], { cwd: ROOT, encoding: "utf8" }).trim();
    const file = path.join(ROOT, FOLDER, `${new Date().toISOString().replaceAll(":", "-")}.json`);
    await mkdir(path.dirname(file), { recursive: true });
    await writeFile(file, JSON.stringify({ commit, url: options.url, results }, null, 4));
    console.log(`Saved ${path.relative(ROOT, file)}`);
}

main().catch((error: unknown) => {
    console.error(error instanceof Mistake ? error.message : error);
    process.exitCode = 1;
});
