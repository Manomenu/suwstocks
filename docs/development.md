# Development

How an agent builds, checks and runs this repository. The owner only starts the app (README, "Starting the app"); every
other command here is an agent's. suwgate requires this file.

## Tools

.NET SDK 10 (`global.json`), Node 24 and pnpm 12 (`corepack enable`), `just`, Docker or Podman (the local PostgreSQL), bash.
Once per clone: `pnpm install --frozen-lockfile` in `Suwstocks.Web/` (it holds the gate, `@maniumek/suwgate`),
`pnpm exec playwright install chromium` there for the browser tests, and `git config core.hooksPath .githooks` for the git hooks.
The full gate also needs `shellcheck`, `gitleaks`, `oasdiff`, `python3` and `curl`; a missing one is a SKIP locally (a failure in
CI) and the report ends with `NOT VERIFIED: <steps>`.

## Commands

`suwgate` below is `Suwstocks.Web/node_modules/.bin/suwgate`; each command takes `--help`.

- `suwgate check --quick`: the repository guards, and build, csharpier, the .NET guards, eslint, tsc and shellcheck for what differs
  from `master`. The Stop hook runs it after a turn that left uncommitted changes, within 20 seconds (`SUWGATE_QUICK_LIMIT=<seconds>` on a slow machine).
- `suwgate step <step> [-- <tool args>]`: one step of the gate; `suwgate step` lists them. `suwgate step e2e -- --headed` after
  changing anything a user clicks: the browser tests with their own server, ports and empty database. `suwgate step criteria --verbose`
  lists every acceptance criterion with the test that guards it.
- The browser tests run two at a time, here and in CI alike, so a race shows on the laptop too. Each test makes its own
  companies; a test that needs the whole app (an empty reading list, a count in the bar) takes `SOLO` and runs alone, and the
  tests that start a research take `RESEARCH`, because the twins and the bar hold one research script at a time. A wait for
  the page's live refresh is skipped with the page clock (`nextRefresh`), never with a longer timeout.
- `just api-types` (`suwgate dev api-types`) after changing a record the API sends or receives: it regenerates `contract/openapi.json`
  and `Suwstocks.Web/src/api/openapi.d.ts`. Then raise the version in `contract/package.json`: the gate compares the contract with
  `master` (oasdiff), a change needs a higher version, a breaking change a higher major.
- `suwgate dev db up|down|reset|psql|status`: the local PostgreSQL of `compose.yaml` (port 5603). `suwgate dev server`: the server
  under `dotnet watch` on port 6370. The owner's `just tmux-dev start` runs both and the web app (port 3370) in tmux.
- `just twin`: the twins of OpenRouter, the Claude API, the SEC, Tiingo, Finnhub, Alpha Vantage, Parallel, Perplexity and the logos on http://127.0.0.1:6770, which `appsettings.Development.json` points the
  server at; `just tmux-dev start` runs them in their own pane unless the owner chooses the real services. Script the model
  twin there with `POST /openrouter/twin/script` (a JSON array of turns: `{"kind": "Says", "text": "..."}`,
  `{"kind": "CallsTools", "calls": [{"name": "...", "arguments": "{...}"}]}`, `Refuses`, `Fails` with `status`,
  `FailsDuringGeneration`; any turn takes `"delayMs"`) and read what it received with `GET /openrouter/twin/requests`.
  Unscripted, it researches Halvard (`HLVD`) by itself when the researcher asks, so adding a company shows something; when
  HLVD has a thesis, it also judges the buy-back as supporting the first assumption and opens the thread "Skup akcji".
- `suwgate dev logs [--trace <traceId>] [--all] [-n N] [--compose]`: the last warnings and errors of the newest server log
  (the local server's or the browser tests'); every error response carries its `traceId`.
- `suwgate dev slow-tests [dotnet|e2e|unit] [-n N]`: the slowest tests, a report, never a check.
- Formatting: `dotnet csharpier format .` and `pnpm exec prettier --write .` in `Suwstocks.Web/`.
- `just record` and `just screenshot`: see AGENTS.md.
- `just quality-researcher`: runs the measurement of the researcher (the same companies, their research marked as a measurement in the journal) on a real model against the app started with `just tmux-dev start`, to compare two versions; besides the numbers it prints each thesis and the signals found beyond the reports, judged by reading against two questions (does the thesis name what decides the company two years out, was a signal beyond the numbers found); the app shows the results; it spends money and never runs in the gate (`--help`).

## Settings

Defaults live in `appsettings.json`, the laptop's values in `appsettings.Development.json`, the rest come from the environment
(`Section:Key` is `Section__Key`, such as `ConnectionStrings__Default`). A setting is an options class of the feature that reads
it, validated with `ValidateOnStart()`. Connection strings name `127.0.0.1`, never `localhost`.

## The real outside services

The gate never calls a model or the SEC: the tests talk to the twins in-process, and a test that reaches another host fails.
The conformance suites of `Suwstocks.Twins.Tests` also run against the real services, on request, after every change of a
twin and now and then, so a twin that drifts from its service shows as a red test; fix the twin, not the suite:

- OpenRouter: `OPENROUTER_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (a few tokens;
  `OPENROUTER_CONFORMANCE_MODEL` tests another model than the default). The same run checks OpenRouter's model list, where
  the price of Opus comes from.
- The Claude API: `ANTHROPIC_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (a few tokens of the owner's
  credits, so only with his consent).
- Tiingo: `TIINGO_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (free; it reads Apple's October 2025 prices).
- Finnhub: `FINNHUB_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (free; it reads Apple's news of the last week).
- Parallel: `PARALLEL_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (three requests; the search costs $0.001).
- Perplexity: `PERPLEXITY_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (three requests; the search costs $0.001, and none uses the Time Machine, whose 50 requests are kept for the replay).
- Alpha Vantage: `ALPHAVANTAGE_CONFORMANCE_KEY=<key> dotnet test --project Suwstocks.Twins.Tests` (free, one of the 25 requests of the day; it reads IBM's call of 2024Q1).
- Logos: `LOGOS_CONFORMANCE_URL=https://logoapi.sh/ dotnet test --project Suwstocks.Twins.Tests` (free; it reads Apple's logo).
- The SEC: `SEC_CONFORMANCE_USER_AGENT="<name> <contact e-mail>" dotnet test --project Suwstocks.Twins.Tests` (free; it
  reads Apple's filings, and one request goes without a `User-Agent` on purpose).

Without the variables those tests are skipped with the reason. The owner's own `.env` holds `OpenRouter__ApiKey`,
`Anthropic__ApiKey`, `Sec__UserAgent`, `Tiingo__ApiKey`, `Finnhub__ApiKey`, `AlphaVantage__ApiKey`, `Parallel__ApiKey` and `Perplexity__ApiKey` for the app; the quality of what a model writes is checked by quality tests outside the gate.

## Worktrees

A linked worktree gets its own test and e2e databases (`suwstocks_test_<suffix>`, `suwstocks_e2e_<suffix>`) and its own e2e ports,
so checkouts that test at the same time do not collide; the main checkout and CI keep `suwstocks_test`, `suwstocks_e2e` and
6371/3371. `suwgate dev checkout-env` prints the variables (the gate's `dotnet-test` and `e2e` steps apply them), and the .NET
tests run by hand in a worktree refuse to start without them: `eval "$(Suwstocks.Web/node_modules/.bin/suwgate dev checkout-env)"`
first. A worktree's databases are left behind: drop them when the worktree goes.

## Hooks

- `.claude/settings.json`: `suwgate hook stop` runs the quick gate when an agent stops and blocks the stop while it fails;
  `suwgate hook guard-edit` refuses an edit of generated files (with the command that regenerates them), of an
  existing migration and of product code on a branch that changes the gate (the `gate-changes` guard; a gate change is a pull request of its own); `suwgate hook guard-pr` refuses `gh pr create` without a ship record. `settings.hooks` in `suwgate.yml`
  adds this repository's own files.
- `.githooks/pre-commit` runs gitleaks and Prettier on the staged changes, then the quick gate; `.githooks/pre-push` refuses a push whose tree has no ship record
  (`suwgate ship`).

## The container stack

`docker compose --profile db up -d --build --wait` builds both images and starts db, server and web on http://127.0.0.1:8260;
`suwgate dev smoke` checks it, as CI does. Values come from `.env` (`.env.example`), each with a default; without the `db` profile,
point `ConnectionStrings__Default` at an external PostgreSQL. The `twins` profile adds the container of the twins; CI starts it
and passes the server their addresses (the `__BaseUrl` of each service the default modes call: OpenRouter, SEC, Tiingo, Finnhub, Parallel,
AlphaVantage and the logos, and `Sec__DataUrl`). It publishes 6770, the port of
`just twin`, so stop one before starting the other.
