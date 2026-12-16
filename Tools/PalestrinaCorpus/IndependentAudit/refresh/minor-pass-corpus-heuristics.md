# Minor-pass change log — PALESTRINA_CORPUS_HEURISTICS.md (C), 2026-10-24

His ruling 7 (the minor pass): every remaining confirmed or undecided finding fixed by (1) stating
the definition a printed figure uses, (2) rewording a sentence to match its figure, or (3) correcting
a small wrong figure. Brief: `../MINOR_PASS_BRIEF.md`. "r2 X Fn" = round-2 report `round2/X.md`,
finding n. Locations are by section (line numbers moved throughout the pass). Where a fix replaces
a figure or a claim, the document now carries the house note *(Until 2026-10-24 this read …;
ISS-166 audit, ledger row …)*; pure definition clauses carry none.

Own scripts (in `minor-pass/`, CSVs only, each takes the Results folder as its one argument):
`ss2_errors.pl` (SS-2: per-mode fifth-class share, standard error of the movement mean, and the
same under §6.2's root-motion design effect), `ps19_window.pl` (PS-19: table 5 row 1 under its
own window, against the analyzer's `QuartersToNearestEntry` column).

**95 fixes.** Every row in the caller's list was fixed; none was left.

| # | ledger ID | location | kind | old | new | source |
|---|---|---|---|---|---|---|
| 1 | CL-3 | §2.3 | 1 | strong-minim strike 96.6%, 3/2 bars not covered | 3/2 bars read at the same quarter positions, so the 304 strikes on a 3/2 bar's second minim count as off; every minim of a 3/2 or 2/2 bar counted would give 99.5%; the strike is worked back from the arrival, reconstructions 96.4–96.5% (figure kept) | r2 cadence-and-line F3 |
| 2 | CL-6 | §3.1 | 1 | leaps 54.1% up / 45.9% down | leaps of a fourth or larger 54.1 / 45.9; thirds 37.0% up; counting thirds 45.3 / 54.7 | r2 cadence-and-line F6 |
| 3 | CL-6, MV-16 (consistency) | §3.2 | 1 | consecutive same-direction leaps 3,788 | "a third counting as a leap here"; fourths and larger only 659 | r2 cadence-and-line F6; r2 melodic-values header (5+ semitones gives 659) |
| 4 | CL-8 | §3.3 | 1 | highest phrase is its first in 43.7% (median position 0.17) | 576 of 1,319 over phrases of ≥ 4 notes (41.8% over all); 0.17 among all phrases, 0.14 among ≥ 4-note phrases | r2 cadence-and-line F8 |
| 5 | CL-9 | §3.4 | 3 + 1 | disagree on 29,642 of 45,026 | 29,643 (by more than a thousandth once rounded to three decimals; 29,726 differ at all) | r2 cadence-and-line F9 |
| 6 | CL-10, RP-16 | §3.5 | 2 | compass "a 9th to a 10th"; tessitura "a 5th to an octave" | an octave to a ninth; a fifth to a minor seventh | r2 cadence-and-line F10 |
| 7 | CL-10, RP-16 | §10 item 13 | 2 | ≈ a 9th to a 10th; tessitura a 5th–octave | ≈ an octave to a ninth (14 semitones, 12 at the top); a fifth to a minor seventh (7–10) | as above |
| 8 | DR-25(a) | §4 rule 2 | 2 | "Dissonant verticals are short … none exceeds 4 quarters" | "Dissonant slices are short …"; merged contiguous dissonant stretches: 127 exceed 4 q, the longest 10 | r2 dissonance-rhythm-sonority F25a |
| 9 | DR-25(a) | §10 item 15 | 2 | "Any dissonant vertical is short" | "Any dissonant slice is short", with the merged-stretch figures | as above |
| 10 | DR-3 | §4, ornament-by-position paragraph | 3 | rank cut 6.8 / 6.4 / 4.4 / 3.1, "a steady fall" | 6.8 / 6.9 / 4.6 / 3.6, "a fall through the lower ranks" | r2 dissonance-rhythm-sonority F3 |
| 11 | DR-25(b) | §5, under the duration table | 1 | (no "other" row; columns sum 99.9 / 99.3) | caption: the eight rows cover 99.9% of notes and 99.3% of time; 755 other notes, 507 of them 24 q | r2 dissonance-rhythm-sonority F25b |
| 12 | DR-22, MV-26(d) | §5 first bullet | 2 | minims "always" on a tactus position; ≥ 3 q starts on one | all but 61 of 268,209 (0.02%); all but 19, every one in one movement | r2 dissonance-rhythm-sonority F22 |
| 13 | DR-22 | §10 item 18 | 2 | minims always on a tactus position | (all but 61 of 268,209); ≥ 3 q (all but 19) | as above |
| 14 | DR-17 | §6.2, "The error on every figure" | 1 | ICC estimator unstated; "12.9 movements per Mass" | intraclass correlations of per-movement shares, reproducible to the second decimal under several estimators, no single one gives all three to the third; 12.9 = 1,319 movements / 102 works; inflation = 1 + (1,319 / 102 − 1) × ICC | r2 dissonance-rhythm-sonority F17 |
| 15 | RP-13(a), DR-13 | §6.2, same paragraph | 1 | "the corpus's 1,313 classified movements" | "1,313 classified movements that have triad time ⁽ᵃ⁾" | r2 requote-and-prose F13a; r2 dissonance-rhythm-sonority F13 |
| 16 | DR-18 | §6.2 | 1 | "a clustering-corrected standard error" (recipe unstated) | √(design effect) × pooled within-mode SD of per-movement shares ÷ √(movements); cluster-robust errors smaller in 16 of 18 cells | r2 dissonance-rhythm-sonority F18 |
| 17 | DR-25(c) | §6.2 | 1 | (per-mode averaging unstated) | each per-mode figure is the unweighted mean of its movements' shares; pooled ticks move cells by up to 2.2 points (Phrygian triad share 61.5% pooled, 2.2 above the next rather than 4.7) | r2 dissonance-rhythm-sonority F25c |
| 18 | RP-13(a) | §6.2 footnote ⁽ᵃ⁾ | 1 | "Lydian: 173 movements / 24 works." | + one Lydian movement has no triad time, so every major-share figure, the family table included, rests on 1,313 of 1,314 | r2 requote-and-prose F13a |
| 19 | RP-13(a) | §6.2 family table | 1 | 613 | 613 ⁽ᵃ⁾ | as above |
| 20 | RP-16 | §6.2 | 3 | "about fifteen standard errors" | "about eleven standard errors of the difference (√(1.4² + 1.3²) = 1.9)" | r2 requote-and-prose F16 (20.7 / 1.9 = 10.9) |
| 21 | DR-24 | §6.2, last paragraph | 2 | Papae Marcelli "near the p90" | "at about the 80th percentile (today 73.0%, against a p90 of 76.6%)" | r2 dissonance-rhythm-sonority F24 |
| 22 | RP-7, DR-8 | §6.3 | 1 | 9,475 of 10,494 quarters (90.3%) | + "with each run's time filed under the run's inversion (filed slice by slice it is 90.2%)" | r2 requote-and-prose F7; r2 dissonance-rhythm-sonority F8 |
| 23 | DR-23 | §6.5 | 1 | "After silence, a triad 96.3%" | "(a moment inside a movement when every voice rests) … 96.3% (129 of 134)" | r2 dissonance-rhythm-sonority F23 |
| 24 | DR-12 | §6.5 | 2 | "never follows itself" | "virtually never follows itself (4 times in 59,546, 0.0%)" | r2 dissonance-rhythm-sonority F12 |
| 25 | TX-3 | §7.2 heading | 2 | "7,761 blocks with full 2-semibreve windows" | "7,761 blocks whose 2-semibreve windows before and after each hold at least one attack" | r2 texture-voices-imitation F3 |
| 26 | TX-4, RP-14 | §7.2 prose | 1 | "the per-block deltas are symmetric" | "the median per-block deltas are symmetric" | r2 requote-and-prose F14 |
| 27 | TX-6 | §7.5 | 1 | triad share by movement decile | "each slice filed under the tenth in which it starts" | r2 texture-voices-imitation F6 |
| 28 | TX-8 | §7.5 | 2 | "70% of D-open time has three voices or fewer" | "70.0% of D-open slices (68.6% of D-open time)" | r2 texture-voices-imitation F8 |
| 29 | VC-7 | §8.1, crossing positions | 1 | "position in the phrase" undefined | the episode's midpoint over the phrase's span from first onset to last onset, capped at 1.0; 20.4% (6,022) at exactly 1.0; from the episode's start the last tenth holds about 21% | r2 voice-crossing F7 |
| 30 | TX-15 | §9 | 1 | head rhythm preserved 70.3% | the first three of the four stored durations; all four 61.4% | r2 texture-voices-imitation F15 |
| 31 | TX-16 | §9 | 1 | entry order 1,749 / 1,935 / 3,646 (convention unstated) | rank order, time order with ties in file order, successive equal ranks not breaking the direction, 270 single-voice points as mixed; strict order 1,672 / 1,875 / 3,783 | r2 texture-voices-imitation F16 (round 2's strict counts, not the ledger's 1,776 / 1,756 / 3,798) |
| 32 | TX-19 | §9.2 | 2 | "minor thirds and steps are balanced" | "minor thirds and whole steps are balanced, and half steps lean slightly down (44.6% up)" | r2 texture-voices-imitation F19 |
| 33 | TX-17 | §9.2 | 2 | octave 0.1% "(all up)" | "(nine of the ten up)" | r2 texture-voices-imitation F17 |
| 34 | RP-16 | §10 item 11 | 2 | "its low point is its cadence note" | "is often its cadence note (45.9% of its phrases end on their minimum)" | r2 requote-and-prose F16 |
| 35 | RP-7 | §10 item 22 | 1 | "90.3% of the time" | "90.3% of run time — 90.2% of slice time" | as row 22 |
| 36 | DR-23 | §10 item 25 | 1 | 96.3% | + "(129 of 134 silences inside a movement — §6.5)" | as row 23 |
| 37 | TX-4, RP-14 | §10 item 27 | 1 | "simultaneity +0.50 … attack density −0.50" | "median per-block change in simultaneity +0.50 … in attack density −0.50" | as row 26 |
| 38 | VC-8, VC-7 | §10 item 32 | 2 | "the top voice never goes below the bass (0.01%)"; "27–29% of episodes in its last tenth" | "essentially never (four episodes, 0.01% of shared time)"; "… by the episode's midpoint — §8.1" | r2 voice-crossing F7, F8 |
| 39 | TX-15 | §10 item 35 | 1 | head's rhythm 70.3% | + "(its first three durations; all four 61.4% — §9)" | as row 30 |
| 40 | RP-16 | §10 item 36 | 2 | "thirds and fifths lean down" | "major thirds and fifths lean down (minor thirds are balanced)" | r2 requote-and-prose F16 |
| 41 | SV-12 | §13.1 | 1 | 9.3% of movement time after the last arrival | + "(a total that includes the 43 boundary-less movements, 0.8% of time)" | r2 sonority-vocabulary F12 |
| 42 | PS-6 | §13.1.1 item 3 | 3 | "a duration the corpus does not write in 15.1% of pairs — close to the old 17.2%" | 11.8%; the analyzer's test treats the dotted breve (2,107 written) and 24 q as unwritten and gives 15.1%, close to the old 17.2% under the same test | r2 position-in-span F6 |
| 43 | PS-25 | §13.2, by-position bullet | 2 | "Lower voices are slower at every position" | "The bottom voice is the slowest at every position"; top and internal trade places (crotchet share: top quicker in most deciles, not decile 3, level in 2; mean duration: top slower in 8 of 10) | r2 position-in-span F25 |
| 44 | RP-15 | §13.4 | 2 | "(§1 caveat 4)" | "(§1 caveat 3)" (no inline note: a cross-reference) | r2 requote-and-prose F15 |
| 45 | PS-26 | §13.5 table 4 caption | 1 | "Every phrase entry" | "… in the 1,276 movements with a boundary (45,297 of the corpus's 45,719 phrases)" | r2 position-in-span F26 |
| 46 | PS-26 | §13.6 table 5 caption | 1 | (none) | "Over the 1,276 movements with a boundary: all 9,806 resolved arrivals, and 16,633 of the corpus's 16,727 evaded ones." | as above |
| 47 | PS-19 | §13.6 table 5 row 1 | 3 | 72.7% / 62.9% | 77.9% / 66.5% (the row's own window [−1 minim, +1 breve], closed; equals the share of arrivals whose `QuartersToNearestEntry` is filled) | `ps19_window.pl`; r2 position-in-span F19 ([−2,+8] 77.91 / 66.52) |
| 48 | PS-21 | §13.6 table 5 row 4, and a note under the table | 1 | "nearest entry offset, median quarters" | "nearest entry in [-2q, +4q], median quarters"; note: the spec's window; the file's same-named column uses [−2, +8] and gives +2 for both | r2 position-in-span F21 |
| 49 | PS-22 | §13.6 general-pause bullet | 1 | 0.7% / 0.3%, test unstated | closed interval from the arrival to one semibreve after; all 73 resolved cases begin exactly at the semibreve, 16 are the movement's own end; none strictly inside | r2 position-in-span F22 |
| 50 | PS-26 | §13.7 table 6 caption | 1 | "per decile of the span" | "… over the 9,439 spans at or above the decile floor" | r2 position-in-span F23, F26 |
| 51 | RP-15, PS-23 | §13.7 table 6 and prose | 3 + 2 | second cell 3.61; "climbing monotonically from 3.62 to 4.06" | 3.60 (file 3.603); "after a slight dip in the second tenth (3.62 → 3.60) it climbs steadily to 4.06" | r2 position-in-span F23; `positional_texture.csv` |
| 52 | DR-9 | §14.1 | 2 | "the longest is 4 quarters" | all but one at most 4 q; the one is a single breve-long slice (Credo_77_c bar 17, C3 E♭4 A4 C5, possibly an encoding fault) | r2 dissonance-rhythm-sonority F9 |
| 53 | RP-7, DR-8 | §14.1 | 1 | "90.3% of the time" | + "(each run's time filed under the run's inversion; filed slice by slice, 90.2%)" | as row 22 |
| 54 | DR-10 | §14.4 table | 3 | lower tone departure leap 0.3% | 0.55% (35 runs) | r2 dissonance-rhythm-sonority F10 |
| 55 | DR-11 | §14.4 first bullet | 2 | "nothing leaps into a diminished triad … leaps are absent from the approach entirely" | "almost nothing leaps …"; leaps of a fourth or more approach the lower tone in 0.9% (57), the upper in 0.75% (48) | r2 dissonance-rhythm-sonority F11 |
| 56 | DR-10 | §14.4 second bullet | 3 | "leaps at 0.3% and 0.2%" | "0.55% and 0.2%" | as row 54 |
| 57 | DR-19 | §14.5 | 1 | 17.1% baseline, population unstated | the 34.3% is exact (closed-window overlap = `NearCadence`); the 17.1% is NOT reproducible; every run-based baseline 14–18%, concentration 1.9–2.5× (2.4× against the length-matched placement baseline, 14.2%); 17.1% and 2.0× kept | r2 dissonance-rhythm-sonority F19 |
| 58 | DR-20 | §14.5 | 1 | historical 10.0% baseline, reading unstated | on today's data 10.0% is the share of sounding time within ±1 quarter of an arrival (9.97%); other readings 10.1–10.2% | r2 dissonance-rhythm-sonority F20 |
| 59 | DR-10, DR-11 | §14.6 | 3 + 2 | "0.3% and 0.2% on departure, none on approach" | "0.55% and 0.2% on departure, 0.9% and 0.75% on approach, about one run in 120 leapt into" | rows 54–55 |
| 60 | DR-19 | §14.6 item 2 | 1 | "a real 2.0× concentration" | + "(1.9–2.5× against every baseline that can be reproduced)" | row 57 |
| 61 | SV-10 | §15.2 prose | 3 | 68.6% (major) and 69.5% (minor) | 68.7% and 69.4% (exact 68.68 and 69.39; the printed values were sums of rounded cells). 68.7 **beyond the row**: the same defect in the same sentence | r2 sonority-vocabulary F10 |
| 62 | SV-10 | §15.2 table, minor triad degree 7 | 3 | 22.8 | 22.7 (exact 22.748; 22.8 was the file's 22.75 rounded again) | as above |
| 63 | SV-11 | §15.2, under the table | 1 | degrees 1, 6, 11 silently omitted | caption: omitted, rows do not sum to 100; 1.3% of the major triad's time, 2.2% of the 7/3's, 0.7% of the bare fifth's, under 0.2% elsewhere | r2 sonority-vocabulary F11 |
| 64 | SV-12 | §15.3 station shares | 1 | after the last arrival 9.3% | + "(which includes the whole of the 43 movements with no arrival at all, 0.8% of sounding time)" | r2 sonority-vocabulary F12 |
| 65 | SV-13 | §15.3 | 3 | "a twentyfold concentration" | "about a twenty-three-fold concentration (13.40 against 0.583)" | r2 sonority-vocabulary F13 |
| 66 | SV-2 | §15.4 caption and header | 1 + 2 | header "events"; "struck (≥2 attack)", "one voice moves" | caption: shares are of each figure's sounding time, the count column is slices; by slice count struck shares run up to 13 points lower (3,7,10 45.9% vs 58.7%); header "slices", "… of time" | r2 sonority-vocabulary F2 |
| 67 | SV-3 | §15.4 | 2 | "Not one non-triadic figure … is ever formed by a release alone"; "always made by something moving" | "Essentially no …"; the one case (Agnus I of Mass 73, bar 28, 2,4,7 → 2,4), and the harmless Kyrie 65 bar 50; "made by something moving" | r2 sonority-vocabulary F3 |
| 68 | SV-4 | §15.5 | 1 | phrase opening 444 times | counting an onset at which any attacking voice begins a phrase; the seventh-forming voice itself only 9 times | r2 sonority-vocabulary F4 |
| 69 | DR-12 | §15.6 | 2 | "The diminished triad never follows itself (0.1%)" | "virtually never follows itself (0.1%)", §6.5's "4 times in 59,546" cited | r2 dissonance-rhythm-sonority F12 ("the two sections should use the same words") |
| 70 | SV-8 | §15.6 root motion | 1 + 2 | n = 53,339 "complete triads"; "Raw slices, n = 52,265" | the augmented triad counts as complete (144 pairs, rooted on its lowest pitch-class number; without it 53,195 and 46.2%); "Raw runs (no ornament removal, the sandwich collapse applied — §15.7)" | r2 sonority-vocabulary F8 |
| 71 | SV-14 | §15.7 | 1 | 23.6% to "other" against the canonical 16.7% | + "(24.4% like for like, counting 'other' against the canonical eight classes rather than its own eight)" | r2 sonority-vocabulary F14 |
| 72 | MV-26(a) | §16.1 | 1 | triplet-semiminim class ambiguous | the boundary is "above a fusa": the two triplet notes of two-thirds of a quarter are semiminims | r2 melodic-values F26a |
| 73 | MV-26(c) | §16.3 | 1 | "every grid-aligned … span of every voice" | "from the span holding the voice's first onset to the end of its last note (spans before a voice enters are not counted)" | r2 melodic-values F26c; round 1 note (c) |
| 74 | MV-8 | §16.3 | 2 | "Three attacks inside a minim ≈ 0.4%" | "Three sung parts … ≈ 0.4%" (H1A0.5A0.5 0.32% or three attacks proper A1A0.5A0.5 0.09%) | r2 melodic-values F8 |
| 75 | MV-8 (consistency) | §16.3 bold headline | 2 | "divides a minim into at most two sung parts" | + "(all but about 0.4% of spans)" | follows row 74 |
| 76 | MV-9 | §16.3 "By station" | 1 | H2 50.7% / H2A2 40.0%, tie rule unstated | station = regime holding most of the span's ticks, ties to the regime at the span's start; the semibreve arrival cell (762 spans) exists only by that rule (5 or 41,216 spans, H2A2 0% or 19.2% under the other two); the 40.0% is a convention, the minim 50.7% holds under every rule | r2 melodic-values F9 |
| 77 | MV-10 (residual) | §16.4 | 2 + 3 | "69.9% pass (same direction), 30.1% turn (neighbor shape)" | "69.9% pass …, 29.0% turn (neighbor shape), and the other 1.1% leap in or out" | r2 melodic-values F10 |
| 78 | MV-26(b), MV-26(e) | §16.4 station bullet | 1 | basis of the station time shares and the opening station unstated | timeline basis (§15.3); per-voice sounding time gives 60.3 / 7.1 / 3.7 / 3.9; the opening station (17.2% of the timeline) is separate and excluded from body shares | r2 melodic-values F26b, F26e |
| 79 | MV-14 | §16.5 | 3 | "a 20-fold spread" | "a spread of about 76-fold from fusa to breve+ (about 11-fold from the semiminim)" | r2 melodic-values F14 |
| 80 | MV-16 | §16.7 | 1 | leap undefined | "A leap here is a third or larger, as in §3.2's 3,788 (counting only fourths and larger gives 659)" | r2 melodic-values F16 |
| 81 | MV-17 | §16.7 | 2 | "(−3,−4 / −4,−3 / +4,+3 / −5,−7 lead everywhere)" | −3,−4 leads in every class; the four complete the top four at the minim and semibreve; at the semiminim +4,+3 is fifth behind −7,−3; at breve+ −4,−3 does not occur | r2 melodic-values F17 |
| 82 | MV-22 | §16.10 definitions | 1 | "the §13 regime holding the majority of its span" | + ties go to the tied regime the run enters first; other tie rules move the small cells by up to two points (body 64.6–67.8%); the chains of (h) use the same rule | r2 melodic-values F22 |
| 83 | MV-23 | §16.10 (h) | 2 | "dies by a factor of ~8 per added note" | "by roughly an order of magnitude per added note (ratios 7.8, 15.3, 14.7, 6.0)" | r2 melodic-values F23 |
| 84 | MV-25 | §16.10 (h) | 2 | "Station: overwhelmingly body" | "a majority in the body, 64.1% — about in proportion to the body's 59.6% of time"; near-absent from the cadential cells (1.8% of chains vs 7.1% of time) | r2 melodic-values F25 |
| 85 | VC-6 | §17.1, under the table | 1 | equal-named 44.4% captioned "§8.1's relationship" where §8.1 prints 36.0% | both right: written-order frame over 1,093 score-adjacent pairs vs rank frame over all 1,250; the 1,093 read in the rank frame 36.7%; frame 7.6 of the 8.4 points (497 pairs' rank order reverses written order), pair set 0.8 | r2 voice-crossing F6 |
| 86 | VC-4 | §17.4 | 1 | "re-entry (the attacking voice began after a rest)" | re-entry takes precedence: ANY attacking voice entering after a rest (a first note counts); 4,615 of 8,325 (55.4%) are both-attack; both-move-first would give 13,019 / 3,710 | r2 voice-crossing F4 |
| 87 | SS-5 | §18.1 | 1 | "absorbs 15,461, leaving 202,178" | + each absorption merges the two neighbours too, removing two entries (233,100 − 2 × 15,461 = 202,178) | r2 sonority-sequence F5 |
| 88 | SS-4, SS-9 | §18.1, new paragraph "Vintage and checkability" | 1 | vintage and checkability unstated | 2026-08-19 run, not re-run; no §18 file lists deleted / substituted tones; against today's grammar: +2 passing, +1 suspension, +67 irregular-hold (0.06%); §4's 517 extra suspensions are a counting-unit difference (516 notes both appoggiatura and suspension) | r2 sonority-sequence F4, F9 |
| 89 | SS-3 | §18.2 | 1 | "Zero analyzer refusals." | "in the sense that the analyzer returned a root and an analysis for every set; it did not always return a NAME": 190 unnamed classes (176 braced, 14 with "?"), 21,014 entries, 9.0% of entries, 6.31% of skeleton time | r2 sonority-sequence F3 |
| 90 | SS-10 | §18.2 | 1 | class identity = name | name together with root-basis tag; "C Major Seventh" under two tags (57-entry dyad, 886-entry triad-or-larger); 355 classes, 354 names | r2 sonority-sequence F10 |
| 91 | SS-6 | §18.3 | 1 | "C Major↔G Major (282 chains" | "ranked here by chains of length ≥ 4: C Major↔G Major (282 such chains, 866 of all lengths" | r2 sonority-sequence F6 |
| 92 | SS-1 | §18.3 | 1 | per-mode 1.0–1.3 chains per 100 entries | these and the §18.4 / §18.7 per-mode ranges are means of the movements' own rates; pooled 0.95–1.15 | r2 sonority-sequence F1 |
| 93 | SS-1, SS-7 | §18.4 | 1 + 2 | 16.8–18.1%; "a fourth statement is a one-in-two-hundred event" | "(movement means; pooled 17.0–18.0%)"; "exactly four statements is a one-in-two-hundred event (1 in 194 plain entries; four or more, 1 in 139)" | r2 sonority-sequence F1, F7 |
| 94 | SS-11 | §18.6 | 1 | M5 rule unwritten | a window may begin at any note boundary; it repeats when every voice's pitch, onset within the window, clipped duration and attacked-or-held status equal the preceding window's; the bar's semibreve grid finds 103 of the 111; breve 0 on every grid | r2 sonority-sequence F11 |
| 95 | SS-1, SS-2 | §18.7 | 1 + 3 | "37.6–39.6% with errors of 0.7–1.3" | "37.6–39.6% (means over each mode's movements; pooled, as the CSV's per-mode rows, 37.1–39.7%), with standard errors of the movement mean of 0.4–0.9 — about 0.7–1.4 once §6.2's root-motion design effect (2.42) is applied" | r2 sonority-sequence F1, F2; `ss2_errors.pl` (SE 0.426–0.874; × √2.42 = 0.663–1.359) |

## Not fixed

None of the rows the caller named. The tension verifier's in-passing note (T5, the "least tense
struck dissonance") concerns the tension document only and does not apply here.

## Choices made where round 2 and the caller's summary differed, or where a choice was needed

- **RP-16, "about fifteen standard errors":** written "about eleven", round 2's arithmetic
  (20.7 / √(1.4² + 1.3²) = 10.9), not "about ten".
- **TX-16:** the strict entry-order counts are round 2's (1,672 / 1,875 / 3,783), not the ledger
  row's (1,776 / 1,756 / 3,798).
- **PS-19:** corrected under the row's OWN label window [−1 minim, +1 breve] (77.9 / 66.5, a move of
  5 and 4 points), not under the spec's [−2, +4] q (that window is the median row's, PS-21). No other
  sentence quotes row 1.
- **SS-2:** the printed 0.7–1.3 is close to, but not exactly, the movement-mean error inflated by
  §6.2's design effect (0.7–1.4); the plain movement-mean error (0.4–0.9) is printed beside it.
- **DR-19:** the 17.1% and the 2.0× were KEPT and declared not reproducible, with the 1.9–2.5× range
  and the length-matched 2.4× — replacing them would change a headline (see below).
- **MV-9:** the semibreve arrival cell's 40.0% kept and labelled a convention, rather than dropped.
- **SV-10:** 68.6 → 68.7 (major) corrected beside the ledger's 69.5 → 69.4, same defect, same
  sentence; the table cell 22.8 → 22.7 so the cells match the corrected sum.
- **SS-3:** round 2's hint that the "?" names may cover more than one pitch-class set was NOT
  written in: round 2 calls it indicative only.

## Noticed, not in any assigned row, not edited

- §16.8 engine-facing bullet: "5ths/8ves at 0.37%, overwhelmingly entered from the longer note" —
  the same section gives 1,402 of 2,333 (60%), a majority, not "overwhelmingly".
- §16.1 checksums cite "successive same-direction leaps 3,788 (§3.1)"; the figure is in §3.2.
- §16.4 "the ornament decorates the suspension, never the resolution" beside an arrival-cell share
  of 1.6% of fusae.
- §18.7 comparability caution says §15's transition table "was built on raw slices"; §15.6 builds
  it on runs after ornament removal.
- §3.3 "leaves its peak by step 71.7%" is measured from the LAST touch of the maximum while the
  approach shares are from the first touch (round 2 cadence-and-line F7 notes it); unstated.

## For his decision

1. **DR-19, the cadence-proximity baseline.** Should §14.5 adopt a defined baseline — the
   length-matched one (each diminished run placed at every quarter position of its own movement,
   14.2%), giving 2.4× — in place of the unreproducible 17.1% and 2.0×? That would change the
   "2.0×" quoted in §14.5, §14.6 item 2 and §15.3, and weaken the sentence "two independent corpora
   now agree that the concentration is about double" (the small corpus measured 1.75×). Left as 2.0×
   with the range stated.
2. **VC-7, "the sharpest positional concentration anywhere in the corpus"** (§8.1): the definition
   is now stated, but round 2 finds the word "sharpest" definition-dependent — 27–29% in the last
   tenth under the midpoint reading, about 21% measured from the episode's start. §15.3 separately
   calls its suspension-cell figures "the sharpest positional concentration measured anywhere in
   this document", so the two sentences already compete. Rewording either would change a stated
   conclusion, so both were left.
3. **PS-22:** whether a movement's own end should count as a "general pause after a cadence" (16 of
   the 73 resolved cases). The definition is now stated; the 0.7% is unchanged.
