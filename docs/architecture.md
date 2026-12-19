# Architecture

## The map

One line per top-level path (at most 300 characters each). suwgate's `repository-layout` guard reads these
lines: a new top-level folder needs its line here, a deleted one loses it.

- `Suwstocks.slnx` — the .NET solution: the ontology, the server, the twins, their tests and the gate's tests.
- `Suwstocks.Ontology/` — the ontology (ADR 0003), a class library: a folder and namespace per part in the layers of `layers.json`, the stores (Dapper, hand-written SQL), the database on NuGet `Suwbackkit.Postgres`. Only its actions write ("Actions").
- `Suwstocks.Ontology/Database/Migrations/up/` — numbered SQL migrations, copied beside the server and applied at its start by `Suwbackkit.Postgres` (grate), never edited afterwards.
- `Suwstocks.Server/` — what stands on the ontology (NuGet `Suwbackkit.Server`): `Api/`, the screens' HTTP door with the actions and reads; `Mcp/`, Claude's door; `Basics/`, the red flags computed before research; `Research/`, the researcher and its clients; `WorkLog/`, the log of calls and steps.
- `Suwstocks.Server.Tests/` — xUnit v3 tests at the HTTP API against a real PostgreSQL, whose database NuGet `Suwbackkit.Testing` recreates (only one named with the word `test`); folders by part.
- `Suwstocks.Twins/` — the twins of the outside services: one ASP.NET process that never ships, a folder per service, run by the tests, by `just twin` and as the compose profile `twins`; the SEC's sample filings are embedded resources under `Sec/Samples/`.
- `Suwstocks.Twins.Tests/` — xUnit v3 tests of the twins and one conformance suite per service, run on the twin in the gate and on the real service when its variables are set.
- `Suwstocks.Gate/` — the xUnit project that calls the .NET guards of NuGet `Suwgate.Architecture` and `Suwgate.Database` (`GuardTests`); `suwgate check --quick` runs it.
- `Suwstocks.Web/` — the web app (React 19, Tailwind 4, Vite, strict TypeScript, pnpm), styled by `@maniumek/suwfrontkit`. A folder per feature under `src/`; `src/api/` the HTTP client and types, `src/text/` the dictionary of the screen texts. Its packages include the gate, `@maniumek/suwgate`.
- `compose.yaml` — the whole stack on a laptop from the same Dockerfiles: db (profile `db`), server, web, twins (profile `twins`); everything configured from `.env` (`.env.example`) with ASP.NET names (`Section__Key`); only web (8260) and twins (6770) publish a port.
- `Suwstocks.Server/Dockerfile` (the server with the ontology), `Suwstocks.Web/Dockerfile`, `Suwstocks.Twins/Dockerfile` — the images (pinned bases, locked restore, build context is the repo root); the web image is nginx serving the build and proxying `/api` and the MCP door `/mcp` to the server.
- `.dockerignore` — keeps `node_modules`, `bin`, `obj` and `.env` out of the build context.
- `.github/` — `workflows/ci.yml`: one call of suwgate's reusable gate workflow: the gate (browser tests and database included), the images built and smoke-tested (`smoke: true`) and the browser tests run on them with the twins (`stack-e2e: true`); nothing is published.
- `.vscode/` — the editor's glue for reading the repository: recommended extensions, formatter per language, the schema of `suwgate.yml`, file nesting. No style rules (they live in `.editorconfig` and the formatters' configs).
- `.githooks/` — `pre-commit` runs `suwgate hook pre-commit` (gitleaks on what is being committed, then the quick gate), `pre-push` `suwgate hook pre-push`; `git config core.hooksPath .githooks` enables them.
- `docs/` — this map, `development.md` (how an agent runs the gate and the stack), the specs in `visual/spec/` (their acceptance criteria live as guardrails, see AGENTS.md), decisions above one feature in `adr/`.
- A tool of this app that `just` runs is a script in a folder of its own with its `mod.just`; the contract types (`api-types`), the logs and the slow-test report are `suwgate dev`. The gate refuses a script that nothing calls.
- `.claude/` — the committed Claude Code settings: `suwgate hook stop` runs the quick gate when Claude stops, `suwgate hook guard-edit` protects migrations and generated files, and refuses a product-code edit on a branch that changes the gate.
- `.config/` — `dotnet-tools.json`: the pinned CSharpier.
- `contract/` — the API contract (`openapi.json`) and its version (`package.json`), generated and committed for consumers.
- `tmux-dev/` — how the owner starts and stops the app (`just tmux-dev start|stop`): checks the tools, installs packages on the first run, opens the tmux session of `suwgate dev tmux`, prints the address once it answers. A start-up question goes into `start`, before the session.

Files at the root: `suwgate.yml` (the gate), `layers.json` (the layers of the ontology and the server, and which project may reference which and see whose internals),
`Directory.Build.props` (the target framework, the settings NuGet reads before any package, and `Suwgate.Architecture`, which brings
the strict compiler, the analyzers and the banned APIs), `Directory.Build.rsp` (no idle MSBuild workers), `Directory.Packages.props`
(every package version, once), `.editorconfig` (whitespace and this app's own rule overrides), `global.json`, `nuget.config`,
`.gitattributes`, `.gitignore`, `.mcp.json` (Claude Code in this folder gets the MCP door of the running app).

## External services and their twins

The rule: the address of an external service comes only from configuration (`<Service>:BaseUrl`, bound to an options class), never
from code; `appsettings.json` holds the real one, `appsettings.Development.json` the twin's.

- Every external service gets a twin: a small ASP.NET minimal API that speaks the provider's routes and error strings for the
  operations the app uses (the shapes come from the provider's official documentation, not from memory), keeps state, is seeded by
  the test and can be made to fail on demand.
- Tests never leave the machine. The test host runs the twin in-process on a loopback port and points the base address at it; its
  outgoing HTTP handler refuses any other host, and the message says to point the address at the twin.
- One conformance suite, two targets: the tests of the provider's surface the app uses run on the twin in the gate, and on the real
  provider only when its variables are set; run them against the real provider on every change of the twin.
- The twin never replaces the database; it is for other people's APIs.
- A client answers with a value, never an exception for an expected failure: `ServiceReply<T, TFailure>` holds the answer
  or one value of the service's closed set of failures (`ModelFailure`, `SecFailure`).
- The gate keeps the rule: a test of `Suwstocks.Gate` fails when server code names a host that is not loopback.
- Claude Desktop is not a service the app calls but a client of its MCP door, so its twin is a test client, not a server: the
  browser tests connect through `Suwstocks.Web/e2e/claude-desktop.ts`, the official MCP TypeScript SDK client over Streamable HTTP,
  with the handshake Claude does, to the address the app shows. It stands in for Claude Desktop and its bridge, not for the model.

The spec of this mechanism is `docs/visual/spec/2026-12-05-service-twin.html`; the template's Slack twin
([solid-dotnet-app-tpl](https://github.com/Manomenu/solid-dotnet-app-tpl)) was its pattern.

### OpenRouter: the researcher's model

What the researcher uses of OpenRouter's API (openrouter.ai/docs: the API reference, errors and debugging, tool calling):

- `POST {OpenRouter:BaseUrl}chat/completions` (`https://openrouter.ai/api/v1/`), `Authorization: Bearer {OpenRouter:ApiKey}`.
  The body: `model` (`OpenRouter:Model`, the vendor and the model joined by a slash; the default is DeepSeek V4 Flash, a cheap model that
  takes `tools`), `messages` (`system`, `user`, `assistant` with its `tool_calls`, and `tool` with the `tool_call_id` it
  answers) and `tools` (`{type: "function", function: {name, description, parameters}}`, sent with every request).
- The answer: `choices[0].message` (`content`, `refusal`, `tool_calls`: `{id, type: "function", function: {name, arguments}}`,
  where `arguments` is a JSON string the caller parses and may find malformed), `choices[0].finish_reason` (`stop`,
  `tool_calls`, `length`, `content_filter`, `error`) and `usage` (`prompt_tokens`, `completion_tokens`, `total_tokens`, `cost`).
- Failures: `{error: {code, message, metadata?}}` with the status: 400 a bad request or an unknown model, 401 a missing or
  wrong key, 402 no credits, 403 a moderation or guardrail block, 408 a timeout, 429 rate limited, 502 the model failed,
  503 no provider. A failure during generation comes with status 200 and only `error` in the body, or `finish_reason: error`.
- `OpenRouterClient.CompleteAsync` maps them to `ModelFailure`: `NotConfigured` (no key, 401), `OutOfCredits` (402),
  `RateLimited` (429), `Rejected` (400, 403, 404, 413, 422), `Unavailable` (the rest, no answer, an error during generation).
  The model's own refusal is an answer, `FinishReason.ContentFilter` with the message's `Refusal`, not a failure.
- The twin (`Suwstocks.Twins/OpenRouter/`) answers what a test scripted (`OpenRouterState.Script(ModelTurn...)`, or
  `POST /openrouter/twin/script` for the local stack), in order, records every request (`Received`,
  `GET /openrouter/twin/requests`), and refuses as OpenRouter does: the key, an unknown model, a `tool` message that
  answers no tool call. A turn may wait before it answers (`DelayMs`), as a real model takes seconds. With nothing scripted,
  a request that carries the researcher's tools gets the twin's default research (`DefaultResearch`): Halvard's filings are
  listed and read, three facts and one event recorded from them, a turn a second; any other company is finished at once.

### The SEC: the company's filings

What the researcher uses of EDGAR (sec.gov: "EDGAR Application Programming Interfaces", "Accessing EDGAR Data", the
developer resources); no key, but every request declares who sends it:

- `{Sec:BaseUrl}files/company_tickers.json` (`https://www.sec.gov/`): `{"0": {cik_str, ticker, title}, ...}`, the ticker to
  the company's number (CIK).
- `{Sec:BaseUrl}files/company_tickers_exchange.json`: `{"fields": ["cik", "name", "ticker", "exchange"], "data": [[...], ...]}`,
  the same list with each company's exchange; the red flag check takes the NYSE companies from it.
- `{Sec:BaseUrl}Archives/edgar/daily-index/xbrl/companyfacts.zip`: the company facts of every company in one archive (about
  1.4 GB in December 2026), rebuilt nightly by the SEC; the red flag check downloads it once a year to a temporary file, streaming,
  and reads only the NYSE companies' entries.
- `{Sec:DataUrl}submissions/CIK##########.json` (`https://data.sec.gov/`, the CIK padded to ten digits): the company and
  `filings.recent`, parallel arrays (`accessionNumber`, `filingDate`, `reportDate`, `form`, `primaryDocument`, ...).
- `{Sec:BaseUrl}Archives/edgar/data/{cik}/{accession without dashes}/{primaryDocument}`: the filing itself (10-K, 10-Q, 8-K, HTML).
- `{Sec:DataUrl}api/xbrl/companyfacts/CIK##########.json`: every reported figure by taxonomy (`dei`, `us-gaap`), concept
  (`Revenues`, `CashAndCashEquivalentsAtCarryingValue`, `LongTermDebtNoncurrent`, `EntityCommonStockSharesOutstanding`)
  and unit, each with `start`, `end`, `val`, `accn`, `fy`, `fp`, `form`, `filed`, `frame`.
- Fair access: at most 10 requests a second, and a `User-Agent` with a name and a contact e-mail (`Sec:UserAgent`, which
  has no default: the owner sets it in `.env`, and without it `SecClient` sends nothing and answers `NotConfigured`).
  The SEC answers an undeclared tool or a caller over the limit with 403 and an HTML page (the limit lasts 10 minutes),
  an unknown CIK or document with 404.
- `SecClient` maps them to `SecFailure`: `NotConfigured`, `UnknownTicker`, `NotFound` (404; a company without XBRL figures
  has no company facts), `Refused` (403, 429), `Unavailable`.
- The twin (`Suwstocks.Twins/Sec/`) serves sample files at the same paths: fictional companies, among them Halvard Instruments
  (`HLVD`, CIK 9000001: a 10-K, a 10-Q, an 8-K and company facts), Quarant Bio (`QRNT`, CIK 9000002: an S-1 and an
  8-K, no facts), and Merrow Tools (`MRRW`, 9000003) and Kestrel Labs (`KSTL`, 9000004), with no filings, whose price moves
  the browser tests check, and Brannock Optics (`BRNK`, 9000007), with no filings, whose news and questions they check. It refuses a request without a `User-Agent` as the SEC does, answers a caller over ten requests a second with the
  rate page and blocks it for ten minutes as the SEC does (`Sec:RequestsPerSecond=0` turns this off, for tests that stop
  the clock), and refuses everything once a test calls `SecState.Throttle()`. A test seeds a company of its own with
  `POST /sec/twin/companies` (`TwinCompany`: ticker, name, filings, annual figures), served at every path above; the exchange
  list and the facts archive add 120 synthetic NYSE companies whose five-year share growth spreads evenly, so the breakpoints
  are known.

### Tiingo: the daily prices

What the researcher uses of Tiingo's end-of-day API (tiingo.com/documentation: "End-of-Day", "Connecting", the pricing page):

- `GET {Tiingo:BaseUrl}tiingo/daily/{ticker}/prices?startDate=YYYY-MM-DD&endDate=YYYY-MM-DD` (`https://api.tiingo.com/`),
  `Authorization: Token {Tiingo:ApiKey}`. The answer is an array of days, oldest first: `date`, `open`, `high`, `low`, `close`,
  `volume`, their adjusted twins `adjOpen` ... `adjClose`, `adjVolume`, and `divCash`, `splitFactor`. The researcher reads
  `date` and `adjClose`, adjusted for splits and dividends, so a split never looks like a fall.
- Tiingo serves stocks and funds, not indices: the S&P 500 is measured by `SPY`, the fund that follows it.
- The free plan: 50 requests an hour, 1000 a day, 500 tickers a month, for personal use. One research asks twice.
- The docs name no error bodies. The client maps 401 and 403 and a missing key to `NotConfigured`, 404 to
  `UnknownTicker`, 429 to `RateLimited`, the rest to `Unavailable` (`PriceFailure`); the conformance suite checks the
  statuses against the real service once there is a key.
- The twin (`Suwstocks.Twins/Tiingo/`) answers a calm series, every weekday moving at most 1%, for the sample tickers and
  `SPY`, a series a test seeded (`TiingoState.Seed`, or `POST /tiingo/twin/prices` with `{ticker, closes: [{date, adjClose}]}`;
  `DELETE` forgets them), 404 for another ticker and 401 without a token.

### Finnhub: the news

What the researcher uses of Finnhub (its OpenAPI document, finnhub.io/static/swagger.json, read for this; the docs pages
need JavaScript): free with an account, for personal use.

- `GET {Finnhub:BaseUrl}company-news?symbol={TICKER}&from=YYYY-MM-DD&to=YYYY-MM-DD` (`https://finnhub.io/api/v1/`), the key in
  the header `X-Finnhub-Token` (`Finnhub:ApiKey`; the query parameter `token` works too, but would put the key in logged addresses).
  Only North American companies; the free plan reaches a year back. The answer is an array of `category`, `datetime` (Unix
  seconds), `headline`, `id`, `image`, `related`, `source`, `summary`, `url`.
- Limits: 60 calls a minute on the free plan, and 30 a second on any plan; over them, status 429. A missing key answers 401
  `{"error":"Please use an API key."}`, a wrong one 401 `{"error":"Invalid API key."}` (both checked live without a key).
- `FinnhubClient` maps them to `NewsFailure`: `NotConfigured` (no key, 401, 403), `RateLimited` (429), `Unavailable` (the rest).
  Without a key it sends nothing. `NewsPace` lets at most 50 requests out in any minute, for every research together.
- The twin (`Suwstocks.Twins/Finnhub/`) answers sample news of the last days for Halvard (`HLVD`), Brannock Optics (`BRNK`, a
  sample company of the SEC twin with no filings) and its competitor Condor Glass (`CNDR`), an empty array for other tickers,
  401 without a key, and 429 to the 61st request within a minute (`Finnhub:RequestsPerMinute`, 0 turns it off for tests that
  stop the clock). The body of its 429 is reconstructed: the docs name only the status. `GET /finnhub/twin/requests` lists the
  tickers it was asked about.

### Parallel: the researcher's web search

What the researcher uses of Parallel's Search API (docs.parallel.ai, read 2026-12-10):

- `POST {Parallel:BaseUrl}v1/search` (`https://api.parallel.ai/`), the key in the header `x-api-key` (`Parallel:ApiKey`, no
  Bearer). The body: `search_queries` (one query), `mode: "fast"`, `max_chars_total` (7500, the excerpts of all results
  together, which the model then reads as tokens) and `advanced_settings.max_results` (5; beside the queries it is a 422).
- The answer: `results` of `url`, `title`, `publish_date` and `excerpts` (markdown), and `usage` (`sku_search` with its count).
  It carries no cost, so `ParallelClient.FastSearchPrice` ($0.001 a fast search, up to 10 results) times the `sku_search` count
  is the cost: the one price kept in the code. It is a constant, not configuration, because it belongs to the mode the code
  sends; a change of the price list or of the mode changes it in the same place.
- Failures: 401 `{"code":16,"message":"Invalid API key (C.1)"}`, 422 `{"type":"error","error":{"ref_id","message":"Request
  validation error"}}`; 402 and 429 are not documented. `ParallelClient` maps them to `SearchFailure`: `NotConfigured` (no
  key, 401, 403), `OutOfCredits` (402), `Unavailable` (the rest, no answer). Without a key it sends nothing. The cause goes
  to the server log; the owner sees only that the research went without web search.
- The twin (`Suwstocks.Twins/Parallel/`) checks the key (`Parallel:ApiKey`), answers 422 without queries or with
  `max_results` beside them, otherwise up to five made-up pages that quote the query and one `sku_search`; a query with
  `out-of-credits` in it gets 402 (its body is reconstructed). It keeps every query it got: `GET /parallel/twin/searches`.
### Perplexity: the web search as it was on a given day

Perplexity's Search API (docs.perplexity.ai, read 2026-12-13) stands beside Parallel behind one interface, `IWebSearch`;
`Research:Search` (`Parallel`, the default, or `Perplexity`; `Research__Search` in `.env`) picks which one the researcher
calls. Perplexity is here for its Time Machine: a search can ask for the web as it was at a past moment, which the replay of
history (ADR 0007) needs, and Parallel cannot (its Lookback goes through sales).

- `POST {Perplexity:BaseUrl}search` (`https://api.perplexity.ai/`), `Authorization: Bearer` with `Perplexity:ApiKey`. The
  body: `query` (one), `search_type: "fast"`, `max_results` (5) and `max_tokens_per_page` (400, about Parallel's 1500
  characters a result). A search with a day adds `snapshot_as_of`, the start of that day in UTC (`2026-11-01T00:00:00Z`):
  the web as it was before anything of that day happened.
- The answer: `results` of `title`, `url`, `snippet`, `date` (may be missing) and `last_updated` (missing on a snapshot),
  and `id`. It carries no cost and no usage, and is billed per successful request, so `PerplexityClient.FastSearchPrice`
  ($0.001 a fast search) is its cost, kept in the code for the same reason as Parallel's.
- Limits: the Time Machine allows 50 requests in total for each API on every self-serve tier (more only through sales),
  and only up to 365 days back; over the limit it answers 429. So the researcher sends a day only in the replay
  (`Replay:Enabled`), the clock's day, and none in the everyday app.
  Parallel refuses a search with a day without sending it (`Unavailable`), so a replay never reads
  today's web by mistake.
- Billing is prepaid credits: when they run out the key is blocked and requests get 402, so with auto-refill off nothing is
  spent past what was bought. Failures map as Parallel's: `NotConfigured` (no key, 401, 403), `OutOfCredits` (402),
  `Unavailable` (the rest, 400 and 429 included).
- The twin (`Suwstocks.Twins/Perplexity/`) checks the Bearer key (`Perplexity:ApiKey`), answers 400 with one to five
  queries missing, `max_results` outside 1 to 20, or a `snapshot_as_of` without a zone, in the future, older than 365 days
  or beside `search_recency_filter`; the 51st snapshot gets 429; a query with `out-of-credits` in it gets 402. It keeps
  every query it got: `GET /perplexity/twin/searches`.

### Alpha Vantage: what management said on the earnings calls

What the researcher uses of Alpha Vantage (alphavantage.co/documentation, "Earnings Call Transcript"; read for this on
2026-12-10): free with a key, 25 requests a day for every function of one key together, for personal use only.

- `GET {AlphaVantage:BaseUrl}query?function=EARNINGS_CALL_TRANSCRIPT&symbol={TICKER}&quarter=YYYYQn&apikey={AlphaVantage:ApiKey}`
  (`https://www.alphavantage.co/`); the quarter is the company's fiscal one, from 2010Q1. The answer is `{symbol, quarter,
  transcript: [{speaker, title, content, sentiment}]}`, one entry a statement in the order of the call; `title` is the
  speaker's role (CEO, CFO, Analyst, Operator).
- Every answer is HTTP 200. A refusal is a body without `transcript`: `Error Message` (a missing or wrong key, a wrong call),
  `Information` or `Note` (the daily limit, whose text repeats the key, and the demo key). The docs name none of them; the
  twin's texts are reconstructed. A quarter without a call has an empty `transcript`.
- `AlphaVantageClient` maps them to `TranscriptFailure`: `NotConfigured` (no key, a message about the key), `RateLimited`
  (a message about the limit), `NotFound` (no statements), `Unavailable` (the rest). Without a key it sends nothing; a message
  goes to the log with the key masked.
- The address with the key is used only for the request. The researcher's tool `read_transcript` reads a quarter from the
  app's copy, or fetches it once and keeps it with the action `keep-transcript`, under the address without the key; each
  statement's address is that address with `#statement-{n}`. A source of kind `transcript` must be such an address of a
  statement the app keeps (`statement-unknown` otherwise), and the source then shows the statement: the quarter, the speaker,
  the role and the words. A failure of Alpha Vantage is an answer to the model, never a failed research.
- The twin (`Suwstocks.Twins/AlphaVantage/`) serves two calls of Halvard (`HLVD`, 2026Q3 and 2026Q2), an empty transcript
  for any other quarter, `Error Message` without a key, and `Information` to the 26th request of a key in a UTC day
  (`AlphaVantage:RequestsPerDay`, 0 turns it off for tests). `GET /alphavantage/twin/requests` lists what it was asked.

### The researcher's questions and the news it reads

With an accepted thesis, a research run asks a minimum list of questions built from the company's ontology as it is that
day (`ResearchQuestions`): one for each assumption, each competitor in the knowledge (with what it competes in, when
known), each revenue engine and each initiative, then four fixed ones: lawsuits, announcements, the price move and what
no assumption covers. Before the model starts, the app reads the news of the company and of each competitor since the
day before the last research that finished without failure (a week for the first, a month at most), up to 20 a ticker,
and puts them into the task beside the questions. The model ends with `finish`, answering each question by its number
(found, and one sentence) and listing its own questions; a finish that leaves one out is refused with the numbers missing and the model goes on ("nothing found" is an answer); only a run that reaches its turn limit after such a refusal fails as `question-skipped`.
The answers and the number of news read are stored with the run and shown under its result on the company page. A
failure of Finnhub ends the run failed with its reason after the model's work, which stays.

In every run the model also has the three knowledge reads Claude has over MCP, as its own tools: `read_knowledge` (any
company by its ticker), `read_relations` (the facts other companies recorded about one as their competitor) and
`search_knowledge` (by words). They give context, never a source: a fact still names the document it comes from.

The model may also search the web with its own tool `web_search`, one query a call, as often as it likes, which the
server runs itself, not the model's provider: OpenRouter's server tool `openrouter:web_search` did not hold `max_uses` on Chat
Completions (a real research searched 5 times where 3 were offered). The server sends each query as one search to Parallel or Perplexity
(below), gives the pages back as the tool's result, adds the search's price to what the research spent and writes the
search's own model-call line (its cost and `searches` 1). A search asked for once the budget is spent is refused, also within
the reply of earlier searches. A search that fails, for any reason, is answered to the model as "web search does not work
now", every later `web_search` of the run gets the same answer without a request, the research goes on and ends as it would
have, and the run keeps `search_unavailable`, which the company page words instead of the number of searches.

Every request asks OpenRouter for the cheapest provider first (`provider.sort: "price"`) among those that support every
parameter sent, tools included (`require_parameters`), so no price is kept in configuration. A research's budget is a
threshold: up to it the researcher works freely; once it is spent, at most two more replies offer only recording and
finish, the second one forced. The run's end line in the work log records how much it spent over its budget and that as a
percent of it, and a model call dearer than the whole budget or five times the median step of the run so far (from the
fourth step) carries a warning.

### The Claude API: Opus as the researcher

`Research:Model` picks who researches: OpenRouter (the default) or `Claude`, Opus on the Claude API through Anthropic's
own SDK, the quality test of the system on the target model. The researcher's loop, tools and budget stay the same; the
Claude client translates the conversation and keeps each reply of the model as it came (its thinking blocks and the
results of its server tools), because the API refuses a thinking block that was changed. Instead of the server's own
`web_search`, Opus gets Anthropic's server tools `web_search` and `web_fetch`, which the API runs within the reply; once
the budget is spent they are no longer offered. Opus thinks always; the depth (`output_config.effort`) comes with the
budget profile from `Research:Budgets:Claude`. A forced tool is refused while the model thinks, so the forced `finish` is
sent as the only tool offered. A long server-tool reply that pauses (`pause_turn`) is continued within the same step;
when a continuation fails, the step still carries the price of the parts already answered, so the research counts it.
The model the budget dialog names and the entry it is priced as live in one place per model (`Anthropic:Models`,
`OpenRouter:Names`), and the server does not start when the chosen model has none.

Opus also gets a workspace of its own: Anthropic's code execution container (bash, Python, sqlite, files, no network),
which lasts the whole research because the client sends back the last container it was given. Every tool of the
researcher may be called from a script there (programmatic tool calling): the call comes back as an ordinary tool call
that names its script, runs through the same tool as a direct one, and its line in the work log carries the script's
id beside a `script` line with the code. The keys, the cost and the day of a replay stay on the server, since nothing
reaches the outside from the container but those tools. A user message that answers a call from a script may hold
only tool results, so the client sends the text that follows them (the count after each turn) as a system message.

The Claude API reports tokens and searches, not dollars, and has no price list of its own: the price of a step is the
usage times the prices of Opus in OpenRouter's public, keyless model list (`GET /api/v1/models`,
equal to Anthropic's list prices, checked 2026-12-09), read at most once an hour; the last prices read stay while the
list does not answer, and without any price a research on Opus does not start (`model-price-unknown`). The twin answers
`POST /anthropic/v1/messages` with scripted turns, a thinking block and made-up searches, and the OpenRouter twin serves
the model list.

### Logos: what the company looks like

What the interface uses of logoapi.sh (logoapi.sh/docs: "Company logo by stock ticker"): free, no key and no sign-up, for
the logos of about 6,500 US tickers; a logo is a trademark of its company and is only shown, never stored in the ontology.

- `GET {Logos:BaseUrl}ticker/{TICKER}.png` (`https://logoapi.sh/`): the logo as a PNG, or 404 with a short text when the
  service has none.
- The server passes it on at `/api/logos/{ticker}` and keeps the answers, a logo or its absence, of the most recently used
  tickers, 150 by default (`Logos:Kept`, the owner's choice; raise it when 150 proves too few): the least recently used one is forgotten first, with no time limit, since a logo
  rarely changes. The browser never talks to the service. Without an answer the browser shows
  the ticker's first letter in the logo's place.
- The twin (`Suwstocks.Twins/Logos/`) draws the logo of each sample company of the SEC twin as the first letter of its name
  on a coloured square, and answers 404 for every other ticker, so the browser tests see both a logo and its absence.

### The unusual price move

With an accepted thesis, a research run first reads the company's and `SPY`'s adjusted closes from a year of sessions before the
first day it judges (`PriceMoves`): a day is unusual when the company's change minus its beta times `SPY`'s is larger, either way, than three
times the standard deviation of that difference over the 250 sessions (a year) before, or all of them from 60 on when the company has fewer,, which also give the beta (1 when `SPY` stood
still in all of them, which only a twin's series does); only the last month is judged. The moves no
`price-move` event with a verdict covers yet go into the model's task, each with the source to cite and the company's
known events around them; the model records each as an event of kind `price-move` whose `cause` is the event that
explains it or none, and judges it. A run that ends with a listed move unjudged fails as `move-not-judged`, so the next
run lists it again; a failure of Tiingo ends the run failed with its reason after the model's work, which stays.

## Actions

Only an action changes the ontology (ADR 0003), and the compiler holds it. `Suwstocks.Ontology` makes public what a door or an
agent may use: the actions, `ActionRegistry` and `ActionPipeline`, the queries (`CompanyStore`'s reads, `Journal`) and the records
they return. Everything that writes is internal: the stores' writing methods, the journal's insert inside the pipeline,
`ActionScope` (the transaction) and `ActionDefinition.RunAsync`, so no code outside the ontology can call them or derive an
action of its own. The ontology shows its internals to no project; `architecture/project-references` fails when one is added
without a line in `layers.json`, and `layers.json` never gives `Suwstocks.Server` the ontology's internals.

An action may run another inside its own transaction with `ActionScope.RunAlongAsync`: the inner action keeps its own
conditions, its actor check and journal entry, written under the outer actor, or under `owner-via-agent` when the owner
ran the outer action and the inner one is not his (the action lists `owner-via-agent` among its actors to allow being
carried out on the owner's behalf; no door sends that actor). A refusal of either rolls both back. A verdict uses it to
change an assumption's state or propose a change of the thesis, so the rule that only one action writes each thing holds.

An action is one class in the part it changes, derived from `ActionDefinition<TInput>`: its name (a value of `ActionName`, kebab
case in the contract), its input (a record that implements `IActionInput`, so every action can say why), the actors allowed to run
it, its conditions (each failure `Refuse(<a value of ActionRefusal>)`) and what it changes, through the internal writing methods
of its part's store, which take the `ActionScope` only the pipeline makes. `ActionPipeline` checks the actor, runs the action in
one transaction and writes its journal entry in the same one; a refused action rolls back and writes nothing. `ActionRegistry`
holds every registered action and refuses to start when a name of `ActionName` has no action or two.

A door reaches an action through `ActionDoor<T>`: every registered action opens itself at a door with its typed input
(`action.OpenAt(door)`), so a door maps every action without knowing their classes. The HTTP door (`ActionEndpoints` in `Api`)
maps `POST /api/actions/<name>`, typed in the contract, lists them at `GET /api/actions`, and acts as the owner unless the request
says `Actor: agent`; a door without HTTP (MCP, the researcher) calls the pipeline with its own actor.

The MCP door (`Mcp`, `/mcp` of the same server, Streamable HTTP, stateless, no login: the server listens on localhost only) is
built from the same registry: every action becomes a tool named by its kebab name, described by its `Description`, its typed
input as the tool's `input` argument, run as `claude`. An action `claude` may not run gets a required `ownerAsked` argument:
true runs it as `owner-via-claude` (the owner asked for it in the conversation), false as `claude`, which the pipeline refuses.
A refusal comes back as a tool error with the refusal's code and sentence; nothing changed. The server's MCP instructions hold
Claude's working agreement. Reads are tools too: each calls the same handler method its `GET` route maps, or the plain `…Async` beside it that both call
(a handler that returns an HTTP result has one), so both doors read the same thing.

How Claude Desktop reaches the door depends on where the app runs, so the server says it: `GET /api/connection` (a read tool too)
gives the door's address, from `Connection:PublicAddress` when set (behind a proxy that hides the public name; an invalid value stops the server at start, and compose passes it as `Connection__PublicAddress`) or else from the host
the request came to (a proxy in front forwards the `Host` header with its port), and the kind of installation: self-hosted when that host is a loopback one, deployed otherwise. The profile in
the web app's bar shows Claude Desktop's steps for that kind: an entry in its configuration file that bridges to the local address
(`mcp-remote` through `npx`), or a custom connector added by URL, which Anthropic's cloud reaches over public https.

To add an action:

1. Add its name to `ActionName` and any new reason to `ActionRefusal`, with its sentence in `RefusalDetail`.
2. Write the input record and the action class in its part (its `Description` tells Claude what it changes, in English), and
   register it in `OntologyServices` with `AddSingleton<RegisteredAction, TheAction>()`. The HTTP endpoint and the MCP tool
   appear by themselves.
3. `just api-types`, raise the contract's version, and add the action's words, and any new reason's, to the dictionary
   of the web app: its type is built from the contract's enums, so a missing word fails `tsc`.

To add a part (as Threads was added):

1. A folder and namespace under `Suwstocks.Ontology/`, and its layer in `layers.json` in the order of ADR 0003, below `.` and
   above the parts it reads.
2. Its tables in a new migration (`NNNN_snake_case.sql`, the next number); an existing one is never changed.
3. Its store: public reads that return public records, internal writing methods that take the `ActionScope`; register it in
   `OntologyServices`. Then its actions, as above.
4. Its reads at the HTTP door: a `*Endpoints` class in `Suwstocks.Server/Api` with `GET` routes that call the store, mapped from
   `ServerApp`; tests of the part at the HTTP API in `Suwstocks.Server.Tests/<Part>/`.
5. Its reads at the MCP door: in the same class, a `Reads` list with one `ReadTool` per read (kebab name, the route of its `GET`,
   an English description of what it reads, and the same handler method the `GET` route maps; a handler that returns an HTTP
   result gets a plain `…Async` beside it that both call), and its `Reads` added to the reads `ServerApp` passes to `AddMcpDoor`.
   A server test walks the app's `GET` routes under `/api` and fails while one has no read tool, or a read tool no route.
6. Its screen: a folder under `src/` of the web app (in `features` of `eslint.config.js`), its calls in `<feature>/api.ts`, and its
   words in the dictionary (`src/text/`). A part shown only as a section of the company page (Knowledge) lives in the `companies`
   feature instead, since a feature does not import another.

An action names what it concerned in its journal entry (`JournalSubject`: an observation, an event, a thesis change, an
assumption's state change, a research run, a verdict, a thread or a thread's entry; a new part adds its own kind). The screen words a history line from that subject and the knowledge it already shows,
so the journal stores no copy of a value or a sentence.

## Knowledge

The facts about a company, stored once (ADR 0001, decisions 4, 5 and 8), in six tables:

- `sources`: one row per source document (url, unique; kind: a company's filing or announcement, a transcript, a regulator, a court,
  the press, or other, such as a forum post; title; publication day). No address is refused: the press and other sources are not primary, so they never
  outweigh a primary one and their links are shown like any other.
- `slots`: one row per company, indicator, subject and period: the identity of a fact. The subject is a revenue engine's or an
  initiative's name, or a competitor, which is another row of `companies`, created unfollowed when first named.
- `observations`: a value one or more sources claim for a slot (text, number, flag or an initiative's stage), with the moment it
  was recorded; `observation_sources` says which sources back it and since when.
- `events`: something that happened (kind, title, day), recorded at a moment; a merged event keeps its row with `merged_into` and
  the moment of the merge. `event_sources` says which sources back it, since when and until when: a merge or a split ends a link
  and starts another instead of moving it, so the events of any past moment can be read back. Links and merges stored before
  that history existed count from the moment their event was recorded.

`Indicator` is the closed list of what a slot can hold, and `IndicatorRule` gives each its part of the fundamentals (revenue engine,
competitor, initiative, capital, management), the kind of its value and its period (none, a year or a quarter, a year): one table,
so a new indicator is one line there, its words in the dictionary (a missing one fails `tsc`) and nothing else. Status is never
stored: the observation that holds is the newest one backed by a primary source, or the newest one when none is; one without a primary source
that differs from a primary one that holds is disputed, whether it was recorded before or after it, because the order of recording
is ours and not the world's; any other older one is superseded. A value equal to the one that holds (or a disputed one) adds its
source to it instead of a second observation. A new leader recorded over a known one is also a `management-change` event.

Reads, the same for the screen and for MCP: `KnowledgeStore.KnowledgeAsync(ticker, asOf)` (the fundamentals grouped by part,
every expected slot present and an empty one with no observations, as known at `asOf` when given) and `EventStore.EventsAsync(ticker, asOf)`
(the events, newest first, each with its sources, as known at `asOf` when given; no mark of certainty: the reader judges the source kind).

What Thesis points at: an assumption names a slot by its address (company, `Indicator`, subject, and a period or none for every period), which is stable, and
reads the slot's observations through `KnowledgeStore`; or it names an `EventKind`. A verdict names an event by its id; an event
merged into another keeps its id and points at the one that replaced it (`merged_into`), so a verdict on it follows the merge.

## Thesis

The interpretation of one company's knowledge (ADR 0001, decisions 6 and 11), in four tables:

- `theses`: one row per company: the text (column `sentence`: a few sentences, at most 500 characters) and the optional line on what the market does not see, or, before a thesis is
  accepted, the reason no thesis could be built ("no thesis" is a result, not an empty row).
- `assumptions`: one row per assumption: its kind, claim, breaking threshold, time horizon, its place in the thesis, and what it
  looks at in Knowledge: an indicator with the subject its part needs and optionally a period (no period: every period of that
  fact), or an event kind, checked by `IndicatorRule`, so an assumption never points at something Knowledge cannot hold. Its
  id is its identity: rewording updates the row and keeps the id; replacing ends the row (`removed_at`) and adds a new one.
- `assumption_states`: one row per change of an assumption's state, with the event that caused it when there is one; the state
  that holds is the newest row (none: "holds"), so the state is stored once.
- `thesis_changes`: one row per change of the content, as the edit it makes (`ThesisEdit`: the text, the market line, and per
  assumption add, reword, replace or remove with its draft and the facts it follows from); status waiting (a proposal),
  accepted or rejected. A direct change by the owner is a row accepted at once; accepting a proposal checks its edit again
  against the thesis as it is now and applies it, so a proposal the thesis has outgrown is refused, not half applied.

Actions: `propose-thesis-change` and `report-no-thesis` (agent, Claude), `change-thesis`, `change-assumption-state`,
`accept-proposal`, `reject-proposal` and `start-following-company` (the owner, also through Claude). A proposal carries
either a change of the content or a new state of one assumption; accepting a state runs `change-assumption-state`. A company is added
(`add-company`, in Companies) by its ticker alone and is followed at once: knowledge can be gathered and a thesis worked out. Its name,
and the name of a competitor that a fact adds, is the official one from the list of US-listed companies (the ticker when the list
has no such company), read through `NameOfListed`, the one thing Companies asks of the server; nobody sends or changes a name. Following is one value of
the company, followed or not, independent of its thesis: `add-company` sets it, `start-following-company` and
`stop-following-company` change it, and accepting a thesis never does. "Thesis to rethink" is derived, never stored: the company is followed and an assumption
became broken after the last accepted change of the thesis.

Reads, the same for the screen and for MCP: `ThesisStore.ThesisAsync(ticker)` (the thesis, its current assumptions with their
states, the waiting proposals, the reason for no thesis, whether to rethink) and `ThesisStore.HistoryAsync(ticker)` (the
journal entries of the thesis, each with its edit or state change and the ids of the assumptions it concerns: the history of
one assumption is the entries that name it).

What Threads attaches to: an assumption by its id, which survives rewording, so a thread follows the assumption and not its
wording, and a replaced assumption's threads stay with the old id. A thread of an assumption may hold a proposal
of its new state, which names the events it follows from; a thread outside the thesis holds the proposal of the assumption
it calls for. Neither needs a new column here.

## Threads

What the thesis made of the news (ADR 0002): verdicts on events and the threads that gather them, in four tables:

- `verdicts`: one row per verdict of an event: toward an assumption (supports, pressures, breaks), or with no assumption
  "important, outside the thesis" or noise. One current verdict per event and assumption (a partial unique index, the null
  assumption counted as one); changing it ends the row (`replaced_at`) and adds a new one, so the old verdict stays in the
  history. Its reason and author are its journal entry's. A verdict never changes its assumption's state.
- `threads`: one row per thread: its company, its assumption (none: outside the thesis), title, when it opened, and how it
  closed (resolved or noise) with when; reopening clears both.
- `thread_events`: one row per event in a thread, with the summary its author wrote when adding it; the newest row's summary
  is the thread's current description, and an event is at most once in a thread.
- `read_marks`: what the owner has read, per kind (thread, proposal, research) and subject, up to which row; an entry is unread
  while something newer than its mark exists, so a read thread comes back when it grows.

Actions: `assign-verdict` (agent, Claude, the owner) needs an accepted thesis and a reason, and changes no state.
`open-thread` and `extend-thread` (agent, Claude) need a verdict on the event that is not noise and a summary; outside the
thesis they carry the thread's one proposal (`propose-thesis-change` with the event), and for an assumption the new state the
event calls for, which rewords the thread's waiting state proposal instead of adding a second. They refuse an event already in the thread or a closed thread. `close-thread` (everyone; as noise only
the owner), `reopen-thread`, `mark-as-read` and `mark-as-unread` (the owner; the last is the screen's "Cofnij").

Reads, the same for the screen and for MCP: `ThreadStore.ThreadsAsync(ticker)` (`company-threads`: every thread with its
timeline, newest first, and every current verdict of the company, noise included) and `ThreadStore.ReadingListAsync()`
(`reading-list`: the unread entries in order: a thread with new events whose assumption is not removed, carrying a waiting
proposal its events led to; a waiting proposal of its own; the latest research run of a company once it ended; first what
pressures or breaks an assumption or proposes a change, then the rest, newest first).

The researcher judges only a company with an accepted thesis: then its prompt lists the assumptions with their states and the
open threads, and it gets `assign_verdict`, `open_thread` and `extend_thread` besides its knowledge tools. Without a thesis it
records knowledge only.

## Basics

The red flags (`docs/visual/spec/2026-12-08-investment-basics.html`) are computed by code, before any research, for $0:
`BasicsChecker` reads the company's figures from the SEC and records the answers with the action `record-basics`, which only
the actor `basics-check` may run. Each answer is one rule (`BasicsRule`, one red flag each), a verdict, the figures and
period it came from and the place on the NYSE scale, or no data with its reason (`BasicsGap`); the check also stores the
report it was computed from. The previous verdict is derived: the latest earlier check computed from another report.

- `BasicsWatcher`, a background service, checks a company right after `add-company` or `start-following-company`, and every
  `Basics:Interval` (6 hours) every followed company whose check is missing a rule, used older breakpoints, or has a newer
  10-K or 10-Q at the SEC, and a day after a check with an interrupted answer (the SEC did not answer, or the breakpoints
  were still computing, `BasicsGaps.IsInterruption`). `Basics:Enabled=false` turns it off for the server tests.
- The share issuance flag measures five-year growth of diluted weighted-average shares from the 10-Ks, chained through the
  ratio of the two years inside each 10-K, so a split never looks like issuance (`ShareGrowth`). The NYSE breakpoints
  (`IssuanceBreakpointsSource`) are the 0th to 100th percentiles of the same growth over every NYSE company, computed once a
  year from the facts archive, kept in `share_issuance_breakpoints` and saved with the next check.
- Reads: `GET /api/basics` (`list-basics`, the number of red flags per checked company) and
  `GET /api/companies/{ticker}/basics` (`company-basics`).

## Research

The researcher (ADR 0003) is one agent in the server's process: `ResearchWorker`, a background service, and `Researcher`,
the loop of one run. A run starts with the owner's action `research-company` (the screen's button, or Claude over MCP on
the owner's word), allowed for any company in the ontology, followed or not. The worker hears it from `ActionPipeline.Ran`
and starts the run in the background; it ends with `finish-research`, which names the run by its id and only the actor
`agent` may run, so a run left over can never end a newer one.

- The run (`research_runs`, read with `ResearchStore.LatestAsync`, `GET /api/research` and the read tool `list-research`):
  the company, when it ended, the failure if any, and how many facts, events and distinct documents it recorded. Who
  started it and when come from the journal entry of `research-company`, whose subject is the run. State is derived:
  running until it ends, failed with a reason, or finished. A unique index lets one run per company go at a time, so a
  second request is refused with `research-running`.
- The loop: the SEC's number of the company (`SecClient.FindCompanyAsync`), then turns of the model (`OpenRouterClient`)
  with its tools, among them (more with a thesis, see Threads): `list_filings`, `read_filing` (the document's text, HTML stripped, a slice from an offset),
  `read_company_facts` (the concepts, or the latest values of the ones named), `record_observation` and `record_event`
  (the action's input as the tool's parameters, derived from its record, the company filled in by the loop, run through
  the pipeline as `agent`), and `finish` (a summary, kept as the reason of `finish-research`). A refusal goes back to the
  model as the tool's answer, with the refusal's code and sentence, so it can correct the call. A reply without a tool call
  also finishes the run.
- The prompt (`ResearchPrompt`) asks for facts only from documents read in the run, a source on each, no opinions and no
  advice to buy or sell, titles and texts in English. What a model writes is checked by a quality test outside the gate.
- Limits, in `appsettings.json` under `Research` (`ResearchOptions`): the run's budget in dollars, and
  `MaxCharactersPerRead` (100000), the most characters one read of a filing or of the facts returns; the model asks for
  fewer with the read's `length`. After each turn the model is told where it stands (turn, tokens, dollars, minutes).
- Failures end the run as failed, with a value of `ResearchFailure` the screen words in the user's language: each `ModelFailure` and the
  model's refusal; the SEC not configured, not knowing the ticker, refusing or not answering (a missing document is an
  answer to the model instead); each `PriceFailure`; an unusual price move left unjudged; the turn limit; an unexpected error; and `interrupted`, given at the server's start to a
  run the last process left going.
- A real run: `just tmux-dev start` asks whether the researcher uses the twins or the real services; the real ones need five
  lines in `.env`, `OpenRouter__ApiKey=<key>`, `Sec__UserAgent="<name> <contact e-mail>"`, `Tiingo__ApiKey=<key>`, `Finnhub__ApiKey=<key>` and `Parallel__ApiKey=<key>` (or `Perplexity__ApiKey=<key>` with `Research__Search=Perplexity`), and the start writes the real
  addresses there. The model is `OpenRouter:Model` (`OpenRouter__Model` in `.env`). The browser tests start a twin of their
  own and point their server at it.

## The history replay

The replay (spec "Powtórka historii", ADR 0007) is the whole app started on a past day: `Replay:Enabled`, taken only with
`Debug:Enabled` (the server refuses to start otherwise), and a database of its own (`suwstocks_replay`, which
`just tmux-dev start` writes into `.env` when you choose the replay).

- The clock: `ReplayClock` replaces `TimeProvider`. Before the replay starts it is the real time; from `POST /api/replay/start`
  (`start-replay` over MCP) it is the morning of the replay's day plus the real time spent on that day, held before
  midnight. `replay_days` keeps every day entered, so a restart goes on where it stood.
- A day moves only with `POST /api/replay/next-day` (`next-day` over MCP, the debug panel's button): refused while a
  research runs and once the day would pass today; it enters the next day and starts the morning run of that day at once
  (`MorningStart`). The morning run's own timer is off in a replay.
- Sources answer as of the clock's day in every mode: the filings listed by filing date, the XBRL facts by their filing
  date, the news, prices and insider trades up to the day. Only in a replay: the web search sends the day (`asOf`), Opus
  searches through the same tool instead of its own, and a call transcript is read only once the company filed a report for
  that fiscal quarter, because the transcript service gives no call date.

## The gate

The gate is suwgate (npm `@maniumek/suwgate`, [its README](https://github.com/Manomenu/suwgate)): `suwgate check` runs the steps
of the profiles `suwgate.yml` names (web, dotnet, database) and its repository guards. This repository keeps only the wiring and what
is its own:

- `suwgate.yml`: the profiles, where the web app lives, the steps it skips and the exceptions, each with its reason, the edit hook's
  extra files, and the names and ports of the local stack (`suwgate dev`). The ports are written out because the template shifts them.
- `layers.json`: the order of the layers of the ontology and the server, which project may reference which and see whose internals; the app's own design.
- `Suwstocks.Gate/`: one test that runs every .NET guard of `Suwgate.Architecture` and `Suwgate.Database` (`SuwgateGuards.VerifyAll`), given
  only what suwgate cannot find itself: the assemblies of the server and the ontology, the gate's own and the type that maps the endpoints; `dotnet-test` fails when
  a guard did not run. It stays a project of its own, apart from
  `Suwstocks.Server.Tests`, because `suwgate check --quick` runs every test of a project that uses those packages: here that is a few
  seconds without a database, while the server tests need PostgreSQL and start the server.
- `Directory.Build.props` and `.editorconfig`: the build defaults, the banned APIs and the analyzer rules come from `Suwgate.Architecture`
  (buildTransitive props and a global analyzer config); the app keeps only what NuGet must read before any package, and its own overrides.
- The tool configs of the web app (`eslint.config.js`, `tsconfig*.json`, `prettier.config.js`, `knip.config.ts`,
  `e2e/playwright.config.ts`) extend suwgate's presets and keep only the app's paths, features and entry points.

A change of the gate never rides with product code: `suwgate.yml`, `layers.json`, `Suwstocks.Gate/` (this app's line in `settings.gate-changes.files`), the hooks, the workflows and the lint, type and build configs go in a pull request of their own, with the reason of each change under "## Gate changes" in its description. The `gate-changes` guard refuses a branch that changes both the gate and product code.

## What the gate forbids

Each line is a build rule, a test or a guard; its message says the fix. Rules live as low as they can: types and analyzers first.
suwgate's guards and steps are listed with their reasons in its README; the ones this app relies on:

- Web: tsc strict, eslint (typescript-eslint strict, feature boundaries, no browser storage, no comments, jsx-a11y: only a button or a link is clickable, a button's label only from `text.buttons`, whose test wants a verb first), vitest, prettier (with Tailwind class order), knip, `openapi.d.ts` and `contract/openapi.json` equal to what the server generates, the contract's version right for what changed (oasdiff).
- Logs: an error response carries the `traceId` that its log lines carry (`Suwbackkit.Server`, tested there); `suwgate dev logs --trace` reads them back.
- Repository (suwgate guards): required files, AGENTS.md short and `CLAUDE.md` exactly `@AGENTS.md`, every path the docs name exists, every top-level folder in the map above, no vague folder or project names (Common, Utils, Services, Components…), every script called and answering `--help`, just modules, pinned images, compose ports on 127.0.0.1, no style keys in `.vscode/settings.json`, the hooks wired.
- Build (`Suwgate.Architecture`, and architecture/build-settings checks no project turns it off): analyzers `latest-all`, warnings are errors, unused private members (IDE0051, IDE0052, CA1823); no `#pragma warning disable`, `@ts-ignore` or `eslint-disable` (`no-in-place-switches`).
- Server tests (architecture/no-fixture-in-field): a test class takes the server from its class fixture, never starts one in a field.
- Banned APIs (the list `Suwgate.Architecture` ships; a BannedSymbols.txt at the root would add the app's own lines): `DateTime.Now`/`UtcNow`, blocking on tasks, `Thread.Sleep`, `Console`, `Activator`, reflection discovery, `Type.GetType(string)`, Newtonsoft.
- Packages (`banned-nuget-packages`, `unused-nuget-versions`, `banned-npm-packages`): no MediatR, AutoMapper, Mapster, Scrutor, mocking libraries, FluentAssertions, Newtonsoft.Json or Entity Framework; every versioned package is referenced.
- Settings (`appsettings-bound`, `connection-host`): every section of appsettings is read by an options class; connection strings name `127.0.0.1`.
- Migrations (`migrations-unchanged`, database/migration-script-names): a script master has is never changed; names are `NNNN_snake_case.sql`.
- Layers (architecture/layers, architecture/endpoints): a layer uses only the layers below it, every namespace has a layer, every `*Endpoints` class is mapped from `Api`, one per namespace.
- Unlisted projects (architecture/layers, architecture/every-project-guarded): a guard over a list covers nothing left off it, so a namespace or project off the list fails until it is added.
- Project graph (architecture/project-references): which project may reference which and see whose internals.
- Names (architecture/unique-type-names, architecture/one-type-per-file, architecture/forbidden-type-names): unique type names, one top-level type per file named like the file; no namespace or type named with a vague word, no `*Repository`, `*Service`, `*UnitOfWork` types.
- Interfaces (architecture/interfaces-have-two-implementations): an interface has at least two implementations.
- Deleting (architecture/nothing-obsolete, architecture/no-unused-types): nothing `[Obsolete]`, no unused non-public type.
- Escape hatches (architecture/no-escape-hatches): no `dynamic`, no null-forgiving `!`.
- Comments (`comments-*` guards and suwgate's eslint rule `no-comments`): none in any code or config file, only the tool directives AGENTS.md lists ("No comments").
- Acceptance criteria (the `criteria` step, full gate only): each spec in `docs/visual/spec/` has an acceptance section with one unique `AC-<feature>-<n>` per criterion, each is named by a guardrail of a known kind, every id a guardrail names is in a spec, no id stands where the gate checks nothing.

## Disabled analyzer and lint rules, and why

`Suwgate.Architecture` turns on every analyzer (`AnalysisLevel` latest-all), makes each warning an error and ships the rules it
switches off, each with its reason, in its README; formatting is CSharpier's (140 columns). A rule that does not fit this app is
switched off in `.editorconfig`, one line each, never with `#pragma`, and gets its row here. The web's lint rules come from
suwgate's preset, with its reasons.

| Rule | Where | Why |
| --- | --- | --- |
| CA2100 | server tests | the test database's name in `CREATE DATABASE` is the test's own, never input |

The web's import boundaries (`app()` of `@maniumek/suwgate/eslint` in `eslint.config.js`): every folder of `src/` is a feature or a
shared folder, named there; a feature imports only itself and the shared folders (`api`), a shared folder only itself. The entry files at
the root of `src/` (`main.tsx`, `App.tsx`) put the page together and may import any feature. When one feature really composes another,
that edge is its own policy, and its reason a row in this section.

Browser storage: state lives on the server, behind an action, or in the address, so a reload, a link and a second tab show the
same thing. When the owner asks for one remembered preference, its one file goes into `storage` of `app()` as the only exception.

## Why some settings are as they are

- NuGet: `nuget.config` clears every source but nuget.org: with a second source (a company feed) central package management raises
  NU1507, and warnings as errors turn it into a failed build.
- Build workers: `Directory.Build.rsp` (`-nodeReuse:false`) and the MSBuild variables `suwgate dev checkout-env` exports leave no MSBuild workers or build
  server running after a build: parallel builds of several checkouts (agents in worktrees) otherwise pile up dozens of idle nodes, gigabytes of memory.
- Line endings: `.gitattributes` keeps LF everywhere whatever the OS (as `.editorconfig`), never normalises binaries, and marks the lockfiles and the
  generated API files as generated, so GitHub collapses them in diffs.
- TypeScript: `tsconfig.json` is the browser app (suwgate's browser preset), `tsconfig.node.json` the code that runs in Node (the Vite
  and knip configs, the Playwright tests; its node preset). The app leaves out exactly the `*.e2e.ts` files the Node project checks.
  The browser preset's `types` already loads Vite's client types, so no file needs a `/// <reference>` line.
- pnpm: `pnpm-workspace.yaml` holds pnpm's settings (it reads them there, not from `package.json`): esbuild (via Vite) needs its
  postinstall for its platform binary, and approving it keeps installs non-interactive; `unrs-resolver` (from eslint-plugin-boundaries)
  gets its prebuilt binary as an optional package, so its fallback build is not needed. `minimumReleaseAgeExclude` lets a new release
  of the two shared kits, `@maniumek/suwgate` and `@maniumek/suwfrontkit`, in on its first day; every other package waits pnpm's day.
- The web image's nginx serves `/healthz` for the container's own liveness, independent of the API. `/api` is proxied through a
  variable so nginx looks the server's name up again every 10 s (a recreated server container gets a new address); with a variable and
  no URI in `proxy_pass` the request goes on unchanged, `/api` prefix included. The browser sees one origin, as behind the Vite proxy.
  Both images are built with the repository root as context: `docker build -f Suwstocks.Server/Dockerfile .`.
- In `compose.yaml` every value comes from the environment (`.env`, see `.env.example`) with a default, so a bare
  `docker compose --profile db up` works; leave the `db` profile out and point `ConnectionStrings__Default` at an external PostgreSQL.
  Every port is on the loopback (the database password is a development one), which suwgate's `compose-ports` guard keeps. The database's
  healthcheck asks over TCP, so the socket-only server a fresh volume first starts never counts as ready, and `suwgate dev db up` waits for it with `--wait`.
- CI pins every action, and suwgate's reusable gate workflow, by its commit; a step's name carries the version the commit is. The
  reusable workflow has no database service, so the gate job starts the database of `compose.yaml` in its command before the gate.
- VS Code recommends only the extensions of the tools this repository uses: C# Dev Kit, CSharpier, Prettier, ESLint, Tailwind CSS
  IntelliSense, Playwright, ShellCheck, EditorConfig, YAML, Containers and Just.

## Decisions the code relies on

Reasons that used to sit in comments and that no name or test can carry.

Server and gate:

- The OpenAPI build step starts the app only to read its routes, so start-up up to that point must not need a database.
- A server-test class starts one server, not one per test: xUnit creates the class anew for every test, and a server per test made
  the tests about five times slower. Each test still works on data of its own.
- The deletion guard (architecture/no-unused-types) gets `ServerApp` as an entry point, because the top-level `Program` that starts it has a
  generated `Main` the architecture reader does not see.

Web:

- A feature's HTTP calls live with the feature (`<feature>/api.ts`) as `dataOf(api.GET(…))` on suwfrontkit's client, typed by the
  `paths` of the generated `openapi.d.ts`, never a hand-written copy of a server model; `src/api/client.ts` makes that one client.
  A failure is suwfrontkit's `ApiError`, a refusal read by its `code` (typed by the contract's enum through `refusalReader`).
- The client calls the page's own origin: the Vite dev proxy and nginx both serve the API at `/api`, one origin for the browser.
  `API_PROXY_TARGET` points the e2e run's Vite at its own server.
- The look (Catppuccin Mocha, dark only, Inter) and the components (Button, Input, Label, Alert, Page…) come from `@maniumek/suwfrontkit`,
  pinned to an exact version: a change of the look is a pull request here, through this app's own tests. Desktop only, 16:9 and 21:9.
- Routes are wouter's (`<Switch>` of `<Route>`s, an unknown path redirected): small, hooks only, no loaders, which a client-only
  desktop tool does not need; the derived apps use it too.
- An error while rendering a screen shows suwfrontkit's `ErrorBoundary` (the error and Try again) in place of that screen, not a blank
  page. It is keyed by the path, so going to another screen clears it. `createRoot`'s `onCaughtError` and `onUncaughtError` log to the
  console with the component stack: the one place to plug in an error reporter later.
- A form sends through a `<form action>` with `useActionState`: Enter submits, the submit button is disabled while the action runs (no
  double sends), and a refusal (the screen's own check or the server's `detail`) comes back as the action's state, never thrown, so it
  shows in the form. React empties a form after its action, so the fields are uncontrolled with the state's text as `defaultValue`: a
  refused text stays, a saved one clears. What an action throws reaches the error boundary.
- A screen reads through TanStack Query (the kit's `createQueryClient`) and draws its reads with `ScreenState` of `src/screen/`:
  the shape of the screen while nothing is known (no spinner), one sentence when it is empty, what failed with "Spróbuj ponownie",
  and the last known state with the time it is from when the server stops answering. The cache keeps a screen's last state, so
  going back to it shows it at once. A new screen gets these by using it; the browser tests walk every screen of `SCREENS`.
- An open screen shows what changed elsewhere (Claude over MCP, the researcher) by reading its queries again every 3 seconds
  (`refetchInterval` of the one query client). One user on one machine: polling needs no server change and no connection to
  keep; server-sent events from the journal would win a few seconds for a change feed in the ontology. After an action the app
  invalidates every query, since an action may change any read.
- Every keyboard shortcut is one row of `SHORTCUTS` (`src/screen/shortcuts.ts`) for one screen or for every screen: a screen
  binds its rows with `listenToShortcuts`, whose type asks for a handler for each, the action shows its key with `KeyCap`, and the
  cheat sheet ("?") lists the rows of the open screen, so a key cannot work without being on the sheet.
- React Compiler memoizes the components at build time (`babel-plugin-react-compiler`, pinned exactly as its docs advise, in the Vite
  React plugin's Babel options; with `@vitejs/plugin-react` 6 it moves to `@rolldown/plugin-babel`). New code needs no `useMemo` or
  `useCallback`; existing ones stay, as React advises.
- Browser tests start their own server and web app on their own ports and an empty database (the gate's `e2e` step), so what runs by hand and its
  data stay untouched.

## How code is split

The server and the web grow by feature: everything that makes one feature work sits in one folder named in the users'
terms, not by technical kind. Wiring is explicit, so grep finds every route.

- A new capability starts as a new folder, or goes into the feature it belongs to, never into a shared bucket. Shared
  code is earned by the second feature that needs it, and is named after what it is, not after who uses it.
- A new folder arrives with its first code.
- Rules live in plain modules with a test beside them; screens only wire them.
- Records an endpoint sends or receives are a contract with the outside; a row from our own SQL is not. Keep them
  apart once they differ.
- A problem the caller can fix is a ProblemDetails whose `detail` says what to do.

## Areas (when a second product area appears)

Not used today: every part sits directly under `Suwstocks.Ontology/` in one flat order. Do not
introduce an area for the first product area — only when a second one arrives.

An area groups the features of one product area (orders beside billing). It is one entry
in the top order and has an order of its own inside. Steps, each with the test that proves it:

1. Move the feature folders of the existing area under `Suwstocks.Ontology/<Area>/` (a move only, in a
   change of its own); namespaces follow the folders (IDE0130 fails the build otherwise).
2. In `layers.json` put the areas on one level of the layers of `Suwstocks.Ontology` (`"Orders | Billing"`).
   Proof: architecture/layers fails for an area missing from the layers.
3. Areas never use each other: siblings on one level are forbidden edges.
   Proof: make `Billing` call `Orders` and see architecture/layers fail.
4. What both areas need moves down into a shared feature below the areas, and shared features never use an area (the same edges).
   The order of the features inside an area goes into `areas` of the `Suwstocks.Ontology` entry in `layers.json`
   (`"areas": { "Orders": ["Checkout", "Cart | Payment"] }`, optionally `"subFeatures": true` to keep a feature's sub-namespaces
   out of the feature and its siblings). Proof: make a feature of the area use one above it and see architecture/layers fail.
5. The server's `Api/` maps each area's routes in a method of its own, so grep finds them.
6. Web (phase 2): `src/<area>/<feature>/`, an `areaFeature` pattern in the `boundaries` rules of
   `eslint.config.js`, and an explicit policy for any edge between features of one area.
7. Add the area's folder to the map above in the same change.
