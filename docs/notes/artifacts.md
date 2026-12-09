# Published artifacts

Every visual page of this project that is published as a claude.ai artifact, with its local source. Read the local file
to learn the content; update the same artifact when a page changes, never publish a second one. The artifacts are
private to the owner.

Read in this order: the brief, the map, then the specs, one goal each, in the order the owner meets them. "Na później" is not
part of the first version.

| Page | What it is | Artifact | Local source |
| :- | :- | :- | :- |
| Praca od first principles | how the owner and the agent work on this product | https://claude.ai/artifact/CAeKzkvP6hrqGJPPaqQUJM | `docs/visual/plan/2026-12-05-first-principles-brief.html` |
| Mapa drogi | the goals in order, each an outcome for the owner, with its state (reached, in progress, next, later); not a task list. The coordinator updates it after each goal | https://claude.ai/artifact/Cfv2f8sXa2LgN7hAcR2r9U | `docs/visual/plan/2026-12-06-roadmap.html` |
| Mapa ontologii | the whole, knowledge, thesis, threads, actions, the application on top, and what is planned (quarterly results, company promises) | https://claude.ai/artifact/4LLY7g8i3pvGWnXaDFgX1e | `docs/visual/plan/2026-12-05-ontology-map.html` |
| Wiedza o spółce (spec) | goal: on the day a company is added you know from the research how it earns, what it costs, who runs it and who competes with it, every fact stored once with its source; the research run itself | https://claude.ai/artifact/EJJCL8JtvUXPVyM4A9RbqN | `docs/visual/spec/2026-12-05-company-knowledge.html` |
| Żywa teza spółki (spec) | goal: a thesis that can be proved wrong: a short text (at most 500 characters) and falsifiable assumptions | https://claude.ai/artifact/BXoUU3kWezVX5FFuA7cD17 | `docs/visual/spec/2026-12-05-living-thesis.html` |
| Wątki tezy (spec) | goal: every morning in a few minutes you know which assumptions moved and why: threads instead of news, verdicts, the morning run, the reading list, the company page and the price chart | https://claude.ai/artifact/T7LE3rQuz95bCDn5f42byP | `docs/visual/spec/2026-12-05-thesis-threads.html` |
| Teza z Claude'em (spec) | goal: you run the thesis and the knowledge in a conversation with Claude and the app shows the result: one closed list of named actions, Claude reads and changes the same ontology, connecting Claude Desktop | https://claude.ai/artifact/9MEWUrHFUVoJnoNbb5bpda | `docs/visual/spec/2026-12-08-thesis-with-claude.html` |
| Śledzone spółki (spec) | goal: you choose the companies the app monitors and reach any company in a few letters: the company field, the followed list, following and unfollowing, the official name | https://claude.ai/artifact/TjjfM4cd8Ev6QhgJ7bqgkX | `docs/visual/spec/2026-12-08-followed-companies.html` |
| Bliźniaki usług zewnętrznych (spec) | goal: tests and the local app never reach the network: the twins of OpenRouter, the SEC and Finnhub | https://claude.ai/artifact/DA6uNepzdgGRbyzowzYKDS | `docs/visual/spec/2026-12-05-service-twin.html` |
| Tryb debug (spec) | on the owner's machine only: a floating panel whose button researches the company again; the start asks about debug and emptying the database | https://claude.ai/artifact/S3SfNQvejkrkeinNhWk7c3 | `docs/visual/spec/2026-12-07-debug-mode.html` |
| Zapowiedzi spółki (spec, draft) | what the company promised about its future (guidance, management programmes with a deadline), with source, date said and deadline, each pointing to a slot or an initiative stage that settles it; a promise is an option for a thesis, never required | https://claude.ai/artifact/M2eb36zgApMihan8ZqAnSs | `docs/draft/spec/2026-12-08-company-promises.html` |
| Log pracy Claude'a i badacza (spec) | a line in a log database of its own for every tool Claude calls and every step of the researcher, with its cost in dollars, queried by Claude with any read-only SQL; no screen | https://claude.ai/artifact/Q8ViHmQNHzb5jYzLPiHhRJ | `docs/visual/spec/2026-12-07-work-trace.html` |
| Newsy bez wydawania pieniędzy | free news sources compared for one user, the choice of Finnhub's free plan, and the researcher's fixed list of questions | https://claude.ai/artifact/HHLcWtxY3QWLk2hm4eb1wq | `docs/visual/plan/2026-12-06-news-sources.html` |
| Relacje między spółkami | how a fact about two companies is stored once in the knowledge, where the researcher puts a finding about a competitor, and what the owner settled | https://claude.ai/artifact/XUjC7VFQFjYwn4st7cvHGf | `docs/visual/plan/2026-12-06-company-relations.html` |
| Teza i wiedza od first principles | why the thesis frame already holds a thesis built from first principles, and what the knowledge lacked for a cost thesis (a unit per revenue engine, cost lines, operating margin, what an engine or cost depends on, initiatives inside the business), so a revenue, a cost and an external-factor thesis can each be built; the owner chose that on 2026-12-07 | https://claude.ai/artifact/PANax2FXmNsYGAXJJTiwe7 | `docs/visual/plan/2026-12-07-thesis-from-first-principles.html` |
| Na później | ideas kept for later: cost observability in dollars (high priority), history backfill, the market's view against the thesis, the XTB portfolio view, quality tests on a real model within a spending limit, a thorough company research designed from first principles, quarterly monitoring (before and after earnings, with an earnings calendar), e-mail on a thesis change, tidying the knowledge (merging what was recorded twice), searching the knowledge by meaning, a cheaper daily research (turning questions and web search on and off), a broken assumption during the day, a counter of reading time, a hierarchy of sources, a quiet day that calls no model, prompt caching for an expensive model, the macro and sector context a thesis depends on (and where a general fact such as a commodity forecast lives), keeping the knowledge fresh, decision days instead of decisions at an event | https://claude.ai/artifact/9wedyhVZmgoUgckS61VKmX | `docs/visual/plan/2026-12-05-later-ideas.html` |

The interface and the actions are not specs of their own: each criterion lives in the spec of the goal it serves (the owner's decision of 2026-12-08). The first version and the daily signals are built (ADR 0003).

Related, not artifacts: the accepted design decisions in `docs/adr/0001-operational-ontology.md` and
`docs/adr/0002-verdict-outside-thesis-and-build-in-repo.md`, the owner's brief in
`docs/notes/product-brief.md`, the interface vocabulary in `docs/notes/ui-vocabulary.md`.
