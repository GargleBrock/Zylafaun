# Independent audit, round 2 — verifier `cadence-and-line` (2026-10-24)

## Header

**Round-1 report verified:** `round1/cadence-and-line.md` (eleven findings against `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` §1, §2, §3 and §10 items 1–13).

**Files used (all under `Tools/PalestrinaCorpus/Results/`):** cadences.csv, notes.csv, phrases.csv, phrase_extrema.csv, movement_extrema.csv, ambitus.csv, slices.csv (row count and the motet's row count only). No analyzer source, no analyzer report, no round-1 script was read.

**Scripts written (all in `round2/cadence-and-line/`):** `probe_cadences.pl`, `probe_notes.pl` (column shapes, the gap histogram, bar lengths); `f1_f2_f11_counts.pl` (Findings 1, 2, 11); `f3_strike.pl` (Finding 3, six readings, ornament unit verified against notes.csv); `f4_ornament.pl` (Finding 4, nine groupings); `f5_last_arrival.pl` (Finding 5, three readings from cadences.csv and two from notes.csv); `f6_f7_f8_f9_line.pl` (Findings 6–9 from notes.csv); `f7_extrema_file.pl` (Finding 7 cross-check from phrase_extrema.csv); `f8_f9_variants.pl` and `f9_exact.pl` (second and third passes for Findings 8 and 9); `f11_cantizans_above.pl` (Finding 11, the kernel voices' pitches read from notes.csv); `f10_ambitus.pl` (Finding 10).

**Definitions I used, written from the document's words and the column names:** a voice = one (File, Rank) stream; a phrase = the analyzer's PhraseIndex within that stream; an interval = two consecutive notes of one phrase, in semitones; step = 1–2, third = 3–4, leap tested at both ≥ 3 and ≥ 5. Completed suspension cadence = `Evaded = False` and `Susp ≠ None`; plain arrival = `Evaded = False`, `Susp = None`; evaded = `Evaded = True`. The Ornament figure is a list of `pitch:units` with the unit = 96 ticks (a fusa) — I checked this against notes.csv: the reconstructed resolution onset is a real onset of the cantizans voice in 9,797 of 9,806 cadences (the 9 others are triplet figures). Position of a peak = (onset of the first note at the phrase maximum − first onset) / (last onset − first onset); note-index position = ordinal / (note count − 1). The motet = the one File not ending in `.krn` (Sicut cervus; 1,123 notes, 69 phrases, 112 cadence rows, 563 slices today).

---

## Finding 1 — §2's cadence counts predate the 2026-10-24 re-run

**Restatement.** The document (line 100) says the re-run left every count and headline figure unchanged at printed precision; the auditor says eight §2 counts and two shares, the §1.1 table's 91.8% and the slice count moved, all by the motet's re-reading.

**Recomputation.** From today's cadences.csv, with the document's figure first and mine second: completed suspension cadences 9,806 / 9,806; plain stepwise arrivals 44,757 / **44,718**; of them phrase-final or at a stop 7,065 / **7,060**; evaded preparations 16,725 / **16,727**; cantizans deflected 5,124 / **5,125**; lower voice leaps 3,866 / **3,867**; suspension of 2 quarters 91.8% / **92.0%** (9,019); one quarter 8.0% / **7.9%** (771); mid-bar arrivals 3,640 / **3,651**; plain figures 6,904 and 1,278 / **6,913 and 1,282**, plain share 83.4% / **83.6%**; arrival on a strong minim 99.2% / **99.3%**. slices.csv holds **297,556** rows (document 297,565). Unchanged: 9,806; 6,083 downbeats; the 1.67 ratio; the lower-voice-rests 3,867, steps-up 2,442, restruck 1,168; 63.0% evasion.

I then tested the auditor's explanation two ways. (a) Dropping the motet's rows from the numerators: 91.8%, 6,904, 1,278 and 3,640 come back exactly, as the auditor said. (b) Better: putting the motet's 20 completed suspension cadences back into their OLD frame (ticks halved, so SuspLenQ 2 → 1, ornament units halved, and the 4/2 bar's beat 5 → the 4/4 bar's beat 3) reproduces **seven** of the document's figures exactly: 91.8% (9,001), one quarter 8.0% (787), mid-bar 3,640, 6,904, 1,278, plain 83.4%, strong-minim arrival 99.2%. The five that do not come back by re-framing (44,757, 7,065, 16,725, 5,124, 3,866) all belong to the plain and evaded populations, whose detection depends on the note stream the old reader produced (gaps not closed); their differences (+39, +5, −2, −1, −1) are small against the motet's 56 plain and 36 evaded rows today, and nothing else in the corpus changed.

**Verdict: CONFIRMED.** The §2 figures at lines 151, 153, 180, 181, 185, 226, 228, the §1.1 table at line 77, line 144's slice count and §10 items 1 and 3 (lines 1021, 1024) are the pre-re-run values, and the sentence at lines 100–101 is wrong for this section.

**Severity: MINOR (agree).** No ordering, share or conclusion changes; the largest move is 0.2 of a percentage point.

**In plain words:** the cadence counts in §2 were copied before the motet was re-read on 2026-10-24; when the motet is put back into its old frame, the document's numbers reappear to the unit, which proves where they came from — but as printed they are now out of date.

---

## Finding 2 — the 384-tick phrase count is 45,694, not 45,671

**Restatement.** The document (line 143) says rest thresholds of 96, 192 and 384 ticks give 45,719 / 45,719 / 45,671 phrases; the auditor finds 45,694 at 384.

**Recomputation.** Phrases = 6,309 voices + within-voice gaps ≥ threshold. Today's gaps between 192 and 383 ticks are 25 kern gaps of exactly 192 and nothing else, so 384 removes 25 phrases: **45,719 / 45,719 / 45,694**. In the old frame the motet's gaps were half their present size: its 22 gaps of 384 and one of 576 were then 192 and 288, below a 384 threshold. 25 + 23 = 48, and 45,719 − 48 = **45,671** exactly, with the 96 and 192 counts unchanged. The document's third figure is therefore not "probably" but demonstrably the pre-re-run count.

**Verdict: CONFIRMED.** As printed, 45,671 does not describe today's data; 45,694 does.

**Severity: MINOR (agree).** The sentence's point — the threshold barely matters — holds either way.

**In plain words:** the document's third phrase count is the one measured before the motet's ticks were doubled; today the same rule removes 25 phrases, not 48.

---

## Finding 3 — the strong-minim strike count is reconstructed, not read

**Restatement.** The document (lines 178–179) says the dissonance is struck on a strong minim in 9,473 of 9,806 cadences, 96.6%; the auditor can only reconstruct the strike and gets 9,457–9,463 (96.4–96.5%).

**Recomputation.** The strike tick = arrival Tick − 96 × (ornament units) − 192 × SuspLenQ; the ornament unit is verified against the cantizans voice's real onsets in 9,797 of 9,806 rows. Bar starts come from a per-movement table built from notes.csv's Measure and Beat. Six readings: (A) strike at quarter 0 or 4 of its bar, any metre: **9,457 = 96.44%**; (B) in 3/2 and 2/2 bars any minim counts: 9,761 = 99.5%; (C) in 3/2 bars only the downbeat counts: 9,452 = 96.4%; (D) ornament ignored, resolution span assumed one minim: 8,708 = 88.8%; (E) bar position taken from the arrival row's own Beat: 9,457; (F) as A with one tick of triplet rounding: **9,463 = 96.50%**. The strikes that are not on a strong minim are 304 on the second minim of a 3/2 bar, 20 on quarter 6 and 15 on quarter 2 of a 4/2 bar, and a handful of triplet positions; no principled subset of these adds the 10–16 the document's 9,473 needs.

**Verdict: UNDECIDED.** The strike position is not a column; every reconstruction gives 96.4–96.5%, and the nearest (F) is within the audit's 0.1-point tolerance of the printed 96.6%, but the count 9,473 is not reached. The document should say how 3/2 bars are treated — almost all 3/2 strikes fall on the bar's second minim, which "beats 1 or 5 of the 4/2 bar" does not cover.

**Severity: none (agree with the auditor that it is not a defect).** "Near-invariant" stands under every reading.

**In plain words:** the exact moment the dissonance is struck has to be worked out backwards from the arrival, and every way of doing that lands within a fifth of a percentage point of the document's figure; the document is right in substance but does not say what counts as a strong minim in triple-time bars.

---

## Finding 4 — "lower-neighbour pair and its variants ~13%" depends on what a variant is

**Restatement.** The document (lines 187–188) says the (−1, −3, −1) ornament and its variants make about 13% of cadences; the auditor gets 13.4% on a loose reading, 10.5% strict, 16.1% for everything non-plain.

**Recomputation.** Over 9,806 cadences and 62 distinct figures: exactly (−1, −3, −1) in any durations 9.0%; three-note (x, x−2, x) with x a tone or semitone below 10.5%; **three-note (step below, third below, step below) in any tone/semitone mix 13.4%** (1,312); any figure containing that shape anywhere 14.6%; any figure visiting the third below 14.9%; any multi-note figure 16.1%; anything but −1:4 / −2:4 16.4%. The 14 commonest figures cover 98.3% (document 98.2%, within tolerance).

**Verdict: REFUTED (no defect).** The sentence names the figure and "its variants"; the plain reading of that — the same three-note shape with its tone and semitone substitutions — gives 13.4%, which the tilde in "~13%" already covers. The auditor's narrower figure drops the variants the sentence includes, and the wider one counts figures such as −1:2 −1:4 and −3:2 −1:4 that contain no lower-neighbour pair at all. A four-word pin ("three-note figures, tone or semitone") would remove the ambiguity, but the printed figure is right.

**Severity: none.** No reader would conclude differently from any of these figures.

**In plain words:** the document says "about 13%", the natural count gives 13.4%, and the other counts come from stretching or shrinking the word "variants" beyond what the sentence says.

---

## Finding 5 — "the very last arrival of all is often a plagal-type extension (lowest voice falling a fourth)"

**Restatement.** The document (lines 248–249) says the movement's final arrival is often a plagal tag with the bass falling a fourth; the auditor finds the bass falls a fourth in 5.7% of last cadence rows.

**Recomputation.** From cadences.csv: the last row of each movement, any kind (n 1,316): bass falls a 4th **5.7%**, steps down 29.5%, falls a 5th 22.4%, held 20.1%. The last completed row (n 1,315): falls a 4th 6.3%. Where a completed arrival follows the last suspension cadence (598 of 1,276 movements): falls a 4th 10.7%, rises a 5th 16.1%, steps up 25.9%, held 22.9%. Independently from notes.csv, with no cadence detector involved: the lowest voice sounding at the movement's final onset arrives there by falling a 5th 22.2%, rising a 5th 19.9%, rising a 4th 15.2%, stepping down 13.4%, held 13.1%, **falling a 4th 9.7%**. Widening "plagal-type" to any bass move from the 4th degree to the final (falls a 4th or rises a 5th): 29.6%; the authentic move (falls a 5th or rises a 4th) is commoner at 37.4%. The bottom-ranked voice's own last interval tells the same story (plagal-type 37.8%, authentic 50.1%).

**Verdict: CONFIRMED.** As printed — "lowest voice falling a fourth" — the figure is between 6% and 11% under every reading; even on the widest reading the plagal move is a minority and less common than the authentic one. "Often" is wrong.

**Severity: MATERIAL for the sentence's content (the auditor gave no call).** A reader would end movements with a IV–I bass tag as the norm when V–I is the commoner ending. No printed figure and no §10 item rests on the sentence, so the repair is one sentence of prose.

**In plain words:** final bass motions were counted from the notes themselves, and the bass falls a fourth into the last chord in about one movement in ten — the opposite of "often".

---

## Finding 6 — "leaps 54.1% up / 45.9% down" holds only if a leap is a fourth or more

**Restatement.** The document (line 331) says leaps rise 54.1% of the time; the auditor says that is true for leaps of a fourth or more, and reverses if thirds count.

**Recomputation.** Within-phrase intervals, all voices: steps up 47.2% / down 52.8% (document 47.2 / 52.8); leaps ≥ a 4th **54.1 / 45.9** (document's figure); leaps ≥ a 3rd **45.3 / 54.7**; leaps ≥ a 3rd excluding octaves 44.1 / 55.9; thirds alone 37.0 / 63.0. The reversal is caused by thirds, the commonest leap, which fall nearly twice as often as they rise.

**Verdict: UNDECIDED.** The document does not define "leap" in §3.1; §3.2 writes "leap ≥ 4th" where it means that, and its same-direction-leap count includes thirds. Under the ≥ 4th reading the printed figure is exact; under the ordinary counterpoint reading (anything larger than a step) it is wrong in direction.

**Severity: MINOR (the auditor gave no call).** The figure is right under the definition the next paragraph uses, but "rise by leap, descend by step" is false for thirds, so the sentence should say "leaps of a fourth or more".

**In plain words:** fourths, fifths and octaves do rise more than they fall, but thirds fall far more than they rise, so whether "leaps rise" depends on whether thirds are called leaps — and the document does not say.

---

## Finding 7 — the peak-approach "leap 18.1%" is wrong; it is 31.0%

**Restatement.** The document (line 363) gives the top voice's approach to its phrase peak as step 46.9%, phrase-initial 22.1%, leap 18.1%; the auditor says the leap share is 31.0% and 18.1% is another quantity.

**Recomputation.** From notes.csv, top voice, 9,121 phrases of ≥ 4 notes, approach to the first touch of the maximum: **step 4,282 = 46.9%, phrase-initial 2,013 = 22.1%, leap 2,826 = 31.0%** — summing to 100%. The analyzer's own phrase_extrema.csv (MaxApproach column, same population) gives the identical three figures. What 18.1% is: the share of peaks LEFT by leap measured at the first touch (1,654 = 18.1%), and also the share of phrase minima falling in the last tenth of the phrase (1,650 = 18.1%) — the figure printed five lines earlier at line 358. Related, both reproduce: "leaves its peak by step 71.7%" is the departure from the LAST touch (from the first touch it is 63.7%), while the approach figures are at the FIRST touch; the text does not say so.

**Verdict: CONFIRMED.** No population, touch or rounding gives 18.1% for the approach by leap.

**Severity: MATERIAL (agree).** A reader would think the top voice reaches its peak by leap about half as often as it does.

**In plain words:** the three approach shares in the document add to 87%, not 100%; the missing 13 points belong to the leap figure, which should read 31.0%, and the 18.1% was most likely copied from the minimum's last-decile figure just above it.

---

## Finding 8 — the highest-phrase position 0.17 and the 43.7% use different phrase populations

**Restatement.** The document (line 367) says the movement's highest phrase is its first in 43.7% of movements, median position 0.17; the auditor says the 43.7% counts phrases of ≥ 4 notes and the 0.17 counts all phrases.

**Recomputation.** Top voice of each of the 1,319 movements; ceiling = the voice's highest pitch. The first phrase touching the ceiling is the voice's first phrase in 551 = 41.8% when every phrase counts and in **576 = 43.7%** when only phrases of ≥ 4 notes count (578 = 43.8% if the ceiling is also taken over qualifying phrases only — the auditor's variant; mine reproduces the printed figure exactly). Median position of that phrase: ordinal / (count − 1) over all phrases **0.167**; over qualifying phrases 0.143; ordinal / count 0.143 and 0.125; the phrase's start tick as a fraction of the voice's span 0.125; the first ceiling touch in time 0.225 (which is line 369's "0.22", and the median MaxPos of movement_extrema.csv). No qualifying-phrase reading gives 0.17.

**Verdict: CONFIRMED.** 43.7% is a count over phrases of four or more notes; 0.17 is a median over all phrases. One sentence, two populations.

**Severity: MINOR (the auditor gave no call).** Both figures are right in their own population and both say "early"; the sentence should name the population or use one for both (0.14 for the qualifying population).

**In plain words:** the percentage and the median in that sentence were taken from two different sets of phrases; each is correct for its set, but a reader cannot know that.

---

## Finding 9 — the peak-measure disagreement count does not reproduce

**Restatement.** The document (line 393) says the time-position and note-index peak measures disagree on 29,642 of 45,026 phrases; the auditor gets 29,726 exactly, 29,710 at three decimals, 28,789 at two, and suspects a pre-re-run figure.

**Recomputation.** All positions, 45,026 phrases of ≥ 4 notes (population confirmed). Exact inequality 29,726; unequal at three decimals 29,710; at two decimals 28,789; |difference| > 0.001 unrounded 29,690; **positions rounded to three decimals and counted as disagreeing when they differ by two or more thousandths: 29,643** (the same under half-up, half-even and sprintf rounding; 29,633 under truncation); |difference| > 0.0015 unrounded 29,646; > 0.005 28,904. The printed 29,642 is one phrase from the nearest rule and is reached by none. On the auditor's explanation: this quantity cannot have moved with the re-run — doubling every tick leaves each phrase's time fraction unchanged, the note ordinals are untouched, and the phrase set is the same 45,026 — so the pre-re-run reading is excluded.

**Verdict: UNDECIDED.** The document does not say what "disagree" means; the readings give 28,789 to 29,726, and the printed count sits one phrase from "differ by more than a thousandth at three decimals", which is almost certainly the rule used, with one boundary case falling the other way.

**Severity: MINOR (agree).** Two-thirds of phrases disagree under every reading.

**In plain words:** the document's count is within one phrase of a tolerance rule it does not state, and it cannot be a leftover from before the re-run because the re-run could not have changed this number at all.

---

## Finding 10 — interval names do not match their semitone counts

**Restatement.** The document (lines 439–442 and 1054) calls a median span of 12–14 semitones "a 9th to a 10th" and tessitura medians of 7–10 semitones "a 5th to an octave"; the auditor says the numbers are right and the names wrong.

**Recomputation.** ambitus.csv, 6,309 voices (TessituraWidth = P90 − P10 in every row): median span outer-top **12** [3..19], internal **14** [3..19], outer-bottom **14** [0..20]; by rank, rank 0 = 12 and ranks 1–7 = 14 each; corpus ranges E3..A5, F2..G5, E2..C5; median tessitura **7 / 8 / 10**. Twelve semitones is an octave and fourteen a major ninth, so the compass medians run "an octave to a ninth". Seven, eight and ten semitones are a perfect fifth, a minor sixth and a minor seventh, so the tessitura band runs "a fifth to a minor seventh". The phrase "a 9th to a 10th" fits the old corpus's 14–16 semitones, which the same paragraph quotes as superseded.

**Verdict: CONFIRMED.** The names describe the previous corpus's figures, not the printed ones.

**Severity: MINOR (agree with "defect in the prose").** The semitone counts stand beside the names in both places, so a careful reader has the right number; a reader taking the names would make the top voice two semitones too wide.

**In plain words:** a span of 12 semitones is an octave, not a ninth, and a band of 7 to 10 semitones stops at a seventh, not an octave; the numbers in the table are right and the words beside them are left over from the smaller corpus.

---

## Finding 11 — the "2-3 (cantizans below)" label, and spelling in notes.csv

**Restatement.** The auditor observes that 234 of the 2,048 completed 2-3 cadences carry `CantizansAbove = True`, so the label "cantizans below" fits most, not all; and that notes.csv carries one fixed spelling per pitch class, so the document's "spelling present on 1,318 movements" cannot be checked from the dump.

**Recomputation.** The column: 234 of 2,048 2-3 rows are indeed `CantizansAbove = True` (6,003 of 6,003 7-6 rows and 1,755 of 1,755 4-3 rows are True). What the column means I tested two ways. Against `BassIsKernel`: 41 of the 234 have the cantizans itself as the lowest voice, so True cannot mean "above the lowest voice" either. Against the notes: for every completed 2-3 and 7-6 row whose two kernel voices have unique names in their movement (960 of the 2,048 2-3 rows; the rest have duplicate-named voices and cannot be resolved by name), I read the cantizans's and tenorizans's sounding pitches one tick before the resolution and at the arrival. **In all 960 checkable 2-3 rows the cantizans is below the tenorizans during the dissonance — including all 53 checkable rows flagged `CantizansAbove = True`** (the arrival is a unison in 871 of them, the cantizans below in 89). In all 2,852 checkable 7-6 rows the cantizans is above. Spelling: the Name column uses only C#, Eb, F#, Ab and Bb for altered notes in kern and MIDI alike, so the dump is unspelled, as the auditor says; the document's line 111 is a claim about the kern files, which the audit brief lists as not recomputable.

**Verdict: REFUTED on the label; the spelling remark stands as a caveat about the dump, not as an error in the document.** The label "2-3 (cantizans below)" is right by the definition of the form and right in every row that can be checked against the notes; what does not fit is the `CantizansAbove` column, which is True in 234 2-3 rows where the cantizans is below. The auditor read the column as the fact and the label as the description; the notes show it the other way round. The column's meaning is a question for the analyzer's author.

**Severity: none.** Nothing in the document is wrong on either point.

**In plain words:** when the two voices' actual pitches are read from the notes, the rising voice is below the falling one in every 2-3 cadence that can be checked, so the document's label is right and it is the True/False column in the data that is odd.

---

## Summary

finding # | verdict | severity
---|---|---
1 | CONFIRMED | MINOR (agree); the old-frame re-framing of the motet's 20 cadences reproduces seven of the document's figures exactly
2 | CONFIRMED | MINOR (agree); 45,671 is exactly the pre-re-run count (25 kern gaps + 23 motet gaps)
3 | UNDECIDED | none (agree: not a defect); 96.4–96.5% under six readings against 96.6%
4 | REFUTED | none; "~13%" is right under the sentence's own reading (13.4%)
5 | CONFIRMED | MATERIAL for the sentence's content; no figure or §10 item rests on it
6 | UNDECIDED | MINOR; right for leaps ≥ 4th, reversed if thirds count
7 | CONFIRMED | MATERIAL (agree); the leap share is 31.0%, 18.1% is the minimum's last-decile share
8 | CONFIRMED | MINOR; 43.7% over phrases ≥ 4 notes (576 of 1,319), 0.17 over all phrases
9 | UNDECIDED | MINOR (agree); nearest rule gives 29,643; the pre-re-run explanation is excluded
10 | CONFIRMED | MINOR (agree); 12 = octave, 14 = major 9th; 7/8/10 = 5th to minor 7th
11 | REFUTED (label); observation stands (spelling) | none; the cantizans is below in all 960 checkable 2-3 rows
