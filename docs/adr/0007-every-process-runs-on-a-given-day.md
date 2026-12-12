# 0007. Every process runs on a given day: its clock and the data known that day

Date: 2026-12-12. Status: accepted by the owner. Built for: the roadmap goal "I test the whole system on the past half
year in hours, not weeks".

## Context

The owner cannot test the product by waiting: a quarter of results or a month of shared-knowledge review takes months to
happen once. He wants a replay: pick a company and a past day D, and the system lives through every day from D to today
exactly as it would have, with everything that runs on its own (the mornings, the research before and after quarterly
results, the monthly review of shared knowledge of [0006](0006-one-company-knowledge-for-all-users.md)). His fixed rule:
the replay behaves like the real product, because a replay that differs would judge the product wrongly. Turning web
search off was refused for that reason.

## Decisions

1. **Every process takes "today" from one injected clock**, never from the machine. A process that runs on a schedule
   asks the clock whether it is due, so the replay drives the same schedule by moving the clock.
2. **Every source answers as it would have answered on the clock's day.** A filter on a date is not enough when the
   source returns today's version of an old item. Per source: an SEC filing exists from its acceptance date, an XBRL value
   from the date of the filing that reported it (later restatements stay hidden), news and prices up to the day, a call
   transcript from the day of the call, web search and page reads from copies of the pages as they were that day.
3. **The model's own memory is accepted.** The model knows the world up to its training date, and no source filter hides
   that; a replay may still start before that date. The owner chose this on 2026-12-12 knowing that such a replay can
   look better than the product would have been. The researcher's prompt, which already gives it the clock's day as
   today, also tells it to use only what was known by that day; the sentence is the same outside a replay, where it
   changes nothing, so the replay does not behave differently from the product.
4. **A new process is built to this rule from its first version** (the quarterly research first), so it joins the replay
   the day it is built and no process needs rewriting later.

## Why not otherwise

- A replay with live web search: pages edited after D leak the outcome. On forecasting questions a model scored 0.94
  with the live web and 0.77 with the web frozen at the question's date (Perplexity, "Freeze the web with Perplexity
  Time Machine", 2026); a 2026 ACL study found that date-filtered search revealed the answer for 41% and 55% of
  questions on the two engines it tested.
- A replay with web search off: the product does search, so the replay would judge a weaker product than the real one.
- Adding the clock and the per-day sources only when the replay is built: every process built until then would need
  rewriting.

## Open

- Which point-in-time search the product uses: Perplexity Time Machine (365 days back, self-serve), Parallel Lookback
  (about 3 years, through sales) or Exa Snapshot.
