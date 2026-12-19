# 0010. The researcher runs on a capable model; two reasons that rested on one user are replaced

Date: 2026-12-19. Status: accepted by the owner (the audit of assumptions in the specs, 2026-12-19). Supersedes in
[0003](0003-first-version-shape.md) the words "on a cheap model reached through OpenRouter, so daily research does not
cost Claude's tokens", and in [0001](0001-operational-ontology.md) the reason given for refusing full event sourcing
("one user with 20 companies does not need"); everything else in both stands.

## Context

0003 put the researcher on a cheap model to save money. On 2026-12-13 the owner decided the product is built for very
capable models and a cheap model only checks that the mechanics work (the principle "Built for very capable models" in
`docs/notes/product-principles.md`). 0001 refused event sourcing because of one user with 20 companies; by
[0006](0006-one-company-knowledge-for-all-users.md) the product has many users, so that reason no longer holds, while the
refusal itself still does.

## Choice

1. **The researcher runs on a capable model.** Its quality is judged on a frontier model; a cheaper model is a setting for
   tests of the mechanics, never the target. What it may spend is the owner's budget in dollars, not the price of a model.
2. **No full event sourcing, for a reason that does not depend on the number of users.** No feature has to rebuild past
   state from the log: the state on a given day comes from the dates of observations and events (a read "as of" a day,
   used by the replay of [0007](0007-every-process-runs-on-a-given-day.md)), and the action log says who changed what and
   why. Revisit when a feature has to rebuild a state those dates do not hold.

## Consequences

Nothing in the code changes: the researcher already takes the model from configuration and the action log already
exists. Specs that repeated the old reasons say the new ones.
