# The owner's preferences

suwstocks serves many investors (the owner's decision, 2026-12-12); while it is built, its first user is its owner. This
file names his own choices: his style, his limits and his decisions about what to track. A rule that exists only because
of one of them says so where it appears (a spec, the interface: "Twoja decyzja") and points here; a rule that holds for
every investor goes to `product-principles.md`.
A new preference goes here the day the owner states it, with that date.

## Style

- Long-term investor: a position is held for 2, 5 or 10 years, never less than 2. Research and signals are judged on
  that horizon; short-term effects (days, months) are left out, and the most recent decade of evidence counts most. (2026-12-09)
- No microcaps: a company below the 20th percentile of NYSE market caps is not tracked (data are poor, control is
  weaker, analysts few; the line Fama and French draw, "Dissecting Anomalies", Journal of Finance 2008). The line is computed, not a fixed amount, so it never needs updating. (2026-12-10)
- The product does not impose this style (owner's decision 2026-12-12: suwstocks serves many investors). The microcap
  condition is his own filter, not a screen of the product; it comes back only as a style each user sets for
  himself, once there are many accounts ("Na później"). The red flags of the product are only those that hold for every
  long-term investor.
- No growth filter (dropped 2026-12-17). Growing revenue and rising forecasts would have turned AMD away in January
  2016 (revenue down 28%, a loss forecast) before the turnaround that the numbers did not yet show, so the filter
  does not do what it was meant to.

## Scope

- About 20 companies at a time today, US first; the Warsaw exchange later. (product brief, 2026-12-05) The 20 is a rule of
  thumb about diversification, not a limit of the product: the number of companies is each investor's own, and every
  measure and budget is per company. (2026-12-19)
- The interface and what the models write are in English only; Polish waits in "Na później". The program is built for
  several languages with one available ([ADR 0009](../adr/0009-english-interface-languages-by-dictionary.md)). His decision, 2026-12-13.
- For his own use and about five friends who invest, free of charge, for now. While it is built, the integrations stay on
  his personal licences (such as a free data key); he fits the sources and their licences to the use when he deploys it. (2026-12-10, 2026-12-12)
- Earnings call transcripts come from one source, Alpha Vantage on his free key, because it costs nothing on a personal
  licence (his decision, 2026-12-10). Its 25 requests a day, for personal use only, shared by every company the research
  reads, are the vendor's limit of its free plan, an inherited limit, not a fact about transcripts. It stops being enough
  on a day when more of his companies report than requests remain, or when the product is used beyond his personal
  licence. An option nobody uses, not tried yet: the company's own free recording of the call, transcribed by us.
- Monitoring budget about 6 PLN (about 1.5 USD) a month per company (120 PLN for his 20); first research is a separate yearly pool. (written down 2026-12-10, per company 2026-12-19)

## Windows and rules he approved as proposed (2026-12-19)

An agent proposed each of these; the owner kept it with its reason on 2026-12-19, so it is his decision. None was measured:
each comes back when a measurement shows it is wrong.

- The facts with one source document are reviewed once a month ([ADR 0006](../adr/0006-one-company-knowledge-for-all-users.md),
  [ADR 0011](../adr/0011-a-confirmation-is-another-source-document.md)): the review's cost grows with the facts, and a month is
  enough until someone shows it is too rare.
- A company listed for less than a year measures its usual swing from 60 sessions: with fewer than about three months of
  prices the deviation jumps from one day to the next.
- The first research after the first thesis looks back a year (it was 90 days): the thesis starts with the whole cycle of
  reports, the same as the four quarters of promises, and not from too little context; older stories that still matter are
  found too.
- Insider trades (Form 4) of the last month in every research: research runs every morning, so a month covers gaps, and older
  trades are already recorded.
- Promises of the last four quarters: a year holds a whole cycle of yearly and quarterly forecasts.
- One edition in the morning has no exception for a broken assumption: the exception of his first rule waits in "Na później".
- The app's own back and forward arrows stay: it runs in Claude Desktop, which has no browser buttons, and without them you
  cannot return from a competitor to the company.
- The last state stays on screen with "No connection": when the server is down you see yesterday's edition, not an empty screen.

## Not tailored on purpose

- Whatever the style, the product does not advise: the principle in `product-principles.md`.
- Relative valuation against a sector is left for later: it is sector-specific and a large topic.
