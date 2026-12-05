# Development

## Requirements

- .NET SDK 10 (`global.json` pins the band), `just`, Docker (it runs the local PostgreSQL).
- A POSIX shell: on Windows use **Git Bash** (the gate's steps are bash).
  Agents call `Suwstocks.Web/node_modules/.bin/suwgate` and the scripts directly, humans use `just`.
- Node 24 and pnpm 11 (`corepack enable`), for `Suwstocks.Web`, whose packages include the gate (`@maniumek/suwgate`); once per machine
  `pnpm exec playwright install chromium` in `Suwstocks.Web/` for the browser tests.
- For the full gate: `shellcheck`, `gitleaks`, `oasdiff`, `python3` and `curl` (the `criteria` step downloads its pinned `vdoc.py`).
  A missing tool is reported as SKIP (a failure in CI), and the report ends with `NOT VERIFIED: <steps>`.

## Everyday commands

```sh
just                      # every recipe, grouped
just tmux-dev start       # the one way to run the stack: PostgreSQL (compose.yaml, localhost:5603), the API on
                          # http://127.0.0.1:6370 (dotnet watch, .env loaded) and the web app on http://localhost:3370 (pnpm dev)
just twin                 # the Slack twin on its own: http://127.0.0.1:6770/api/, seeded with channel C0TEAM and token twin-token
                          # (Suwstocks.Twins/appsettings.json); appsettings.Development.json points the server at it
just logs                 # why did it fail? last warnings/errors of the newest server log (see below)
just db up                # the local PostgreSQL alone (also down, reset, psql, logs, status)
just api-types            # regenerate contract/openapi.json and Suwstocks.Web/src/api/openapi.d.ts after changing a record the API
                          # exposes; then raise the contract's version in contract/package.json
just slow-tests           # the 10 slowest tests of each category, dotnet, e2e, unit (just slow-tests e2e for one, -n 25 for
                          # more): a report, the gate never measures time
just criteria             # every acceptance criterion of the specs with the test that guards it (kind and file:line)
just mutate               # Stryker.NET (MTP runner, preview) on the server code changed since master; needs a master with commits
just check-quick          # suwgate check --quick: the repository guards, and for what changed only build, csharpier, the .NET guards
                          # (Suwstocks.Gate), eslint, tsc, shellcheck
just check                # suwgate check: the whole gate, every test (the browser tests with their own server, database
                          # and ports among them), the whole repository (the same CI runs)
just e2e                  # suwgate step e2e: the browser tests alone, with their own server, database and ports, after changing
                          # anything a user clicks; arguments go to Playwright (just e2e --headed, just e2e -g notes)
just record               # a video of an interaction with the app running locally, built from blocks, one action on the page each,
                          # for a PR proof or a recap, never a test (just record --help explains and lists the blocks)
just screenshot           # a picture of a state of the app, reached with the same blocks (just screenshot --help)
just fmt                  # csharpier and prettier
```

The same without `just`: `Suwstocks.Web/node_modules/.bin/suwgate check --quick`, `… check`, `… step e2e -- --headed`, `… dev db up`; `… step` lists the steps. What the gate runs and why
is in `suwgate.yml` and in suwgate's README; `suwgate check --verbose` lists every step with its time.

## Settings

Defaults live in `appsettings.json`, laptop values in `appsettings.Development.json`, the rest
come from the environment (`Section:Key` is `Section__Key`: `ConnectionStrings__Default`). A
setting is an options class of the feature that reads it, validated with `ValidateOnStart()`.

## The Slack twin and the conformance run

`just twin` starts the twin of Slack (`dotnet run --project Suwstocks.Twins`) on the address of `Twin:Url`, with the channel and token of its `Slack` section; Ctrl+C stops it.
Start it beside `just tmux-dev start` and share a note: `curl -X POST http://127.0.0.1:6370/api/notes/<id>/share -H 'content-type: application/json' -d '{"channelId":"C0TEAM"}'`,
then read the channel back from the twin: `GET http://127.0.0.1:6770/api/conversations.history?channel=C0TEAM` with the bearer token of `Slack:Token` in `Suwstocks.Server/appsettings.Development.json`.
The tests start their own twin on a free loopback port; no test reaches the network.

The conformance suite (`Suwstocks.Twins.Tests/Slack/`) runs on the twin in every gate. To run it against the real Slack, in a test workspace, with a bot token that has
`chat:write` and `channels:history`, on a channel the bot is in (the run posts messages there):

```sh
SLACK_CONFORMANCE_TOKEN=xoxb-... SLACK_CONFORMANCE_CHANNEL=C0123456789 dotnet test --project Suwstocks.Twins.Tests --filter-class '*RealSlackConformanceTests'
```

Without the two variables that run is skipped with the reason. Run it on every change of the twin and now and then; a red test is a difference between the twin and Slack, fixed in the twin.

## Worktrees

A linked git worktree gets its own test and e2e databases (`suwstocks_test_<suffix>`, `suwstocks_e2e_<suffix>`) and its own e2e
port pair (20000-29999), so checkouts that run the browser tests at the same time do not collide. `suwgate dev checkout-env`
(the gate's `dotnet-test` and `e2e` steps and `suwgate dev slow-tests` apply it) derives the suffix from the directory name (lower-case, at most 30 characters, plus a hash of
the repository and the whole name, because worktrees of one repository share a long prefix and worktrees of two repositories
can share a name). The main checkout and CI keep the plain names and ports
(`suwstocks_test`, `suwstocks_e2e`, 6371/3371); a value already in the environment wins. A worktree's databases are left behind, not dropped.
The .NET tests run by hand in a worktree refuse to start without `TEST_CONNECTION_STRING`, so they never recreate the main
checkout's test database: run them after `eval "$(Suwstocks.Web/node_modules/.bin/suwgate dev checkout-env)"`.

## Claude Code hooks

`.claude/settings.json` runs `suwgate hook stop` when Claude stops: the quick gate, which blocks the stop while it fails (the loop is
cut after one retry), skipped when nothing changed since it last passed. The quick gate has a budget of 20 seconds and fails above it;
`SUWGATE_QUICK_LIMIT=<seconds>` raises it on a machine that is slow across the board. It costs what the change costs: the repository
guards, plus build, csharpier, the .NET guards of `Suwstocks.Gate`, eslint, tsc and shellcheck only for what differs from where the branch
left `master` (committed or not, and new files). No database and no other tests; they and the acceptance criteria run in the full gate.

`suwgate hook guard-edit` refuses an agent's edit of the gate and of generated files with a message saying what to run, and of a
migration that already exists. A characterization recording is the agent's to write the first time, fixes included; one git already
tracks is the owner's. `settings.hooks` in `suwgate.yml` adds this repository's own files to its lists.

`.githooks/pre-commit` runs `suwgate hook pre-commit`: gitleaks on what is being committed, then the quick gate. The full gate and CI
run gitleaks too, but a secret found after the push is already on GitHub and in every clone.

## Personal agent rules

Rules that are yours alone (how you commit, which tools you use) go in `CLAUDE.local.md`:
Claude Code loads it, and git ignores it.

## The container stack

`docker compose --profile db up -d --build --wait` builds both images and starts db, server and web on
http://127.0.0.1:8260, and `just smoke` checks it, as CI does. Settings come from `.env` (copy `.env.example`); every value
has a default. With an external PostgreSQL, set `ConnectionStrings__Default` in `.env` and run
`docker compose up -d --build --wait` (no `db` profile). Use `127.0.0.1`, not `localhost`, in connection strings:
on Windows `localhost` tries IPv6 first and every new connection waits seconds.

## Logs

The server writes JSON log lines (the console JSON formatter `Suwbackkit.Server` sets up; `Logging` in `appsettings.json` or the
environment overrides it, such as `Logging__Console__FormatterName=simple`).
The server of `just tmux-dev start` (`suwgate dev server`) also writes them to .artifacts/logs/server.jsonl, the browser tests' server to .artifacts/logs/e2e-server.jsonl;
the container stack is read with `--compose`. `just logs` prints the last warnings and errors of the newest log, one
line each; `just logs --trace <traceId>` shows every line of one request, with the `traceId` any error response
carries. `--all` shows every level, `-n N` the last N lines.

## Editors

VS Code: accept the recommended extensions (`.vscode/extensions.json`); formatting, tasks and debug launch are set up.
Rider: install the CSharpier plugin; everything else comes from `.editorconfig` and the repo's configs.
Personal files (.idea/, `*.DotSettings.user`) are ignored.
