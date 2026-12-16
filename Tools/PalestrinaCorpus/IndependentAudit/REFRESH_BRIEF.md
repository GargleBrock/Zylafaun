# Refresh brief — his ruling of 2026-10-24: refresh every stale count in place

His decision, on the audit's first question: refresh every stale count and share in the two
heuristics documents to today's data (the 2026-10-24 re-run), in place, and correct the two
sentences that claim the re-run moved nothing.

## Scope — what to change

ONLY figures the audit found STALE: a printed count or share that differs from today's CSVs
because the text was not re-quoted after a re-run (mostly the 2026-10-24 motet re-read; a few
older), or a quote of a figure that its own section has since changed. In `LEDGER.md` these are
the rows marked "CONFIRMED (stale)", plus the rows listed by ID below. Take the current value
from the ROUND-2 report of that block (`round2/<name>.md`); where round 2 corrected round 1,
round 2 wins. Where a round-2 report does not give the current value, compute it yourself from
`Tools/PalestrinaCorpus/Results/*.csv` with your own Perl (the round-1 rules of independence in
`round1/AUDIT_BRIEF.md` still apply: no analyzer source, no analyzer reports).

## Out of scope — do NOT change

- Any finding that is not staleness: wrong definitions, wording, captions, copying slips,
  the MATERIAL text defects (CL-5, CL-7, VC-1, MV-2's wording beyond what the refresh forces,
  RP-1/TX-13 "five bars", RP-2 the handoff, SV-1, PS-5, PS-7, PS-12, TX-10, TX-18), anything
  REFUTED or UNDECIDED. Those are his later rulings, one at a time.
- §18 (the sonority-sequence section): its files were not re-run; leave it as it is.
- The parameterization plan and the handoff documents.
- Historical figures deliberately kept as history ("until 2026-08-16 this read X", "the old
  corpus gave Y", "was X"): leave them. The refreshed figure replaces only the CURRENT claim.
- Rounding: replace a figure only when it differs from today's data at its printed precision.

## How to change

- Keep the sentence and its precision; change the number. Where a refreshed number makes the
  surrounding sentence false (for example "in every position", "beats by a tenth", "three are in
  Sicut cervus"), make the smallest wording change that makes it true, and list it.
- Where a refreshed count changes a share or a ratio printed beside it, recompute that too.
- Use the Edit tool for the document. No version-control commands. No other file but the
  document and your change log.
- Write a change log `IndependentAudit/refresh/<doc>.md`: one row per edit, `line | ledger ID |
  old text | new text | source (round-2 report or your script)`. Keep any script in
  `IndependentAudit/refresh/<doc>/`.
