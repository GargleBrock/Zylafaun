# Independent audit of the Palestrina corpus measurements (ISS-166)

Ordered 2026-10-24 ("let's run the audit now"). This folder is the record: the brief the
auditors worked from, every script they wrote, and their reports, kept so the audit can be read
and repeated.

## Why

`PALESTRINA_CORPUS_HEURISTICS.md` opens by stating its verification standard: every headline
figure re-derived by independent agents writing their own code against the raw CSV dumps, never
the analyzer's source, in two adversarial rounds. The original 37-movement figures met it.
Everything measured from 2026-08-15 onward (the 1,319-movement enlargement, the repairs, §13 to
§18, and the 2026-10-24 re-run) had ONE round, by its own author — the first half of the
standard, not the second. ISS-166 holds the seventeen defects that single round found and the
reasons an independent reader was still owed. This audit is that reader.

## Protocol

- Ten auditors, each a fresh session with no knowledge of the analyzer, one per section group
  (see `round1/AUDIT_BRIEF.md` for the rules and `round1/*.md` for the reports):
  `cadence-and-line` (§1–§3), `dissonance-rhythm-sonority` (§4–§6, §14),
  `texture-voices-imitation` (§7–§9), `position-in-span` (§13), `sonority-vocabulary` (§15),
  `melodic-values` (§16), `voice-crossing` (§17, §8.1), `sonority-sequence` (§18), `tension`
  (the tension document), and `requote-and-prose` (a reading audit: §10 against its sections,
  the downstream documents against the heuristics, the prose arithmetic, the seventeen earlier
  defects).
- Each auditor wrote its own Perl against `Results\*.csv`, forbidden to read anything under the
  analyzer folders or the analyzer's own reports. Pre-aggregated CSVs were recomputed from the
  event-level files where one exists.
- Verdicts: AGREES (within 0.1 point at printed precision, counts exact), DIFFERS (MATERIAL or
  MINOR), DEFINITION-DEPENDENT, NOT RECOMPUTABLE. Round 2 verifies every DIFFERS adversarially
  before it is called a defect.

## Data vintage

The event-level CSVs (`notes.csv`, `slices.csv`, `cadences.csv`, `dissonance_events.csv` and the
other 21 files `.gitignore` keeps out of the repository) do not travel between worktrees. On
2026-10-24 this tree's copies were from 2026-08-19 while the current ones, from that day's re-run
with the normalized MIDI reader, were in the corpus-enlargement tree; they were copied here
before any auditor started, and the copied files match the tracked aggregates byte for byte
where both exist. The §18 inputs (`skeleton_entries.csv`, `skeleton_exceptions.csv`,
`oscillation_chains.csv`) are from the 2026-08-19 sonority-sequence run, which has not been
re-run; §18's text rests on them.

## Outcome

Both rounds were completed 2026-10-24, and every finding was ruled on or fixed by 2026-10-25. The
verdicts and the eleven rulings are in `LEDGER.md`; the change logs of the corrections are in
`refresh/`.

- **180 findings:** 135 confirmed, 19 refuted (the document was right), 17 definition-dependent,
  9 records or observations. Sixteen survived round 2 as MATERIAL. Round 1 made 1,971 numeric
  checks, of which 1,571 agreed outright, and 469 reading checks.
- **One systematic cause** accounts for about a hundred of the confirmed findings: the 2026-10-24
  re-run (the MIDI motet read in original values) moved counts and a few shares by small amounts
  throughout both heuristics documents, and only the headline fusa figures had been re-quoted.
  Six verifiers reproduced the stale figures exactly by simulating the old frame, so these were
  vintage, not computation. All refreshed in place (ruling 1).
- **One analyzer defect:** the §13 span lookup gave an arrival note to the span after the one it
  closes (PS-7). Fixed in `PalestrinaAnalysis\Positional.cs`, the corpus re-run, §13 and §10
  item 38 re-quoted (ruling 4).
- **The material text errors** (the peak approached by leap, the median reduced section, the
  crossing durations, the tritone span, the plagal extension, the raw sonority table, the
  repeated-note placement, the tactus-syncope definition, the parallel imperfects) were each
  corrected with the old figure named beside the new (rulings 2 and 5); the handoff's §6 and §7
  were brought up from the 37-movement corpus (ruling 3); every remaining finding was fixed by
  stating its definition, rewording, or correcting a small figure (ruling 7); the four that
  changed a stated conclusion went to him one at a time (rulings 8 to 11).
- **The audit made one wrong-direction correction of its own,** and it was caught: TN-10 had
  cut the tension document's "11.5 for n = 3, 4, 5 and 6" to "3, 4 and 5" on the analyzer's
  `Ceiling` column, which comes from the analyzer's copy of `LimitFor`, not the engine's. Checked
  against the removed engine code and reversed under ruling 8. A verifier's column is evidence
  about the instrument that wrote it.
- **The standard ISS-166 asked for is met** for everything measured from 2026-08-15 to
  2026-10-24: two adversarial rounds by readers who never saw the analyzer. ISS-166 is closed.

**Left over, outside this audit's edits:**
- ~~The analyzer's `GeneralPause` flag and its generated report still count a movement's own end
  as a pause.~~ DONE 2026-10-25 at his word (ruling 12): the analyzer no longer counts it, the
  corpus re-run, and the report now agrees with the document (0.6% / 0.1%).
- ~~§18's inputs are 2026-08-19 files, not re-run.~~ DONE 2026-10-25 at his word (ruling 13):
  re-run on the current data and the current app analyzer, §18 re-quoted. The PDF report in
  `Results`, stale since 2026-08-19, rebuilt the same day (ruling 14).
- ~~The "2,214 voicings" count in three texts; the ISS-135 status line.~~ DONE 2026-10-25 at
  his word (ruling 15): the count stripped from the comment in `SonorityTensionOracle.cs`, a
  dated correction set beside it in the two records (RULINGS.md D108.1, ISSUES_RESOLVED.md
  ISS-134), and the ISS-135 card brought up to the 2026-08-14 measurement.
- ~~**For the Counterpoint Agent Studio thread** (`Zylafaun-ctp`): any style weight on
  `limit-parallel-imperfects` tuned to chains of two to four should be checked against the
  corpus's chains, which run to 22 (rulings 5 and 6).~~ DONE 2026-10-26 on that thread: no
  weight is tuned to chain length; the finding is in the parameterization plan's row 33. The two wording items once listed here
  were DONE from this tree 2026-10-25 at his word (ruling 16): `SEAM_TEXTURE_PLAN.md`'s reduced
  section now reads two and a half bars, and `FREE_FABRIC_MODE_PLAN.md` §7 item 1 carries the
  corpus proportions beside his ruling C37.
