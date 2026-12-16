# Minor-pass change log — `Design, etc/PALESTRINA_STYLE_PARAMETERIZATION_PLAN.md` (P)

His ruling of 2026-10-24 (the sixth question; `IndependentAudit/MINOR_PASS_BRIEF.md`). Applied to
P: RP-11 and RP-12 as assigned, plus two figures in the same document that a ledger row cites or
that RP-12's fix would otherwise contradict (RP-10's P 244; TX-9's total at P 245). Rows 33 and 34
were done earlier today and were not touched.

**Sources.** R2-RP = `round2/requote-and-prose.md` (Findings 10, 11, 12). Current values read from
`PALESTRINA_CORPUS_HEURISTICS.md` as it stands after today's refresh: 4 direct tritone/seventh
leaps in 624,804 intervals (§3.1: 1 tritone, 3 sevenths), 152 parallel perfects in 427,025
both-moved motions (§8.2, also plan row 33), weak-minim struck dissonance 5.3% of struck dissonant
slices (§4), fusae off the tactus 99.6% (§1.1, §5), passing 32,025 (§4). No recomputation needed.

**Line numbers** are after this pass (the K1 edit adds four lines above the others).

| ledger ID | location (now) | kind | old | new |
|---|---|---|---|---|
| RP-12 | §3, K1 definition, 73–78 | 3 (with a kind-2 reword) | "where the corpus cell is empty (0 direct tritone/7th leaps; parallel perfects 6 events in 22,140; struck dissonance on weak minims 7%)" | "where the corpus cell is empty or nearly so (direct tritone/7th leaps 4 in 624,804 intervals; parallel perfects 152 events in 427,025 both-moved motions; struck dissonance on the weak minim 5.3% of struck dissonant slices)". "Empty" → "empty or nearly so" so the definition matches its own examples, none of which is zero at 1,319 movements; the old wording is named in a note as the 37-movement corpus's figures. |
| RP-11 | row 18, 141 | 3 | "fusae off the tactus 99.0%" | "fusae off the tactus 99.6%", with the old figure named (the value from before the motet's eighths stopped being counted as fusae) |
| RP-10 (its P 244 citation) | §6.1 BaselineR table, `passing-tone` / `neighbor-tone`, 248 | 3 | "32,023 / 7,944 events" | "32,025 / 7,944 events", old count named |
| TX-9, RP-12 (contradiction check) | §6.1 BaselineR table, `no-parallel-fifths/octaves`, 249 | 3 | "152 events in 426,797 both-moved motions (0.036%)" | "152 events in 427,025 …" (0.036% unchanged), old total named — the same total the K1 line and row 33 now carry |
| RP-12 | §10 open decision 5, 341–343 | 3 | "The corpus cell is 7%, near-empty but not zero" | "The corpus cell is 5.3% of struck dissonant slices (… old 7% named …), near-empty but not zero" |

Five edits.

## Not fixed, and why

- **Rows 33 and 34** — done earlier today (rulings 5 and 6, and ruling 2); not touched.
- **H 114** (RP-12's handoff citation, "The corpus cell is 7%") — the record of ruling C25.5;
  the ledger lets it stand as history. Outside this document in any case.

## Checked for contradictions after the edits

- Row 9 (4 tritone/7th leaps in 624,804), row 14 (the 5.3% cell) and row 33 (152 in 427,025)
  agree with the new K1 examples. Row 9's "refuses exactly the corpus-empty cells" was already
  beside the figure 4 before this pass and is not made worse by it.
- No other "99.0", "7%", "22,140", "426,797" or "32,023" remains in P outside the notes that name the old figures.

## Noticed, outside the assigned rows (not changed)

- **The strict block share is still 25.4% in P**: `StrictBlockTimeShare` **0.254** (§4 Texture,
  line 182) and "25.4% against 25.6%" (line 195). The corpus document now says 25.5% (refreshed
  today under RP-9; the data give 25.45%). No ledger row cites these two plan lines, so they were
  left; a one-line refresh if he wants it. Neither changes the breve-versus-semibreve argument.
