# Product principles

What the product is built from. A change that breaks one is refused in the review of the ship flow, and the reviewer names the
principle it breaks. Each one has its goal and one change it refuses; a principle without such an example is a slogan and does not
belong here. A principle a guard or a test can hold moves there and leaves this list; one nobody has named for long is removed by the
weekly gardening.

Each one also names its source: the owner's decision with its date, a measurement or an outside document. A fixed rule lives
in the spec that needs it; it comes here, or to `owner-preferences.md`, an ADR or `AGENTS.md`, only when a second spec needs it,
and from then on a spec links to it instead of repeating it. The gate refuses a fixed rule in a built spec whose source is
neither a link nor a dated decision.

- **The real limit is dollars.** Goal: the owner decides what knowing a company is worth. Every piece of work a model does (the first
  research of a company, the daily monitoring) has a budget in dollars, counted from the cost the model's provider reports; the
  budget is a threshold after which the model may only record and finish, and the trace records how far a run went over.
  Refuses: a limit counted in turns, calls or tokens as a stand-in for cost, a worst-case reserve that keeps the model from working,
  and model work with no budget at all. Source: the owner's decisions, 2026-12-08 (a budget in dollars) and 2026-12-09 (a threshold, not a ceiling).

- **Built for very capable models.** Goal: the product gets better as models do, instead of being shaped around what a weaker
  model cannot do. Prompts, tools and limits assume a frontier model. A cheaper model (DeepSeek through OpenRouter) only checks,
  cheaply, that the flow works end to end; the quality of the product is never judged or tuned on it. Refuses: a guardrail, a
  preset or a prompt rule added because a weaker model needed it. Source: the owner's decision, 2026-12-13.

- **Enforce by structure, not by prose.** Goal: a rule the product depends on holds without trusting the model. What the researcher must do is held by the
  server: a refusal, a required field, a tool that is not offered. Refuses: a sentence added to a prompt that asks the model to behave,
  where the server could refuse or the tool could say what it takes before the mistake is made. Source: the owner's decision, 2026-12-08.
- **Freedom inside the goal.** Goal: the researcher reaches the goal cheaper and better by choosing its own way. The server guards
  only the goal's invariants (the budget, every required fact recorded or named as missing, nothing written but through an action);
  how many searches, reads or steps, and in what order, is the model's choice. By analogy only, since it measured coding agents, not research:
  Microsoft's Freehand harness (December 2026, one tool,
  a short prompt, few guardrails) beat the vendors' own harnesses on frontier models at about half the cost; the evidence for
  the researcher itself is its quality measurement (`just quality-researcher`), so a guardrail earns its place by a
  measured run on a capable model, not by a guess. Refuses: a cap on
  searches per step, on turns or on reads, a fixed sequence of phases, and a prompt rule about strategy, where the goal's invariant
  already holds. Source: the owner's decision, 2026-12-09.
- **Attention saved is the measure.** Goal: few minutes a day per followed company, so the measure fits any
  investor whatever the number of companies he follows; it is the time until the list is empty, never time spent in the app. Refuses: an entry, a screen or a number that adds
  reading without a decision of the owner behind it, such as raw news shown to him. Source: the owner's product brief, 2026-12-05; measured per company, the owner's decision, 2026-12-19.
- **The product does not advise.** Goal: the decision stays the owner's. It sorts signal from noise against the thesis and shows
  facts. Refuses: any text that says what to do with the shares ("undervalued", "a good moment", "sell"). Source: the owner's product brief, 2026-12-05.
- **Impact is a change in the investor, not traffic.** Goal: the people who use suwstocks hold theses, know their process and
  know when they would exit; the owner learns it from an interview before and after about their last decision, a thesis with an
  exit signal, and whether they come back unprompted. Refuses: a measure of visits, clicks or time in the app, and a feature
  whose only purpose is to bring people back without a decision behind it. Source: the owner's decision, 2026-12-12.
- **Knowledge of a company is shared, a thesis is private.** Goal: what is known about a company grows with every user who
  follows it, so a copy of the code does not have it. Refuses: a per-user copy of a company's fact, and any view of another
  user's thesis. Source: the owner's decision, 2026-12-12; ADR 0006.
- **The product does not show what others think or do.** Goal: the reasons behind a thesis stay the investor's own; imitating
  near models is how people buy because others buy (René Girard, mimetic desire). Refuses: "N investors follow this", a
  popularity ranking, another user's verdict or thesis. Source: the owner's decision, 2026-12-12.
- **The reader sees evidence, not our doubt.** Goal: he trusts what he reads without checking it himself. Every fact
  shows the quotes from its source that back it; how sure we are (how many independent researches confirm it) stays ours
  (ADR 0006). Refuses: a fact shown with only a link, and a mark of our own confidence on what he reads. Source: the owner's decision, 2026-12-12; ADR 0006.
- **The owner starts the first research, the rest runs by itself.** Goal: money goes only to a company he wants to know,
  and after that knowing it costs him no attention. Adding a company only computes the free red flags; the first, paid
  research starts when he asks for it, and every research after it starts on its own: after the first thesis is accepted and
  every morning. Refuses: research started by adding a company, and a button in the product that runs research again.
  Source: the owner's decisions, 2026-12-06 and 2026-12-10; ADR 0008.
- **One edition in the morning.** Goal: the owner reads once a day and is not pulled back in between. New entries arrive in
  the morning run; during the day an entry appears only as the result of his own decision. Refuses: a notification or a new
  entry during the day that no decision of his caused. Source: the owner's decision, written down 2026-12-08; on 2026-12-19
  he kept it without the exception of his first rule (a broken assumption at once), which waits in "Na później".
- **What can be computed is computed by code.** Goal: a number the owner reads is the same every time it is read and costs
  nothing. A number that a filing's data give or a rule can compute (the capital figures in XBRL, a red flag, an assumption's
  numeric threshold) is taken or checked by code, for $0; the model is left what no table gives: who pays, the offering, the
  competitors, the management, a judgement in words. Refuses: asking the model for a number the data already hold, and a
  model run to check what a comparison of two numbers settles. Source: the owner's decisions, 2026-12-07 (capital from SEC
  data), 2026-12-10 (red flags without a model) and 2026-12-19 (a principle of the product).
- **Every fact is recorded once.** Goal: one answer to "what do we know and from where". Views only show it. Refuses: a second place
  that keeps its own copy or its own version of a fact. Source: ADR 0001, decision 4, accepted by the owner, 2026-12-05.
