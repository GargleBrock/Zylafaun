# Minor-pass change log — `Design, etc/PALESTRINA_TENSION_HEURISTICS.md` (T)

His ruling of 2026-10-24 (the sixth question; `IndependentAudit/MINOR_PASS_BRIEF.md`): fix every
remaining confirmed or undecided finding by (1) stating the definition a figure uses, (2) rewording
to match the figure, or (3) correcting a small wrong figure. Applied to T: TN-1, TN-4, TN-6, TN-8,
TN-10, TN-14, TN-15, RP-7 (its T side), and the tension verifier's in-passing note on T5.

**Sources.** R2-T = `round2/tension.md`; R2-RP = `round2/requote-and-prose.md`. One recomputation:
`refresh/minor-pass/tn6_voices.pl` on `Results/tension_slices.csv` (2026-10-24 12:05) reproduced
TN-6's row exactly — 8 voices: 3,027 slices, 0.916% of sounding time, mean 13.956, 45 movements;
7 voices: 1,012 slices, 0.305%, mean 14.609, 51 movements; the seven printed means agree. A one-line
count of `Ceiling` by `DistinctPitches` on the same file confirmed TN-10: 11.500 for 1–5 distinct
pitches, Infinity for 6 (8,348), 7 (790) and 8 (73) = 9,211 slices.

**Line numbers** are the lines after this pass (the ledger's numbers are five lower, from before
the morning refresh, and the edits here add about thirty lines).

| ledger ID | location (now) | kind | old | new |
|---|---|---|---|---|
| TN-1 | §2.3, new caption above the table, 214–216; table header 218 | 1 | header "share at or below the ceiling"; no caption | caption: the share is time-weighted (§1) and taken against the per-sonority ceiling `LimitFor(n)` as the analyzer emits it — 11.5 up to five distinct pitches, no limit at six or more (§4(b)); against the flat 11.5 each share would be 0.2 to 2.0 points lower. Header "share of time at or below `LimitFor(n)`". Figures unchanged (R2-T Finding 1, variant A reproduces all five; variant B gives 65.47 / 76.71 / 87.39 / 93.99 / 97.59). |
| TN-1 | T6, 477 | 1 | "= 0.674 … 0.987 for k = 1…5+, and" | "… for k = 1…5+ (time-weighted, against the per-sonority ceiling `LimitFor(n)`, as in §2.3), and" |
| TN-4 | §2.6, 300–305 | 2 | "Counting back from each movement's last sounding quarter: −0 through −7 …" | "Counting back from each movement's last quarter of nonzero tension: …" plus: a closing octave or unison measures 0.00, so the count skips it and starts from the sonority before it; the twenty movements that end on one are measured from there. Old wording named in a note. |
| TN-4 | T11, 531–541 | 2 | "Counting back from the last sounding quarter"; "(7.45 … falls below … 8.20 because a minority of movements close on a bare fifth or octave, which measures 1.00 or 0.00.)" | "Counting back from the last quarter of nonzero tension (§2.6)"; "(… because in a minority of movements the −0 cell holds a bare fifth (1.00, 95 movements, about half a point of the pull) or a bare third or sixth (3.40, 78 movements, about three tenths). A closing octave or unison measures 0.00 and is skipped by the count, so it pulls nothing.)" Old wording named in a note. |
| TN-15 | §2.6 table, decile 7, 275; note 277–278 | 3 | 59% | 58% (data 58.48% under the bucketing that reproduces the mean row; R2-T Finding 15) |
| TN-6 | §2.11, 414–418 | 3 | list ends "7 voices 14.61." | adds "8 voices 13.96 (3,027 slices in 45 movements, 0.92% of sounding time; seven voices hold 1,012 slices, 0.31%). The rise is therefore not monotone at the top: eight voices measure below seven." |
| TN-6 | T13, 559–562 | 3 | "(… 6 voices 12.85, 7 voices 14.61) are the table to consult" | "(… 7 voices 14.61, 8 voices 13.96 — the one step that falls, §2.11) are the table to consult" |
| in passing (R2-T, "Noted in passing"; ledger, tension block) | T5, 460–466 | 2 | "the suspension, is the **least** tense of the struck dissonances (16.65, 75.3% above ceiling)" | "… the **least** tense of the three held dissonances (16.65, 75.3% above ceiling, against 24.27 for the irregular hold and 25.77 for the passive hold) and sits in the lower half of §2.9's table, below the passing note's 21.40; only five struck kinds — neighbour, anticipation, other-struck, appoggiatura and escape, 14.35 to 15.80 — measure below it." Matches the handoff's §8 item 7 as reworded earlier today. |
| TN-8 (= RP-7's T 547 half) | T15, 577–583 | 3 | "of the 3.8% of all sounding time that is triad-above-ceiling, diminished first inversion is 1.97 points, …" | "triad-above-ceiling time is 3.8% of triad time, which is 2.22% of all sounding time, and of those 2.22 points diminished first inversion is 1.97, …" (R2-T Finding 8: 3.823% of triad time = 2.224% of sounding time; components sum to 2.22) |
| TN-14 | the complete triad table's caption, 587–594 | 2 | "… a complete major or minor triad — 2,214 voicings across three roots — measures exactly one of six values:" | count removed from the sentence; a note says the rule as written cannot give 2,214 (297 voicings per triad, 561 for a triad containing C; three roots in both qualities give 1,782, 2,046 or 2,310 depending on the roots), that the scan's exact enumeration rule was not recorded, and that the six-value result stands on all 150,330 complete major and minor triad slices of the corpus (R2-T Finding 14). |
| RP-7 | §3, the diminished-triad paragraph, 608–610 | 1 | "90.2% of that is first inversion — exactly where" | "90.2% of that is first inversion (of slice time; `PALESTRINA_CORPUS_HEURISTICS.md` §6.3 and §14.1 give 90.3%, measured over triad runs) — exactly where" |
| RP-7 | §4(c), 658–659 | 1 | "90.2% of the corpus's diminished-triad time" | "90.2% of the corpus's diminished-triad slice time" |
| TN-10 | §4(b), 631–636 | 3 | "It returned exactly 11.500 for n = 3, 4, 5 and 6 — verified …" | "It returned exactly 11.500 for n = 3, 4 and 5 — verified … — and the analyzer's ceiling for six or more distinct pitches is Infinity, no limit at all." Note gives the 9,211 slices. |

Thirteen edits for nine ledger rows and the one in-passing note. Every replaced claim carries the
house-style note *(Until 2026-10-24 this read X; ISS-166 audit, ledger row ID.)*; the four pure
definition clauses (TN-1 twice, RP-7 twice) carry none, as the brief allows.

## Not fixed, and why

- **TN-2, TN-7, TN-11, TN-13** — REFUTED; left as instructed. RP-8 (= TN-7, T 499 / 503) left with
  them: the tension verifier showed both figures correctly labelled.
- **TN-3, TN-5, TN-12** — done by the morning refresh (`refresh/tension-heuristics.md`).
- **TN-9, TN-16** — records; nothing in T to change (TN-9's T count was refreshed with TN-3).

## Checked for contradictions after the edits

- No other sentence in T says "last sounding quarter", "least tense of the struck", "3.8% of all
  sounding time", "n = 3, 4, 5 and 6" or "2,214".
- §2.7's second row ("cardinality-aware `LimitFor(n)`", 64,303 excursions) and §4(b)'s last
  sentence (18.6%, "entirely the 6-or-more-tone sonorities") agree with the Infinity ceiling now
  stated in §2.3 and §4(b).
- The old-corpus comparison under §2.3 (68 / 76 / 86 / 93 / 98%) is untouched; the old corpus's
  ceiling convention is not recorded here.

## For his decision (not changed)

- **§4(b) still calls `LimitFor(n)` "inert" and its removal "behavior-neutral".** With the
  ceiling Infinity at six or more distinct pitches, that holds only below six: the analyzer's
  per-sonority ceiling admits the 0.94% of sounding time (six-plus-pitch sonorities above 11.5)
  that the flat 11.5 refuses. Whether the engine's removed `LimitFor` behaved like the analyzer's
  column at six or more, or returned 11.5 there as the oracle query of 2026-08-06 reported, is an
  instrument question the CSVs cannot answer. Saying which would change a conclusion, so it is
  left for him.
- **The 2,214 count also stands in three record texts** this pass does not edit:
  `RULINGS.md` (D108.1), `ISSUES_RESOLVED.md` (ISS-134), and the comment in
  `Services\Composing\SonorityTensionOracle.cs` above the removed `LimitFor`. They record the
  ruling as made; a session that next touches them may add a pointer to ledger row TN-14.
