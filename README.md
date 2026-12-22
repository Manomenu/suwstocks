# suwstocks

> **The code here is an older version.** I am considering turning suwstocks into a paid product, so the current code and the
> specifications are private, and the researcher's instructions in this code are a short stand-in. The recording below shows
> where it is heading: the app as it was on December 22, 2026.

![A walk through suwstocks on December 22, 2026: the first research of a company, thesis proposals, the accepted thesis, threads, knowledge, the reading list and the next round with the researcher](media/suwstocks-2026-12-22.gif)

[The same recording as a sharper video](media/suwstocks-2026-12-22.mp4) (MP4, a little over two minutes). The companies and their figures are invented, and the
researcher's answers are scripted for the recording; waiting for the researcher is sped up, and a few steps are left out.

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

## First principles, in decisions you can check

I start from the goal and from facts that can be checked, question every requirement, my own first, and delete before I improve.
Five decisions where that shows:

1. **The measure is attention saved, not information shown.** The usual investing app shows more: feeds, alerts, tickers. The goal
   here is to know whether the reasons for holding a company still stand, and the scarce thing is the reader's time. So raw news
   never reaches the screen, there are no notifications, and the app opens on a list that ends: an entry leaves it once it is decided.
   See the reading list in the recording and [`src/reading/`](Suwstocks.Web/src/reading/).
2. **I deleted my own filter.** I had a screen built for companies that fit my style: growing revenue, rising forecasts, no
   microcaps. But the app is meant for many investors, and those three are my taste, not facts about companies, so the code went
   before it shipped. One red flag stayed, share dilution, because it holds for every long-term investor:
   [`BasicsRule.cs`](Suwstocks.Ontology/Basics/BasicsRule.cs). Five days later I held the growth rule against AMD in January 2016,
   with revenue down 28% and the turnaround not yet in the numbers. It would have rejected the company, so I dropped the rule for
   myself too.
3. **What can be computed is not asked of a model.** Companies already report their figures to the SEC as data. So a red flag is
   computed by code: the same answer every time, for $0, before any paid research starts. Its line is not a number I picked but the top
   tenth of NYSE companies, computed again every year: [`Basics/`](Suwstocks.Server/Basics/).
4. **The limit is dollars.** Agents are usually held back by a number of steps or searches. Those stand in for the real limit, what
   knowing a company is worth to me. So a run gets a budget in dollars, counted from what the calls cost, and no cap on steps or
   searches. When it is spent, the agent may only record what it has read and finish: [`ResearchTally.cs`](Suwstocks.Server/Research/ResearchTally.cs).
5. **Tests need a service's behaviour, not the service.** An AI product seems to need paid model calls to be tested. What the
   tests need is the same protocol, answers and errors. So every outside service has a twin that runs on this machine, and one set of
   tests is written for both the twin and the real service, which shows when the twin drifts: [`Suwstocks.Twins/`](Suwstocks.Twins/).

## Status

The code is a snapshot from the middle of December 2026, kept as one commit, so the app you start from it looks different and does less
than the one in the recording. It works from end to end on one machine:

- **Companies.** Add a company by its ticker, follow it, and see its red flags computed from its SEC figures before any research.
- **Research.** An agent reads the company's filings, earnings calls, news and the web within a budget in dollars, and records facts
  and events. Each one names its source and quotes it.
- **Thesis.** A few sentences and the assumptions they stand on, each with the threshold that breaks it. The agent proposes changes
  and the owner accepts or rejects them.
- **Threads.** Every followed company is researched each morning. What matters for the thesis is gathered into threads with a
  verdict, and one reading list shows what is new.
- **Claude.** Claude Desktop or Claude Code reads and changes the same data over MCP.

## How it is built

| Folder | What it holds |
|---|---|
| `Suwstocks.Ontology/` | Companies, knowledge, theses and threads. Only its actions write, each in one transaction with a journal entry. Dapper with hand-written SQL on PostgreSQL. |
| `Suwstocks.Server/` | ASP.NET on .NET 10: the HTTP API, the MCP door, the red flags and the researcher with its clients of outside services. |
| `Suwstocks.Web/` | The web app: React 19, Tailwind 4, Vite, strict TypeScript. Its types are generated from `contract/openapi.json`. |
| `Suwstocks.Twins/` | Twins of the outside services (the models, the SEC, prices, news, web search), so the app and its tests run offline and for free. |
| `*.Tests/`, `Suwstocks.Gate/`, `Suwstocks.Web/e2e/` | Tests of the HTTP API on a real PostgreSQL, conformance tests of the twins, architecture guards, and the browser tests' setup. |

## Starting the app

```sh
just tmux-dev start
```

First it asks where the researcher takes its model and the companies' filings from: the twin (press Enter; a pretend model
and two sample companies, free) or the real model through OpenRouter, the real filings of the SEC, Tiingo's prices, Finnhub's news, Alpha Vantage's call transcripts and Parallel's web search (or Perplexity's, with `Research__Search=Perplexity` in `.env`), which cost tokens.
The real ones need six lines in the `.env` file at the root of the repository, and the question says which one is
missing:

```sh
OpenRouter__ApiKey=<your key from https://openrouter.ai/keys>
Sec__UserAgent="<your name> <your contact e-mail>"
Tiingo__ApiKey=<your key from https://www.tiingo.com/account/api/token, a free account>
Finnhub__ApiKey=<your key from https://finnhub.io/dashboard, a free account>
AlphaVantage__ApiKey=<your key from https://www.alphavantage.co/support/#api-key, free>
Parallel__ApiKey=<your key from https://platform.parallel.ai>
```

To search with Perplexity instead of Parallel, put these two lines in place of the last one:

```sh
Research__Search=Perplexity
Perplexity__ApiKey=<your key from https://console.perplexity.ai>
```

Then it asks whether to turn on the debug mode (press Enter for yes): a round button in the bottom right corner whose
panel, on a company page, researches that company again. Last it asks whether to empty the database (press Enter for no):
yes starts the app with no companies, theses or facts.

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

## Tests

```sh
docker compose --profile db up -d db
dotnet test --solution Suwstocks.slnx
cd Suwstocks.Web && pnpm install && pnpm exec suwgate step e2e
```

## License

[Functional Source License 1.1, Apache 2.0 future license](LICENSE.md) (FSL-1.1-ALv2): you may use, read and change the code for
any purpose except a product that competes with this one; each version becomes Apache 2.0 two years after its release.
