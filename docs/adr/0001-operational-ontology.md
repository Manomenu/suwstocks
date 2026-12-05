# 0001. An operational ontology: nouns, actions, and an application on top

Date: 2026-12-05. Status: accepted by the owner.

## Context

suwstocks keeps, per company, a living ontology of an investment thesis. Three parties change it: the owner, AI agents
that do the research, and Claude in a conversation. A review of proven practice (Palantir Foundry's Ontology, Wikidata's
statement model, Fowler on bitemporal history, event sourcing and CQRS, domain-driven design) was held against the first
draft. This record keeps what the owner accepted; the research notes themselves are disposable.

## Decisions

1. **The ontology has nouns and verbs.** Nouns: knowledge about a company, the thesis, threads. Verbs: a closed list of
   named actions. An action is the only way to change the ontology, for the UI, for agents and for Claude alike.
2. **The list of actions is closed but has no size limit.** There are as many actions as the product needs; a new one is
   added through the actions spec, never ad hoc.
3. **Every action leaves a log entry**: who, when, with which inputs, why, and what it changed. History shown anywhere in
   the product is this log, not a separate record.
4. **A fact is a slot plus observations.** The slot is the identity (company, metric, period) and exists once. An
   observation is a value claimed by a source, with the time it was recorded and a status (current, superseded,
   disputed). "Never collected twice" is guaranteed by the slot key, not by an agent behaving well.
5. **Two times on facts and judgements**: the period a value is about and the moment it was recorded, so the thesis can
   be read "as known then". Kept light: timestamps on records, no bitemporal query engine.
6. **Agents get a subset of the actions.** Actions reserved for the owner (accepting a proposal, changing the thesis,
   following or unfollowing a company) are refused to agents; a change of thesis content from an agent arrives as a
   proposal.
7. **A verdict is its own record linking an event to an assumption** (direction, reasoning, author). One event can
   support one assumption and weaken another.
8. **Model the real thing once.** A competitor is a link to another company record, described only as far as the thesis
   needs. A bet and an open option are one initiative at different stages of its life. Price is a time series; an
   unusual move is an event the system derives by a rule.
9. **Screens are not part of the ontology.** The application is built on top of it: it reads only from the ontology and
   changes it only through actions. State a screen would otherwise hide (what was read, when a company was last
   checked) is ontology data.
10. **One solution, two layers.** The ontology layer and the application layer live in one repository and one solution,
    with the boundary between them enforced by a check, not as separate projects or services.
11. **The ontology is a versioned schema.** Assumptions have stable identities (rewording keeps the history, replacing
    starts a new one); one glossary names things the same way in the UI, the code and the tools Claude sees; a breaking
    change of the schema comes with a migration.

## Mistakes others already made, to avoid

- **Action sprawl.** One action per field ("set threshold", "set horizon", "set state"). An action has the shape of a
  real operation: "review quarterly report" sets the states of all assumptions at once.
- **Treating "the same event" as never wrong.** Recognising that two documents describe one event will fail sometimes,
  so merging and splitting events are actions from day one.
- **Full event sourcing or CQRS.** Rebuilding state from a log adds complexity one user with 20 companies does not need.
  The action log is enough.
- **Modelling the screen or the table instead of the real thing.** A view in the ontology, a competitor as a text field,
  a version of a record as a separate record.
- **An oversized system.** Each part is added when the product needs it, not because a platform has it. Where a simple
  thing reaches the goal, the simple thing wins.

## Where each decision is promised

Product promises live in the specs under `docs/visual/spec/`: actions (1, 2, 3, 6, 9), company knowledge (4, 5, 8),
living thesis (11), thesis threads (7, 9). Decisions 10 and the mistakes list have no user-visible promise and live only
here.

## Sources

- Palantir Foundry docs: ontology overview, action types, action log, ontology best practices, anti-patterns, structural
  guidance, applications, Ontology MCP (palantir.com/docs/foundry).
- Wikibase data model primer (statements, references, ranks).
- Martin Fowler: Bitemporal History; Event Sourcing; CQRS.
