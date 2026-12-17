# suwstocks

A system for holding about 20 companies in a portfolio without drowning in them.

It does two jobs:

1. **Get to know a company and find the thesis.** What the company stands on (revenue sources, position against
   competitors, optionality it has shown and still has), and whether an investment thesis can be stated for it: concrete
   assumptions that, if they keep holding, mean the position earns more.
2. **Monitor the thesis.** For each followed company, separate signal from noise *in the context of its thesis*. News is
   collected daily, but the reader never sees raw news: items are gathered into threads, a thread grows as the story
   develops, and threads that stop mattering to the thesis are removed.

Both jobs maintain one living thing per company: an **ontology of the investment thesis**. The thesis itself evolves too;
a critical threat, for example, becomes part of it ("this must not happen").

The system does not say what to do. It filters, so that reading it is calm and takes minutes.

## Status

The repository is set up from the solid .NET app template. The foundation of the first version is built: companies the owner
follows, and the one pipeline every change of the ontology goes through, with its journal as the history. The knowledge about a
company is built: sources, facts and events, shown on the company page. The thesis and its threads are built, with the morning
reading list. The owner is the first user.

- [Published pages](docs/notes/artifacts.md): the brief, the ontology map and the specs, in reading order
- [Product brief](docs/notes/product-brief.md): the owner's description of the product
- [Interface vocabulary](docs/notes/ui-vocabulary.md): the qualities the interface must have

## Starting the app

```sh
just tmux-dev start
```

First it asks where the researcher takes its model and the companies' filings from: the twin (press Enter; a pretend model
and sample companies, free), the real model through OpenRouter, or Opus through the Claude API. Both real ones use the real
filings of the SEC, Tiingo's prices, Finnhub's news and Alpha Vantage's call transcripts, and cost tokens; OpenRouter also
searches the web with Parallel (or Perplexity, with `Research__Search=Perplexity` in `.env`), Opus with its own tool.
They need these lines in the `.env` file at the root of the repository, and the question says which one is missing:

```sh
OpenRouter__ApiKey=<your key from https://openrouter.ai/keys>
Sec__UserAgent="<your name> <your contact e-mail>"
Tiingo__ApiKey=<your key from https://www.tiingo.com/account/api/token, a free account>
Finnhub__ApiKey=<your key from https://finnhub.io/dashboard, a free account>
AlphaVantage__ApiKey=<your key from https://www.alphavantage.co/support/#api-key, free>
Parallel__ApiKey=<your key from https://platform.parallel.ai>
```

For Opus through the Claude API, `Anthropic__ApiKey=<your key from https://platform.claude.com/settings/keys>` takes the place of
the OpenRouter and Parallel lines.

To search with Perplexity instead of Parallel, put these two lines in place of the last one:

```sh
Research__Search=Perplexity
Perplexity__ApiKey=<your key from https://console.perplexity.ai>
```

Then it asks whether to turn on the debug mode (press Enter for yes): a round button in the bottom right corner whose
panel, on a company page, researches that company again. With the debug mode, it asks whether to run the history replay
instead (press Enter for no): the app lives on a chosen day of the past, on a database of its own, and it then asks whether to start the replay over on an
empty replay database. Without the replay, last it
asks whether to empty the database (press Enter for no): yes starts the app with no companies, theses or facts.

Then it starts the database, the server, the web app and, unless you chose the real ones, the twin, in one tmux session,
says what it is doing, and prints the address to open when everything answers: http://localhost:3370. The first start installs the web app's packages and builds the server,
so it takes a minute or two. `Ctrl-b d` leaves the session running in the background; `just tmux-dev start` opens it again.
`just tmux-dev stop` stops everything; the data stays.

It needs [just](https://just.systems), tmux, Docker (or Podman with its `docker` command), the .NET 10 SDK, and Node 24 with
pnpm (`corepack enable`). A missing one is named when you start, with what to install.

With the app running, Claude Code opened in this folder reads and changes the ontology through the app's MCP door
(`.mcp.json` points it at http://localhost:6370/mcp; Claude Code asks once to allow it). It changes things only through the
same actions as the screens, and the history says it was Claude, or you through Claude when it ran one of your actions on
your word. There is no login: the server listens only on this machine.

## For agents

The rules are in [AGENTS.md](AGENTS.md), where the code goes in [docs/architecture.md](docs/architecture.md), and how to run
the gate, the tests and the local stack in [docs/development.md](docs/development.md).

## License

[Functional Source License 1.1, Apache 2.0 future license](LICENSE.md) (FSL-1.1-ALv2): you may use, read and change the code for
any purpose except a product that competes with this one; each version becomes Apache 2.0 two years after its release.
