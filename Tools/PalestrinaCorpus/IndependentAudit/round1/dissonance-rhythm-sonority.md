# Independent audit, round 1 — auditor `dissonance-rhythm-sonority` (2026-10-24)

## Header

**Sections audited** (`Design, etc/PALESTRINA_CORPUS_HEURISTICS.md`): §4 Dissonance treatment grammar
(lines 455–583, including §4.0 and §4.0.1); §5 Rhythm vocabulary (584–623); §6 Sonority and triads
(624–765); §14 The diminished triad (1601–1735); §10 items 14–25 (1057–1090).

**Files used** (all under `Tools/PalestrinaCorpus/Results/`): `dissonance_events.csv` (223,184 rows),
`notes.csv` (670,523), `slices.csv` (297,556), `triad_runs.csv` (72,476), `diminished_triads.csv` (6,417),
`cadences.csv` (71,251), `root_trace_phrases.csv` (mode and final per movement), `outer_motion_events.csv`
(mode and Mass per movement). Definitions taken from the document's §1, §1.1, §1.2, §3.0, §4.0, §4.0.1, §13.1
and the brief. Nothing under the analyzer folders, no `.cs`/`.ps1`/`.pl`, and no `.md`/`.pdf` in Results
was read.

**Scripts** (all in `Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority/`):
`distinct.pl`, `sample.pl` (column vocabularies and sample rows); `meter.pl` (derives every bar's start tick
and length from notes.csv → `bars.tsv`); `modes.pl`, `mass_check.pl` (movement → mode / work map →
`modes_map.tsv`, `modes_map2.tsv`); `diss.pl` (§4 event table, ornaments by position, independent metric
classifier check); `slices.pl` (§4 rules, §6.1, §6.3–6.5, §14 baselines, §4.0 cadence beats, per-movement
figures → `perfile.tsv`); `modestats.pl` (§6.2 means, ICC, design effects, standard errors, per-work
distribution); `rhythm.pl`, `syncope.pl` (§5); `dim.pl` (§14); `triadruns.pl` (§4.0.1 block figures);
`near.pl`, `baseline2.pl` (§14.5 cadence-proximity baseline probes).

**Method notes and definitions I had to choose.**
- Metric class was derived independently: `bars.tsv` gives 1,204 movements with 1,536-tick bars (4/2), 114
  with 1,152 (3/2) and 1 with 768 (2/2), none mixed — matching §1.2. Strong = quarters 0 and 4 of a duple
  bar (quarter 0 of a triple bar); weak = the other notated minims; off = odd quarters and sub-quarter
  positions. This classifier agrees with the analyzer's `BeatClass` on all 223,184 dissonance events and
  with the `Beat` column on all 297,556 slices and all 670,523 notes.
- "Dissonant slice" = Class `X` plus `D-dissonant` (this reproduces every §4 rule figure; `X` alone does not).
  "Struck" = `Attacks` ≥ 1. "Adjacent" = the next slice starts where this one ends; "silence" = a gap between
  slices (there are 134 in the corpus). Time-weighting is by `DurTicks`.
- Mode per movement: `root_trace_phrases.csv` covers all 1,319 movements, `outer_motion_events.csv` 1,314;
  they disagree on none. Work = the `Mass` column of `outer_motion_events.csv`. Five kern movements carry no
  Mass label anywhere in the CSVs (`Benedictus_29_a`, `Credo_15_b`, `Credo_16_c`, `Gloria_90_b`,
  `Kyrie_II_11_a`; the number in a kern file name is a running index, not a Mass id). They are treated as
  one pseudo-work; where this matters it is said in the row.
- Rounding: "AGREES" means within 0.1 percentage point at the printed precision; counts and medians exact.

## Table

| # | doc line | claim as printed | recomputed | verdict | note |
|---|---|---|---|---|---|
| 1 | 459 | 223,184 events | 223,184 | AGREES | row count of dissonance_events.csv |
| 2 | 459 | over 670,523 notes | 670,523 | AGREES | |
| 3 | 459 | 33.3 per 100 notes | 33.29 | AGREES | |
| 4 | 459 | 99,975 struck | 99,975 | AGREES | Struck = True |
| 5 | 459 | 123,209 held | 123,209 | AGREES | Struck = False |
| 6 | 470 | beat 5 carries 37% of all cadential arrivals | 37.2% of the 9,806 resolved suspension-cadence arrivals; 22.7% of all 71,251 detected cadences; 29.0% of the 54,524 non-evaded ones | DEFINITION-DEPENDENT | "all cadential arrivals" is not the population that gives 37% |
| 7 | 476–477 | 22 report lines moved; eight non-4/4 movements of the 37-movement corpus | — | NOT RECOMPUTABLE | report history and the old corpus |
| 8 | 480 | suspension on a strong beat 75.6% (old 76.1%) | 75.57% | AGREES | old value not recomputable |
| 9 | 480 | cambiata 2.4% (old 2.4%) | 2.43% | AGREES | |
| 10 | 480–481 | passive-hold 0.1% (old 0.1%) | 0.09% | AGREES | |
| 11 | 499 | strict block share 25.4% (old 25.6%) | 25.45% (quarters of IsBlock runs / 480,259 sounding quarters) | AGREES | IsBlock equals DurQuarters ≥ 8 in every run |
| 12 | 499–500 | the semibreve gives 41.7% | 41.73% (runs ≥ 4 quarters) | AGREES | |
| 13 | 500–501 | blocks ending at a cadence 7.7% (old 9%) | 7.71% of blocks have NearCadence = True | AGREES | the only cadence column in triad_runs.csv; "ending at" read as that flag |
| 14 | 501 | (semibreve 17.3%) | 17.26% of runs ≥ 4 quarters | AGREES | |
| 15 | 501–502, 521 | tolerant-block share 46.6% (old 50.0%) | — | NOT RECOMPUTABLE | the bridging logic is not represented in any CSV |
| 16 | 503–504 | median block 11 quarters at the breve, 6 at the semibreve | 11.0 / 6.0 | AGREES | |
| 17 | 506 | 9,806 suspension cadences either way | 9,806 rows with Susp ≠ None and Evaded = False | AGREES | only the current setting is in the data; "either way" not recomputable |
| 18 | 506–507 | resolved arrivals 54,525 (against 54,894) | 54,524 rows with Evaded = False | DIFFERS | MINOR, off by one; the alternative setting not recomputable |
| 19 | 507 | evaded 16,725 (against 16,719) | 16,727 | DIFFERS | MINOR, off by two |
| 20 | 511 (also §1 line 142) | phrase gap 45,719 / 45,719 / 45,671 at fusa, semiminim, minim | 45,719 / 45,719 / 45,694 (new phrase when the gap to the next note of the voice ≥ 96 / 192 / 384 ticks); PhraseIndex column also gives 45,719 | DIFFERS | MINOR: third figure off by 23 |
| 21 | 513–514 | five event classifications out of 223,000 moved | — | NOT RECOMPUTABLE | needs the alternative tolerance run |
| 22 | 516–517 | 96 ticks = a semiminim of the old transcription, a fusa in original values | 96 = 0.5 quarter | AGREES | arithmetic |
| 23 | 519 | fusae are 1.4% of the corpus's notes | 1.37% (9,178) | AGREES | |
| 24 | 520 | 42.1% against 41.7% | — | NOT RECOMPUTABLE | old tolerant measurement |
| 25 | 532 | passive-hold 56,995 / med 1 q / 0.1 / 4.6 / 95.3 | 56,995 / 1.00 / 0.09 / 4.62 / 95.29 | AGREES | |
| 26 | 533 | agent-of-suspension 53,241 / 1 / 36.4 / 4.1 / 59.4 | 53,241 / 1.00 / 36.41 / 4.15 / 59.45 | AGREES | |
| 27 | 534 | irregular-hold 36,191 / 1 / 0.4 / 2.4 / 97.2 | 36,191 / 1.00 / 0.41 / 2.43 / 97.16 | AGREES | |
| 28 | 535 | passing 32,025 / 1 / 7.6 / 9.9 / 82.5 | 32,025 / 1.00 / 7.63 / 9.86 / 82.50 | AGREES | |
| 29 | 536 | suspension 30,023 / 2 / 75.6 / 2.3 / 22.1 | 30,023 / 2.00 / 75.57 / 2.33 / 22.09 | AGREES | |
| 30 | 537 | neighbor 7,944 / 1 / 20.8 / 10.0 / 69.2 | 7,944 / 1.00 / 20.80 / 10.02 / 69.18 | AGREES | |
| 31 | 538 | appoggiatura-shape 2,279 / 2 / 59.9 / 34.4 / 5.8 | 2,279 / 2.00 / 59.85 / 34.36 / 5.79 | AGREES | |
| 32 | 539 | other-struck 1,543 / 2 / 79.6 / 9.0 / 11.4 | 1,542 / 2.00 / 79.57 / 9.01 / 11.41 | DIFFERS | MINOR: count is 1,542 |
| 33 | 540 | escape 1,501 / 2 / 91.9 / 4.1 / 4.0 | 1,502 / 2.00 / 91.94 / 4.06 / 3.99 | DIFFERS | MINOR: count is 1,502 (the two errors cancel; both tables sum to 223,184) |
| 34 | 541 | cambiata 659 / 1 / 2.4 / 0.5 / 97.1 | 659 / 1.00 / 2.43 / 0.46 / 97.12 | AGREES | |
| 35 | 542 | anticipation 460 / 2 / 72.8 / 1.5 / 25.7 | 460 / 2.00 / 72.83 / 1.52 / 25.65 | AGREES | |
| 36 | 543 | entered-from-rest 323 / 2 / 49.5 / 50.5 / 0.0 | 323 / 2.00 / 49.54 / 50.46 / 0.00 | AGREES | |
| 37 | 529–543 | (table as a whole: metric classes) | my classifier from bars.tsv matches the BeatClass column on all 223,184 events; the twelve kinds sum to 223,184 | AGREES | independent confirmation of the ISS-163 repair |
| 38 | 546 | suspensions on the strong minim 75.6% | 75.57% | AGREES | |
| 39 | 547–548 | passing, neighbour, cambiata off the tactus 69–97% | 82.5 / 69.2 / 97.1 | AGREES | |
| 40 | 549 | struck dissonance on the weak minim 5.3% of struck dissonant slices | 5.28% (X + D-dissonant slices with Attacks ≥ 1, n = 77,794; X alone 5.32%) | AGREES | |
| 41 | 551 | 77.0% of dissonant verticals last a quarter or less | 77.00% of 77,796 X + D-dissonant slices (X alone 76.76%) | AGREES | per slice; merged runs of contiguous dissonant slices give 71.3% |
| 42 | 551 | 6.9% an eighth or less | 6.73% (5,236 slices ≤ 96 ticks; X alone 6.65%) | DIFFERS | MINOR, 0.17 pp; likely the pre-2026-10-24 fusa reading of the motet |
| 43 | 551–552 | none exceeds 4 quarters | longest dissonant slice 4.00 quarters (21 slices); 0 exceed | AGREES | true of slices; merged dissonant runs reach 10 quarters (127 exceed 4) |
| 44 | 552–553 | struck dissonant slices strong 27.7 / weak 5.3 / off 67.0 | 27.74 / 5.28 / 66.98 | AGREES | |
| 45 | 555 | 4th above the bass in 46.4% of dissonant time (old 46%) | 46.39% (interval 5 semitones mod 12 above the lowest sounding pitch, time-weighted over X + D-dissonant) | AGREES | old value not recomputable |
| 46 | 555–556 | 4th+5th set alone 26.6% (old 26%) | 26.63% (interval set above the bass exactly {P4, P5}) | AGREES | "both present" would be 33.0% |
| 47 | 556 | 2nd/9th 32.0% (old 32%) | 31.99% (1 or 2 semitones mod 12) | AGREES | |
| 48 | 556 | 7th 28.5% (old 28%) | 28.50% (10 or 11 semitones mod 12) | AGREES | |
| 49 | 557 | tritone only 6.2% (old 6.8%) | 6.22% | AGREES | |
| 50 | 560–561 | cambiata 659 events, not 42 | 659 | AGREES | 42 is the old corpus |
| 51 | 561 | 0.1 per 100 notes | 0.098 | AGREES | |
| 52 | 561–562 | almost perfectly off-tactus (97.1%) | 97.12% | AGREES | |
| 53 | 569 | outer-top 9,851 ornaments / 145,872 notes / 6.75 | 9,852 / 145,872 / 6.754 | DIFFERS | MINOR: count off by one; rate agrees |
| 54 | 570 | internal 28,426 / 404,073 / 7.03 | 28,427 / 404,073 / 7.035 | DIFFERS | MINOR: count off by one; rate agrees |
| 55 | 571 | outer-bottom 3,851 / 120,578 / 3.19 | 3,851 / 120,578 / 3.194 | AGREES | |
| 56 | 573–575 | internal very slightly more; lowest voice less than half | 7.03 vs 6.75; 3.19 / 6.75 = 0.47 | AGREES | |
| 57 | 576 | rank cut 6.8 / 6.4 / 4.4 / 3.1 for ranks 0 / 2 / 4 / 6 | 6.75 / 6.90 / 4.60 / 3.60 (ranks 1, 3, 5, 7: 6.84 / 5.76 / 3.97 / 2.37) | DIFFERS | MINOR: quoted as the superseded cut; on today's data rank 2 is not below rank 0, the fall begins at rank 3 |
| 58 | 591 | 2q 40.0% of notes / 29.0% of time | 40.00 / 29.04 | AGREES | |
| 59 | 592 | 4q 25.1 / 36.5 | 25.15 / 36.51 | AGREES | 25.15 sits on the rounding boundary |
| 60 | 593 | 1q 20.2 / 7.3 | 20.17 / 7.32 | AGREES | |
| 61 | 594 | 3q 7.0 / 7.6 | 7.00 / 7.62 | AGREES | |
| 62 | 595 | 8q 3.5 / 10.1 | 3.49 / 10.14 | AGREES | |
| 63 | 596 | 6q 1.9 / 4.1 | 1.88 / 4.10 | AGREES | |
| 64 | 597 | 0.5q 1.4 / 0.3 | 1.37 / 0.25 | AGREES | 0.25 sits on the rounding boundary |
| 65 | 598 | 16q / 12q 0.8 / 4.4 | 0.82 / 4.33 | AGREES | |
| 66 | 589–598 | (table as a whole) | the eight rows cover 99.89% of notes and 99.3% of time; 755 notes of other values, 507 of them 24 quarters (0.08%) | AGREES | caption: no "other" row, so the columns do not sum to 100 |
| 67 | 600–601 | minim 40% of notes; semibreve 36.5% of time | 40.00 / 36.51 | AGREES | |
| 68 | 601–602 | eighth 1.4% of notes, 0.3% of time (old 19%) | 1.37 / 0.25 | AGREES | old not recomputable |
| 69 | 604 | eighths off the tactus 99.6% | 99.64% | AGREES | |
| 70 | 605 | semiminims mostly off it 65.7% | 65.68% | AGREES | |
| 71 | 605 | minims are always on a tactus position | 99.98%: 61 minims in 49 movements start off the tactus | AGREES | "always" has 61 counter-examples (0.02%) |
| 72 | 605 | split 42.5% strong / 57.5% weak | 42.46 / 57.51 | AGREES | |
| 73 | 606 | anything of 3 quarters or more starts on a tactus position | 99.99%: 19 notes in one movement do not | AGREES | |
| 74 | 606 | 76.2% of them strong | 76.21% | AGREES | |
| 75 | 607–608 | tactus syncope 7.3 outer-top / 6.6 internal / 4.4 outer-bottom per 100 notes | 7.33 / 6.63 / 4.37 as "onset on a weak minim and duration ≥ a semibreve"; 10.34 / 9.21 / 5.56 as the literal "onset on the weak minim, lasting across the strong one that follows" (note ends beyond the next strong minim); 7.11 / 6.38 / 4.03 as "covers the whole next strong minim" | DEFINITION-DEPENDENT | the printed figures are the semibreve-or-longer reading |
| 76 | 608–609 | old corpus 7.0 / 7.8 / 6.4 / 4.4 | — | NOT RECOMPUTABLE | |
| 77 | 611–612 | sub-tactus syncope 11–14 per 100 notes | 14.26 / 13.56 / 11.15 (off-tactus onset, duration ≥ 192) | AGREES | |
| 78 | 616 | 2q→2q 22.9% | 22.92% (contiguous same-voice pairs within a phrase, n = 624,804) | AGREES | over all same-voice pairs including across rests (n = 664,214): 21.7 |
| 79 | 616 | 1q→1q 11.6% | 11.54% | AGREES | |
| 80 | 616 | 2q→4q 11.4% | 11.44% | AGREES | |
| 81 | 617 | 4q→2q 9.5% | 9.51% | AGREES | |
| 82 | 617 | 4q→4q 7.8% | 7.84% | AGREES | |
| 83 | 617 | 3q→1q 6.9% | 6.94% | AGREES | |
| 84 | 617 | 1q→2q 5.4% | 5.41% | AGREES | |
| 85 | 618 | mean duration 2.87 in the first decile | 2.869 (deciles of movement time, pooled over all notes) | AGREES | |
| 86 | 618 | flat at 2.62–2.67 through the middle | 2.65 2.65 2.67 2.62 2.64 2.65 2.64 | AGREES | |
| 87 | 619 | 2.82 | 2.818 | AGREES | |
| 88 | 619 | 3.51 in the final tenth | 3.5165 (prints 3.52) | AGREES | one unit of the last place |
| 89 | 629 | T 58.2% / 157,152 slices | 58.17 / 157,152 | AGREES | |
| 90 | 630 | X 18.5% / 73,959 | 18.47 / 73,959 | AGREES | |
| 91 | 631 | D-imperfect 14.6% / 42,192 | 14.62 / 42,187 | DIFFERS | MINOR: count off by 5 |
| 92 | 632 | D-open 4.9% / 14,655 | 4.85 / 14,653 | DIFFERS | MINOR: count off by 2 |
| 93 | 633 | U 3.0% / 5,770 | 2.97 / 5,768 | DIFFERS | MINOR: count off by 2; the six printed counts sum to §1's 297,565, the file holds 297,556 |
| 94 | 634 | D-dissonant 0.9% / 3,837 | 0.91 / 3,837 | AGREES | |
| 95 | 636 | complete triad 64.2% when at least 3 voices sound (old 66.0%) | 64.22% | AGREES | old not recomputable |
| 96 | 637 | major 59.6 / minor 36.6 / diminished 3.8 / augmented 0.1 | 59.62 / 36.56 / 3.76 / 0.07 | AGREES | |
| 97 | 638 | root 77.2 / first inversion 19.9 / six-four 2.9 | 77.16 / 19.90 / 2.94 | AGREES | |
| 98 | 644 | 300 movements of one mode with 202 of another | finals on G: Mixolydian 300, Dorian 202 | AGREES | |
| 99 | 652–653 | the ruling moves 164 movements | Lydian finals on F: 174 in all; the F+1♭ / F split (164 / 10) needs the key signature, which no CSV carries | NOT RECOMPUTABLE | total 174 agrees |
| 100 | 658 | Dorian 360 movements / 53 works / G+1♭ ×202, D ×158 | 360 / 53 / G ×202, D ×158 | AGREES | |
| 101 | 659 | Mixolydian 346 / 56 / G ×300, C+1♭ ×46 | 346 / 56 (57 if the five unlabelled movements are a work of their own) / G ×300, C ×46 | AGREES | see header note on the five unlabelled movements |
| 102 | 660 | Aeolian 223 / 54 / A ×154, D+1♭ ×69 | 223 / 54 (55 with the pseudo-work) / A ×154, D ×69 | AGREES | |
| 103 | 661 | Lydian 174 / 25 / F+1♭ ×164, F ×10 | 174 / 25 / F ×174 | AGREES | split not recomputable (row 99) |
| 104 | 662 | Phrygian 117 / 16 / E ×116, A+1♭ ×1 | 117 / 16 / E ×116, A ×1 | AGREES | |
| 105 | 663 | Ionian 94 / 28 / C ×94 | 94 / 28 / C ×94 | AGREES | |
| 106 | 664 | unclassified 4 / 3 / E+1♭ ×3, B♭ ×1 | 4 / 3 / E ×3, B♭ ×1 | AGREES | |
| 107 | 665 | unknown 1 / 1 / the one MIDI movement | 1 / 1 (Sicut cervus, final G) | AGREES | |
| 108 | 669 | 102 works | 101 Masses with a label + the motet = 102 | AGREES | five movements carry no Mass label |
| 109 | 670–671 | correlation within a Mass 0.668 (triad quality), 0.289 (triad share), 0.119 (root motion) | 0.672 / 0.292 / 0.124 (one-way ANOVA over works, classified movements, pseudo-work as one cluster; over all 1,319: 0.671 / 0.291 / 0.124) | DEFINITION-DEPENDENT | third decimal depends on the estimator and on the five unlabelled movements |
| 110 | 671–672 | 12.9 movements per Mass | 1,313 / 102 = 12.87 | AGREES | |
| 111 | 672 | variance inflation 8.97, 4.45 and 2.42 | 8.97 / 4.47 / 2.47 (1 + (12.87 − 1) × ICC) | DEFINITION-DEPENDENT | first exact, the other two follow the ICC differences of row 109 |
| 112 | 672–673 | the corpus's 1,313 classified movements | 1,314 classified (the census table's six modes sum to 1,314); 1,313 have triad time | DIFFERS | MINOR internal inconsistency |
| 113 | 673–674 | about 146 independent observations | 1,313 / 8.97 = 146.3 | AGREES | |
| 114 | 674–675 | 89 of 102 Masses span more than one mode | 89 of the 101 labelled Masses (the five unlabelled movements span Mixolydian and Aeolian between them) | AGREES | with the header caveat |
| 115 | 687 | Dorian 360 / 53 / 51.4% ±1.8 / 57.1% ±1.6 / 49.4% ±1.1 | 360 / 53 / 51.41 ±1.81 / 57.15 ±1.59 / 49.40 ±1.11 (means = unweighted means of per-movement shares; SE = √DEFF × pooled within-mode SD / √n) | DEFINITION-DEPENDENT | means agree; the SE definition is not stated — per-mode SD × √DEFF gives ±2.0 / ±1.6 / ±1.1, cluster-robust ±1.6 / ±1.4 / ±1.0 |
| 116 | 688 | Mixolydian 346 / 56 / 70.8 ±1.8 / 58.8 ±1.6 / 49.4 ±1.1 (b) | 346 / 56 / 70.80 ±1.84 / 58.80 ±1.62 / 49.35 ±1.14 (n = 345) | DEFINITION-DEPENDENT | means agree; SE as row 115 (per-mode SD: ±1.8 / ±1.8 / ±1.2; cluster-robust ±1.2 / ±1.7 / ±1.2) |
| 117 | 689 | Aeolian 223 / 54 / 48.7 ±2.3 / 57.5 ±2.0 / 49.0 ±1.4 | 223 / 54 / 48.74 ±2.30 / 57.53 ±2.02 / 49.00 ±1.42 | DEFINITION-DEPENDENT | means agree; SE as row 115 (per-mode SD: ±2.3 / ±2.0 / ±1.3; cluster-robust ±1.2 / ±1.4 / ±1.0) |
| 118 | 690 | Lydian 174 / 25 / 72.7 ±2.6 (a) / 58.6 ±2.3 / 46.1 ±1.6 (a) | 174 / 25 / 72.72 ±2.61 (n = 173, 24 works) / 58.60 ±2.28 / 46.11 ±1.61 (n = 173) | DEFINITION-DEPENDENT | means agree; SE as row 115 (per-mode SD: ±2.2 / ±1.9 / ±1.6; cluster-robust ±1.6 / ±1.4 / ±1.4) |
| 119 | 691 | Phrygian 117 / 16 / 50.9 ±3.2 / 63.7 ±2.8 / 45.7 ±1.9 | 117 / 16 / 50.93 ±3.17 / 63.74 ±2.78 / 45.77 ±1.96 | DEFINITION-DEPENDENT | means agree (45.77 on the boundary); SE as row 115 (per-mode SD: ±2.9 / ±2.3 / ±2.1; cluster-robust ±1.8 / ±1.8 / ±2.0) |
| 120 | 692 | Ionian 94 / 28 / 69.7 ±3.5 / 59.0 ±3.1 / 47.2 ±2.2 | 94 / 28 / 69.73 ±3.54 / 58.96 ±3.10 / 47.18 ±2.18 | DEFINITION-DEPENDENT | means agree; SE as row 115 (per-mode SD: ±3.5 / ±3.2 / ±2.0; cluster-robust ±1.7 / ±2.8 / ±1.6) |
| 121 | 694 | (a) Lydian 173 movements / 24 works; (b) Mixolydian 345 movements | Credo_81_c (Lydian, Missa L'homme armé 1570) has no triad time → 173 / 24; Credo_16_c (Mixolydian) and Credo_81_c have no triad-to-triad root change → 345 and 173 | AGREES | |
| 122 | 703 | major-leaning 613 / 63 / 71.2% ±1.4 | 613 with a major share (614 movements) / 63 / 71.18 ±1.39 | DEFINITION-DEPENDENT | mean and counts agree; SE as row 115 (cluster-robust ±1.0) |
| 123 | 704 | minor-leaning 700 / 73 / 50.5% ±1.3 | 700 / 73 / 50.48 ±1.30 | DEFINITION-DEPENDENT | mean and counts agree; SE as row 115 (cluster-robust ±1.0) |
| 124 | 706–707 | gap 20.7 points against errors of 1.4 — about fifteen standard errors | 71.18 − 50.48 = 20.70; 20.7 / 1.4 = 14.8 | AGREES | arithmetic |
| 125 | 707–708 | differences inside a family 2 to 3 points against errors of 1.8 to 3.5 | major 72.7 / 70.8 / 69.7 (spread 3.0); minor 51.4 / 50.9 / 48.7 (spread 2.7); SEs 1.8–3.5 as printed | AGREES | |
| 126 | 709 | Dorian cannot be told from Phrygian | 51.4 vs 50.9 | AGREES | |
| 127 | 712 | 71% and 51% | 71.2 / 50.5 | AGREES | |
| 128 | 714–715 | per-work spread 45 points; corpus mean 59.6% | per-work major share (ticks pooled within the work): min 37.3 (Salvum me fac), max 83.1 (Hodie Christus natus est), spread 45.8; corpus 59.62 | AGREES | |
| 129 | 718–720 | triad share 57.1–59.0 for five modes; Phrygian 63.7 ±2.8, 4.7 above the next, about 1.7 standard errors | 57.15–58.96; 63.74; 63.7 − 59.0 = 4.7; 4.7 / 2.8 = 1.7 | AGREES | |
| 130 | 720–722 | root motion 45.7–49.4 with errors 1.1 to 2.2; extremes about 1.7 standard errors apart | 45.77–49.40; 3.7 / √(1.1² + 1.9²) = 1.7 | AGREES | |
| 131 | 725–726 | Papae Marcelli 73.4% near the p90; Nigra sum 38.6% near the minimum | old-corpus values; on today's corpus Papae Marcelli 73.0% (82nd of 103 works, p90 = 76.6), Nigra sum 39.1% (3rd lowest; minimum 37.3) | NOT RECOMPUTABLE | "near the p90" is generous: about the 80th percentile either way |
| 132 | 730 | root 77.2 / first 19.9 / six-four 2.9 | 77.16 / 19.90 / 2.94 | AGREES | |
| 133 | 731–732 | first inversion struck on a strong minim 29.8% against root position's 44.4% | 29.83 / 44.38 (triad slices with Attacks ≥ 1) | AGREES | counting only chord onsets gives 30.9 / 50.4 |
| 134 | 732 | its bass leaves by step 65.2% | 65.25% (lowest pitch of the next adjacent slice vs this slice's, 1–2 semitones) | AGREES | per chord rather than per slice: 67.8 |
| 135 | 733 | root-position bass holds 51.7% | 51.68% | AGREES | per chord: 41.1 |
| 136 | 733 | leaps a 4th or 5th 19.6% | 19.57% (5–7 semitones) | AGREES | |
| 137 | 734 | 5,539 runs of 6,417 (86.3%) | 5,539 / 6,417 = 86.32% | AGREES | |
| 138 | 734 | 9,469 of 10,486 quarters (90.3%) | 9,474.5 of 10,493.5 quarters = 90.29% | DIFFERS | MINOR: both quarter totals off (sum of EndTick − StartTick; equals the diminished slice time in slices.csv); share agrees |
| 139 | 735 | 382 runs in root position and 496 in six-four | 382 / 496 | AGREES | |
| 140 | 735 | holds 3.8% of triad time | 3.76% | AGREES | |
| 141 | 738 | "5,803 … 385 … 507, 86.7%" were slice counts | diminished slices by inversion 5,803 / 385 / 507 (sum 6,695); 5,803 / 6,695 = 86.68% | AGREES | the correction note is right |
| 142 | 743 | every figure within two points of the 37-movement corpus | — | NOT RECOMPUTABLE | |
| 143 | 746 | root doubled 72.8 / fifth 30.1 / third 24.4 | 72.83 / 30.11 / 24.43 (triad slices with ≥ 4 voices, a member doubled when its pitch class sounds twice or more) | AGREES | |
| 144 | 747 | old corpus 74.3 / 33.7 / 25.1 | — | NOT RECOMPUTABLE | |
| 145 | 750 | a triad exits into dissonant tissue 70.8% | 70.88% (adjacent exits from T to another class, n = 71,238; exits to silence or the end excluded) | AGREES | on the boundary (prints 70.9) |
| 146 | 750–751 | into a 3rd/6th dyad 20.9% | 20.93% | AGREES | |
| 147 | 751 | a dissonant vertical returns to a complete triad 83.1% | 83.14% (adjacent exits from X, n = 66,565) | AGREES | |
| 148 | 751–752 | after silence, a triad 96.3% | 96.27% (129 of 134 slices that follow a gap) | AGREES | n = 134 not stated; movement openings are 20.6% T and 72.9% single pitch class |
| 149 | 753 | n = 59,546 | 59,546 adjacent triad-to-triad pairs with a root change | AGREES | 1,212 further pairs change quality or inversion on the same root |
| 150 | 753–754 | 5th-class 48.8 (up-4th/down-5th 27.2 + up-5th/down-4th 21.6) | 48.77 (27.17 + 21.61) | AGREES | |
| 151 | 754 | steps 17.2 (up 9.1, down 8.1) | 17.17 (9.09, 8.08) | AGREES | |
| 152 | 754–755 | down minor 3rd 9.8 | 9.83 | AGREES | |
| 153 | 755 | up minor 3rd 6.7 | 6.65 | AGREES | |
| 154 | 755 | up semitone 5.4 | 5.42 | AGREES | |
| 155 | 755 | major 3rds 9.8 both directions | 9.79 (4.89 up, 4.90 down) | AGREES | |
| 156 | 755–756 | down semitone 1.3 | 1.32 | AGREES | tritone root motion 1.03% is the unlisted remainder |
| 157 | 756 | old corpus 52.8% on 2,969 events | — | NOT RECOMPUTABLE | |
| 158 | 758 | maj→maj 29.4 / maj→min 23.2 / min→maj 21.2 / min→min 15.2 | 29.37 / 23.16 / 21.18 / 15.15 | AGREES | |
| 159 | 759 | diminished participates in 10.8% of transitions | 10.91% (6,497 of 59,546 with a diminished triad on either side) | DIFFERS | MINOR, 0.11 pp |
| 160 | 759 | and never follows itself | 4 root-changing dim→dim successions (and 11 same-root inversion changes) | DIFFERS | MINOR; §15.6 line 1963 already says "never follows itself (0.1%)" |
| 161 | 760–761 | struck on the weak minim 48.5%, strong 41.4%, off the tactus 10.0% | 48.55 / 41.44 / 10.02 (triad slices with Attacks ≥ 1) | AGREES | |
| 162 | 761–762 | 26.1% baseline for all onsets | 26.09% (all slices with Attacks ≥ 1) | AGREES | |
| 163 | 1619–1620 | 6,417 runs across 6,695 slices, in 1,187 of 1,319 movements | 6,417 / 6,695 / 1,187 | AGREES | |
| 164 | 1620 | 22 times the 292 runs | 6,417 / 292 = 22.0 | AGREES | arithmetic; 292 not recomputable |
| 165 | 1625 | 10,485.8 quarters | 10,493.5 | DIFFERS | MINOR (0.07%) |
| 166 | 1625 | 3.8% of complete-triad time | 3.76% | AGREES | |
| 167 | 1625 | 2.2% of sounding time | 2.18% | AGREES | |
| 168 | 1626 | 97.1% of runs last two quarters or less | 97.15% | AGREES | |
| 169 | 1626 | 40.1% last a quarter or less | 40.00% (2,567 of 6,417) | AGREES | on the boundary |
| 170 | 1627 | the longest is 4 quarters | longest 8 quarters: Credo_77_c.krn, bar 17, beat 5 (A diminished in first inversion over C3, struck by four voices on a strong minim); also 3 runs of 2.67 q, 35 of 3 q, 144 of 4 q | DIFFERS | MINOR: one counter-example |
| 171 | 1627–1629 | old corpus 98.6% / longest 2 quarters | — | NOT RECOMPUTABLE | |
| 172 | 1630 | first inversion 86.3% of runs, 90.3% of the time | 86.32 / 90.29 | AGREES | |
| 173 | 1630–1631 | six-four 7.7% of runs (4.6% of time) | 7.73 / 4.62 | AGREES | |
| 174 | 1631 | root position 6.0% (5.1%) | 5.95 / 5.09 | AGREES | |
| 175 | 1631 | old corpus 86.0% | — | NOT RECOMPUTABLE | |
| 176 | 1633–1634 | weak minim 59.2 (35.5), off-tactus 26.9 (26.1), strong minim 13.9 (38.4) | 59.17 (35.52) / 26.93 (26.09) / 13.90 (38.39); baseline = all slices with Attacks ≥ 1 | AGREES | |
| 177 | 1635 | less than half as likely on a strong minim | 13.9 / 38.4 = 0.36 | AGREES | |
| 178 | 1637 | 3v 33.1 / 4v 54.3 / 5v 11.6 / 6v 1.0 | 33.05 / 54.26 / 11.63 / 1.01 (7v 0.03, 8v 0.02) | AGREES | |
| 179 | 1641 | in 86.3% of runs neither tritone tone is the lowest voice | 86.32% | AGREES | |
| 180 | 1648–1649 | first inversion 0.0%, root position 100%, six-four 100% | 0 of 5,539; 382 of 382; 496 of 496 | AGREES | |
| 181 | 1652 | 13.7% of runs put the tritone against the bass | 13.68% | AGREES | |
| 182 | 1655–1656 | augmented fourth 61.4%, diminished fifth 38.6% | 61.41 / 38.59 | AGREES | |
| 183 | 1657 | old corpus 53.8 / 46.2 | — | NOT RECOMPUTABLE | |
| 184 | 1662 | none 33.1 / third 29.7 / fifth 29.4 / several 6.3 / root 1.5 | 33.05 / 29.73 / 29.37 / 6.31 / 1.53 | AGREES | |
| 185 | 1663 | tritone member doubled in 37.2% of runs (old 38.7%) | 37.21% (fifth + root + several) | AGREES | old not recomputable |
| 186 | 1672 | lower tone, approach 36.2 / 31.7 / 19.2 / 5.6 / 4.1 / 2.2 | 36.17 / 31.71 / 19.25 / 5.63 / 4.13 / 2.17 | AGREES | row sums to 99.0; the missing 1.0% is 57 leaps of a 4th or more (0.89%) and 4 first notes |
| 187 | 1673 | upper tone, approach 35.1 / 34.2 / 23.9 / 1.8 / 3.1 / 1.1 | 35.14 / 34.19 / 23.94 / 1.76 / 3.09 / 1.09 | AGREES | missing 0.8% = 48 leaps (0.75%) and 3 first notes |
| 188 | 1676 | lower tone, departure 59.1 / 18.2 / 17.5 / 1.8 / 2.7 / leap 0.3 | 59.12 / 18.22 / 17.47 / 1.81 / 2.73 / leap 0.55 (35 runs: 7 up a 4th, 18 down a 4th, 9 up a 5th, 1 down a 5th); 7 runs end the movement (0.11) | DIFFERS | MINOR: the leap cell; no interval set tried gives 0.3 (±5 only 0.39, ±7 only 0.16); row sums to 99.6 |
| 189 | 1677 | upper tone, departure 47.8 / 34.0 / 13.7 / 2.5 / 1.7 / 0.2 | 47.84 / 33.96 / 13.71 / 2.46 / 1.65 / 0.26 | AGREES | |
| 190 | 1680–1682 | nothing leaps into a diminished triad; combined step 50.9 / 58.1; held-into 36.2 / 35.1; leaps absent from the approach entirely | step 50.96 / 58.13; held-into 36.17 / 35.14; leaps of a 4th or more on approach: lower 57 (0.89%), upper 48 (0.75%), 26 of them octaves | DIFFERS | MINOR: the figures agree, the "absent entirely" claim has 105 counter-examples |
| 191 | 1683 | leave by step 77.3 / 81.8, leaps 0.3 / 0.2 | 77.34 / 81.80; 0.55 / 0.26 | AGREES | except the lower leap (row 188) |
| 192 | 1683–1684 | lower tone's preference is upward 59.1% | 59.12% | AGREES | |
| 193 | 1685–1686 | similar 34.9 / one holds 28.7 / contraction 21.8 / expansion 10.1 / broken 4.5 | 34.92 / 28.72 / 21.79 / 10.08 / 4.49 | AGREES | |
| 194 | 1686–1687 | diminished fifth 55.9% contract; augmented fourth 16.0% expand | 55.90 (1,384 of 2,476); 16.04 (632 of 3,941) | AGREES | |
| 195 | 1691–1692 | old corpus 56.3 / 12.1 | — | NOT RECOMPUTABLE | |
| 196 | 1693 | augmented fourth the commoner voicing at 61.4% | 61.41 | AGREES | |
| 197 | 1703 | preceded by a complete triad 47.2%, by dissonant tissue 46.4% | 47.19 / 46.41 | AGREES | |
| 198 | 1703–1704 | followed by a complete triad 54.2%, dissonant tissue 22.6%, 3rd/6th dyad 18.7% | 54.18 / 22.61 / 18.67 | AGREES | |
| 199 | 1705–1706 | entered struck 55.9%, by one voice moving 44.1%; the 0.7% by-release category vanished | 55.88 / 44.12; Onset has only these two values | AGREES | |
| 200 | 1707 | 34.3% of runs within ±2 quarters of a resolved suspension-cadence arrival | 34.30% (2,201) — reproduced exactly by "run overlaps [arrival − 384, arrival + 384]" with arrivals = cadences.csv rows with Susp ≠ None and Evaded = False | AGREES | fixes the window (384 ticks) and the arrival set |
| 201 | 1708 | against a 17.1% baseline | not reproduced. Same test on: all same-chord triad runs 14.4%; all slices 13.4% by count, 15.9% by time; triad slices 13.7% / 15.7%; triad_runs.csv NearCadence 20.7%; quarter positions within ±2 q 10.1%, within ±4 q 17.9%; semibreve-rule blocks 17.3% | DEFINITION-DEPENDENT | the population behind 17.1 is not stated and none tried gives it |
| 202 | 1708 | a 2.0× concentration (old 1.75×) | 34.3 / 17.1 = 2.01; with my baselines 2.2× to 2.6× | AGREES | arithmetic on the printed pair; old not recomputable |
| 203 | 1709 | the baseline read 10.0% before ISS-164 | share of sounding time within ±192 ticks of an arrival 9.97%; quarter positions within ±384 ticks 10.1% | DEFINITION-DEPENDENT | two readings land on 10.0 |
| 204 | 1711 | 3.4× | 34.3 / 10.0 = 3.43 | AGREES | arithmetic |
| 205 | 1712 | 65.7% of its occurrences not near a cadence | 65.70% | AGREES | |
| 206 | 1718 | a minim or less 97.1%; 13.9% against a 38.4% baseline; first inversion 86.3% | 97.15 / 13.90 / 38.39 / 86.32 | AGREES | |
| 207 | 1720 | leaps essentially absent — 0.3% and 0.2% on departure, none on approach | 0.55 / 0.26 on departure; 0.89 / 0.75 on approach | DIFFERS | MINOR: see rows 188 and 190 |
| 208 | 1726–1727 | augmented-fourth voicing the majority (61.4%); expands 16.0% of the time | 61.41 / 16.04 | AGREES | |
| 209 | 1729 | a real 2.0× concentration | arithmetic on 34.3 / 17.1 | AGREES | depends on row 201 |
| 210 | 1057–1058 | item 14: 75.6%; 5.3% cell | equal to §4 (75.57 / 5.28) | AGREES | |
| 211 | 1059 | item 15: 77.0% ≤ a quarter, none over 4 quarters | equal to §4 rule 2 | AGREES | |
| 212 | 1060–1061 | item 16: 46.4 > 32.0 > 28.5 >> 6.2 | equal to §4 rule 3 | AGREES | |
| 213 | 1062–1064 | item 17: 6.75 / 7.03 / 3.19; formerly "3.1 against 6.8" | equal to §4 table; the old line matches §4's 6.8 and 3.1 | AGREES | |
| 214 | 1068–1069 | item 18: fusae off the tactus 99.6%; minims always on a tactus position; ≥ 3 quarters 76.2% strong | equal to §5 | AGREES | |
| 215 | 1070–1071 | item 19: 40.0% of notes; 36.5% of time | equal to §5 | AGREES | |
| 216 | 1071 | item 19: tactus syncope 4.3–7.1 per 100 notes | §5 line 608 prints 7.3 / 6.6 / 4.4, i.e. 4.4–7.3; recomputed 4.37–7.33 | DIFFERS | MINOR: §10 disagrees with §5 |
| 217 | 1073 | item 20: 2.62 → 3.51; 2.87 | equal to §5 (recomputed 2.62 / 3.52 / 2.87) | AGREES | |
| 218 | 1077 | item 21: 58.2%; 64.2% | equal to §6.1 | AGREES | |
| 219 | 1078–1080 | item 21: 71.2% / 50.5%; 20.7-point split; errors of 1.4 | equal to §6.2 | AGREES | |
| 220 | 1080–1081 | item 21: 2–3 points against errors of 1.8–3.5 | equal to §6.2 | AGREES | |
| 221 | 1082 | item 21: corpus mean 59.6% | equal to §6.1 | AGREES | |
| 222 | 1084 | item 22: 77.2 / 19.9 | equal to §6.3 | AGREES | |
| 223 | 1086 | item 22: 86.3% of runs, 90.3% of the time | equal to §6.3 and §14.1 | AGREES | |
| 224 | 1087 | item 23: 72.8 / 30.1 / 24.4 | equal to §6.4 | AGREES | |
| 225 | 1088 | item 24: 48.8 / 17.2 / 9.8 | equal to §6.5 | AGREES | |
| 226 | 1089–1090 | item 25: 83.1%; 96.3% | equal to §6.5 | AGREES | |

**Verdict counts** (one per row): AGREES 176, DIFFERS 22, DEFINITION-DEPENDENT 14, NOT RECOMPUTABLE 14.

## Findings

1. **Two event counts in the §4 table are off by one** (lines 539–540). The data hold 1,542 other-struck
   events and 1,502 escapes; the table prints 1,543 and 1,501. The two errors cancel, so the table still
   sums to 223,184. The percentages are unaffected.
2. **Two ornament counts are off by one** (lines 569–570). Outer-top ornaments are 9,852 and internal
   28,427, not 9,851 and 28,426; the rates (6.75 / 7.03 / 3.19 per 100 notes) are unchanged. As printed,
   the position table (42,128 ornaments) does not add up to the kind table's passing + neighbour + cambiata
   + escape (42,129 as printed, 42,130 in the data).
3. **The superseded rank cut is misquoted** (line 576). Today's data give 6.8 / 6.9 / 4.6 / 3.6 ornaments
   per 100 notes for ranks 0 / 2 / 4 / 6, not 6.8 / 6.4 / 4.4 / 3.1. The point the paragraph makes (a fall
   through the ranks that is really the bottom voice) still stands, but rank 2 is not below rank 0.
4. **"6.9% an eighth or less" is 6.7%** (line 551): 5,236 of 77,796 dissonant slices last 96 ticks or
   less. The most likely cause is the motet's eighths having been read as fusae before the 2026-10-24
   re-run (§1.1). Minor.
5. **Three slice counts and the slice total are stale** (lines 631–633, and §1 line 139). The file holds
   42,187 D-imperfect, 14,653 D-open and 5,768 U slices, 297,556 in all; the document prints 42,192 /
   14,655 / 5,770 and 297,565. The time shares are unchanged.
6. **The cadence counts of §4.0.1 are off by one and two** (lines 506–507): 54,524 resolved arrivals, not
   54,525; 16,727 evaded, not 16,725. The 9,806 suspension cadences agree exactly.
7. **The phrase count at a minim gap is 45,694, not 45,671** (line 511, repeated at §1 line 142). The
   counts at a fusa and a semiminim gap (45,719 / 45,719) agree exactly.
8. **Diminished-triad time is 10,493.5 quarters, not 10,485.8 or 10,486** (lines 1625 and 734), and
   first-inversion time is 9,474.5 quarters, not 9,469. The shares (3.8% of triad time, 90.3% in first
   inversion) are unchanged. Items 4 to 8 look like one class of residue: counts left from before the
   2026-10-24 re-run, which §1.1 says left "every count unchanged at printed precision".
9. **"The longest is 4 quarters" has a counter-example** (line 1627). One diminished run lasts 8 quarters,
   a whole bar: Credo_77_c.krn, bar 17, beat 5 — A diminished in first inversion over C, struck by four
   voices on a strong minim. The 97.1% "a minim or less" and the 40.1% figures are unaffected.
10. **The lower tritone tone's departure leap is 0.55%, not 0.3%** (lines 1676, 1683, 1720): 35 runs leave
    by a 4th or 5th. No interval set I tried gives 0.3% (4ths alone 0.39%, 5ths alone 0.16%), and the row
    as printed sums to 99.6%. The upper tone's 0.2% does reproduce (0.26%).
11. **"Nothing leaps into a diminished triad" and "leaps are absent from the approach entirely" are not
    true** (lines 1680–1682, 1720). The lower tritone tone is approached by a leap of a 4th or more in 57
    runs (0.9%) and the upper tone in 48 (0.75%), 26 of them octave leaps. The two approach rows sum to
    99.0% and 99.2%, and the missing per cent is exactly these leaps. "Essentially absent" would be right.
12. **"Never follows itself" has four counter-examples and the participation share is 10.9%** (line 759).
    Of the 59,546 root changes between adjacent triads, 6,497 (10.91%) involve a diminished triad, not
    10.8%; four of them go from one diminished triad to another on a different root. §15.6 (line 1963)
    already says "never follows itself (0.1%)", so the two sections disagree with each other.
13. **"1,313 classified movements" should be 1,314** (lines 672–673). The census table's six modes sum
    to 1,314; 1,313 is the number that have any triad time (one Lydian Credo has none). Trivial, but the
    two figures sit a few lines apart.
14. **§10 item 19 disagrees with §5 on tactus syncope** (line 1071 vs line 608). §10 says 4.3–7.1 per 100
    notes; §5 says 7.3 outer-top / 6.6 internal / 4.4 outer-bottom, i.e. 4.4–7.3. The §10 line is stale.
15. **DEFINITION-DEPENDENT — tactus syncope** (line 608). The printed 7.3 / 6.6 / 4.4 reproduce only as
    "onset on a weak minim and duration of a semibreve or longer" (7.33 / 6.63 / 4.37). The words in the
    document, "onset on the weak minim, lasting across the strong one that follows", also describe a dotted
    minim on beat 3, which crosses beat 5; counted that way the figures are 10.3 / 9.2 / 5.6. The caption
    should say which it means.
16. **DEFINITION-DEPENDENT — "beat 5 carries 37% of all cadential arrivals"** (line 470). Beat 5 carries
    37.2% of the 9,806 resolved suspension-cadence arrivals; of all 71,251 detected cadences it carries
    22.7%. "All cadential arrivals" is not the population that gives 37%.
17. **DEFINITION-DEPENDENT — the within-Mass correlations and design effects** (lines 670–672). I get
    0.672 / 0.292 / 0.124 against 0.668 / 0.289 / 0.119, and inflation factors 8.97 / 4.47 / 2.47 against
    8.97 / 4.45 / 2.42. The third decimal depends on the analysis-of-variance estimator and on five
    movements whose Mass no CSV records (finding 21). The "about 146 independent observations" agrees.
18. **DEFINITION-DEPENDENT — the standard errors of §6.2** (lines 687–692, 703–704). All twenty printed
    errors reproduce to 0.1 under one reading: square root of the design effect, times one pooled
    within-mode standard deviation per quantity, divided by the square root of the mode's movement count.
    The document does not say this is the recipe. Using each mode's own spread changes several (Dorian
    major share ±2.0, Lydian ±2.2, Phrygian ±2.9); a cluster-robust error that sums within works is
    generally smaller (Dorian ±1.6, Phrygian ±1.8, Ionian ±1.7). None of the alternatives disturbs the
    two-family conclusion; the recipe should be stated.
19. **DEFINITION-DEPENDENT — the 17.1% cadence-proximity baseline is not reproduced** (line 1708). The
    34.3% for diminished runs reproduces exactly (a run within ±2 quarters of a resolved suspension-cadence
    arrival, 2,201 runs), so the window and the arrival set are known. Applied to every other population I
    could think of, the baseline comes out 13.4%–15.9% (all slices, by count or by time), 13.7%–15.7%
    (triad slices), 14.4% (same-chord triad runs), 20.7% (the NearCadence flag of triad_runs.csv), 10.1%
    (quarter positions within ±2 quarters) or 17.9% (within ±4 quarters). Under the run-based baselines
    the concentration is 2.2× to 2.6×, so the finding's direction holds, but the printed 17.1% should say
    what it is a share of.
20. **DEFINITION-DEPENDENT — the historical 10.0% baseline** (line 1709) lands under two readings: the
    share of sounding time within ±1 quarter of an arrival (9.97%) and the share of quarter positions within
    ±2 quarters (10.1%). Recorded for whoever reconciles finding 19.
21. **Defect in the data, not the text — five movements have no work label.** The Mass of a movement is
    carried only by outer_motion_events.csv (dated 2026-09-02), which lacks Benedictus_29_a, Credo_15_b,
    Credo_16_c, Gloria_90_b and Kyrie_II_11_a; the number in a kern file name is a running index, not a
    Mass id. Every work count in §6.2 (lines 659–660, 669, 674, 703–704) therefore agrees only on the
    assumption that those five belong to Masses already present in their modes. Stamping the work into
    slices.csv or notes.csv would make the counts auditable.
22. **Two "always" claims have small counter-examples** (lines 605–606): 61 minims in 49 movements (0.02%)
    begin off the tactus, and 19 notes of three quarters or more in one movement do. Both round to 100%.
23. **A sample size is missing** (line 752). "After silence, a triad 96.3%" rests on 134 events — the corpus
    has only 134 internal gaps between slices (129 of them followed by a complete triad). Worth printing.
24. **"Near the p90" is loose** (line 726). The Papae Marcelli and Nigra sum figures are old-corpus values
    and cannot be recomputed as printed; on today's per-work distribution Papae Marcelli is 73.0%, the 82nd
    of 103 works (the p90 is 76.6%), and Nigra sum is 39.1%, the third lowest. "Near the minimum" is fair;
    "near the p90" is about the 80th percentile.
25. **Caption notes.** (a) Line 551–552: "dissonant verticals" are slices; merged runs of contiguous
    dissonant slices reach 10 quarters, 127 of them longer than 4, so "none exceeds 4 quarters" is true of
    the slice unit only. (b) Lines 589–598: the §5 table has no "other" row, so its columns sum to 99.9% and
    99.3%; 507 notes (0.08%) are 24 quarters long. (c) Lines 686–687: the per-mode figures are unweighted
    means of per-movement shares, which the table does not say (tick-pooled shares differ by up to 2.2
    points, e.g. Phrygian triad share 61.5 pooled against 63.7 printed).
