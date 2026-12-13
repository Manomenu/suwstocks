# Product principles

What the product is built from. A change that breaks one is refused in the review of the ship flow, and the reviewer names the
principle it breaks. Each one has its goal and one change it refuses; a principle without such an example is a slogan and does not
belong here. A principle a guard or a test can hold moves there and leaves this list; one nobody has named for long is removed by the
weekly gardening.

- **The real limit is dollars.** Goal: the owner decides what knowing a company is worth. Every piece of work a model does (the first
  research of a company, the daily monitoring) has a budget in dollars, counted from the cost the model's provider reports; the
  budget is a threshold after which the model may only record and finish, and the trace records how far a run went over.
  Refuses: a limit counted in turns, calls or tokens as a stand-in for cost, a worst-case reserve that keeps the model from working,
  and model work with no budget at all.

- **Built for very capable models.** Goal: the product gets better as models do, instead of being shaped around what a weaker
  model cannot do. Prompts, tools and limits assume a frontier model. A cheaper model (DeepSeek through OpenRouter) only checks,
  cheaply, that the flow works end to end; the quality of the product is never judged or tuned on it. Refuses: a guardrail, a
  preset or a prompt rule added because a weaker model needed it.

- **Enforce by structure, not by prose.** Goal: a rule the product depends on holds without trusting the model. What the researcher must do is held by the
  server: a refusal, a required field, a tool that is not offered. Refuses: a sentence added to a prompt that asks the model to behave,
  where the server could refuse or the tool could say what it takes before the mistake is made.
- **Freedom inside the goal.** Goal: the researcher reaches the goal cheaper and better by choosing its own way. The server guards
  only the goal's invariants (the budget, every required fact recorded or named as missing, nothing written but through an action);
  how many searches, reads or steps, and in what order, is the model's choice. Microsoft's Freehand harness (December 2026, one tool,
  a short prompt, few guardrails) beat the vendors' own harnesses on frontier models at about half the cost, so a guardrail earns its place by a
  measured run on a capable model, not by a guess. Refuses: a cap on
  searches per step, on turns or on reads, a fixed sequence of phases, and a prompt rule about strategy, where the goal's invariant
  already holds.
- **Attention saved is the measure.** Goal: minutes a day for twenty companies. Refuses: an entry, a screen or a number that adds
  reading without a decision of the owner behind it, such as raw news shown to him.
- **The product does not advise.** Goal: the decision stays the owner's. It sorts signal from noise against the thesis and shows
  facts. Refuses: any text that says what to do with the shares ("undervalued", "a good moment", "sell").
- **Impact is a change in the investor, not traffic.** Goal: the people who use suwstocks hold theses, know their process and
  know when they would exit; the owner learns it from an interview before and after about their last decision, a thesis with an
  exit signal, and whether they come back unprompted. Refuses: a measure of visits, clicks or time in the app, and a feature
  whose only purpose is to bring people back without a decision behind it.
- **Knowledge of a company is shared, a thesis is private.** Goal: what is known about a company grows with every user who
  follows it, so a copy of the code does not have it. Refuses: a per-user copy of a company's fact, and any view of another
  user's thesis.
- **The product does not show what others think or do.** Goal: the reasons behind a thesis stay the investor's own; imitating
  near models is how people buy because others buy (René Girard, mimetic desire). Refuses: "N investors follow this", a
  popularity ranking, another user's verdict or thesis.
- **The reader sees evidence, not our doubt.** Goal: he trusts what he reads without checking it himself. Every fact
  shows the quotes from its source that back it; how sure we are (how many independent researches confirm it) stays ours
  (ADR 0006). Refuses: a fact shown with only a link, and a mark of our own confidence on what he reads.
- **Every fact is recorded once.** Goal: one answer to "what do we know and from where". Views only show it. Refuses: a second place
  that keeps its own copy or its own version of a fact.
