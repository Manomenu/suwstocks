# suwstocks

A system that keeps a living investment-thesis ontology per company: find the thesis, then monitor it as threads, signal
over noise. Concept stage: specs are drafts, no code yet. The owner is the first user.

## Start here

- `docs/notes/artifacts.md`: every published page (brief, ontology map, four specs) with its artifact link and local
  source, in reading order.
- `docs/adr/0001-operational-ontology.md`: the accepted design decisions and the mistakes to avoid.
- `docs/adr/0002-verdict-outside-thesis-and-build-in-repo.md`: what 0001 got refined by; read both.
- `docs/notes/product-brief.md`: the owner's description of the product.
- `docs/notes/ui-vocabulary.md`: the qualities the interface must have.
- `docs/visual/plan/2026-12-05-later-ideas.html` ("Na później"): ideas kept for after the first version; add to that
  page and republish its artifact, do not spec them early.

## The ontology map is always current

The ontology map (`docs/visual/plan/2026-12-05-ontology-map.html`, artifact in `docs/notes/artifacts.md`) is the page the
owner checks the structure against: whether it still makes sense and whether he is getting lost. Any change to the
ontology (a spec, an ADR, the schema or the actions in code) updates the map and republishes the same artifact in the
same change. A change that leaves the map out of date is not finished.

## Where things live

- `docs/visual/spec/`: the living specs, one per feature.
- `docs/visual/plan/`: the first-principles brief and the ontology map.
- `docs/adr/`: decisions that span features; never edited, superseded by a new file.
