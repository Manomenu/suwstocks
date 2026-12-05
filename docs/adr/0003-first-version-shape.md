# 0003: The shape of the first version

Date: 2026-12-05. Builds on 0001 and 0002; supersedes nothing.

## Context

The four specs describe the whole product. The owner needs a first version he can use, and he does not read code, so the
structure has to keep itself honest: the gate, not a reviewer, stops a change that goes around the ontology.

## The choice

**What the first version does.** It runs the thesis of one company end to end, with two layers of AI that never mix.
The product's own researcher fills the knowledge: an agent inside the server that reads the company's filings and
records observations and events through the actions, on a cheap model reached through OpenRouter, so daily research
does not cost Claude's tokens; the model is a setting and gets replaced by a better one when the product proves itself.
Claude, in conversation with the owner beside the open app, builds the thesis with him over MCP, runs the owner's
actions on his word, and corrects knowledge the two of them disagree with, so the owner never has to dig in the
ontology by hand. Events get verdicts and become threads, and the owner reads the reading list and the company page.
Research starts when the owner asks for it (on the screen or through Claude). Left for the next version: the run every
morning without anyone asking, the price data with its chart and the unusual-move trigger; they call the same actions.

**The researcher is one agent with a short loop, not a swarm yet.** One run takes a company, reads its primary sources
(the SEC filings, since the first version covers US-listed companies), and fills the slots of the fundamentals with a
source on each. More agents come when one run is measurably too slow or too weak, each as another caller of the same
actions. Every outside service (OpenRouter, the SEC) has its address in configuration and a twin for the tests.

**Two projects, so the compiler holds the boundary.** `Suwstocks.Ontology` is the ontology: the layers
`Threads` → `Thesis` → `Knowledge` → `Companies` → `Actions`, the database schema and its migrations. A part reads the
parts below it and never the ones above (`layers.json`). `Suwstocks.Server` is everything that stands on it: `Api` (the
HTTP door the screens use), `Mcp` (Claude's door) and `Research` (the researcher). The server references the ontology
and sees only what the ontology makes public: the actions, the registry and the queries. The stores and everything that
writes are internal to the ontology, so no door and no agent can change a table except by running an action; that is a
compile error, not a rule someone has to remember. The web app stands outside both and talks to the `Api` only.

**When code becomes a project of its own.** A project gives three things a folder does not: the compiler holds who
sees what and who depends on whom; the code runs or ships separately; the code has dependencies the rest must not get.
Where none of the three is needed, a folder with its layer in `layers.json` is enough. By that measure: the ontology is
a project (the first reason); the twins of outside services become one with the researcher (the second: a process of
their own that never ships); the researcher and the MCP door stay layers of the server, because they run in its process
and can change the ontology only through actions anyway. The researcher becomes a project when the morning run is a
process of its own.

**An action is one class** in the part it changes: a name (English, kebab case, such as `record-observation`), a typed
input, the actors allowed to run it, its conditions, and what it changes. The `Actions` layer owns what they share: the
actor, the refusal, the journal and the one pipeline that runs an action in a single database transaction together with
its journal entry. A refused action changes nothing, writes no entry and returns its reason as a value of an enum.
Nothing else writes to the ontology's tables.

**One registry, three doors.** Every action is registered once. From that registry come the HTTP endpoints
(`POST /api/actions/<name>`, typed in the contract), the tools Claude gets over MCP (`/mcp` of the same server), and the
list a test walks. A new action therefore appears at every door or fails the build; no door has an action of its own.
Reading works the same way: an MCP read tool calls the query the screen's `GET` endpoint calls.

**Actors.** `owner` (the screens), `agent`, `claude`, `owner-via-claude`. The first version runs on the owner's machine
without a login: the HTTP API acts as the owner unless the caller names itself an agent, and the MCP door acts as Claude.
The researcher inside the server acts as `agent`. Claude has the agent's actions too, as the layer that
corrects knowledge and verdicts in conversation; an owner-only action it runs only with the
explicit flag that the owner asked for it, and the journal then says `owner-via-claude`. Before the app is reachable
from outside the machine, actors get credentials; that is a decision for then.

**The journal is the history.** One table, one row per executed action: who, when, which action, what it concerned
(company, and the assumption, thread, slot or event where there is one), what changed in words, and why. The history of
a thesis, an assumption or a thread is a query over it. State is never rebuilt from it (0001).

**Polish on the screen, English in the code.** Every text the owner reads comes from one typed dictionary of the web
app, Polish today; a second language is a second dictionary of the same type. Text written by Claude into the ontology
(a thesis, a thread's summary) is stored as written, in Polish.

**The template's example goes.** Notes and the Slack twin were the pattern; the first version replaces them with its
own features and the twins of its own outside services.

## Why not otherwise

- An endpoint per screen that writes what the screen needs: three doors drift apart and the journal has holes (0001, mistake 1).
- MCP as a separate process with its own data access: a second way into the tables.
- The ontology as folders of the server project: the boundary would be a guard's rule; as a project it is the compiler's.
- The ontology as a separate repository or package: nothing else uses it yet (0002); a project is one move away from that.
- A translation library now: one language and one user do not need it; the typed dictionary keeps the door open.

## Consequences

The specs of knowledge, thesis and actions can be fully built and move to `docs/visual/spec/` with a browser test per
criterion. The spec of threads stays a draft until the morning agent and the price data exist; what the first version
builds of it is tested without criterion ids.
