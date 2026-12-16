# Body-saturation measurement — run procedure (ISS-142)

Written 2026-08-08, when the machinery was built and smoke-verified. This file is the
complete procedure for producing the official measurement. It is deliberately mechanical:
every command, every verification value, and every file to edit is listed. The session
that executes it needs no design judgment — where a judgment call appears to be needed,
STOP and report instead of deciding.

## 1. What is being measured, and for whom

**Body saturation** = the share of tones lying inside completed figure statements.

The counterpoint thread's C32 figure-vocabulary plan (its tree: `E:\ZylaphonX\Zylafaun-ctp`,
`Design, etc\FIGURE_VOCABULARY_AND_LINE_SHAPE_PLAN.md`) gates its Phase B on this same
share measured over generated output. Its §7d asked whether the corpus reference should be
a loose orientation or a real measurement; the user chose the real measurement on
2026-08-08 ("we need a proper body-saturation measurement from the corpus"). Phase B of
that plan waits on this number. Cite that plan by ruling number (C32 §7d) — do not copy
its text into this tree.

The detector is `PalestrinaAnalysis\Saturation.cs`; it writes report section 14 of
`Results\PALESTRINA_ANALYSIS.md` plus two CSVs. Definitions are in that file's header
comment and summarized below.

## 2. The definitions, and the decisions embedded in them

A candidate figure is a window of n contiguous tones (n = 3..6; his amendment 2026-08-08
dropped the 2-tone level, which the setup smoke run had shown near-saturated) inside one
phrase.
A window is a **completed statement** when its shape recurs inside the same movement.
Each item below is a decision the detector embeds. They are the user's to amend; a re-run
after an amendment costs seconds.

1. **Contour identity = signed generic interval classes** (unison; second = 1–2
   semitones; third = 3–4; fourth = 5; tritone = 6, its own class; fifth = 7;
   sixth = 8–9; seventh = 10–11; octave = 12). This is the working proxy for the
   engine's degree-offset transposition, which preserves an interval's generic class
   while moving its semitone size. It deliberately differs from the §9 entry detector's
   ±1-semitone rule, which admits step-versus-third crossings that are not degree
   transpositions.
2. **Rhythm identity = the full n-duration sequence, exact**, with statements in exact
   2:1 proportion admitted as the same figure (the plan's §7b answer). 2:1 links close
   transitively: a 1x and a 4x form joined through a 2x form fall in one family.
3. **All-unison windows are excluded.** A contourless repetition is recitation, not a
   figure.
4. **Recurrence scope = the whole movement, no time window** (the plan's vocabulary is
   per piece, statable in any phrase). Cross-voice recurrence always counts; same-voice
   recurrence counts only when the two windows occupy disjoint spans of notes — this
   keeps an even scale run from certifying itself through its own shifted sub-windows,
   while genuine sequence restatement, which abuts rather than overlaps, still counts.
5. **Body = a phrase's tones minus the first 4 and the last 2** (the entry zone the
   engine's imitation planner pins, and the cadential arrival). Both widths are
   constants at the top of `Saturation.cs`, flagged [DESIGNER] for his tuning.
6. **Two modes.** "exact" = contour plus rhythm — the C32 statement identity, the
   primary number. "contour" = contour alone — an upper bound showing what rhythm
   variation adds (the corpus preserves rhythm in only 67.3% of paired entries).
7. **top5** = coverage by each movement's five most-stated figure families alone. The
   detector's headline numbers count ANY recurring shape (an open stock); the engine's
   Phase B counts statements of a small planned vocabulary (a closed stock). top5 is
   the closed-stock analog and is expected to be the number closest in kind to the
   Phase B gate.

## 3. LIMITATIONS

- **Open-stock versus closed-stock**: the all-figures numbers are an upper reference for
  the Phase B dimension, not the same quantity; top5 narrows the gap but a planned
  vocabulary is still not the same object as the five most frequent detected families.
- **No inversion, retrograde, or free variation** is recognized (matching the plan's own
  LIMITATION 4). The contour mode bounds rhythm variation only, not pitch variation.
- **MIDI ties are merged**: a tied pair appears as one long duration, so rhythm identity
  across a notated tie differs from the notation.
- **Phrase segmentation inherits the corpus convention** (a rest of a quarter or longer
  ends a phrase); the body zones inherit whatever that rule decides.
- Performing-key transpositions in the corpus files do not matter — the measure is
  relative throughout.
- Nothing here is irreversible: the measurement is read-only over the corpus and
  regenerates files under `Results\`.
- Unknowable until measured was the shape of the length sweep; the smoke run showed a
  usable slope (the 2-tone level near-saturated and meaningless — dropped on his order —
  and n=4..6 discriminating), so the reference band should be read from n = 4..6, with
  n=3 reported but near-saturated.

## 4. The run

Work in `E:\ZylaphonX\Branches\Zylafaun-palestrina` on `wip/palestrina-statistics`. Check before
anything: `git status -sb` must show that branch and a clean tree.

1. **Corpus present?** `Corpus\Palestrina_Curated_MIDI\` must hold the 37 .mid files.
   If absent, fetch per `README.md` ("Getting the corpus") and compare the fresh
   manifest against the committed one. Never commit MIDI.

2. **Run the corpus analyzer** (from `Tools\PalestrinaCorpus\`):

   ```powershell
   dotnet run --project .\PalestrinaAnalysis
   ```

3. **Verify the diff is exactly scoped.** `git status` / `git diff` must show:
   - `Results\PALESTRINA_ANALYSIS.md` changed at line 2 (timestamp) and by the new
     section 14 — sections 1–13 byte-identical;
   - the 16 committed CSVs unchanged — if any of them changed, your corpus differs
     from the manifest: STOP and report;
   - two new files: `Results\body_saturation.csv` (297 lines incl. header) and
     `Results\body_saturation_figures.csv`.

   Determinism checkpoints from the smoke run (2026-08-08, manifest corpus — your
   values must match exactly): the corpus-level table's n=4 row reads
   exact all 69.6, exact body 75.0, top5 body 20.8, contour all 96.9, contour body
   99.3, families/statements 3901 / 13069; the per-movement spread reads
   n=4 med 72.7%, p10 65.1%, p90 80.9%.

4. **Do not re-run `TensionAnalysis`** — its two inputs (`cadences.csv`,
   `dissonance_events.csv`) are unchanged, so its outputs would be byte-identical.

5. **Rebuild the PDF** (prerequisite: pandoc — `winget install --id JohnMacFarlane.Pandoc`):

   ```powershell
   .\Report\build-report-pdf.ps1
   ```

6. **Write the numbers into the heuristics document.** Append to
   `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md`, after its §11, a new section:

   ```
   ## 12. Body saturation (measured YYYY-MM-DD; ISS-142, commissioned per the counterpoint thread's C32 §7d)
   ```

   containing: (a) the one-paragraph definition from report §14; (b) the corpus-level
   table, copied verbatim from report §14; (c) the per-movement spread lines for n=3
   and n=4; (d) a closing paragraph stating, plainly: the Phase B gate's
   tones-inside-completed-statements share should be read against the n=4..6 exact-body
   band for the open-stock ceiling and against the top5-body column for the
   closed-stock reference, and that these numbers reach the counterpoint engine's tree
   at the next full merge, never by editing across folders.

7. **Close ISS-142.** Move its entry from `ISSUES.md` to `ISSUES_RESOLVED.md` verbatim,
   adding the closure date and the n=4 headline numbers.

8. **Commit and push** on `wip/palestrina-statistics`, one commit: the regenerated
   `PALESTRINA_ANALYSIS.md`, the two new CSVs, the rebuilt PDF, the heuristics §12,
   and the ISS-142 move. Nothing from `Corpus\` may be staged.

## 5. After the run

The counterpoint thread (folder `Zylafaun-ctp`) owns the next steps: marking its plan's
§7d ANSWERED and gating Phase B on these numbers. Say so in the closing report; do not
edit that tree from this one.
