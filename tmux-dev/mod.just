set shell := ["bash", "-euo", "pipefail", "-c"]

[private]
default:
    @just --list tmux-dev --unsorted

# Start Suwstocks on this machine (database, server, web app) in one tmux session, and print the address to open
start:
    @"{{ source_directory() }}/stack.sh" start

# Stop the server, the web app and the database; the data stays
stop:
    @"{{ source_directory() }}/stack.sh" stop
