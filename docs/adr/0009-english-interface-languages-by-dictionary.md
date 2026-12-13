# 0009. English on the screen; a language is a dictionary

Date: 2026-12-13. Status: decided by the owner. Supersedes the paragraph "Polish on the screen, English in the code" of
[0003](0003-first-version-shape.md).

## Context

0003 put the interface in Polish, with every text in one typed dictionary so that English could come later as a second
one. On 2026-12-13 the owner turned it around: the whole system is in English, only English is maintained, and Polish
waits in "Na później". The program stays built for several languages, with one available.

## Decisions

1. **Every text of the interface is English** and comes from the one dictionary of the web app (`en`). The dictionary's
   type is the contract of a language: another language is another object of that type, so the type checker refuses
   one that misses a text. Only one exists; nothing picks a language until a second one does.
2. **A unit test refuses Polish letters in the dictionary**, and the lint rule that refuses a text written in a component
   stays, so Polish cannot come back by habit or by a branch built before this decision.
3. **What a model writes into the ontology is English too**: the researcher's prompt and the descriptions of the actions
   Claude calls ask for English titles, summaries and answers. Text is stored as written; what was written in Polish
   before stays until the company is researched again.
4. **The addresses of the app are English** (`/companies/AAPL?tab=threads`), since the owner reads them too.
5. **The owner's own pages stay in his language**: specs, PR proofs and the pages of decisions are written for him, not
   for the product's users (his decision, 2026-12-13). They describe the screen in his words; the screen's exact words
   live only in the dictionary.

## Why not otherwise

- A translation library (i18next, react-intl): one language and a typed object need none; it is weighed again with the
  second language, when the choice of language and plural rules beyond English are real.
- Keeping the Polish dictionary beside the English one: a second dictionary nobody reads rots and doubles every change of
  a text, which the owner refused ("only English is maintained").
