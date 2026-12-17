set shell := ["bash", "-euo", "pipefail", "-c"]

# Start and stop Suwstocks on this machine: just tmux-dev start, just tmux-dev stop (tmux-dev/mod.just)
mod tmux-dev

[private]
default:
    @just --list --unsorted

# The twins of the external services on their own (http://127.0.0.1:6770): a scripted model, sample filings and the rest, so the local app spends no tokens; the address and the key are in Suwstocks.Twins/appsettings.json; Ctrl+C stops it
twin:
    dotnet run --project Suwstocks.Twins

# A video of an interaction with the app running locally, built from blocks, one action on the page each; for a PR proof or a recap, never a test (just record --help explains the blocks and lists them)
[positional-arguments]
record *args:
    @cd Suwstocks.Web && pnpm --silent record "$@"

# A picture of a state of the app running locally, reached with the blocks of just record; for a PR proof or a recap, never a test (just screenshot --help)
[positional-arguments]
screenshot *args:
    @cd Suwstocks.Web && pnpm --silent screenshot "$@"

# Regenerate the API contract (contract/openapi.json) and the web app's types from it, after changing a record the API sends or receives; then raise the contract's version in contract/package.json
api-types:
    @Suwstocks.Web/node_modules/.bin/suwgate dev api-types

# Run the measurement of the product's researcher (the same companies, marked as a measurement) in the app running locally, for comparing two versions; spends real money, never a test (just quality-researcher --help)
[positional-arguments]
quality-researcher *args:
    @cd Suwstocks.Web && pnpm --silent quality-researcher "$@"
