set shell := ["bash", "-euo", "pipefail", "-c"]

suwgate := "Suwstocks.Web/node_modules/.bin/suwgate"

# The local stack in one tmux session, the one way to run it — `just tmux-dev start [--restart]|stop` (tmux-dev.just)
mod tmux-dev

[private]
default:
    @just --list --unsorted

# The Slack twin on its own, seeded with one channel and token (the address and the seed are in Suwstocks.Twins/appsettings.json); Ctrl+C stops it
[group('run')]
twin:
    dotnet run --project Suwstocks.Twins

# Why did it fail? The last warnings and errors of the newest server log, one line each (--all, --trace <id>, --compose, -n N)
[group('run')]
[positional-arguments]
logs *args:
    @{{ suwgate }} dev logs "$@"

# The local PostgreSQL of compose.yaml: up, down, reset, psql, logs, status
[group('run')]
db *args:
    @{{ suwgate }} dev db {{ args }}

# Smoke test of the running container stack (just smoke, or just smoke <base-url>)
[group('run')]
smoke *args:
    @{{ suwgate }} dev smoke {{ args }}

# A video of an interaction with the app running locally, built from blocks, one action on the page each; for a PR proof or a recap, never a test (just record --help explains the blocks and lists them)
[group('run')]
[positional-arguments]
record *args:
    @cd Suwstocks.Web && pnpm --silent record "$@"

# A picture of a state of the app running locally, reached with the blocks of just record; for a PR proof or a recap, never a test (just screenshot --help)
[group('run')]
[positional-arguments]
screenshot *args:
    @cd Suwstocks.Web && pnpm --silent screenshot "$@"

# Regenerate the API contract (contract/openapi.json) and the web app's types from it, after changing a record the API sends or receives; then raise the contract's version in contract/package.json
[group('dev')]
api-types:
    @{{ suwgate }} dev api-types

# The whole gate: build with analyzers, csharpier, every test, the browser tests against an empty database, the web checks, the API contract and its version, acceptance criteria, shellcheck, gitleaks (the same CI runs)
[group('maintenance')]
check:
    @{{ suwgate }} check

# The quick gate: the repository guards, and build, csharpier, the .NET guards, eslint, tsc, shellcheck for what changed (what the Claude Code Stop hook runs)
[group('maintenance')]
check-quick:
    @{{ suwgate }} check --quick

# The browser tests alone, against their own server and empty database, after changing anything a user clicks (just e2e --headed, just e2e -g notes)
[group('maintenance')]
[positional-arguments]
e2e *args:
    @{{ suwgate }} step e2e -- "$@"

# Which acceptance criterion is guarded by which test: every criterion of the specs with its kind of test and file:line
[group('maintenance')]
criteria:
    @{{ suwgate }} step criteria --verbose

# Which tests take the longest, per category (dotnet, e2e, unit): runs them once and lists the slowest (just slow-tests e2e, -n 25 for more); a report, never a check
[group('maintenance')]
[positional-arguments]
slow-tests *args:
    @{{ suwgate }} dev slow-tests "$@"

# Format the code: CSharpier for C#, Prettier for the web app
[group('maintenance')]
fmt:
    dotnet tool restore >/dev/null && dotnet csharpier format .
    cd Suwstocks.Web && pnpm exec prettier --write --log-level warn .

# Mutation testing of the server code changed since master (Stryker.NET): a surviving mutant is a test that is too weak
[group('maintenance')]
mutate:
    @{{ suwgate }} dev db up >/dev/null
    dotnet tool restore >/dev/null
    cd Suwstocks.Server.Tests && dotnet tool run dotnet-stryker

# Install tools and packages from the lockfiles, and enable the git hooks
[group('maintenance')]
sync:
    git config core.hooksPath .githooks
    dotnet tool restore
    dotnet restore Suwstocks.slnx
    cd Suwstocks.Web && pnpm install --frozen-lockfile
