# 0006. One knowledge of a company for every user, confirmed by blind research; the thesis stays private

Date: 2026-12-12. Status: accepted by the owner. Extends "every fact is recorded once" of [0001](0001-operational-ontology.md)
to many users; [0005](0005-no-uncertain-mark.md) stands.

## Context

suwstocks is to be used by more than its owner: first about five friends, later paying strangers. The owner wants what is
known about a company to grow with every user who follows it, so that a copy of the public code does not have it, and
wants that shared knowledge to be of very high quality: a fact found in many places is sure, a fact found once needs
another look. His first idea was a personal ontology per user, merged into a shared one by an agent once a month.

## Decisions

1. **One knowledge of a company for all users.** No user keeps a copy of a company's fact. A user's thesis, the companies
   he follows and his budget are his own; nobody else ever sees them.
2. **A user's research runs blind.** It does not read the shared knowledge, so what it finds is independent. When it
   writes, each fact it found becomes a new fact, or one more independent confirmation of a fact that is already there.
3. **The number of confirmations is ours, not the reader's.** Under 0005 the reader sees no mark of our confidence. He
   sees every fact with the quotes from its source that back it, never only a link. At most a positive note such as
   "confirmed by five researches".
4. **Once a month an agent reviews the facts that have one source**: it confirms, rejects or keeps each one. The cycle is
   monthly until a shorter one proves needed.
5. **The product never shows what other users think or do**: no "N investors follow this", no other user's thesis or
   verdict (product principles).

## Why not otherwise

- Personal copies merged monthly: a copy of a fact breaks "recorded once"; a user's findings would reach others only a
  month later; and the merge agent would read every copy, so its cost grows with users times companies, while the
  monthly review here reads only the facts with one source.
- Research that starts from the shared knowledge would repeat it instead of confirming it.
- A visible "unconfirmed" mark would teach the reader to distrust everything his own research just found.

## What it changes now

The press-only "niepotwierdzone" mark of the company knowledge spec (AC-company-knowledge-15) goes, decided by the owner
on 2026-12-12: an event from the press shows its quote and its source with the kind of source ("prasa"), and a reader who
does not trust the press judges that himself. Built for: the milestone "five friends" of the roadmap.
