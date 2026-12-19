# suwstocks

A system that keeps a living investment-thesis ontology per company: find the thesis, then monitor it as threads, signal
over noise. The owner is the first user. The repository is set up from the solid .NET app template; each spec describes one goal of the owner.

Rules for anyone — human or AI agent — changing this repository. `CLAUDE.md` only points here;
this file is the one to edit. Commands, hooks and worktrees: [docs/development.md](docs/development.md). Not built yet: [TODO.md](TODO.md).

Read @AGENTS.shared.md first: the rules every repository of the stack shares. This file adds this repository's own and wins where it says otherwise.

## Start here

- `docs/notes/artifacts.md`: every published page (brief, ontology map, specs) with its artifact link and local source, in reading order.
- `docs/adr/0001-operational-ontology.md`: the accepted design decisions and the mistakes to avoid; `docs/adr/0002-verdict-outside-thesis-and-build-in-repo.md`: what 0001 got refined by; read both.
- `docs/adr/0003-first-version-shape.md`: what the first version builds, the layers, the action registry and its three doors.
- `docs/adr/0004-owner-via-agent-and-thesis-text.md`: the actor `owner-via-agent` and the thesis as a short text; refines 0002 and 0003.
- `docs/notes/product-principles.md`: what the product is built from; the review of the ship flow refuses a change that breaks one.
- `docs/notes/product-brief.md`: the owner's description of the product; `docs/notes/ui-vocabulary.md`: the qualities the interface must have; `docs/notes/owner-preferences.md`: the owner's own style and limits the product is tailored to, where a new one is written down.
- `docs/visual/plan/2026-12-05-later-ideas.html` ("Na później"): ideas kept for after the first version; add to that
  page and republish its artifact, do not spec them early.

## The ontology map is always current

The ontology map (`docs/visual/plan/2026-12-05-ontology-map.html`, artifact in `docs/notes/artifacts.md`) is where the
owner checks the structure. Any change to the ontology (spec, ADR, schema, actions) updates it and republishes the same
artifact in the same change; a later idea goes on its "planned" diagram, without a spec. A node is just its name, an
edge a few words (longer ends in "…"); the rest goes as points into the `node-notes` table under the diagram.

## Where things live

- `docs/draft/spec/`: the specs written ahead of their features. A spec moves to `docs/visual/spec/` when its feature is
  built, together with the tests that guard its criteria; the gate reads only that folder.
- `docs/visual/plan/`: the first-principles brief (`2026-12-05-first-principles-brief.html`, the repository's own copy of the method
  every decision of approach follows, so no rule depends on an outside page), the roadmap, the ontology map, "Na później" and the pages of research and decisions.
- `docs/adr/`: decisions that span features; never edited, superseded by a new file.

## Commands

- For the owner: `just tmux-dev start` starts the app and `just tmux-dev stop` stops it (`tmux-dev/`). He builds, edits and verifies
  nothing by hand, so the `justfile` holds only his start and the recipes the gate or an agent needs; agents call
  `suwgate` (`Suwstocks.Web/node_modules/.bin/suwgate`) directly, configured in `suwgate.yml`: [docs/development.md](docs/development.md).
- `suwgate step e2e -- --headed` when you want to watch a flow before shipping; ship runs the changed e2e tests and CI all of them, against a fresh database of their own.
- A video or a picture for a page the owner reads (a PR proof, a recap): `just record` and `just screenshot`, the project's own tools for the app
  running locally. Both are built from blocks, one action on the page each; their `--help` explains the idea, lists the blocks and says how to
  add one. What they make is not a test and proves nothing to the gate: it only goes into a page. Never record or shoot with a script of your own.

## Rules

- A number or a rule in the code that shapes what the product shows or what the researcher does (a window, a threshold, a limit, a rule in a prompt) is named in a spec, an ADR or `docs/notes/owner-preferences.md`, with its reason written there, citing an external source (a paper, a dataset) where it helps but never one of our own research pages, which are ephemeral; a purely technical value (a timeout, a retry) is not in scope. Each `/suwgate:garden` run lists the ones it finds unbacked, at most ten, each with a proposal: write down the backing, ask the owner, or remove it; it changes none of them itself. Each run also audits the specs, ADRs and notes against the first-principles brief: a goal that is a tool, an assumption or an inherited limit (a vendor's, a habit's, a price's) shown as a fact, a requirement whose author or reason is missing or that an agent wrote and the owner never approved, a reason that no longer holds, a decision never tried small. It lists at most ten findings for the owner, each with its place, the quote and a proposal, and changes none of them itself.
- This app holds only its wiring, its own config and its feature code. What every app needs (the gate and the .NET guards, the server
  defaults and the database, the look and the components) comes from the shared packages: npm `@maniumek/suwgate` and `@maniumek/suwfrontkit`,
  NuGet `Suwgate.*` and `Suwbackkit.*`. A fix or a missing piece goes to that package, never as a copy here.
- Take from suwgate everything that fits this repository: its profiles, guards and guard sets, hooks, the dev stack, the CI workflow, the
  dashboard, and what each new version brings. Take nothing by force and nothing for later: no profile, guard set, step or setting that has
  nothing to check here today. A repository modelled on this one follows the same rule.
- A closed set of string values in a record the API sends (`contract/openapi.json`) (a kind, a reason, the name of an event) is an enum in the contract,
  never a plain string, so a consumer generates it with the types and learns of a new value from the contract, not from a copy.
- An agent that makes something temporary outside its worktree (a database for a recording, a container, a stack on another
  port) removes it before its task ends, and says so in one line; what the gate and the dev stack make and clean up themselves
  is theirs.
- An external service's address comes only from configuration, and tests talk to its twin, never the network: [docs/architecture.md, "External services and their twins"](docs/architecture.md#external-services-and-their-twins).
- The local environment is as close to the deployed one as it can be: the same server and doors, the same way in, every address from
  configuration. Where they must differ because of a fixed point outside this repository (Claude reaches a connector from Anthropic's
  cloud, so an app on localhost needs a bridge), the difference is the smallest one possible and the spec names it and its reason.
- Names: the users' language here is English, so domain words in code, the API and the database are English. Every text the
  owner reads in the interface is English and comes from the web app's one typed dictionary, never from a literal in a component
  (a lint rule refuses one): another language is another dictionary of its type ([ADR 0009](docs/adr/0009-english-interface-languages-by-dictionary.md)).
- An error or a refusal says in the user's words what happened and what he can do, never a vendor, service, setting or file;
  the cause goes to the server log, and a unit test of the dictionary refuses the technical words it knows.

## Specs

The kinds of guardrail come with the profiles of `suwgate.yml`; `boundaryOnly` there fails a unit test that names a criterion id.
A criterion of the product is guarded by an end-to-end test (a browser test of `Suwstocks.Web/e2e/`), the owner's decision: he does not
read code, so the proof of a criterion is the behaviour a user sees. A promise that no end-to-end test
can hold is handled in this order. First reword it into behaviour a user can see, and test that. A rule about structure
(only actions write) is held by a guard of the gate. A promise about what a model writes (a proposal follows from
fundamentals, no advice to buy or sell) is held by a quality test: an evaluation on a real model, run on request, outside the gate. The gate and CI
never call a model and never spend tokens; they talk to twins.
What still has no guard goes into the same spec, outside the acceptance criteria and without an id, in a section that
names for each promise the guard it waits for: a visible debt, never loose prose. A sentence that is only a reason
belongs to the spec's "why", not to its promises. Unit tests are welcome for logic, without a criterion id.

## Review

How a change reaches `master` here:

1. Every change of the product is built on its own branch and shipped with `/suwgate:ship`: the gate, the pull request,
   CI watched until green and a red run fixed, the review by a separate agent, and the PR proof with screenshots or a
   recording.
2. A pull request that has a PR proof waits for the owner: the agent posts the link to the proof and merges only after
   the owner said he agrees with it. The owner never has to click the merge himself. Nothing is merged unseen.
3. Fixes merge without a PR proof. A change with nothing to show (a refactor, docs, configuration, a fix of the dev tools) the agent merges itself once CI is green, and says so in one line.
4. A change that stands on an unmerged one is built on that change's branch, so work does not wait for the owner's
   reading; its pull request follows in order.
5. What the owner settles in conversation about the specs, the map and the notes goes in directly, without a proof.

The always-careful list: login and permissions, payments, data migrations, code without characterization tests. A change
that touches it is a pull request of its own, never mixed with other work, and merges like any other.

