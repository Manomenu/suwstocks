#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
suwgate="$root/Suwstocks.Web/node_modules/.bin/suwgate"
session="suwstocks-dev"
env_file="$root/.env"
real_services=(
    "OpenRouter__BaseUrl=https://openrouter.ai/api/v1/"
    "Sec__BaseUrl=https://www.sec.gov/"
    "Sec__DataUrl=https://data.sec.gov/"
    "Tiingo__BaseUrl=https://api.tiingo.com/"
    "Finnhub__BaseUrl=https://finnhub.io/api/v1/"
    "Logos__BaseUrl=https://logoapi.sh/"
)

usage() {
    cat <<'TEXT'
usage: just tmux-dev start | just tmux-dev stop

start  Starts Suwstocks on this machine, in one tmux session named suwstocks-dev:
         the database (PostgreSQL in a container; its data stays between runs),
         the server (top right; it restarts when the code changes),
         the web app (bottom right),
         the twins of OpenRouter, the SEC, Tiingo and Finnhub (bottom left), unless you choose the real services;
         they read .env as the server does, so they accept the OpenRouter key the server sends.
       First it asks whether the researcher uses the twins (free, the default) or the real
       model through OpenRouter, the real SEC filings, Tiingo's prices and Finnhub's news, which needs
       OpenRouter__ApiKey, Sec__UserAgent, Tiingo__ApiKey and Finnhub__ApiKey in .env; it writes the addresses of the real services into .env or
       removes them. Without a terminal it takes the twins.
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

has_value() {
    grep -Eq "^$1=[\"']?[^\"' ]" "$env_file" 2>/dev/null
}

forget_real_services() {
    if [ -f "$env_file" ]; then
        cp -p "$env_file" "$env_file.tmp"
        grep -Ev '^(OpenRouter__BaseUrl|Sec__BaseUrl|Sec__DataUrl|Tiingo__BaseUrl|Finnhub__BaseUrl|Logos__BaseUrl)=' "$env_file" >"$env_file.tmp" || true
        mv "$env_file.tmp" "$env_file"
    fi
}

use_real_services() {
    forget_real_services
    if [ -s "$env_file" ] && [ -n "$(tail -c 1 "$env_file")" ]; then
        echo >>"$env_file"
    fi
    printf '%s\n' "${real_services[@]}" >>"$env_file"
}

choose_researcher() {
    local answer=1 missing=()
    if [ -t 0 ]; then
        echo
        echo "Skąd badacz ma brać model i dokumenty spółek?"
        echo "  1) z bliźniaka: udawany model i przykładowe spółki, nic nie kosztuje (domyślnie)"
        echo "  2) z prawdziwego modelu przez OpenRouter, prawdziwych dokumentów z SEC, kursów z Tiingo i newsów z Finnhub: każde badanie kosztuje tokeny"
        read -r -p "Wpisz 1 albo 2 i naciśnij Enter [1]: " answer || answer=1
    fi
    if [ "${answer:-1}" = 2 ]; then
        has_value OpenRouter__ApiKey || missing+=("OpenRouter__ApiKey=<twój klucz z https://openrouter.ai/keys>")
        has_value Sec__UserAgent || missing+=("Sec__UserAgent=\"<nazwa i e-mail kontaktowy, np. Jan Kowalski jan@example.com>\"")
        has_value Tiingo__ApiKey || missing+=("Tiingo__ApiKey=<twój klucz z https://www.tiingo.com/account/api/token, darmowe konto>")
        has_value Finnhub__ApiKey || missing+=("Finnhub__ApiKey=<twój klucz z https://finnhub.io/dashboard, darmowe konto>")
        if [ ${#missing[@]} -eq 0 ]; then
            use_real_services
            echo "Badacz użyje prawdziwego modelu przez OpenRouter, dokumentów z SEC, kursów z Tiingo i newsów z Finnhub."
            twins=0
            return
        fi
        echo "Do prawdziwego modelu brakuje w pliku $env_file tych linii:"
        printf '  %s\n' "${missing[@]}"
        echo "Dopisz je i uruchom ponownie. Tym razem badacz użyje bliźniaka."
    else
        echo "Badacz użyje bliźniaka: nic nie kosztuje."
    fi
    forget_real_services
    twins=1
}

start_twins() {
    local pane
    pane="$(tmux split-window -v -d -t "$session:" -c "$root" -P -F '#{pane_id}')"
    tmux select-pane -t "$pane" -T "twins: (6770)"
    tmux send-keys -t "$pane" "bash -c 'set -a; if [ -f .env ]; then source .env; fi; set +a; exec just twin'" Enter
}

start() {
    require tmux "tmux (on Fedora: sudo dnf install tmux)"
    require docker "Docker, or Podman with its docker command (on Fedora: sudo dnf install podman-docker)"
    require dotnet "the .NET 10 SDK (on Fedora: sudo dnf install dotnet-sdk-10.0)"
    require pnpm "Node 24, then pnpm with: corepack enable"
    if tmux has-session -t "=$session" 2>/dev/null; then
        echo "Suwstocks is already running: opening its session. The address: http://localhost:$(port web)"
    else
        choose_researcher
        echo "Starting Suwstocks: the database, the server and the web app, each in a pane of the tmux session $session."
        if [ ! -x "$suwgate" ]; then
            echo "First run: installing the web app's packages."
            (cd "$root/Suwstocks.Web" && pnpm install --frozen-lockfile)
        fi
        TMUX_DEV_NO_ATTACH=1 "$suwgate" dev tmux start
        if [ "$twins" = 1 ]; then
            start_twins
        fi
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
