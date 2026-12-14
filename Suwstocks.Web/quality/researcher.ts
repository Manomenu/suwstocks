import { execFileSync } from "node:child_process";
import path from "node:path";

const DEFAULT_URL = "http://127.0.0.1:6370";
const DEFAULT_TICKERS = ["IOT", "ARM", "AXON"];
const POLL_MS = 10_000;
const LONGEST_RUN_MS = 45 * 60_000;
const ROOT = path.resolve(import.meta.dirname, "../..");

const HELP = `Usage: just quality-researcher [--url <server>] [--yes] [<ticker> ...]

Runs the measurement of the product's researcher: the same companies researched one after another in the server running
locally (just tmux-dev start, with the model to measure), so two versions of the prompt, the loop or the model are compared
on the same set. Each research is an ordinary one, kept in the work log like any other, and its reason in the journal says it
is a measurement and names the commit it ran on. Each finished run prints one row, and the end prints the table of all of
them: the cost in dollars, the model's turns, the minutes, the facts recorded, the questions left without an answer, the
refusals of the app and the web searches, read from the run and the work log. It is not a test: the gate and CI never
run it, it spends real money on a real model, and only a person asks for it.

  <ticker> ...   the companies, ${DEFAULT_TICKERS.join(" ")} when none is given; a company not followed yet is added first, then each
                 is researched (a first research while it has no accepted thesis, a daily one after)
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
    state: { kind: "running" | "finished" | "failed"; failure?: string; endedAt?: string };
    startedAt: string;
    facts: number;
    searches: number;
    questions: readonly { found: boolean }[];
}

interface Logged {
    cost: number | null;
    turns: number;
    refusals: number;
}

const COLUMNS = ["ticker", "run", "end", "cost $", "turns", "minutes", "facts", "gaps", "refusals", "searches"] as const;
const LONGEST_END = "failed: prices-unknown-company".length;
const NARROWEST = COLUMNS.map((name) => (name === "end" ? LONGEST_END : Math.max(name.length, 6)));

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

async function call<T>(options: Options, route: string, body?: unknown): Promise<T> {
    const headers = { "Content-Type": "application/json" };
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
    if (!(await followed(options, ticker))) {
        await call(options, "/api/actions/add-company", { ticker, reason });
    }
    await call(options, "/api/actions/research-company", { ticker, reason });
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

async function logged(options: Options, run: Run): Promise<Logged> {
    const sql = `select sum(cost_usd)::float8 as cost, count(*) filter (where step = 'model-call')::int as turns, count(refusal)::int as refusals from work_log where run = ${run.id}`;
    const [row] = await call<Logged[]>(options, `/api/work-log?sql=${encodeURIComponent(sql)}`);
    return row ?? { cost: null, turns: 0, refusals: 0 };
}

async function row(options: Options, run: Run): Promise<string[]> {
    const log = await logged(options, run);
    const minutes =
        run.state.endedAt === undefined ? "?" : ((Date.parse(run.state.endedAt) - Date.parse(run.startedAt)) / 60_000).toFixed(1);
    return [
        run.ticker,
        String(run.id),
        run.state.kind === "failed" ? `failed: ${run.state.failure ?? "?"}` : run.state.kind,
        log.cost === null ? "?" : log.cost.toFixed(2),
        String(log.turns),
        minutes,
        String(run.facts),
        String(run.questions.filter((question) => !question.found).length),
        String(log.refusals),
        String(run.searches),
    ];
}

function table(rows: readonly (readonly string[])[]): string {
    const all = [COLUMNS, ...rows];
    const widths = NARROWEST.map((narrowest, column) => Math.max(narrowest, ...all.map((cells) => (cells[column] ?? "").length)));
    return all
        .map((cells) =>
            cells
                .map((cell, column) => cell.padEnd(widths[column] ?? 0))
                .join("  ")
                .trimEnd(),
        )
        .join("\n");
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
    const rows: string[][] = [];
    console.log(table([]));
    for (const ticker of options.tickers) {
        const done = await row(options, await research(options, ticker, reason));
        console.log(table([done]).split("\n")[1]);
        rows.push(done);
    }
    console.log(`\n${reason}:\n${table(rows)}`);
}

main().catch((error: unknown) => {
    console.error(error instanceof Mistake ? error.message : error);
    process.exitCode = 1;
});
