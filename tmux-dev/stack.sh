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
    "AlphaVantage__BaseUrl=https://www.alphavantage.co/"
    "Parallel__BaseUrl=https://api.parallel.ai/"
    "Perplexity__BaseUrl=https://api.perplexity.ai/"
    "Logos__BaseUrl=https://logoapi.sh/"
)
claude_api=(
    "Anthropic__BaseUrl=https://api.anthropic.com/"
    "Anthropic__PricesUrl=https://openrouter.ai/api/v1/models"
    "Research__Model=Claude"
)

usage() {
    cat <<'TEXT'
usage: just tmux-dev start | just tmux-dev stop

start  Starts Suwstocks on this machine, in one tmux session named suwstocks-dev:
         the database (PostgreSQL in a container; its data stays between runs),
         the server (top right; it restarts when the code changes),
         the web app (bottom right),
         the twins of OpenRouter, the Claude API, the SEC, Tiingo, Finnhub, Alpha Vantage, Parallel, Perplexity and the logos (bottom left), unless you choose the real services;
         they read .env as the server does, so they accept the OpenRouter, Parallel and Perplexity keys the server sends.
       First it asks whether the researcher uses the twins (free, the default), the real
       model through OpenRouter, or Opus through the Claude API, both with the real SEC filings, Tiingo's prices,
       Finnhub's news and Alpha Vantage's call transcripts. OpenRouter needs OpenRouter__ApiKey and the key of its web
       search: Parallel__ApiKey, or Perplexity__ApiKey when .env says Research__Search=Perplexity, the Claude API Anthropic__ApiKey (Claude searches with its own tool),
       and both Sec__UserAgent, Tiingo__ApiKey, Finnhub__ApiKey and AlphaVantage__ApiKey in .env; it writes the addresses of the real services into .env or
       removes them. Without a terminal it takes the twins.
       Then it asks whether to turn the debug mode on (yes by default; it writes Debug__Enabled into .env
       or removes it); with the debug mode, whether to run the history replay instead (no by default; yes writes
       Replay__Enabled and the replay's own database suwstocks_replay into .env, below your own database line, which stays, and asks whether to start the replay
       over on an empty replay database); without the replay, whether to empty the database (no by default; yes drops
       and recreates only the app's database, so the test databases of other checkouts stay).
       Without a terminal it takes the defaults.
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

forget_line() {
    if [ -f "$env_file" ]; then
        cp -p "$env_file" "$env_file.tmp"
        grep -Ev "$1" "$env_file" >"$env_file.tmp" || true
        mv "$env_file.tmp" "$env_file"
    fi
}

forget_setting() {
    forget_line "^($1)="
}

add_setting() {
    if [ -s "$env_file" ] && [ -n "$(tail -c 1 "$env_file")" ]; then
        echo >>"$env_file"
    fi
    printf '%s\n' "$@" >>"$env_file"
}

forget_real_services() {
    forget_setting 'OpenRouter__BaseUrl|Sec__BaseUrl|Sec__DataUrl|Tiingo__BaseUrl|Finnhub__BaseUrl|AlphaVantage__BaseUrl|Parallel__BaseUrl|Perplexity__BaseUrl|Logos__BaseUrl|Anthropic__BaseUrl|Anthropic__PricesUrl|Research__Model'
}

use_real_services() {
    forget_real_services
    add_setting "${real_services[@]}" "$@"
}

choose_researcher() {
    local answer=1 missing=() search=Parallel
    if [ -t 0 ]; then
        echo
        echo "Skąd badacz ma brać model i dokumenty spółek?"
        echo "  1) z bliźniaka: udawany model i przykładowe spółki, nic nie kosztuje (domyślnie)"
        echo "  2) z prawdziwego modelu przez OpenRouter, prawdziwych dokumentów z SEC, kursów z Tiingo, newsów z Finnhub, transkryptów z Alpha Vantage i wyszukiwania w sieci z Parallel albo Perplexity (Research__Search w .env): każde badanie kosztuje tokeny"
        echo "  3) z Opusa przez Claude API, z tymi samymi prawdziwymi dokumentami, kursami, newsami i transkryptami: każde badanie płacisz kredytami Claude API"
        read -r -p "Wpisz 1, 2 albo 3 i naciśnij Enter [1]: " answer || answer=1
    fi
    if [ "${answer:-1}" = 2 ] || [ "${answer:-1}" = 3 ]; then
        if [ "$answer" = 3 ]; then
            has_value Anthropic__ApiKey || missing+=("Anthropic__ApiKey=<twój klucz z https://platform.claude.com/settings/keys>")
        else
            has_value OpenRouter__ApiKey || missing+=("OpenRouter__ApiKey=<twój klucz z https://openrouter.ai/keys>")
            if grep -Eiq '^Research__Search=["'"'"']?Perplexity' "$env_file" 2>/dev/null; then
                search=Perplexity
                has_value Perplexity__ApiKey || missing+=("Perplexity__ApiKey=<twój klucz z https://console.perplexity.ai>")
            else
                has_value Parallel__ApiKey || missing+=("Parallel__ApiKey=<twój klucz z https://platform.parallel.ai>")
            fi
        fi
        has_value Sec__UserAgent || missing+=("Sec__UserAgent=\"<nazwa i e-mail kontaktowy, np. Jan Kowalski jan@example.com>\"")
        has_value Tiingo__ApiKey || missing+=("Tiingo__ApiKey=<twój klucz z https://www.tiingo.com/account/api/token, darmowe konto>")
        has_value Finnhub__ApiKey || missing+=("Finnhub__ApiKey=<twój klucz z https://finnhub.io/dashboard, darmowe konto>")
        has_value AlphaVantage__ApiKey || missing+=("AlphaVantage__ApiKey=<twój klucz z https://www.alphavantage.co/support/#api-key, darmowy>")
        if [ ${#missing[@]} -eq 0 ] && [ "$answer" = 3 ]; then
            use_real_services "${claude_api[@]}"
            echo "Badacz użyje Opusa przez Claude API, dokumentów z SEC, kursów z Tiingo, newsów z Finnhub i transkryptów z Alpha Vantage."
            twins=0
            return
        fi
        if [ ${#missing[@]} -eq 0 ]; then
            use_real_services
            echo "Badacz użyje prawdziwego modelu przez OpenRouter, dokumentów z SEC, kursów z Tiingo, newsów z Finnhub, transkryptów z Alpha Vantage i wyszukiwania z $search."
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

choose_debug() {
    local answer=t
    if [ -t 0 ]; then
        read -r -p "Włączyć tryb debug (pływająca ikonka z przyciskami, np. ponowne badanie spółki)? [T/n]: " answer || answer=t
    fi
    forget_setting Debug__Enabled
    case "${answer:-t}" in
        n | N) echo "Tryb debug wyłączony." ;;
        *)
            add_setting "Debug__Enabled=true"
            echo "Tryb debug włączony."
            ;;
    esac
}

choose_replay() {
    local answer=n fresh=n
    forget_setting Replay__Enabled
    forget_line '^ConnectionStrings__Default=.*Database=suwstocks_replay;'
    replay=0
    if ! grep -Eq '^Debug__Enabled=true' "$env_file" 2>/dev/null; then
        return
    fi
    if [ -t 0 ]; then
        read -r -p "Uruchomić powtórkę historii (osobna baza, aplikacja żyje w wybranym dniu z przeszłości)? [t/N]: " answer || answer=n
    fi
    case "${answer:-n}" in
        t | T | y | Y)
            add_setting "Replay__Enabled=true" "ConnectionStrings__Default='Host=127.0.0.1;Port=$(port database);Database=suwstocks_replay;Username=suwstocks;Password=suwstocks'"
            replay=1
            if [ -t 0 ]; then
                read -r -p "Zacząć powtórkę od nowa (czysta baza powtórki; twoja zwykła baza zostaje)? [t/N]: " fresh || fresh=n
            fi
            case "${fresh:-n}" in
                t | T | y | Y)
                    "$suwgate" dev db up >/dev/null
                    "$suwgate" dev db psql -d postgres -q -c "drop database if exists suwstocks_replay with (force)" -c "drop database if exists suwstocks_replay_log with (force)" -c "create database suwstocks_replay"
                    echo "Powtórka zacznie się od nowa: wybierz dzień startu w panelu debug."
                    ;;
                *)
                    "$suwgate" dev db up >/dev/null
                    "$suwgate" dev db psql -d postgres -q -tA -c "select 1 from pg_database where datname = 'suwstocks_replay'" | grep -q 1 \
                        || "$suwgate" dev db psql -d postgres -q -c "create database suwstocks_replay"
                    echo "Powtórka toczy się dalej od dnia, w którym stanęła."
                    ;;
            esac
            ;;
        *) echo "Aplikacja działa na dziś, na twojej zwykłej bazie." ;;
    esac
}

choose_clean_database() {
    if [ "$replay" = 1 ]; then
        return
    fi
    local answer=n
    if [ -t 0 ]; then
        read -r -p "Wyczyścić bazę (aplikacja zacznie pusta, bez spółek, tez i faktów)? [t/N]: " answer || answer=n
    fi
    case "${answer:-n}" in
        t | T | y | Y)
            "$suwgate" dev db up >/dev/null
            "$suwgate" dev db psql -d postgres -q -c "drop database if exists suwstocks with (force)" -c "create database suwstocks"
            echo "Baza wyczyszczona."
            ;;
        *) echo "Baza zostaje." ;;
    esac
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
        choose_debug
        choose_replay
        echo "Starting Suwstocks: the database, the server and the web app, each in a pane of the tmux session $session."
        if [ ! -x "$suwgate" ]; then
            echo "First run: installing the web app's packages."
            (cd "$root/Suwstocks.Web" && pnpm install --frozen-lockfile)
        fi
        choose_clean_database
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
