# TODO

- Run the conformance suites of the twins against the real OpenRouter and the real SEC once the owner has a key and his
  contact line (docs/development.md, "The real outside services"): they were written from the docs and never ran there.
- Run the Tiingo conformance suite against the real Tiingo once the owner has a free key: its error statuses (401, 404, 429)
  are not in Tiingo's docs and were assumed.
- The chart of the price with the thesis changes and threads on it (spec "Wątki tezy", the waiting promises about the chart):
  it needs a year of price history, which the unusual-move check does not read.
- Drop the columns `state_change` and `state_before` of `verdicts`: since a verdict no longer changes an assumption's state
  nothing writes or reads them. A data migration, so a pull request of its own (the always-careful list).
