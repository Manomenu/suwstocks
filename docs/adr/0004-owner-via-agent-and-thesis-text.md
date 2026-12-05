# 0004. An actor for what the system does on the owner's behalf; the thesis is a short text

Date: 2026-12-05. Status: accepted by the owner. Refines the actors of [0003](0003-first-version-shape.md) and decision 2
of [0002](0002-verdict-outside-thesis-and-build-in-repo.md); everything else in them stands.

## Context

A verdict runs other actions inside its own transaction: "breaks" changes the assumption's state, "important, outside
the thesis" proposes a thesis change. Both inner actions belong to agents. When the owner gave the verdict, they ran
without an actor check and the journal wrote them under the owner's name, as if he had changed the state by hand.

The thesis was described as one sentence. Real theses the owner writes need a few sentences.

## Decisions

1. **A fifth actor, `owner-via-agent`** (refines 0003, "Actors"). It is an action the system carries out as a consequence
   of the owner's own decision. An action run inside another keeps its actor check: it runs under the outer actor, or
   under `owner-via-agent` when the owner ran the outer action and the inner one is not his. An action allows it by
   listing it among its actors (today: changing an assumption's state, proposing a thesis change). No door sends it:
   neither the screens, nor the HTTP API, nor Claude over MCP. The history says „w Twoim imieniu”.
2. **The thesis is a short text of at most 500 characters** (refines 0002, decision 2, "the thesis sentence"). It may
   have a few sentences, never an essay; a longer text is refused with a reason. The field keeps its name `sentence` in
   the API and the database, so the contract does not break.

## Why not otherwise

- Writing the inner action under `owner` hides that the owner did not do it himself; writing it under `agent` hides that
  it followed from his decision. Skipping the check let an action run for an actor it never allowed.
- Renaming the field to `text` would be a breaking change of the contract and a migration, for a word only code reads.

## Where each decision is promised

Actions spec (1: AC-ontology-actions-17), living thesis spec (2: AC-living-thesis-1).
