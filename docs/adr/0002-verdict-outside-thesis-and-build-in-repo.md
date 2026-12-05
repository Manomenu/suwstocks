# 0002. A verdict can point outside the thesis; the ontology layer is built in this repository

Date: 2026-12-05. Status: accepted by the owner. Refines decisions 6, 7 and 10 of
[0001](0001-operational-ontology.md); everything else in 0001 stands.

## Context

Walking through the threads diagram, the owner found a blind spot: an event was judged only against the assumptions of
the thesis, so anything the thesis did not anticipate ended as "noise for the thesis" unless it was a threat. An
important event nobody thought of is the most valuable signal, because it also says the thesis is incomplete.

The owner also asked whether the ontology layer should be a separate engine, in its own project, or an existing product.

## Decisions

1. **A verdict has three outcomes** (refines 0001, decision 7). It concerns an assumption (supports, weakens, unclear);
   or it is **important, outside the thesis**; or it is noise. A verdict stays its own record on an event; only the first
   outcome links it to an assumption.
2. **"Important, outside the thesis" is measured against the company's fundamentals**, not against the assumptions: the
   event changes a revenue engine, a competitor link or an initiative, or it undermines the thesis sentence. It covers
   opportunities as well as threats. When the product is unsure, it shows the event marked "uncertain".
3. **Such a verdict always creates a thesis-change proposal**, shown at the top of the reading list. The thesis itself
   still changes only when the owner accepts it.
4. **Claude may run an action reserved for the owner, on the owner's explicit command** (refines 0001, decision 6). The
   log entry says the owner did it through Claude. Agents working on their own still cannot.
5. **The ontology layer is built in this repository, as its own layer of the one solution** (confirms 0001, decision 10).
   Not a separate engine project, and not an existing product. A separate, reusable layer is extracted when a second
   product needs it, from what actually repeated.

## Why not an existing tool

Open-source projects with this shape exist (typed objects, named actions as the only write path, refusals with a
reason, a log, access for agents over MCP): operational-ontology, nano-onto, Ontos, ObjectStack. Checked on 2026-12-05
from their READMEs and repository data only; none was run.

- None provides the part that is this product's real work: slots with observations, a thesis with assumptions, verdicts.
- The generic part needed here is small: about 13 actions, a check of who may run each, and a log table.
- Each was weeks to months old with a handful of authors, and the core of the product would depend on it.

That others arrived at the same shape confirms the design. Two of their ideas are worth borrowing: actions described as
data, so the tools Claude sees are generated from them; and a "waiting for approval" state for proposals.

Revisit when one of these projects is mature and maintained, or when the generic part here grows past what the list
above describes.

## Where each decision is promised

Thesis threads spec (1, 2, 3: AC-thesis-threads-3, 7, 19), living thesis spec (3: AC-living-thesis-9), actions spec
(4: AC-ontology-actions-8). Decision 5 has no user-visible promise and lives only here.
