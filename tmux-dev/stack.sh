#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
suwgate="$root/Suwstocks.Web/node_modules/.bin/suwgate"
session="suwstocks-dev"

usage() {
    cat <<'TEXT'
usage: just tmux-dev start | just tmux-dev stop

start  Starts Suwstocks on this machine, in one tmux session named suwstocks-dev:
         the database (PostgreSQL in a container; its data stays between runs),
         the server (top right; it restarts when the code changes),
         the web app (bottom right).
       The first run installs the web app's packages. When the server and the web app
       answer, the shell on the left prints the address to open in the browser.
       Run again while the session is up, it only opens the session.
stop   Stops the server, the web app and the database. The data stays.

Inside the session, Ctrl-b d leaves it running in the background.
TEXT
}

port() {
    sed -n "s/^ *$1: *\([0-9][0-9]*\) *$/\1/p" "$root/suwgate.yml" | head -n 1
}

require() {
    command -v "$1" >/dev/null || {
        echo "Suwstocks needs $1, which is not installed: install $2, then run just tmux-dev start again." >&2
        exit 1
    }
}

start() {
    require tmux "tmux (on Fedora: sudo dnf install tmux)"
    require docker "Docker, or Podman with its docker command (on Fedora: sudo dnf install podman-docker)"
    require dotnet "the .NET 10 SDK (on Fedora: sudo dnf install dotnet-sdk-10.0)"
    require pnpm "Node 24, then pnpm with: corepack enable"
    if tmux has-session -t "=$session" 2>/dev/null; then
        echo "Suwstocks is already running: opening its session. The address: http://localhost:$(port web)"
    else
        echo "Starting Suwstocks: the database, the server and the web app, each in a pane of the tmux session $session."
        if [ ! -x "$suwgate" ]; then
            echo "First run: installing the web app's packages."
            (cd "$root/Suwstocks.Web" && pnpm install --frozen-lockfile)
        fi
        TMUX_DEV_NO_ATTACH=1 "$suwgate" dev tmux start
        tmux send-keys -t "$session:" "tmux-dev/stack.sh ready" Enter
    fi
    "$suwgate" dev tmux start
}

ready() {
    local server web
    server="$(port server)"
    web="$(port web)"
    echo "Waiting for the server (top right) and the web app (bottom right); the first start builds them."
    for _ in $(seq 1 300); do
        if curl -sf -o /dev/null "http://127.0.0.1:$server/api/health" && curl -sf -o /dev/null "http://localhost:$web/"; then
            echo
            echo "Suwstocks is ready: open http://localhost:$web"
            echo "Stop it with: just tmux-dev stop"
            return 0
        fi
        sleep 1
    done
    echo "Suwstocks did not answer within 5 minutes: the panes on the right show what went wrong." >&2
    return 1
}

stop() {
    if [ -x "$suwgate" ]; then
        "$suwgate" dev db down
        "$suwgate" dev tmux stop
    fi
}

case "${1:-}" in
    start) start ;;
    stop) stop ;;
    ready) ready ;;
    -h | --help) usage ;;
    *)
        usage >&2
        exit 2
        ;;
esac
