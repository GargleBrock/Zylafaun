# Minor-pass brief — his ruling of 2026-10-24

His decision: fix every remaining confirmed or undecided finding of the ISS-166 audit in the
documents, where each fix is one of three kinds:

1. **State the definition** a printed figure already uses (the round-2 report says which
   definition reproduces it). Add a short clause or parenthesis; do not change the figure.
2. **Reword** a sentence so it matches its own figure ("never" → "essentially never",
   "overwhelmingly" → "a majority", a wrong interval name, a stale cross-reference).
3. **Correct a small wrong figure** to the value the round-2 report verified (or that you
   recompute from `Tools/PalestrinaCorpus/Results/*.csv` with your own Perl).

No fix may change what a figure means or any conclusion. If a fix would, do NOT make it: list it
in your final message as needing his decision.

## Rules

- Read `LEDGER.md` first (its "Rulings" section says what is already done — do not redo it) and
  the round-2 report for each row you fix (`round2/<block>.md`); round 2 wins over round 1.
- Skip every REFUTED row and every row marked record / observation with severity none, except
  where your row list below names it.
- Where a fix replaces an old figure or claim, name the old one beside it in the house style
  already used in the documents: *(Until 2026-10-24 this read X; ISS-166 audit, ledger row ID.)*
  For a pure definition clause (kind 1) no such note is needed.
- Line numbers in the ledger are from before today's edits; search by text.
- Use the Edit tool. No version-control commands. Keep Bash commands short (a guard refuses
  long compound commands and anything mentioning git). Scripts, if any, in
  `IndependentAudit/refresh/minor-pass/`.
- Before finishing, search the document for any sentence that now contradicts a corrected figure.
- Write a change log `IndependentAudit/refresh/minor-pass-<doc>.md`: `ledger ID | location |
  kind (1/2/3) | old | new`. Return: the number of fixes, every row you did not fix and why, and
  anything you think needs his decision.
