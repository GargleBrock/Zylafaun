# Independent audit, round 1 — `texture-voices-imitation` (2026-10-24)

## Header

**Document audited:** `Design, etc/PALESTRINA_CORPUS_HEURISTICS.md` — §7 Texture (lines 766–852), §8 Voice relations (853–933), §9 Imitation (934–1014), §10 items 26–37 (1093–1136). Definitions taken from §1, §3.0, §4.0.1, §6.1 and the audit brief.

**Data files used (all `Tools/PalestrinaCorpus/Results/`):** `triad_runs.csv`, `slices.csv`, `notes.csv`, `cadences.csv`, `crossing_pairs.csv`, `crossing_rank_episodes.csv`, `subset_spans.csv`, `imitation_entries.csv`, `phrases.csv`, `subject_census.csv`, `subject_head_shapes.csv`. Vintage: all dated 2026-10-24 except `subject_census.csv` and `subject_head_shapes.csv` (2026-08-15); their totals (7,330 points, 7,330 heads) still match today's `imitation_entries.csv`.

**Scripts (all in `Tools/PalestrinaCorpus/IndependentAudit/round1/texture-voices-imitation/`, outputs beside them as `out_*.txt`):**
- `s7a_triad_runs.pl` — §7.1 runs/blocks, §7.4 placement and harmonic rhythm, §7.2 from the window columns
- `s7a2_windows_filecols.pl` — §7.2 table for the block set whose windows hold attacks; old-bound (semibreve) comparison
- `s7b_slices.pl` — §7.3 coupling, §7.4 chord-change metre and block bass, §7.5 openings, deciles, cadence windows, D-open voicing
- `s7c_windows_notes.pl` — §7.2 attack-event texture re-derived from `notes.csv` (including the ≥ 4-voices row, which no CSV carries)
- `s7d_tolerant.pl` — §7.1 tolerant blocks under eight bridging readings
- `s7e_misc.pl` — fusa share; blocks ending at a suspension cadence re-derived from `cadences.csv`
- `s8a_crossing_files.pl` — §8.1 from `crossing_pairs.csv` / `crossing_rank_episodes.csv`
- `s8b_crossing_notes.pl` — §8.1 re-derived from `notes.csv` alone
- `s8c_motion.pl` — §8.2 motion types, parallels, hidden fifths, chains (three parallel readings)
- `s8d_subsets.pl`, `s8d2_debug_sections.pl` — §8.3 activity grid under eight readings, matched row-by-row against `subset_spans.csv`
- `s9_imitation.pl`, `s9b_detector_rule.pl` — §9, §9.1, §9.2 and the detector rule
- `fix_cr.pl` — housekeeping (the CSVs are CRLF)

**Definitions I had to choose (stated once, referenced in the table):**
- *Dyad transition* (§8.2): a tick at which at least one voice of a pair attacks a note while both voices were sounding immediately before (held, or a previous note ending exactly there) and both sound after; every voice pair in the movement is examined. A voice "moves" when its pitch changes; a transition with no pitch change in either voice (a re-struck dyad, 107,060 cases) is not counted. Oblique = exactly one pitch changes; both-moved = both change. Parallel 3rds/6ths were tried three ways: *generic* (a 3rd of either size to a 3rd of either size), *same-size mod 12* (M3 → M3 or M10), *exact* (same semitone count). Perfect parallels: both intervals ≡ 7 (5ths) or ≡ 0 non-zero (octaves) mod 12, same direction; unison doubling: both intervals exactly 0.
- *Activity* (§8.3): sample points every 192 ticks (the file's span boundaries are all multiples of 192); a voice is active at t when one of its notes overlaps the open interval (t − 1,536, t + 1,536); a section is a maximal run of samples with the same active set, fewer than all voices active, at least 3,072 ticks long. This reproduces all 1,805 rows of `subset_spans.csv` exactly.
- *Pair kind* (§8.1): equal-named when the two part names agree after lower-casing and stripping numerals and spaces; otherwise adjacent when consecutive in the movement's sorted rank list; otherwise non-adjacent. Inverted = the written-upper (lower Rank) voice sounds strictly below.
- *Metre*: the brief's classes (beats 1 and 5 strong, 3 and 7 weak, all else off) unless a row says otherwise.

Tolerance applied as the brief states: 0.1 point at printed precision; counts exact.

**Verdict counts (252 rows):** AGREES 184 · DIFFERS 29 (27 MINOR, 2 MATERIAL) · DEFINITION-DEPENDENT 16 · NOT RECOMPUTABLE 23 (all historical 37-movement or pre-repair figures with no data in Results).

## Table

| # | doc line | claim as printed | recomputed | verdict | note |
|---|---|---|---|---|---|
| 1 | 770 | 72,479 runs | 72,476 rows in `triad_runs.csv` | DIFFERS (MINOR) | −3; every share and shape agrees; stale against the 2026-10-24 re-run (the one MIDI motet re-read in original values) |
| 2 | 770 | holding 58.2% of sounding time | 58.17% (53,638,240 of 92,209,728 ticks; identical to the T-class share of `slices.csv`) | AGREES | |
| 3 | 770 | median run 2 quarters | 2 | AGREES | |
| 4 | 770 | p90 8 | 8 | AGREES | |
| 5 | 770 | max 138 | 138 | AGREES | |
| 6 | 771 | breve runs number 9,015 | 9,026 (IsBlock True; identical to DurQuarters ≥ 8 on every row) | DIFFERS (MINOR) | +11, same cause as row 1 |
| 7 | 771 | hold 25.4% of sounding time | 25.45% | AGREES | |
| 8 | 772 | median 11 quarters | 11 | AGREES | |
| 9 | 772 | max 138 | 138 | AGREES | |
| 10 | 772 | about 7 per movement | 6.84 over 1,319 movements (7.05 over the 1,281 that hold a block) | AGREES | |
| 11 | 772 | median 3 chord changes each | 3 (mean 3.38) | AGREES | |
| 12 | 777–778 | 25.4% against the old 25.6% | 25.45%; the 25.6% is the 37-movement corpus | AGREES (25.4) / NOT RECOMPUTABLE (25.6) | counted once as AGREES; the old figure has no data in Results |
| 13 | 778 | blocks ending at a cadence 7.7% | 7.71% (696 of 9,026 flagged NearCadence; the flag re-derives exactly as "a non-evaded suspension cadence within ±768 ticks of the block end", agreeing on 9,026 of 9,026 blocks) | AGREES | |
| 14 | 778 | against 9% | — | NOT RECOMPUTABLE | 37-movement corpus |
| 15 | 779 | tolerant share 46.6% | 46.75% under the nearest reading (row 20) | DEFINITION-DEPENDENT | see row 20 |
| 16 | 779 | against 50.0% | — | NOT RECOMPUTABLE | 37-movement corpus |
| 17 | 779 | 24,499 blocks (semibreve bound) | 24,532 runs of ≥ 4 quarters | DIFFERS (MINOR) | +33, same cause as row 1 |
| 18 | 780 | 41.7% | 41.73% | AGREES | |
| 19 | 785 | 13,635 tolerant blocks | 13,592 when a run of non-triad slices totalling ≤ 192 ticks is bridged and the bridged span must reach 1,536 ticks; 13,560 when only a single non-triad slice may be bridged; 13,337 when only dissonant (X) interruptions are bridged | DEFINITION-DEPENDENT | no reading tried lands on 13,635; the strict blocks reproduce, so the bridging rule has a detail the text does not state (the count may also be stale, cf. row 1) |
| 20 | 786 | spanning 46.6% of sounding time | 46.75% / 45.83% / 45.43% under the three readings of row 19 | DEFINITION-DEPENDENT | nearest reading is 0.15 point off |
| 21 | 786 | net triad content 41.4% | 41.50% / 40.84% / 40.50% | DEFINITION-DEPENDENT | |
| 22 | 786 | median 14 quarters | 14 / 13 / 13 | DEFINITION-DEPENDENT | |
| 23 | 787 | Against 25.4% strict … 50.0% against 25.6% | 25.45%; the old pair is historical | AGREES | |
| 24 | 788 | collapsed to 42.1%-against-41.7% | — | NOT RECOMPUTABLE | configuration no longer run (96-tick bridge at the semibreve minimum); at the breve a 96-tick bridge gives 25.95% against 25.45% strict, which confirms the collapse mechanism |
| 25 | 789 | fusae are 1.4% of the corpus's notes | 9,178 of 670,523 = 1.37% | AGREES | |
| 26 | 790 | roughly a fifth of sounding time is interrupted chordal writing | 46.75 − 25.45 = 21.3 points | AGREES | |
| 27 | 793 | 7,751 blocks with full 2-semibreve windows | 7,761 blocks whose pre and post windows each hold at least one attack (the only reading that reproduces every table figure); 7,710 blocks whose two windows lie wholly inside the movement | DIFFERS (MINOR) | the caption's "full" means "non-empty"; the count is stale (cf. row 1) |
| 28 | 796 | attack events per semibreve 2.59 / 2.01 / 2.79 | 2.592 / 2.008 / 2.792 (mean of per-block values; my attack-event counts from `notes.csv` equal the file's window columns on all 9,026 blocks) | AGREES | |
| 29 | 797 | voices attacking together 2.31 / 2.85 / 2.30 | 2.308 / 2.846 / 2.300 | AGREES | |
| 30 | 798 | events with ≥ 3 together 41.5% / 60.7% / 41.4% | 41.43% / 60.66% / 41.36% | AGREES | "before" prints 41.4 on today's set |
| 31 | 799 | events with ≥ 4 together 17.1% / 34.0% / 17.1% | 17.07% / 33.94% / 17.05% (no CSV column; from `notes.csv`) | AGREES | |
| 32 | 800 | voices sounding 3.96 / 4.20 / 4.08 | 3.958 / 4.201 / 4.075 | AGREES | "after" prints 4.07 on a set ten blocks larger |
| 33 | 803 | drop from 23,159 blocks | 23,192 semibreve-minimum runs with non-empty windows | DIFFERS (MINOR) | same cause as row 1 |
| 34 | 804 | simultaneity +0.50 going in, −0.50 coming out | +0.54 / −0.55 (mean per-block deltas; the table's own columns give 2.85 − 2.31 = +0.54 and 2.30 − 2.85 = −0.55) | DIFFERS (MINOR) | rounded in the prose |
| 35 | 805 | attack density −0.50 in | −0.58 (the table's own 2.01 − 2.59; per-block mean −0.584) | DIFFERS (MINOR) | internal inconsistency; repeated in §10 item 27 |
| 36 | 805 | +0.78 out | +0.78 | AGREES | |
| 37 | 807 | 60.7% inside against 41.5% outside | 60.66% / 41.43% | AGREES | |
| 38 | 807–808 | the semibreve gave 56.0% against 39.3% | 55.98% / 39.29% (semibreve-minimum runs with non-empty windows, n 23,192) | AGREES | |
| 39 | 819 | P(complete triad) 37.1 / 43.9 / 61.3 / 86.5 / 94.8 % | 37.12 / 43.95 / 61.28 / 86.46 / 94.78 (slices with k attacking voices; 1,047 slices with no attack excluded) | AGREES | |
| 40 | 820 | n 99,146 / 81,763 / 67,560 / 37,708 / 10,332 | identical | AGREES | |
| 41 | 822 | Old corpus 39 / 47 / 63 / 84 / 94 | — | NOT RECOMPUTABLE | |
| 42 | 826 | preceded by X 67.8% | 67.78% (6,118 of 9,026) | AGREES | |
| 43 | 827 | followed by X 58.4% | 58.36% (5,268) | AGREES | |
| 44 | 827 | Only 7.7% end at a suspension cadence | 7.71% | AGREES | |
| 45 | 827 | (695 of 9,015) | 696 of 9,026 | DIFFERS (MINOR) | same cause as row 1 |
| 46 | 828 | old corpus's 9% | — | NOT RECOMPUTABLE | |
| 47 | 830 | median 2.86 quarters per chord | 2.857 (DurQuarters / (ChordChanges + 1) per block) | AGREES | |
| 48 | 830–831 | 21.7% of blocks in the 1–2q band | 21.69% (1 ≤ q ≤ 2) | AGREES | |
| 49 | 831 | none under 1q | 0 | AGREES | |
| 50 | 831–832 | chord changes favour the strong minim 61.5%, weak 33.7%, off the tactus 4.8% | 61.50 / 33.68 / 4.83 when, in 3/2 bars, only the first minim is strong and quarters 3 and 5 are weak; 63.38 / 31.82 / 4.83 under the brief's classes applied to every bar (beats 1 and 5 strong). A change = root or quality change (30,532, equal to the ChordChanges column) | DEFINITION-DEPENDENT | 115 movements have bars shorter than 8 quarters; the document does not say how their minims are classed |
| 51 | 832 | block bass moves by step 39.5% | 39.54% (12,051 of 30,476 root changes) | AGREES | |
| 52 | 832 | by 4th/5th 32.5% | 32.52% | AGREES | |
| 53 | 832 | holds 16.6% | 16.56% | AGREES | |
| 54 | 833 | descends in 55.6% of its moves | 55.57% (14,132 of 25,429) | AGREES | |
| 55 | 836 | 962 of 1,319 movements (72.9%) open on a single pitch class | 962; 72.93% | AGREES | |
| 56 | 836 | 271 (20.5%) on a complete triad | 271; 20.55% | AGREES | |
| 57 | 837 | 60 on a bare 5th | 60 | AGREES | |
| 58 | 837 | 26 on a 3rd/6th dyad | 26 | AGREES | |
| 59 | 838 | first complete triad median 16 quarters | 16 (1,318 movements; one has no complete triad) | AGREES | |
| 60 | 838 | p90 = 36 | 36 | AGREES | |
| 61 | 838 | max 58 | 58 | AGREES | |
| 62 | 840 | 39.5% in the first tenth | 39.54% when each slice is assigned to the decile of its start tick; 39.24% when slice time is split exactly at decile boundaries | DEFINITION-DEPENDENT | reproduced by the first reading |
| 63 | 840 | 57–60% through the body | 57.3–59.8% (deciles 2–8) | AGREES | |
| 64 | 840–841 | 63.4% and 68.6% in the last two tenths | 63.41 / 68.63 (slice by start tick); 62.46 / 69.57 (exact split) | DEFINITION-DEPENDENT | reproduced by the first reading |
| 65 | 841 | 72.8% within a quarter of a suspension-cadence arrival | not reproduced: 70.91% of the time within ±1 quarter of the 9,806 non-evaded suspension-cadence arrivals (pooled; the mean of per-cadence shares is also 70.90%); 60.42% around all 26,533 suspension-bearing arrivals; 59.17% for the arrival slice alone; a sweep of 49 windows from −4 to +4 quarters never gives 72.8 | DEFINITION-DEPENDENT | the conclusion (well above baseline) holds under every reading |
| 66 | 842 | 58.2% baseline | 58.17% | AGREES | |
| 67 | 845 | D-open 10.1% of the first decile | 10.15% (slice by start tick; 10.24% exact split) | AGREES | |
| 68 | 845 | against 3.4–4.9% everywhere else | 3.43–4.87% | AGREES | |
| 69 | 846 | 70% of D-open time has three voices or fewer | 68.6% of D-open TIME; 70.0% of D-open SLICES (10,251 of 14,653) | DIFFERS (MINOR) | the figure is a slice count, not the time share the sentence names |
| 70 | 847 | true 5th above the bass 85.2% | 85.18% (time-weighted) | AGREES | |
| 71 | 847 | against a 4th 14.8% | 14.82% | AGREES | |
| 72 | 848 | old corpus 53% / 9% | — | NOT RECOMPUTABLE | |
| 73 | 858 | equal-named 36.0% | 35.98% from `crossing_pairs.csv`; 35.98% re-derived from `notes.csv` alone | AGREES | |
| 74 | 858 | unison 9.5% | 9.45% (both sources) | AGREES | |
| 75 | 858 | episodes 11,937 | 11,937 (both) | AGREES | |
| 76 | 858 | med length 6q | 6 (`crossing_rank_episodes.csv` and `notes.csv`) | AGREES | |
| 77 | 858 | med depth 5 semis | 5 (both) | AGREES | |
| 78 | 859 | adjacent 5.8% | 5.75% (both) | AGREES | |
| 79 | 859 | unison 5.5% | 5.46% | AGREES | |
| 80 | 859 | episodes 11,824 | 11,824 (both) | AGREES | |
| 81 | 859 | med length 4q | 4 | AGREES | |
| 82 | 859 | med depth 4 | 4 | AGREES | |
| 83 | 860 | non-adjacent 1.3% | 1.34% (both) | AGREES | |
| 84 | 860 | unison 2.1% | 2.12% | AGREES | |
| 85 | 860 | episodes 5,761 | 5,761 (both) | AGREES | |
| 86 | 860 | med length 4q | 4 | AGREES | |
| 87 | 860 | med depth 4 | 4 | AGREES | |
| 88 | 868 | the bucket read 11.9% | — | NOT RECOMPUTABLE | pre-repair classifier |
| 89 | 870 | old corpus's 34.8% | — | NOT RECOMPUTABLE | |
| 90 | 871 | calto/calto 37.9% | 37.94% | AGREES | |
| 91 | 871 | tenor/tenor 36.5% | 36.45% | AGREES | |
| 92 | 871–872 | cant/cant 35.5% | 35.52% | AGREES | |
| 93 | 872 | bass/bass 23.9% | 23.90% | AGREES | |
| 94 | 876 | tenor over calto 34.9% | 34.93% (adjacent pairs with the tenor ranked above the calto; 287,232 shared ticks) | AGREES | |
| 95 | 876 | calto over cant 44.3% | 44.27% (157,440 shared ticks) | AGREES | |
| 96 | 877 | tenor over barit 12.3% | 12.25% | AGREES | |
| 97 | 878 | cant over bass 0.01% non-adjacent | 0.01% (58.4 M shared ticks, 4 episodes) | AGREES | |
| 98 | 878 | 0.00% adjacent | 0.00% (36,864 shared ticks, 0 episodes) | AGREES | |
| 99 | 879 | across 670,523 notes | 670,523 | AGREES | |
| 100 | 881–882 | 27.4–29.4% of episodes in the upper voice's final tenth | adjacent 27.4, equal-named 29.4, non-adjacent 27.6 | AGREES | |
| 101 | 882 | about 8% in each middle decile | 6.5–9.9% (deciles 2–9) | AGREES | |
| 102 | 883–884 | lower voice: 9–13% in each of the first two deciles | 9.9–12.5% | AGREES | |
| 103 | 884 | and again at the end (13–20%) | 13.0 / 13.1 / 20.2 | AGREES | |
| 104 | 886 | equal-named 29.4% in the upper voice's last tenth | 29.4% | AGREES | |
| 105 | 887 | 20.2% in the lower's | 20.2% | AGREES | |
| 106 | 890 | 1,162,935 dyad transitions | 1,162,961 (definition in the header) | DIFFERS (MINOR) | +26 (0.002%) |
| 107 | 890 | 63.3% are oblique | 63.28% | AGREES | |
| 108 | 890 | 426,797 both-moved events | 427,025 | DIFFERS (MINOR) | +228 (0.05%); 63.3% and every share below agree |
| 109 | 891 | contrary 56.5% | 56.51% | AGREES | |
| 110 | 891 | similar non-parallel 32.7% | 32.69% when "parallel" requires the same interval size (M3 → M3); 17.23% when any 3rd → 3rd or 6th → 6th counts | DEFINITION-DEPENDENT | |
| 111 | 891 | parallel 3rds/10ths 6.6% | 6.56% same-size only (28,009); 19.02% generic (81,224) | DEFINITION-DEPENDENT | MATERIAL for a reader who takes "parallel thirds" in the ordinary sense (major and minor thirds in succession) — the ordinary figure is three times the printed one |
| 112 | 892 | parallel 6ths 1.9% | 1.86% same-size; 4.86% generic | DEFINITION-DEPENDENT | |
| 113 | 892 | parallel 4ths 2.3% | 2.32% | AGREES | |
| 114 | 892–893 | every figure within a point and a half of the 37-movement corpus | — | NOT RECOMPUTABLE | |
| 115 | 895 | 76 fifths | 76 | AGREES | |
| 116 | 895 | 76 octaves | 76 | AGREES | |
| 117 | 895 | 152 events in 426,797 | 152 (in 427,025) | AGREES | |
| 118 | 896 | 0.036% | 0.036% | AGREES | |
| 119 | 896 | 0.18 per thousand each | 0.178 | AGREES | |
| 120 | 900 | 110 literal unison-doubling motions | 110 | AGREES | |
| 121 | 902 | 6,291 similar motions into a perfect interval with the upper voice leaping | 6,291 — similar, non-parallel motion arriving on a 5th or octave (unison excluded) with the written-upper voice moving more than 2 semitones | AGREES | reproduced only with the unison excluded (6,553 with it) and the written-upper voice (6,445 if the higher-sounding voice is meant) |
| 122 | 905 | 2,422 chains of length ≥ 2 | 2,451 (same-size parallel 3rds/6ths in consecutive transitions of one pair; an oblique motion breaks the chain) | DIFFERS (MINOR) | +29; the generic reading gives 19,792 chains, so the chain figures also rest on the same-size reading |
| 123 | 905 | length 2 ×2,091 | 2,117 | DIFFERS (MINOR) | |
| 124 | 905 | 3 ×255 | 255 | AGREES | |
| 125 | 906 | 4 ×69 | 71 | DIFFERS (MINOR) | |
| 126 | 906 | 5 ×6 | 7 | DIFFERS (MINOR) | |
| 127 | 906 | one of 6 or more | 1 (length 7) | AGREES | |
| 128 | 906 | max 7 | 7 | AGREES | |
| 129 | 906 | small corpus "never longer than 4" | — | NOT RECOMPUTABLE | |
| 130 | 912–914 | one bar either side; half-tactus grid; at least two bars | a 1,536-tick halo (open-interval overlap), a 192-tick grid and a 3,072-tick minimum reproduce all 1,805 rows of `subset_spans.csv` exactly | AGREES | the grid in force is a quarter (semiminim), which is half a tactus only if the tactus is the minim; a 384-tick grid reproduces 1,168 rows and gives 82.2% full ensemble |
| 131 | 917 | Full ensemble active 80.8% | 80.76% (fraction of 480,670 grid samples) | AGREES | |
| 132 | 917 | one voice resting 11.7% | 11.66% | AGREES | |
| 133 | 918 | two or more resting 7.6% | 7.57% | AGREES | |
| 134 | 918 | 1,803 reduced sections | 1,805 (file rows and recomputation) | DIFFERS (MINOR) | the motet's two sections are new since the re-run (cf. row 1) |
| 135 | 918 | median 20 quarters | 20 | AGREES | |
| 136 | 918 | p90 33 | 33 | AGREES | |
| 137 | 918 | max 224 | 224 | AGREES | |
| 138 | 920 | bass 1,022 | 1,022 | AGREES | |
| 139 | 920 | tenor 1,018 | 1,018 kern "tenor" (plus one MIDI "Tenor") | AGREES | |
| 140 | 920 | cant 549 | 549 | AGREES | |
| 141 | 920 | calto 429 | 429 | AGREES | |
| 142 | 921 | barit 62 | 62 | AGREES | |
| 143 | 922 | 4-of-5 (353) | 353 | AGREES | |
| 144 | 922 | 3-of-4 (343) | 344 (file and recomputation) | DIFFERS (MINOR) | the motet's new 3-of-4 section |
| 145 | 924 | 83.8% of consecutive reduced sections use a different subset | 83.85% (706 of 842) | AGREES | |
| 146 | 925 | small corpus's 73% | — | NOT RECOMPUTABLE | |
| 147 | 927 | from 67.0% | — | NOT RECOMPUTABLE | pre-repair configuration |
| 148 | 928 | Four fifths of Palestrina's time | 80.76% | AGREES | |
| 149 | 929 | median five bars | median 20 quarters = five semibreves = 2.5 bars of 4/2 | DIFFERS (MATERIAL) | unit slip; repeated in §10 item 34 (line 1122) |
| 150 | 936 | phrases ≥ 5 notes | 43,753 of 45,719 phrases, equal to the entry count | AGREES | |
| 151 | 936–937 | first four intervals matching in direction and within one semitone, clustered within an 8-bar window | successive entries in a point are never more than 64 quarters (8 bars) apart; but 81 of 7,330 points hold an entry whose first four stored intervals match no earlier entry within one semitone (the direction clause makes no difference) | DIFFERS (MINOR) | the rule as stated is approximate, or the stored Head is not the head the detector compared; the window is a chaining window — points span up to 304 quarters |
| 152 | 944 | 60.6% of entries participate in a point | 60.55% | AGREES | |
| 153 | 944 | (26,497 of 43,753) | 26,494 of 43,753 | DIFFERS (MINOR) | −3, cf. row 1 |
| 154 | 944 | 7,330 points | 7,330 clusters of ≥ 2 entries | AGREES | |
| 155 | 945 | median 3 entries per point | 3 | AGREES | |
| 156 | 945 | max 28 | 28 | AGREES | |
| 157 | 945 | four-bar window 56.4% and 7,190 points | — | NOT RECOMPUTABLE | configuration no longer run |
| 158 | 947 | lags median 12 quarters | 12 (19,164 successive lags) | AGREES | |
| 159 | 948 | 4 ×2,826 | 2,829 | DIFFERS (MINOR) | cf. row 153 |
| 160 | 948 | 8 ×2,330 | 2,329 | DIFFERS (MINOR) | |
| 161 | 948 | 12 ×2,195 | 2,198 | DIFFERS (MINOR) | |
| 162 | 948 | 16 ×2,053 | 2,053 | AGREES | |
| 163 | 948 | 20 ×1,301 | 1,303 | DIFFERS (MINOR) | |
| 164 | 948 | 24 ×1,256 | 1,257 | DIFFERS (MINOR) | |
| 165 | 947–948 | the common values are all multiples of four quarters | the six commonest lags are 4, 8, 12, 16, 20, 24; next come 0 (687), 6 (675), 28 (664) | AGREES | |
| 166 | 951 | unison/octave 37.3% | 37.29% (ordered pitch-class interval between successive entries; simultaneous entries kept in file order) | AGREES | |
| 167 | 951 | 4th-class 24.7% | 24.66% (24.53% if simultaneous entries are ordered by rank) | AGREES | |
| 168 | 951 | 5th-class 23.7% | 23.71% | AGREES | |
| 169 | 951 | other 14.3% | 14.34% | AGREES | |
| 170 | 952 | old 40.4 / 24.5 / 21.3 / 13.8 | — | NOT RECOMPUTABLE | |
| 171 | 954 | rhythm of the head preserved 70.3% | 70.32% when the first THREE durations are compared; 61.37% for the full stored rhythm (up to four durations); 75.42% for the first two | DEFINITION-DEPENDENT | |
| 172 | 954 | old 67.3% | — | NOT RECOMPUTABLE | |
| 173 | 955 | descending register 1,749 | 1,749 under a non-strict rank order (a voice re-entering counts as continuing), simultaneous entries in file order; 1,776 strict | DEFINITION-DEPENDENT | reproduced by the first reading |
| 174 | 955 | ascending 1,935 | 1,935 non-strict; 1,756 strict | DEFINITION-DEPENDENT | |
| 175 | 955 | mixed 3,646 | 3,646 = 3,376 mixed + 270 points whose entries all lie in one voice; 3,798 strict | DEFINITION-DEPENDENT | |
| 176 | 965 | 5,395 of 7,330 clusters hold slightly differing heads | 5,395 | AGREES | |
| 177 | 968 | 1,296 of 1,319 movements contain at least one point | 1,296 (census rows; and from `imitation_entries.csv`) | AGREES | |
| 178 | 968–969 | points per movement median 4 (min 1, max 43) | 4 (1, 43) | AGREES | |
| 179 | 969 | distinct subjects median 4 (min 1, max 39) | 4 (1, 39) | AGREES | |
| 180 | 970 | small corpus said 7 and 7 | — | NOT RECOMPUTABLE | |
| 181 | 971 | repeats 362 of 7,330 (4.9%) | 362; 4.94% | AGREES | |
| 182 | 972 | small corpus 10.9%; four-bar window 9.9% | — | NOT RECOMPUTABLE | |
| 183 | 975 | beginning 32/3,313 (1.0%) | 32 / 3,313 = 0.97% | AGREES | |
| 184 | 975–976 | middle 138/2,577 (5.4%) | 138 / 2,577 = 5.36% | AGREES | |
| 185 | 976 | end 192/1,440 (13.3%) | 192 / 1,440 = 13.33% | AGREES | |
| 186 | 977 | 3,281 → 2,439 → 1,248 | identical | AGREES | |
| 187 | 977 | small corpus 2.0 / 10.9 / 22.5 | — | NOT RECOMPUTABLE | |
| 188 | 979 | 19 of 1,296 movements (1.5%) | 19; 1.47% | AGREES | |
| 189 | 980 | small corpus's 1/37 | — | NOT RECOMPUTABLE | |
| 190 | 985 | 7,330 points' heads | 7,330 rows | AGREES | |
| 191 | 988 | openings of 5–7 tones | heads carry 4, 5 or 6 intervals (247 / 411 / 6,672), i.e. 5–7 tones | AGREES | |
| 192 | 991 | Intervals (43,075) | 43,075 | AGREES | |
| 193 | 991 | whole step 42.4% | 42.41% | AGREES | |
| 194 | 991 | half step 22.0% | 21.98% | AGREES | |
| 195 | 991 | repeated note 13.7% | 13.72% | AGREES | |
| 196 | 992 | minor third 9.5% | 9.53% | AGREES | |
| 197 | 992 | fourth 5.0% | 4.99% | AGREES | |
| 198 | 992 | major third 3.9% | 3.85% | AGREES | |
| 199 | 992 | fifth 3.0% | 3.04% | AGREES | |
| 200 | 992 | octave 0.4% | 0.41% | AGREES | |
| 201 | 992 | minor sixth 0.1% | 0.08% (35); one major sixth also occurs and is not listed | AGREES | |
| 202 | 993 | zero tritones and zero sevenths | 0 and 0 | AGREES | |
| 203 | 994 | 64.4% steps | 64.38% | AGREES | |
| 204 | 994 | against 54.9%; 13.7% against 19% | — | NOT RECOMPUTABLE | |
| 205 | 995–996 | fourths 1,501 up / 648 down | 1,501 / 648 | AGREES | |
| 206 | 996 | octaves 125/50 | 125 / 50 | AGREES | |
| 207 | 996 | minor sixth 35/0 | 35 / 0 | AGREES | |
| 208 | 997 | major thirds 455/1,204 | 455 / 1,204 | AGREES | |
| 209 | 997 | fifths 508/800 | 508 / 800 | AGREES | |
| 210 | 997 | minor thirds and steps are balanced | minor thirds 1,947 up / 2,156 down (47.5% up); whole steps 9,026 / 9,240 (49.4%); half steps 4,221 / 5,246 (44.6% up) | AGREES | qualitative; half steps lean down 55:45, so "balanced" is generous for them |
| 211 | 998 | opening whole step 32.5% | 32.47% | AGREES | |
| 212 | 998–999 | repeated note 31.8% | 31.76% | AGREES | |
| 213 | 999 | small corpus 42.5% | — | NOT RECOMPUTABLE | |
| 214 | 1000 | half step 11.3% | 11.28% | AGREES | |
| 215 | 1000 | minor third 10.1% | 10.07% | AGREES | |
| 216 | 1000 | rising fourth 6.1% | fourth openings 6.07% of heads (445), 354 of them rising | AGREES | |
| 217 | 1000 | 354 of 445 upward, 79.6% | 354 / 445 = 79.55% | AGREES | |
| 218 | 1000–1001 | major third 4.2% | 4.23% | AGREES | |
| 219 | 1001 | fifth 4.0% | 3.96% | AGREES | |
| 220 | 1001 | octave 0.1% (all up) | 10 heads = 0.14%; 9 up, 1 DOWN | DIFFERS (MINOR) | the "all up" claim fails by one head |
| 221 | 1002 | median 5 semitones | 5 | AGREES | |
| 222 | 1002 | p10 4 | 4 | AGREES | |
| 223 | 1002 | p90 9 | 9 | AGREES | |
| 224 | 1002 | max 16 | 16 | AGREES | |
| 225 | 1002 | exactly a fourth (39.5%) | 39.45% (span 5 semitones) | AGREES | |
| 226 | 1003 | exactly a fifth (27.4%) | 27.44% (span 7) | AGREES | |
| 227 | 1003 | covers 66.9% of all heads | 66.89% | AGREES | |
| 228 | 1003–1004 | small corpus 66%; 386-item sample | — | NOT RECOMPUTABLE | |
| 229 | 1004–1005 | span ≤ 4 semitones 11.9% | 11.91% | AGREES | |
| 230 | 1005 | a full octave 3.6% | 3.64% | AGREES | |
| 231 | 1005–1006 | Spans of a sixth are rare (127) — the sixth is skipped | 127 is the number of heads spanning 6 SEMITONES (an augmented fourth / tritone); heads spanning a sixth (8 or 9 semitones) number 895 = 12.2% of all heads (473 minor, 422 major) | DIFFERS (MATERIAL) | the semitone count was read as an interval name; the "sixth is skipped" conclusion does not hold — the tritone span is what is skipped |
| 232 | 1007 | 67.5% change direction twice or more | 67.54% | AGREES | |
| 233 | 1008 | 26.4% once | 26.43% | AGREES | |
| 234 | 1008 | monotone 6.0% | 6.03% | AGREES | |
| 235 | 1008 | first move up 37.5% / down 30.8% / repeat 31.8% | 37.46 / 30.78 / 31.76 | AGREES | |
| 236 | 1009 | first tone median a semibreve (4 quarters) | 4 | AGREES | |
| 237 | 1009 | mean 3.57 | 3.574 | AGREES | |
| 238 | 1009–1010 | 2.52 for tones 2–4 | 2.522 (21,990 durations) | AGREES | |
| 239 | 1010 | 53.3% of heads open long-first | 53.26% (the file's flag and a recomputation from the durations both give 3,904) | AGREES | |
| 240 | 1011 | small corpus 50.8% | — | NOT RECOMPUTABLE | |
| 241 | 1093–1096 | item 26: at least a breve; 25.4%; median 11q; ~7 per movement; median 3 chord changes; 46.6% | equal to §7.1 (rows 7–11, 15) | AGREES | §10 matches §7; the 46.6% carries §7.1's definition dependence |
| 242 | 1097–1098 | item 27: simultaneity +0.50, attack density −0.50, exact restore after | equal to §7.2 lines 804–805; the table itself gives +0.54 / −0.55 and −0.58 | DIFFERS (MINOR) | repeats rows 34–35; "exact restore" = before/after within 0.01–0.2 of each other, which holds |
| 243 | 1099–1100 | item 28: 2.86 quarters; 61.5%; 39.5 / 32.5 / 16.6 | equal to §7.4 (rows 47, 50–53) | AGREES | 61.5% carries row 50's definition dependence |
| 244 | 1101 | item 29: only 7.7% end at a cadence | equal to §7.4 (row 44) | AGREES | |
| 245 | 1102–1103 | item 30: 86.5–94.8% | equal to §7.3 (row 39) | AGREES | |
| 246 | 1104–1106 | item 31: 72.9%; ~16 quarters; bare 5ths at double rate in the first tenth; 68.6%; 72.8% | equal to §7.5 (rows 55, 59, 64, 65, 67–68); 10.1% against 3.4–4.9% is two to three times | AGREES | 72.8% carries row 65's non-reproduction |
| 247 | 1109–1115 | item 32: 36.0%; 23.9–37.9%; 6 quarters; 5 semitones; 5.8%; 1.3%; 34–44%; 0.01%; 27–29% | equal to §8.1 (rows 73, 76–78, 83, 90–98, 100) | AGREES | |
| 248 | 1116–1119 | item 33: 56.5%; chains of 2–4, longer negligible; 152 in 426,797; 0.036% | equal to §8.2 (rows 108–109, 117–118, 122–128) | AGREES | 426,797 carries row 108's count difference |
| 249 | 1120–1124 | item 34: 83.8%; 80.8%; 11.7%; 7.6%; median five bars; (88.7% and 67.0% before) | equal to §8.3 (rows 131–133, 145, 149); 88.7 / 67.0 historical | DIFFERS (MINOR) | repeats the "five bars" unit slip of row 149 |
| 250 | 1127–1130 | item 35: 60.6%; 12q; 37.3 / 24.7 / 23.7; 70.3%; 1,749 / 1,935 / 3,646 | equal to §9 (rows 152, 158, 166–168, 171, 173–175) | AGREES | |
| 251 | 1131–1133 | item 36: 66.9%; 67.5%; 53.3%; fourths and octaves up, thirds and fifths down; zero tritones and sevenths | equal to §9.2 (rows 202, 205–209, 227, 232, 239) | AGREES | "thirds lean down" generalises §9.2's "major thirds lean down; minor thirds balanced" (minor thirds are 47.5% up) |
| 252 | 1134–1136 | item 37: 4.9%; 1.0 / 5.4 / 13.3; 1.5% | equal to §9.1 (rows 181, 183–185, 188) | AGREES | |

## Findings

1. **Stale counts after the 2026-10-24 re-run (lines 770, 771, 779, 793, 803, 827, 918, 922, 944, 948; MINOR).** Ten whole-number counts in these sections are a few units off today's files while every percentage, median and ratio around them agrees: 72,479 runs (file 72,476), 9,015 blocks (9,026) and 695 of them at a cadence (696), 24,499 semibreve-bound blocks (24,532), 7,751 and 23,159 windowed blocks (7,761 and 23,192), 1,803 reduced sections (1,805) with 343 of the 3-of-4 kind (344), 26,497 participating entries (26,494), and the lag counts 2,826 / 2,330 / 2,195 / 1,301 / 1,256 (2,829 / 2,329 / 2,198 / 1,303 / 1,257). The pattern — the one MIDI motet gaining a handful of blocks and two reduced sections — fits the brief's note that the motet was re-read in original values on 2026-10-24; the text was not refreshed. No reader would conclude anything different.

2. **Tolerant blocks are not pinned down (lines 785–786; DEFINITION-DEPENDENT).** The document says 13,635 tolerant blocks spanning 46.6% of sounding time with 41.4% net triad content. Bridging any run of non-triad slices up to one semiminim (192 ticks) gives 13,592 blocks, 46.75% and 41.50%; bridging only a single short slice gives 13,560, 45.83% and 40.84%; bridging only dissonant interruptions gives 13,337, 45.43% and 40.50%. None lands on the printed figures, although the strict blocks reproduce exactly, so the bridging rule has a detail the text does not state. The headline ("about a fifth of sounding time is interrupted chordal writing") holds under all three.

3. **The §7.2 caption's "full 2-semibreve windows" means "windows holding at least one attack" (line 793; MINOR).** The table's figures are reproduced to the printed digit only when the block set is "pre and post windows each contain an attack event" (7,761 blocks today). Requiring both windows to lie wholly inside the movement gives 7,710 blocks and moves the "before" attack density to 2.60.

4. **The switch deltas are misstated against the table's own numbers (lines 804–805 and §10 item 27, lines 1097–1098; MINOR).** The prose says simultaneity +0.50 in / −0.50 out and attack density −0.50 in / +0.78 out. The table gives 2.31 → 2.85 → 2.30 (that is +0.54 / −0.55) and 2.59 → 2.01 → 2.79 (that is −0.58 / +0.78); the mean per-block deltas are the same. The "−0.50" for attack density is simply wrong, and §10 repeats it.

5. **The strong/weak/off split inside blocks depends on how 3/2 bars are read (lines 831–832 and §10 item 28; DEFINITION-DEPENDENT).** The printed 61.5% / 33.7% / 4.8% is reproduced exactly only when, in the 115 movements whose bars are shorter than eight quarters, just the first minim counts as strong and the third and fifth quarters as weak. Applying the brief's rule (beats 1 and 5 strong in every bar) gives 63.4% / 31.8% / 4.8%. The document should say which it means.

6. **The decile shares depend on how a slice that straddles a decile boundary is counted (lines 840–841 and §10 item 31; DEFINITION-DEPENDENT).** Assigning each slice to the decile of its start tick reproduces 39.5%, 63.4% and 68.6% exactly; splitting slice time exactly at the boundaries gives 39.2%, 62.5% and 69.6%. The shape of the finding is the same either way.

7. **"72.8% within a quarter of a suspension-cadence arrival" could not be reproduced (line 841 and §10 item 31; DEFINITION-DEPENDENT).** Taking the 9,806 non-evaded suspension cadences and the time within one quarter either side of each arrival, the complete-triad share is 70.9% (whether pooled or averaged per cadence); around all 26,533 suspension-bearing arrivals it is 60.4%; the arrival slice alone gives 59.2%; a sweep of 49 windows from four quarters before to four after never gives 72.8. Every reading is well above the 58.2% baseline, so the sentence's conclusion stands, but the number itself needs its definition stated.

8. **"70% of D-open time" is a slice count, not a time share (line 846; MINOR).** Bare-fifth slices with three voices or fewer are 70.0% of such slices but 68.6% of such time. The sentence names time.

9. **The §8.2 totals differ slightly (lines 890–891; MINOR).** Under the definition stated in the header I count 1,162,961 dyad transitions and 427,025 both-moved events against the document's 1,162,935 and 426,797 — differences of 26 and 228. The oblique share (63.3%), the contrary share (56.5%) and all the perfect-parallel figures agree, so the small gap is a boundary detail in what counts as a transition, not a different measurement.

10. **"Parallel 3rds/10ths 6.6%, parallel 6ths 1.9%, similar non-parallel 32.7%" count only same-size parallels (lines 891–892 and §10 item 33; DEFINITION-DEPENDENT, MATERIAL for interpretation).** Those three figures are reproduced (6.56%, 1.86%, 32.69%) only when a parallel third means a major third followed by a major third, or a minor by a minor. In the ordinary musical sense — any third followed by any third in the same direction — parallel thirds are 19.0% of both-moved motions, parallel sixths 4.9%, and the remaining similar motion 17.2%. A reader using 6.6% as "how often Palestrina writes parallel thirds" would be low by a factor of three. The chain figures (2,422 chains; see finding 11) rest on the same narrow reading: the generic reading gives 19,792 chains with one of length 22.

11. **The parallel-chain counts differ by a little (lines 905–906; MINOR).** With same-size parallels and an intervening oblique motion ending a chain, I find 2,451 chains of two or more (2 ×2,117, 3 ×255, 4 ×71, 5 ×7, one of 7) against the document's 2,422 (2 ×2,091, 3 ×255, 4 ×69, 5 ×6, one of 6 or more, max 7). The maximum of 7 and the "longer is negligible" conclusion hold.

12. **"Half-tactus grid" is a quarter-note grid (line 913; observation).** The section boundaries in `subset_spans.csv` are all multiples of 192 ticks, and only a 192-tick sampling grid with a one-bar open-interval halo reproduces all 1,805 rows; a 384-tick grid (half a semibreve tactus) reproduces 1,168 rows and would give 82.2% full ensemble instead of 80.8%. The phrase is right only if the tactus is the minim. Not a defect in the numbers, which all agree, but the words could mislead someone re-implementing it.

13. **"Median five bars" is a unit slip (line 929 and §10 item 34, line 1122; MATERIAL).** The median reduced section is 20 quarters, which is five semibreves, that is two and a half bars of 4/2 — the document's own unit everywhere else ("one bar of 4/2 = 8 quarters"). A reader would think reduced sections are twice as long as they are; a generator built on "five bars" would rest voices far too long.

14. **The stated detector rule is not exactly what the clusters obey (lines 936–937; MINOR).** In 81 of the 7,330 points, some entry's first four stored intervals match no earlier entry of the point within one semitone, whichever way the direction clause is read. Either the rule is a simplification or the stored Head is not the head the detector compared. The eight-bar window is confirmed as a chaining window: successive entries are never more than 64 quarters apart, while a point can span up to 304 quarters.

15. **"Rhythm preserved 70.3%" compares only the first three durations (line 954 and §10 item 35; DEFINITION-DEPENDENT).** Comparing the first three durations of successive entries gives 70.32%; comparing the whole stored rhythm (up to four durations) gives 61.4%; the first two give 75.4%. The text does not say how much of the rhythm is compared.

16. **The entry-order counts use a non-strict register order (line 955 and §10 item 35; DEFINITION-DEPENDENT).** "Descending 1,749, ascending 1,935, mixed 3,646" is reproduced exactly only when a voice re-entering counts as continuing the direction and simultaneous entries are kept in file order; 270 of the "mixed" points are single-voice re-entries. Under a strict reading the counts are 1,776 / 1,756 / 3,798. The conclusion (no preference for entering from the top) holds either way.

17. **"Octave 0.1% (all up)" is false by one head (line 1001; MINOR).** Ten heads open with an octave; nine rise and one falls.

18. **"Spans of a sixth are rare (127) — the sixth is skipped" misreads a semitone count as an interval name (lines 1005–1006; MATERIAL).** The 127 heads are those spanning exactly 6 semitones — an augmented fourth, the tritone. Heads spanning a sixth (8 or 9 semitones) number 895, 12.2% of all heads, more than the full-octave spans (267) and more than a third of the fifth spans. What Palestrina's heads skip is the tritone span, not the sixth; the bold conclusion should be rewritten.

19. **"Minor thirds and steps are balanced" is generous for the half step (line 997; observation).** Minor thirds are 47.5% up, whole steps 49.4%, but half steps 44.6% up / 55.4% down. Whole steps and minor thirds are balanced; half steps lean down.

20. **Data vintage (observation).** `subject_census.csv` and `subject_head_shapes.csv` are dated 2026-08-15, before the re-run that every other file in this audit reflects. Their totals (7,330 points, 7,330 heads, 1,296 movements) still agree with today's `imitation_entries.csv`, so nothing visible is inconsistent, but §9.1–§9.2 rest on files that were not re-generated.

21. **In passing, outside my sections (observation for the §1/§6 auditors).** `slices.csv` holds 297,556 rows against §1's 297,565, and today's slice-class counts read D-imperfect 42,187, D-open 14,653, U 5,768 against §6.1's 42,192 / 14,655 / 5,770 — the same re-run staleness as finding 1.
