# Palestrina corpus — measured constraints and heuristics

Written 2026-08-06 for **ISS-093** (the Palestrina / Byrd / Lassus style triangle). Every number
in this document is **measured from the corpus described in §1** — not estimated, not taken from
literature. This replaces "designer defaults" for the Palestrina corner wherever a slider it
covers exists (per the 2026-07-05 playground reframe: corpus quantities are updatable defaults,
and this is the update). Companion documents: `large_scale_phenomena_palestrina_byrd_lassus.md`
(above-the-motif design briefing), `surface_level_data_palestrina_byrd_lassus.md` (motivic level).

**Verification protocol, and where it has and has not been met.** On the original 37-movement
corpus every headline statistic was re-derived by independent agents writing their own code
against raw CSV dumps (never the analyzer's source), in two adversarial rounds; all checks
agreed within tolerance, and sampled event classifications (dissonance kinds, texture windows)
were spot-verified row by row.

**Everything measured from 2026-08-15 onward has had ONE round, by its own author** — the
1,319-movement enlargement, the ISS-162 / ISS-163 / ISS-164 repairs, §13, §14, §15, and the
2026-08-16 re-quote. Each headline was re-derived from the raw CSVs by separate code, which is
the first half of the standard; none was handed to an independent reader, which is the second.
That single round found **nine** defects, several in material already checked once: the station
table's start-tick binning (§15.8), the line battery's voice-name key (§3.4), ISS-163's third
instance in the tension analyzer, two arithmetic slips in §15's prose, a rank-bucketed ornament
constraint that survived the ISS-162 repair (§4, §10 item 17), the reversal of the 4-3 and 2-3
suspension order, the peak-position conflation between §3.3 and §3.4, §10 item 34 carrying
sectioning figures measured before the ISS-164 repair (67.0% against §8.3's 80.8%), and §15.1's
census caption claiming a 0.10% cutoff the table never had. They are catalogued in **ISS-166**.
**Read the post-2026-08-15 numbers as measured but not independently audited.** The independent
two-round audit was run on 2026-10-24 (ISS-166, `Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`);
its findings are being ruled on and corrected.

The technique that found all nine is the one to reach for first: **put each new number beside
the number it replaces and demand a reason for the difference.** "The corpus is twenty times
larger" is a reason. No reason at all is a defect.

---

## 1. The corpus and its properties

**Rewritten 2026-08-15. Every number in this document now comes from a corpus 18.9 times the
size of the one it was first measured on** (ISS-161, ruling D176). The previous figures, taken
from 37 movements, are in git history at commit 5dd4ab9 and before.

**1,319 movements: 101 Masses and one motet. 6,309 sounding voices. 670,523 notes.**

Two sources, merged:

| source | movements | format | spelling |
|---|---|---|---|
| Miller/Aarden Humdrum kern (music21 `corpus/palestrina`) | 1,318 | `*.krn` | yes |
| learnchoralmusic.co.uk transcriptions | 1 (*Sicut cervus / Sitivit anima mea*) | `*.mid` | no |

The kern corpus was encoded by **John Miller** and converted to Humdrum by **Bret Aarden**. All
five Masses of the old MIDI corpus are in it, so the merge kept the kern encodings of those and
dropped 36 MIDI movements (34,325 notes), leaving the motet — which a Masses corpus does not
hold — as the one MIDI survivor. The decision on every contested movement is in
`Tools\PalestrinaCorpus\Results\corpus_overlap.csv`.

**Neither source is in the repository.** Both are third parties' work, measured here and never
redistributed; the kern files additionally state "Rights to all derivative electronic formats
reserved" and cite a licensing agreement whose address no longer resolves — the agreement itself
was recovered from the Internet Archive on 2026-10-20 (non-commercial individual use, no
redistribution; ISS-161, `THIRD-PARTY-NOTICES.md`). Obtain
your own copies with `Corpus\fetch_palestrina_kern.ps1` and
`Corpus\download_palestrina_curated.ps1`; both write SHA-256 manifests. See
`Tools\PalestrinaCorpus\README.md`.

### 1.1 THE NOTATIONAL UNIT CHANGED, and every duration in this document with it

The old corpus was transcribed into **4/4 with the quarter carrying the original minim's
function**. The kern corpus is in **original mensural values — 4/2, where the minim is a half
note**. Ticks are 192 per quarter in both, so *every duration statement in this document is now
twice the tick value it was, for the same musical fact.*

Three measurements confirm the doubling rather than assume it, each landing on the identical
musical value:

| quantity | old (4/4 transcription) | new (4/2 original) | musical value |
|---|---|---|---|
| suspension length | 1 quarter, 93.5% | 2 quarters, 92.0% | **one minim** |
| median inter-cadence gap | 16 quarters | 32 quarters | **four bars** |
| suspension cadences per 100 quarters | 4.3 | 2.0 | **the same rate** |

**Read every note value in this document as the notated original**, not as a halved
transcription. A "minim" is 2 quarters = 384 ticks; a semibreve is 4 quarters = 768 ticks; the
4/2 bar is 8 quarters = 1,536 ticks, and its strong minims are beats 1 and 5.

**The one MIDI movement is read in original values too, since 2026-10-24** (ISS-161, his
decision "pool on those terms"). Until then the motet entered the corpus in its transcribed
frame, every named threshold meeting it at twice its musical value. The MIDI reader now doubles
its ticks and halves its time-signature denominators on read, and closes every gap shorter than
a semiminim between consecutive notes of a voice — the transcription cuts 2.8% of its notes a
32nd short, a convention the kern corpus has nowhere, and those gaps alone moved time-weighted
sonority shares by about 1.5 points on the five Masses both sources hold. The evidence is
`Tools\PalestrinaCorpus\Results\SOURCE_COMPARISON.md`: the five contested Masses measured in each
encoding separately by this analyzer's own code. Its verdict for reading this document against
its 37-movement predecessor: the grammar RATES (dissonance kinds, cadences, intervals, syncopes)
agree between the encodings within two standard errors; time-weighted sonority shares, the
duration mix and anything phrase-based do not — the MIDI's phrase count runs 19% above kern's on
the same music — so a difference in those between the old text and this one is partly the
encoding, not only the corpus.

The re-run of 2026-10-24 with the normalized reader moved counts throughout this document by small
amounts and a few shares at their last printed digit (397 report lines moved at the second decimal
or in a count); no conclusion moved. It also corrected one thing outright: **the motet's
transcribed eighths, musically semiminims, had been counted as fusae.** The fusa census is 9,178, not 9,400; fusae off the tactus 99.6%, not
99.0%; fusa runs of three or more number 33, not 54, every one exactly four long and none in Sicut
cervus; the corpus writes no run of six fusae and no semifusa anywhere. §5, §10 item 18 and §16
are corrected in place, the old figure named beside the new where a claim rested on it. The rest
of the text was refreshed to the re-run's data on 2026-10-24, wherever the ISS-166 independent
audit found it stale (`Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`). §18, which rested on
its 2026-08-19 files until then, was re-run on 2026-10-25 and re-quoted (§18.1, "Vintage").

### 1.2 What the encoding now carries, and what it still does not

- **Note spelling is present** on 1,318 of 1,319 movements: letter, octave and alteration, so a
  B♭ is distinguishable from an A♯ and a diminished fourth from a major third. This was the
  reason for taking kern over MIDI.
- **Editorial ficta is NOT marked, anywhere.** Counted across all 1,318 files: not one `i`,
  `X`, `x` or `y` signifier in any data token, and no `!!!RDF` record defining one. The corpus
  spells every note and says nothing about which accidentals stood in the print and which an
  editor supplied. Every altered note therefore carries `AccidentalSource.Unknown`. **Any
  statement in this document about ficta is inferred from sounding pitch, exactly as it was
  when the corpus was MIDI** — the encoding did not settle it.
- No spine splits or joins anywhere, no chords, meters 4/2 (1,204 — the MIDI motet among them
  since 2026-10-24, when its reader began reading it in original values; see §1.1), 3/2 (114),
  2/2 (1).
- Voices per movement: 4 (499), 5 (477), 6 (215), 3 (75), 8 (47), 7 (5), 2 (1).
- Every voice strictly monophonic: **0 overlapping notes and 0 zero-length notes** across
  670,523 notes.

**Caveats (verified, not repaired):**

1. Movements sound at various finals within a Mass — G and D within one Mass is common, and is
   ordinary modal practice rather than damage. All degree-relative statistics are
   transposition-proof; cross-mass absolute-pitch unions mix levels and should not be taken.
2. Reduced-voice Benedictus movements are genuine Palestrina practice, not file damage. The
   corpus holds 75 three-voice and one two-voice movement.
3. The old corpus's sequencer artifacts — sub-eighth articulation gaps of 32/72/144 ticks, and
   arrivals restruck rather than tied — were transcription facts and are gone with it. **Held
   anticipation into a cadential arrival is now measured, not inferred: 20 events in 9,806
   suspension cadences, 0.2%.** It is genuinely rare in the practice, which the old corpus
   could not have told us.

**Definitions used throughout.** A *phrase* = a run of one voice's notes with no internal rest
of a quarter or longer (**45,719 phrases; median 12 notes**, deciles 6/12/26 at p10/p50/p90).
The threshold barely matters: 96, 192 and 384 ticks give 45,719 / 45,719 / 45,694 phrases. A
*slice* = a span during which no voice attacks or releases (**297,556 slices**). Slice classes:
**T** complete triad; **X** dissonant set; **D-imperfect** 3rd/6th dyad; **D-open** bare
5th/4th; **U** single pitch class. A *block* = ≥ 1 semibreve of consecutive triad slices.

---

## 2. Cadences, by exact clausula form

**9,806 completed suspension cadences**; 44,718 plain stepwise octave-arrivals (only 7,060
phrase-final or followed by a stop — the rest are ordinary counterpoint, not cadences);
**16,727 cadential preparations that never complete**.

### 2.1 Kernel orientation
| form | count | share |
|---|---|---|
| 7-6 (cantizans above the tenorizans) | 6,003 | 61.2% |
| 2-3 (cantizans below) | 2,048 | 20.9% |
| bassizans-4-3 (suspended 4th over a bass that leaps; no tenorizans) | 1,755 | 17.9% |

The 37-movement corpus gave 56.5 / 24.5 / 19.0. The ordering holds and 7-6 gains.

### 2.2 Ficta, from sounding pitch
Of the 8,051 cadences that have a tenorizans at all (the 4-3 form has none):

| cantizans rise / tenorizans fall | count | share | reading |
|---|---|---|---|
| +1 / −2 | 6,583 | 81.8% | standard clausula with subsemitonium |
| +2 / −1 | 1,168 | 14.5% | phrygian clausula |
| +2 / −2 | 300 | 3.7% | whole-tone rise without ficta — nearly absent |

The old corpus gave 76 / 20 / 3.5. **The subsemitonium is commoner at scale than the small
corpus suggested, and the whole-tone rise stays negligible in both.** Still inferred from
sounding pitch — see §1.2.

### 2.3 Rhythm of the formula (near-invariant)
- Dissonance struck on a **strong minim** (beats 1 or 5 of the 4/2 bar): 9,473 of 9,806 =
  **96.6%**. A 3/2 bar is read at the same quarter positions, so a strike on its second minim
  (304 cadences) counts as off the strong minim; counting every minim of a 3/2 or 2/2 bar as
  strong would give 99.5%. The strike is not a column of the data but is worked back from the arrival,
  and the independent reconstructions land at 96.4–96.5%.
- Dissonance lasts **one minim** (2 quarters): **92.0%**. One quarter: 7.9%.
- Arrival on the following strong minim: **99.3%** — downbeat 6,083, mid-bar 3,651, a ratio of
  1.67 : 1 (the old corpus gave 1.86 : 1).

### 2.4 Resolution figure inventory
- Plain: suspension → step down → final: **83.6%** (6,913 falling a semitone, 1,282 a tone).
  The old corpus gave 84%.
- Ornamented with the lower-neighbor pair (−1, −3, −1 relative to the final) and its variants:
  **~13%**. The old corpus gave ~12%.
- The 14 commonest figures cover 98.2% of all cadences — the ornament stock is small.
- Held anticipation into the arrival: **20 events, 0.2%** — and now a fact about the practice
  rather than about a sequencer.

### 2.5 The lowest voice at the arrival
- A kernel voice is itself the lowest part in **4,620 of 9,806 (47.1%)** — the two-voice frame
  suffices nearly half the time. The old corpus gave 41%.
- Where a free lowest voice exists (5,186): **bassizans (falls a 5th 2,523 / rises a 4th 553)
  59.3%**; **steps up to the 6th degree 20.3%** (the deceptive family — the bass rises a step from
  the 5th degree instead of falling a fifth to the final, and the arrival tone becomes the third
  of a 6th-degree sonority); enters from rest **9.7%**; steps down 4.3%.
  **The 6th degree is measured, not inferred** (checked 2026-08-16): in **1,054 of 1,054** of these
  cadences the arrival sonority contains a sixth above the final, and 3 contain a second. Until
  that check this line read "steps up to the degree above the final", which is the 2nd degree and
  contradicted its own parenthesis. These are **completed, non-evaded** cadences — evasion is §2.7
  and a different measurement.

### 2.6 Arrival sonority
| arrival | count | share |
|---|---|---|
| complete triad (3rd and 5th) | 4,021 | 41.0% |
| third only | 1,524 | 15.5% |
| fifth only | 685 | 7.0% |
| unison / octave only | 509 | 5.2% |
| other | 3,067 | 31.3% |

Inside "other" the commonest sets above the final are [0+5+7] ×796, [0+5+8] ×377, [0+4+9] ×338,
[0+8] ×328 — the deceptive-family sonorities plus arrivals where another voice's suspension is
still resolving. **65.7% of suspension cadences are phrase-final** (6,441); only 57 are followed
by a full stop.

### 2.7 Evasion
**63.0% of cadential preparations do not complete** (16,727 evaded against 9,806 completed).
The old corpus gave 58%, so evasion is if anything commoner at scale. What happens instead:

| evasion | count | share of evaded |
|---|---|---|
| cantizans deflected | 5,125 | 30.6% |
| lower voice rests at the resolution moment | 3,867 | 23.1% |
| lower voice leaps (all intervals) | 3,867 | 23.1% |
| lower voice steps up | 2,442 | 14.6% |
| lower voice restruck | 1,168 | 7.0% |
| lower voice stops, irregular arrival, cantizans rests | 258 | 1.5% |

(Descending 7-6 chains are excluded from this count — they are texture, not cadence attempts.)

### 2.8 Cadence degrees
Aggregate over all 9,806 suspension cadences, relative to each movement's final:
**final 42.4%, 5th above 23.2%, 4th above 15.7%**, then 2nd 4.8%, minor 3rd 4.3%, minor 7th
3.8%, 6th 2.4%; everything else under 2%. The 37-movement corpus gave 44 / 21 / 15 — **this
distribution was already right, and 101 Masses barely moved it.**

Per-Mass character is real and large: phrygian-final Masses (*In duplicibus minoribus*) put
34% of their cadences on the 4th degree against 36% on the final, while *Gia fu chi m'ebbe
cara* puts more on the 5th (25) than the final (21). Use the per-Mass rows in §1456 of
`PALESTRINA_ANALYSIS.md` when modelling one mode, not the aggregate.

The last suspension cadence of a movement is on the final in **967 of the 1,276 movements that
have one (75.8%)** — against 28/37 = 75.7% in the old corpus, which is as close as two
independent samples come. 43 movements contain no suspension cadence at all. A plagal-type
extension after the last arrival (the lowest voice falling a fourth to the last note) is NOT
common: in each movement's last cadence row the lowest voice falls a fourth in 75 of 1,316
movements (5.7%), and at the movement's final onset in 9.7%. *(Until 2026-10-24 this sentence
called it "often"; no measurement supported that — ISS-166 audit, ledger row CL-5.)*

### 2.9 Cadential rhythm (spacing)
Inter-cadence gaps: **median 32 quarters (four 4/2 bars), p10 = 12, p90 = 88, max 300**
(n = 8,530). Median rate **2.0 suspension cadences per 100 quarters**. Consecutive cadences land
on the **same** degree **31.6%** of the time — the old corpus gave 31.8%.

All three are the same musical values the old corpus gave, re-expressed in original note values
(§1.1). The same-degree figure needed no conversion and matched to two significant figures.

### 2.10 The close by voice position (measured 2026-10-28; the counterpoint thread's A4)

Whether the top voice always carries the octave close — the counterpoint thread's cadence planner
closes it on the cadence tone an octave up, always (item A4 of its
`CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`). Report §24, `PalestrinaAnalysis\CadenceClose.cs`,
`cadence_close_by_voice.csv` (one row per voice per cadence, regenerated, not committed).

**The reading, each choice named.** The cadences are this section's structural ones: every
suspension cadence, and every plain stepwise arrival that ends a kernel voice's phrase or is
followed by a full stop, one per instant — 16,707 (9,804 suspension, 6,903 plain). A voice's
CLOSE is the note it sounds at the arrival instant; with none it is RESTING. The close is classed
against the cadence's own final (the pitch class it resolves to, not the mode's final). A close
on the final is read against the REFERENCE — the note the tenorizans arrives on, or the
cantizans's in the 1,755 cadences with no tenorizans: the voice IS the reference voice, sings
the final in unison with it, an octave or more above it, or below it.

| voice, which closes | n | is the reference | unison | octave above | octave below | fifth | major third | minor third | other | resting |
|---|---|---|---|---|---|---|---|---|---|---|
| top, every cadence | 16,707 | 17.5% | 0.9% | **28.7%** | 0.0% | 9.2% | 13.8% | 7.2% | 10.9% | 11.9% |
| top, suspension cadences | 9,804 | 16.4% | 1.0% | 29.1% | 0.0% | 11.0% | 16.3% | 7.1% | 7.3% | 11.8% |
| top, closes ending its phrase | 5,654 | 27.9% | 1.2% | **47.5%** | 0.0% | 7.8% | 12.1% | 1.6% | 1.9% | — |
| internal, every cadence | 48,958 | 19.5% | 5.6% | 11.5% | 4.7% | 17.7% | 8.3% | 5.7% | 12.6% | 14.4% |
| internal, closes ending its phrase | 14,534 | 36.1% | 8.5% | 17.7% | 8.1% | 14.6% | 6.9% | 1.3% | 6.7% | — |
| bottom, every cadence | 16,707 | 25.3% | 7.8% | 0.2% | 25.4% | 0.5% | 0.8% | 0.7% | 19.8% | 19.4% |
| bottom, closes ending its phrase | 5,547 | 44.6% | 12.0% | 0.1% | 33.5% | 0.2% | 0.1% | 0.0% | 9.4% | — |
| soprano (four voices), closes ending its phrase | 2,063 | 29.6% | 1.3% | **52.1%** | 0.0% | 6.4% | 9.6% | 0.9% | 0.1% | — |

Of the cadences at which it sounds, the voice closes on the final in any octave: top **53.4%**,
internal 48.4%, bottom **72.9%**. The top voice's role: cantizans at 31.5% of cadences (then an
octave above the reference 87.4%, in unison 2.2%, itself the reference 10.4% where there is no
tenorizans), tenorizans 14.2%, another voice 54.3% (then the major third 25.4%, the fifth 16.9%,
the minor third 13.3%, other 20.1%, resting 21.9%). "Other" is mostly the fourth above the final
(5 semitones: 1,226 of the top voice's 1,820, 1,328 of the bottom voice's 3,303) and the sixths
(8 or 9: 532 of the top's, 1,882 of the bottom's — §2.5's deceptive family). Suspension
cadences differ little from all cadences in the top voice.

So, directly: **the top voice does not always carry the octave close.** At a cadence it sings
the final an octave above the reference 28.7% of the time, sings the tenorizans itself 17.5%,
and closes on the fifth or a third 30.2% (it rests at 11.9%). Where the top voice ENDS ITS
PHRASE at the cadence the octave close is commoner — **47.5%**, the four-voice soprano 52.1% —
and the final in some form reaches 76.6% (83.0% for the four-voice soprano); the rest close on
the fifth (7.8%), a third (13.7%) or another tone (1.9%). The bass closes on the final far more often (72.9% when it
sounds), an octave below the reference or as the reference itself.

**One cadence read note by note:** Kyrie_82, the 7–6 cadence on F at m.8 — the cantus F4 (the
cantizans, an octave above the reference), the tenor F3 (the tenorizans, the reference), the
altus resting, the bass D3 (a minor third below the final F3, so its pitch class lies a major
sixth above the final's: "other"). The rows say exactly this.

**Verification, stated honestly:** one round, by its author — the cadence above read note by
note; the top voice as tenorizans 100.0% "is the reference" and as cantizans 0.0% fifth or third,
which the definitions require; the run otherwise unchanged. Not independently audited.

---

## 3. The melodic line

### 3.0 THE PER-VOICE ROWS ARE NOW BUCKETED BY VOICE POSITION (ISS-162, repaired 2026-08-16)

Until 2026-08-16 the analyzer bucketed voices by **rank number** and labelled the buckets with
the old MIDI corpus's channel scheme — rank 0 "Treble", 2 "Countertenor", 4 "Tenor", 6 "Bass".
That scheme was written for 4-to-7-voice movements with fixed channel assignments and does not
survive a corpus whose movements carry 2 to 8 voices: in a four-voice movement the lowest voice
is rank 3, and only 53 of 1,319 movements have a rank-6 voice at all, so the row labelled "Bass"
described the seventh voice of large-scoring works and nothing else.

Every per-voice row now groups by **voice position within its own movement — outer-top,
internal, outer-bottom** — which is defined for every movement whatever its voice count, and is
the grouping §3.4's line battery had right before the analyzer did. `VoicePart.Position` is
stamped by the corpus loader, so the analyzer, the tension analyzer and the auxiliary scripts
cannot derive it differently.

**The cross-check that had to hold, and does:** the outer-top rows reproduce the old rank-0 rows
exactly — 1,319 voices, median span 12 semitones, E3..A5, 9,121 phrases of ≥ 4 notes. Rank 0 was
always the top voice of every movement, so nothing about the top voice moves.

**What the repair changed, and it is not small.** The bottom voice is now measured on all 1,319
movements instead of 53:

| | old "Bass" row (rank 6) | new outer-bottom row |
|---|---|---|
| within-phrase intervals | 6,261 | **111,047** |
| repeated notes | 17.1% | 9.5% |
| step motion | 43.5% | **60.3%** |
| fourths | 14.8% | 9.0% |
| fifths | 12.8% | 9.4% |

**The lowest voice of the corpus is far more stepwise than the rank-6 row made it look** — 60%
step motion against 44%, and fourths and fifths take 18.4% of its motion rather than 27.6%. Any
rule written from the old row would have made generated bass lines much too disjunct.

A secondary cut by absolute rank is still printed in `PALESTRINA_ANALYSIS.md` §2, labelled
"rank 0…7" with no voice names attached. A rank is a rank.

### 3.1 Interval grammar (within phrases)

**Corpus-wide, all 624,804 within-phrase intervals** (670,523 notes less 45,719 phrase
starts) — this is the sound figure:

| repeat | step | 3rd | 4th | 5th | 6th | 8ve | 7th/tritone |
|---|---|---|---|---|---|---|---|
| 11.5% | 67.4% | 10.9% | 5.3% | 4.0% | 0.15% | 0.85% | ~0.00% |

By voice position within the movement (§3.0), which covers all 1,319 movements:

| position | n | repeat | step | 3rd | 4th | 5th | m6 | 8ve |
|---|---|---|---|---|---|---|---|---|
| outer-top | 136,642 | 11.8 | 72.3 | 10.1 | 3.6 | 1.6 | 0.2 | 0.37 |
| internal | 377,115 | 11.9 | 67.7 | 11.3 | 4.9 | 3.2 | 0.1 | 0.92 |
| outer-bottom | 111,047 | 9.5 | 60.3 | 10.4 | 9.0 | 9.4 | 0.1 | 1.21 |

**The gradient is real and it runs top to bottom, but it is gentler than the rank rows made it
look.** Fourths and fifths take 5.2% of the top voice's motion, 8.1% of an internal voice's and
18.4% of the bottom's; step motion falls 72.3 → 67.7 → 60.3. The old rank-6 row put the bottom
at 27.6% fourths-and-fifths and 43.5% step, which is the seventh voice of eight-voice writing,
not the corpus's bass. **Internal voices sit between the outer two on every column** — the same
finding §3.4 reports for contour.

- **The forbidden leaps hold, and now at a scale that means something: 1 direct tritone, 3
  direct sevenths, 2 beyond-octave leaps in 624,804 intervals** — six events, 0.001%. The old
  corpus could only say "none in 33,000".
- Large-leap inventory: **octave up ×3,862 against octave down ×1,463** (ascending 2.6×, where
  the old corpus said 3.4×); **minor 6th up ×814 against down ×7** — the ascending-minor-6th
  rule is corpus-real at 99.1%, and the old corpus's "down: none" was a small-sample absolute.
  Major 6th up ×54, down ×1.
- Steps are **47.2% up / 52.8% down**; leaps of a fourth or larger **54.1% up / 45.9% down** —
  rise by leap, descend by step, though less sharply than the 58/42 the small corpus gave. Thirds
  go the other way (37.0% up), and counting them as leaps reverses the split to 45.3 / 54.7.

### 3.2 Leap recovery
After a leap ≥ 4th (n = **54,651** with a following note): **opposite direction 76.4%**, by
step 51.9%, opposite step 45.3%. By size:

| leap | n | recovered by opposite step |
|---|---|---|
| 4th | 29,061 | 50.3% |
| 5th | 19,632 | 33.2% |
| minor 6th | 821 | 70.4% |
| octave | 5,076 | 58.8% |

**Ascending leaps recover by opposite step 50.7% against descending leaps' 37.8%** — the
descent continues more freely, exactly as the old corpus found (48% vs 36%). The dip at the
5th is real and was in the old data too: a leap of a fifth is the one large interval the line
will carry on past.

Consecutive same-direction leaps, a third counting as a leap here: **3,788, 0.61% of
intervals** (old 0.69%; fourths and larger only, 659), nearly all
triad-outlines — −3,−4 ×969, −4,−3 ×696, +4,+3 ×500, −5,−7 ×312.

### 3.3 Phrase contour and extrema (top voice — 9,121 phrases of ≥ 4 notes)
- Phrase maximum touched **once 57.6%**, twice 25.1%, three or more 17.3%; at most twice 82.7%.
  The minimum is touched once 64.3%.
- **The peak comes early**: median position **0.286**, with 27.4% of maxima in the first tenth
  of the phrase. The minimum's median position is 0.46 and its distribution is U-shaped —
  22.0% in the first decile, 18.1% in the last. The line rises fast and descends slowly.
  **"Position" here is a fraction of ELAPSED TIME** — the peak's onset measured against the
  span from the phrase's first onset to its last. The peak's ordinal among the phrase's notes
  is a different number (§3.4); do not quote one for the other.
- The top voice **leaves its peak by step 71.7%** (measured from the peak's LAST touch; the
  approach is measured to its FIRST touch — approach: step 46.9%, phrase-initial 22.1%,
  leap 31.0% — the three sum to 100). *(Until 2026-10-24 the leap share read 18.1%, a copying
  slip from the line above; ISS-166 audit, ledger row CL-7.)* It leaves its minimum by step 50.3%, or the minimum is simply the phrase's last
  note (23.4%).
- Successive phrase maxima: **higher 33.5% / same 34.5% / lower 31.9%** (n = 7,803), median
  move 2 semitones — a level line returning to a fixed ceiling, not a climb to one late summit.
  The movement's highest phrase is its first in 43.7% of movements (576 of 1,319, counting only
  phrases of ≥ 4 notes; over all phrases 41.8%), at a median position of 0.17 among all the
  voice's phrases (0.14 among the phrases of ≥ 4 notes).
- The movement's ceiling is touched a median of 3 times, once only in 357/1,319 movements, and
  reached within a single phrase in 500/1,319, at median position 0.22.
- Phrase-final approach, all voices: **by step 65.3%** (descending step 34.5%), repeated note
  9.0%.

The internal and outer-bottom rows of the same battery are in §3.4 and in
`PALESTRINA_ANALYSIS.md` §4, which now reports all three positions rather than rank 0 against
the seventh voice of large-scoring works (§3.0).

### 3.3.1 The phrase peak above the phrase's final note (measured 2026-10-28; the counterpoint thread's A2)

For the planner's rule that sets a voice's peak at least a step above any pinned tone after the
peak window (item A2 of the counterpoint thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`).
Report §22, `PalestrinaAnalysis\PeakAboveFinal.cs`, `phrase_peak_above_final.csv` (one row per
phrase, regenerated, not committed).

**The reading, each choice named.** A phrase is the analyzer's own — no rest of a semiminim or
longer inside it — of four notes or more: 45,026 phrases. Its PEAK is its highest pitch, its
FINAL its last note; peak − final is in semitones and never negative, and **0 means the phrase
ends on its highest pitch**. The CADENCES are §2's structural ones — every suspension cadence,
and every plain stepwise arrival that ends a kernel voice's phrase or is followed by a full stop
(§2: the rest are ordinary counterpoint) — one per instant, the suspension cadence kept where two
are detected at once: 16,707 cadences (9,804 suspension, 6,903 plain). A phrase ENDS AT A CADENCE
when the note sounding at the arrival is the phrase's last note — §2's own phrase-final test,
applied here to every voice, not only the two that form the cadence. 54.6% of phrases end at a
cadence by this test (24,587; 14,189 of them at a suspension cadence). *(First printed the same
day from every resolved arrival, plain mid-line ones included — 62.1%; recounted at once on §2's
definition. The all-phrase rows did not change; the cadence and no-cadence rows moved by up to
1.3 points, and the bottom voice's no-cadence median from 5 to 7.)*

| phrases | n | median | 0 | 1–2 | 3–4 | 5–7 | 8+ |
|---|---|---|---|---|---|---|---|
| all | 45,026 | **5** | 11.5% | 12.3% | 15.4% | 36.1% | 24.7% |
| top voice (outer-top) | 9,121 | **5** | 9.4% | 14.0% | 20.6% | 35.1% | 21.0% |
| internal | 26,537 | **5** | 12.0% | 13.0% | 16.8% | 36.0% | 22.1% |
| bottom voice (outer-bottom) | 9,368 | **7** | 12.2% | 8.6% | 6.1% | 37.4% | 35.7% |
| top voice, ending at a cadence | 5,350 | 5 | 8.7% | 13.8% | 22.7% | 34.9% | 19.9% |
| top voice, not | 3,771 | 5 | 10.3% | 14.2% | 17.5% | 35.4% | 22.5% |
| top voice, at a suspension cadence | 3,211 | 5 | **6.3%** | 9.9% | 25.5% | 36.9% | 21.4% |
| bottom voice, ending at a cadence | 5,423 | 7 | 11.1% | 9.0% | 6.2% | 37.5% | 36.2% |
| bottom voice, not | 3,945 | 7 | 13.6% | 8.1% | 5.9% | 37.4% | 35.0% |
| the cantizans of the cadence | 7,918 | **3** | **19.3%** | 15.9% | 24.2% | 31.4% | 9.3% |
| the tenorizans of the cadence | 8,603 | **7** | **0.0%** | 10.5% | 10.0% | 47.1% | 32.4% |
| another voice at the cadence | 8,066 | 5 | 13.6% | 10.3% | 16.6% | 31.8% | 27.7% |

Four-voice movements (499), by slot: soprano median 5 (0: 8.1%), alto 5 (10.2%), tenor 5
(9.8%), bass 7 (10.8%); the cadence and non-cadence rows for each slot are in report §22d.

So, directly: **a phrase's peak lies a median of a fourth (5 semitones) above its final**; the
phrase ends on its own highest pitch in about one phrase in nine (11.5%; the top voice 9.4%),
and the peak is three or more semitones above the final in **76.2%** of phrases (top voice
76.7%). Ending at a cadence moves this little in the upper voices (the top voice at a cadence:
five points more in 3–4, about three fewer in 8+); what moves it is the voice's ROLE in the
cadence: **the tenorizans never ends on its peak** (it steps down into the final, so its last note
is always below an earlier one), and its peak lies a fifth above the final (median 7); **the
cantizans ends on its peak in 19.3% of its cadential phrases** (it rises into the final) and its
peak lies a median minor third above it. The bottom voice's peak lies a fifth above its final
(median 7): a fourth or more above it in 73.1% of its phrases, a third above it in only 6.1%.

**One phrase read note by note:** Kyrie_82, the cantus from m.3 — F4 F4 F4 G4 A4 B♭4 A4 B♭4
A4 G4 F4 G4 F4 E4 F4, the peak B♭4, the final F4, 5 semitones; its last note sounds at the
arrival of a 7–6 suspension cadence on F in which this voice is the cantizans, and the row says
so.

**Verification, stated honestly:** one round, by its author — the tenorizans's 0.0% at zero
(the clausula requires it), the phrase above read note by note, and the run otherwise
byte-identical to the committed results. Not independently audited.

### 3.3.2 Where the phrase's final sits in the voice's range (measured 2026-10-28; the counterpoint thread's A3)

For the cadence planner, which closes the top voice on the cadence tone an octave up, always —
and whose lone soprano closed AT its ceiling in 55% of the phrases that peak on it (item A3 of
the counterpoint thread's list). Report §23; the same code, phrases and cadence test as §3.3.1,
with four columns added to `phrase_peak_above_final.csv`.

**The reading.** The voice's RANGE is its lowest and highest note in the whole movement (§3.5's
numbers, checked equal on Kyrie_82). BELOW THE CEILING = the voice's highest note minus the
phrase's final, in semitones; 0 = the phrase ends on the highest note the voice sings in the
movement. SHARE OF THE COMPASS = (final − lowest) / (highest − lowest), 0 at the floor, 1 at the
ceiling.

| phrases | n | below the ceiling, median [10th..90th pct] | at the ceiling | at the floor | share of the compass, median |
|---|---|---|---|---|---|
| top voice | 9,121 | **7** [3..12] | **1.9%** | 4.7% | **0.50** |
| top voice, at a cadence | 5,350 | 7 [3..12] | 2.0% | 4.5% | 0.50 |
| top voice, at a suspension cadence | 3,211 | 7 [3..12] | 1.6% | 4.6% | 0.50 |
| internal | 26,537 | 7 [3..12] | 3.0% | 7.5% | 0.50 |
| bottom voice | 9,368 | **9** [5..14] | 1.6% | **16.4%** | 0.41 |
| bottom voice, at a suspension cadence | 3,138 | 10 [5..15] | 1.4% | 22.5% | 0.29 |
| the cantizans of a cadence | 7,918 | 5 [2..10] | 5.6% | 0.0% | 0.58 |
| the tenorizans of a cadence | 8,603 | 9 [5..14] | 0.0% | 14.0% | 0.37 |
| another voice at a cadence | 8,066 | 7 [3..14] | 1.6% | 11.3% | 0.50 |

The cadences are §3.3.1's (§2's structural ones, recounted the same day as §3.3.1 says; the
cadence rows moved by under one point). When the top voice is the cantizans its final lies a
median 5 below its ceiling (3.0% at it);
when it is the tenorizans, 10 below (never at it). Four-voice movements by slot: soprano 7 below
(at the ceiling 1.2%, share 0.47), alto 7 (2.3%, 0.53), tenor 7 (2.6%, 0.50), bass 9 (1.5%,
0.42). The top voice's finals by tenth of its compass, floor to ceiling: 6.1, 6.9, 10.5, 10.6,
12.6, **20.6**, 12.3, 11.4, 5.6, 3.4%. The tenth from 0.5 up to 0.6 is the largest at every
position because a final exactly in the middle of the compass falls in it — 7.8% of top-voice
finals are exactly at 0.50.

**Phrases that climb to the voice's movement ceiling rarely end on it:** of the top voice's
phrases, 37.4% touch the ceiling somewhere, and of those only **5.0%** end on it (5.2% of those
ending at a cadence); internal voices 8.1%, the bottom voice 5.1%.

So, directly: **Palestrina's top voice closes its phrases in the middle of its range, a median
fifth below its movement ceiling, and on the ceiling itself in about one phrase in fifty
(1.9%).** A phrase that reaches the ceiling ends on it 5.0% of the time, against the engine's
55%. The bass closes in the lower part of its range, on its floor in 16.4% of its phrases (22.5%
at suspension cadences). The cantizans's 0.0% at the floor and the tenorizans's 0.0% at the
ceiling are what the clausula requires (one rises into the final, the other falls into it).

**Verification, stated honestly:** one round, by its author — the two clausula zeros, one row
read by hand (Kyrie_82, the cantus from m.3: range C4–C5, final F4, 7 below the ceiling, share
0.42), and the run otherwise unchanged. Not independently audited.

### 3.3.3 Successive phrase minima of the lowest voice (measured 2026-10-28; the counterpoint thread's B1)

For the bass's movement-level floor goal — the mirror of §3.3's successive phrase maxima of the
top voice (item B1 of the counterpoint thread's list). Report §25, `bass_phrase_minima.csv` (one
row per phrase of the lowest voice, committed).

**The reading.** The voice is the movement's lowest (outer-bottom) voice whatever its name; its
phrases of four notes or more, in order; each phrase's MINIMUM is its lowest pitch. The LOWEST
PHRASE holds the voice's lowest minimum; where several phrases tie, its position is given at the
first of them and at the last. Position = the phrase's index ÷ (phrases − 1), 0 the first phrase,
1 the last; 1,236 movements have two such phrases or more. The same code re-run on the top
voice's maxima reproduces §3.3's figures exactly (higher 33.5 / same 34.5 / lower 31.9%, n =
7,803; first decile 43.7%, median 0.17).

- **Next phrase's minimum against the previous one's: higher 29.7% / same 35.6% / lower
  (deeper) 34.8%** (n = 8,050); median move 2 semitones; the signed move's 10th–90th
  percentiles −5 and +5. A level floor with a slight downward drift — deeper five points more
  often than higher, where the top voice's ceiling is balanced.
- **The lowest phrase is touched early AND late.** At its first touch it falls in the first tenth
  of the movement's phrases in 43.9% of movements (median position 0.18); at its last touch in
  the last tenth in 71.5% (median 1.00). It is the movement's **first phrase in 41.6%** of
  movements and its **last phrase in 69.4%**; only 33.4% of movements reach the floor in a single
  phrase (median 2 phrases).
- Against the top voice by the same code: its highest phrase is the first in 40.5% of movements
  and the last in 51.4%. The top voice's minima are touched first 34.2% and last 33.5%; the
  bass's maxima first 39.9% and last 27.9%. **The bass returning to its floor in the movement's
  last phrase (69.4%) is the strongest end-placement of the four.**

So, directly: **the bass does not descend to one late trough; it returns to a floor it has
usually sounded at the start, and sounds it again in the last phrase in about seven movements
in ten.** Phrase to phrase its low point moves a median two semitones, a little more often down
than up.

**On the denominator:** §3.3's "first phrase in 43.7% (576 of 1,319)" counts every movement and
takes the ceiling over all the voice's notes (audit round 2, cadence-and-line, line 119); this
section counts the 1,236–1,244 movements with two phrases or more and takes the extreme over the
qualifying phrases, which for the top voice gives 504 first-phrase movements, or 578 of 1,319
with the 74 single-phrase movements added — the auditor's variant exactly.

**Verification, stated honestly:** one round, by its author — §3.3's top-voice figures reproduced
by the same code, and the run otherwise unchanged. Not independently audited.

### 3.3.4 The contour conditioned on the peak (measured 2026-10-29; the counterpoint thread's B3)

For the planner that derives a phrase's contour class, its first move and its final approach
from the peak it has drawn, where today it would have to guess the derivation (item B3 of the
counterpoint thread's list; the C94 fourth amendment's "extrema shape the contour"). Report §28,
`PalestrinaAnalysis\ContourOnExtremum.cs`, `phrase_contour_on_extremum.csv` (one row per phrase,
regenerated, not committed).

**The reading, each choice named.** The phrases, peaks, finals and cadence test are §3.3.1's:
45,026 phrases of four notes or more. THE PEAK'S PLACE is its FIRST touch as a share of the
phrase's elapsed time, first onset to last (§3.3's measure), classed as the FIRST NOTE (the
phrase begins on its peak), the LAST NOTE (the peak is first reached on the last note), or
otherwise the tenth of the phrase it falls in. THE CONTOUR CLASS is `phrase-contour-classes.pl`'s
(2026-08-20), from the first pitch, the last and the highest: **arch** (begins and ends below the
peak), **falls-from-first** (begins on it), **rises-to-last** (ends on it), **level-ends** (begins
and ends on it). THE FIRST MOVE is the direction of the first interval that is not a repeat. THE
FINAL APPROACH is the last interval: repeat, step (1–2 semitones) or leap (3 or more), with its
direction — §3.4's classes.

**The peak's place against the contour class and the first move** — all positions; the % of the
row's phrases (the falls-from-first and level-ends classes occur only in the first-note row, 87.0%
and 13.0% of it):

| peak first touched | share of phrases | arch | rises-to-last | first move up: all | top voice | bottom voice | peak sung once |
|---|---|---|---|---|---|---|---|
| on the first note | 24.7% | — | — | 0.0% | 0.0% | 0.0% | 27.6% |
| 0.0–0.1 | 4.8% | 96.5% | 3.5% | **95.2%** | 96.1% | 98.1% | 35.5% |
| 0.1–0.2 | 10.2% | 94.6% | 5.4% | 86.5% | 86.3% | 90.1% | 47.1% |
| 0.2–0.3 | 12.0% | 93.9% | 6.1% | 77.5% | 76.0% | 84.3% | 55.2% |
| 0.3–0.4 | 9.5% | 94.5% | 5.5% | 67.7% | 66.7% | 70.7% | 60.0% |
| 0.4–0.5 | 8.9% | 93.2% | 6.8% | 61.9% | 59.6% | 65.2% | 65.1% |
| 0.5–0.6 | 8.5% | 92.6% | 7.4% | 59.0% | 56.9% | 62.2% | 67.5% |
| 0.6–0.7 | 7.7% | 92.3% | 7.7% | 60.4% | 59.3% | 62.6% | 74.4% |
| 0.7–0.8 | 5.8% | 87.9% | 12.1% | 54.8% | 54.4% | 54.7% | 75.0% |
| 0.8–0.9 | 3.9% | 86.5% | 13.5% | 55.3% | 54.4% | 55.4% | 79.5% |
| 0.9–1.0 | 0.9% | 94.7% | 5.3% | 54.2% | 52.9% | 51.5% | 90.2% |
| on the last note | 3.2% | — | 100% | 64.5% | 69.3% | 62.0% | 100% |

The first-note share by position: top voice 22.1%, internal 24.4%, bottom voice 28.1%. The
rows by position are in report §28b; the class columns differ from the all-positions row by at
most four points.

**The final approach against the peak's height above the final** (§3.3.1's bins; the % of the
row's phrases):

| voice | peak − final | n | repeat | step down | step up | leap down | leap up |
|---|---|---|---|---|---|---|---|
| top voice | 0 | 857 | 16.7% | — | **75.0%** | — | 8.3% |
| | 1–2 | 1,274 | 9.6% | 36.1% | 52.3% | — | 2.0% |
| | 3–4 | 1,875 | 9.8% | 22.7% | 56.2% | 9.3% | 2.0% |
| | 5–7 | 3,201 | 9.2% | 37.7% | 41.8% | 9.6% | 1.7% |
| | 8+ | 1,914 | 4.3% | **54.0%** | 27.4% | 14.2% | 0.2% |
| | at a cadence | 5,350 | 4.5% | 30.4% | **59.2%** | 5.3% | 0.7% |
| | no cadence | 3,771 | 15.5% | 39.8% | 28.1% | 12.5% | 4.2% |
| internal | 0 | 3,186 | 19.7% | — | 61.9% | — | 18.4% |
| | 1–2 | 3,462 | 14.3% | 38.2% | 41.8% | — | 5.7% |
| | 3–4 | 4,471 | 12.1% | 29.3% | 44.9% | 9.9% | 3.7% |
| | 5–7 | 9,545 | 9.8% | 43.4% | 25.7% | 18.3% | 2.8% |
| | 8+ | 5,873 | 5.8% | 43.0% | 13.4% | 37.0% | 0.8% |
| | at a cadence | 13,814 | 9.1% | 39.8% | 41.8% | 7.1% | 2.2% |
| | no cadence | 12,723 | 13.3% | 29.9% | 22.7% | 26.6% | 7.6% |
| bottom voice | 0 | 1,139 | 4.7% | — | 31.8% | — | **63.6%** |
| | 1–2 | 808 | 1.7% | 52.5% | 19.9% | — | 25.9% |
| | 3–4 | 572 | 1.9% | 33.7% | 20.1% | 5.4% | 38.8% |
| | 5–7 | 3,506 | 1.7% | 43.4% | 8.4% | 32.0% | 14.5% |
| | 8+ | 3,343 | 1.4% | 32.3% | 3.1% | **61.7%** | 1.5% |
| | at a cadence | 5,423 | 0.2% | 46.1% | 10.9% | 24.9% | 18.0% |
| | no cadence | 3,945 | 4.4% | 18.2% | 11.3% | 47.4% | 18.7% |

The dashes are cells the definitions forbid (a final at the peak cannot be approached from
above; a final one or two semitones below it cannot be reached by a falling leap); the run counts
them and finds none.

So, directly:

- **The peak's place decides the contour class almost alone.** A phrase that begins on its peak —
  a quarter of all phrases — falls from it (87%) or comes back to it at the very end (13%); a
  peak anywhere inside the phrase makes an arch 86.5–96.5% of the time, and the rest come back to the
  peak on the last note, more often the later the peak (about 4% in the first tenth, 12–14% in
  0.7–0.9). The planner can derive the class from the place and draw only the return to the peak
  as a choice.
- **The first move follows the peak's place.** A peak in the first tenth (after the first note)
  is approached by an opening rise 95% of the time; the share falls steadily — 87, 78, 68, 62% —
  to the middle of the phrase and then stays at 55–60%: **a late peak is preceded by an opening
  dip nearly half the time.** The bottom voice opens upward slightly more often for an early peak.
- **The later the peak, the more often it is sung once only**: 28% when the phrase begins on it,
  rising to 90% just before the end.
- **The final approach follows the peak's height above the final.** A phrase that ends on its
  peak rises into its final — the top voice by step (75%), the bottom voice by leap (64%). As
  the peak stands higher above the final, the line comes DOWN into it: at 8 semitones or more the
  top voice steps down 54% of the time and the bottom voice leaps down 62%. The top voice still
  steps UP into the final 42% of the time with the peak a fourth to a fifth above it, and 59%
  at a cadence — the cantizans rising into the final (§3.3.1); away from a cadence it steps
  down 40% and repeats 15.5%.

**One phrase read note by note:** Kyrie_82, the cantus from m.3 (§3.3.1's case) — F4 F4 F4 G4
A4 B♭4 A4 B♭4 A4 G4 F4 G4 F4 E4 F4; first onset tick 3072, last 10752; the peak B♭4 first
touched at 6144, 0.400 of the phrase's time (note index 0.357), touched twice; an arch, opening
upward, stepping up E4–F4 into the final, the peak 5 semitones above it. The row says each of
these.

**Verification, stated honestly:** one round, by its author. The contour shares are identical to
`phrase-contour-classes.pl`'s, run the same day from `notes.csv` — independent code (arch 67.0%,
falls-from-first 21.5%, rises-to-last 8.3%, level-ends 3.2%; first move up 52.1%; every position
alike). The final-approach shares summed over the bins equal §3.4's line battery exactly (step
80.6 / 67.7 / 45.4%, leap 10.4 / 21.2 / 52.6%, repeat 9.0 / 11.1 / 2.0%). The cells the
definitions force all hold: rises-to-last plus level-ends equals §3.3.1's "ends on its peak" count
(5,182, and per position); the first-note row holds only falls-from-first and level-ends and
moves first down (the 0.6% left are the 71 phrases on one pitch); the last-note row is all
rises-to-last, touched once; the forbidden approach cells are empty. The run otherwise left every
results file byte-identical. Not independently audited.

### 3.4 The line battery by voice position — the sound low-voice measurement

The §3.3 battery run separately for the **outer-top, internal and outer-bottom** voices of
each movement, by voice position rather than rank label, so it covers all 1,319 movements.
`Tools\PalestrinaCorpus\internal-voice-line-battery.ps1` →
`Results\line_battery_by_voice_position.csv`.

| position | phrases | max once | max ≤2× | peak: note index | peak: time | min at edge | min at final | final: repeat | step | (down) | leap |
|---|---|---|---|---|---|---|---|---|---|---|---|
| outer-top | 9,121 | 57.6% | 82.7% | 0.278 | 0.286 | 39.3% | 23.4% | 9.0% | 80.6% | 34.3% | 10.4% |
| internal | 26,537 | 53.8% | 79.2% | 0.286 | 0.286 | 44.6% | 29.9% | 11.1% | 67.7% | 35.1% | 21.2% |
| outer-bottom | 9,368 | 52.5% | 79.9% | 0.273 | 0.273 | 58.3% | 45.9% | 2.0% | 45.4% | 34.4% | 52.6% |

**Two peak-position columns, because they are two quantities.** "Note index" is the peak's
ordinal among the phrase's notes divided by one less than their count; "time" is its onset's
share of the span from the phrase's first onset to its last. They disagree on **29,643 of the
corpus's 45,026 phrases** (by more than a thousandth once each is rounded to three decimals;
29,726 differ at all), because a phrase's notes are not of equal length. *(Until 2026-10-24 this
read 29,642, which no stated rule gives; ISS-166 audit, ledger row CL-9.)* Until 2026-08-16
this table printed the note-index figure under the same name §3.3 uses for the time figure, and
the section then read a four-point contour difference off the pair — the sentence "peak median
0.29 against 0.28" was comparing a time position with a note-index position. **The medians are
in fact equal or near-equal on both measures for all three voice positions**, which strengthens
the negative result below rather than weakening it. A consumer fitting a peak WINDOW must say
which measure it wants: a window in note indices takes the first column, a window in beats or
ticks the second.

**These rows were wrong until 2026-08-16 and are corrected here.** The script derived voice
position from the voice NAME, and many movements in this corpus carry two voices with the same
label — the tenor/tenor and calto/calto pairs §8.1 reports on. The name key collapsed each such
pair into one voice, and the phrase grouping then merged their phrases, so a measured "phrase"
could hold notes from two different voices and its contour was a fiction. It cost **7,836
internal phrases**: 18,701 reported against the 26,537 that exist. Position is now read from the
column the analyzer stamps on every note, and the battery's three phrase counts match the
analyzer's own by-position rows exactly — 9,121 / 26,537 / 9,368.

**The headline is still a negative result, and it survives both the 20-fold corpus and the
correction: internal lines keep the arch discipline nearly intact.** The single early peak
survives (53.8% against the top's 57.6%), and **the peak sits at the same place in the phrase
for both — 0.286 in time for either voice**. Internal laxity in contour terms is about four
points of peak uniqueness and nothing at all in peak placement, not a regime change.

Where the gradient is real, and it is the same gradient the small corpus found:

- **the final approach** — leaps onto the final: top 10.4%, internal 21.2%, bottom 52.6%;
- **the minimum's position** — at the phrase edge: 39.3% / 44.6% / 58.3%, and at the phrase's
  last note: 23.4% / 29.9% / 45.9%;
- **the cadential step** — 80.6% / 67.7% / 45.4%.

A register-function gradient running top to bottom, with the internal voices sitting between
the outer two rather than outside their rules. For the laxity table: internal-line freedom
concentrates in the cadential approach and in crossing at phrase ends — **not** in abandoning
the arch. The figures that moved materially from the 37-movement measurement are the bottom
voice's leap onto the final, 58.6% → 52.6%, and its cadential step, 37.5% → 45.4%: the larger
corpus makes the lowest voice slightly more melodic at the cadence than the small one suggested.

### 3.5 Ambitus and tessitura (per voice per movement, by position — §3.0)

| position | voices | span semitones med [range] | corpus range | tessitura p10–p90 med |
|---|---|---|---|---|
| outer-top | 1,319 | 12 [3..19] | E3 .. A5 | 7 |
| internal | 3,671 | 14 [3..19] | F2 .. G5 | 8 |
| outer-bottom | 1,319 | 14 [0..20] | E2 .. C5 | 10 |

**A voice's written compass in one movement is an octave to a ninth** — the median span is 14
semitones for every position but the top, which is 12 — and the band holding 80% of its
sounding time is a fifth to a minor seventh, widening downward: 7 semitones at the top, 10 at the
bottom. *(Until 2026-10-24 this read "a 9th to a 10th" and "a 5th to an octave", names that fit
the old corpus's 14–16 semitones, not these counts; ISS-166 audit, ledger row CL-10.)* The old corpus gave 14–16 semitones; the larger corpus is slightly narrower and
strikingly uniform across positions. The extreme spans (0 and 20 semitones) are single
reduced-voice or highly florid movements, not a spread.

The secondary per-rank cut is in `PALESTRINA_ANALYSIS.md` §2 under neutral "rank N" labels. It
is worth one observation: every rank from 1 to 7 has a median span of 14 and the top has 12, so
**the compass is a property of not being the top voice, not of a particular register**.

Absolute corpus ranges are not quoted here: 101 Masses at many finals make an absolute union
meaningless (§1 caveat 1).

### 3.5.1 Each voice's compass relative to the tenor's, and to the final (measured 2026-10-27; the counterpoint thread's A1)

The register rule for the engine's voice windows (item A1 of the counterpoint thread's
`CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`), replacing a window of "the chant's compass plus 7
semitones per stack", which puts the soprano's ceiling at C6–G6. Report §21,
`PalestrinaAnalysis\VoiceCompass.cs`, `voice_compass_vs_tenor.csv` (one row per voice per
movement, regenerated, not committed).

**The reading, each choice named.** THE TENOR is the voice the source names tenor — one voice in
623 movements; where there are two (663 movements, one with three), the LOWER of them; where none
is named (33 movements), the internal voice nearest the bottom, the commission's fallback. No
movement lacked both. The tenor is an internal voice in 1,174 movements and the BOTTOM voice in
144 (sections sung without a bass). A voice's compass is its lowest and highest note in the
movement; its 80% band the duration-weighted 10th and 90th percentile pitch (§3.5's numbers,
checked equal row by row). Internal voices are split by the side of the tenor they sit on.
THE FINAL is the lowest note of the movement's concluding sonority, taken as a pitch.

**Relative to the tenor** — semitones, median, with the 10th–90th percentile of movements in
brackets:

| voice | n | low − tenor low | high − tenor high | band low − tenor's | band high − tenor's |
|---|---|---|---|---|---|
| top voice (outer-top) | 1,318 | **+12** [+7..+14] | **+10** [+7..+12] | +12 | +10 |
| internal, above the tenor | 2,350 | **+3** [0..+9] | **+3** [0..+8] | +5 | +4 |
| internal, below the tenor | 147 | **−6** [−8..−2] | **−5** [−7..−3] | −5 | −5 |
| bottom voice (outer-bottom) | 1,175 | **−7** [−9..−5] | **−7** [−9..−4] | −7 | −7 |

By the part name the source gives: cantus +12 / +10, altus **+4 / +3** [0..+7 / +3..+7], bassus
−7 / −7, baritonus −3 / −5, a second tenor 0 / 0. In four-voice movements with the tenor third
from the top (390): **soprano +10 / +10, alto +2 / +3, bass −7 / −5** (low / high).

So, directly: **the top voice lies an octave above the tenor at its floor and a minor seventh above
at its ceiling** — its compass is two semitones narrower than the tenor's, as §3.5 found; **the
altus overlaps the tenor, a third higher at both ends**; **the bass lies a fifth below the tenor
at both ends** (in four-voice movements a fifth at the floor, a fourth at the ceiling). The top voice's highest note anywhere in the corpus is **A5**; its movement
ceiling has median F5 and 90th percentile G5. The tenor's median compass is F3–G4, the bass's
B♭2–C4.

**Relative to the final, by mode** (low − final / high − final, medians):

| mode (movements) | tenor | top voice | internal above the tenor | bottom voice |
|---|---|---|---|---|
| Dorian (360) | 0 / +14 | +10 / +24 | +3 / +17 | −7 / +7 |
| Mixolydian (346) | 0 / +14 | +12 / +24 | +4 / +17 | −7 / +7 |
| Aeolian (223) | 0 / +12 | +10 / +22 | +3 / +15 | −4 / +10 |
| Lydian (174) | 0 / +16 | +12 / +26 | +7 / +19 | −7 / +9 |
| Phrygian (117) | −2 / +12 | +10 / +20 | +3 / +15 | −7 / +5 |
| Ionian (94) | +5 / +21 | +16 / +31 | +7 / +24 | 0 / +12 |

In every mode but Ionian the tenor's floor is the final (Phrygian two semitones below it). The
bottom voice reaches a fifth below the final in Dorian, Mixolydian, Lydian and Phrygian, and a
fourth to a major sixth above it; in Aeolian a major third below and a minor seventh above. Ionian
(94 movements, the final C) is the exception: there the bass's floor is the final and every upper
voice sits higher against it. The 10th–90th percentile range of each cell, in report §21d, is
commonly 8 to 16 semitones wide, so one movement's compass can sit a fourth or more from the
median.

**Verification, stated honestly:** one round, by its author — the per-voice compasses equal the
§3.5 ambitus table row by row (checked on Kyrie_82), the run otherwise byte-identical to the
committed results. Not independently audited.

### 3.5.2 The movement ceiling and floor relative to the final, by position and mode (measured 2026-10-28; the counterpoint thread's B2)

For the movement-level goal, the top voice's ceiling drawn first and the phrase goals within it
(item B2 of the counterpoint thread's list). Report §26, from §3.5.1's rows
(`voice_compass_vs_tenor.csv`). A voice's CEILING and FLOOR are its highest and lowest note in
the movement; THE FINAL is §3.5.1's, the lowest note of the concluding sonority, as a pitch.
Grouped by position — all internal voices together, and the bottom voice whatever its name, so
the bottom row includes the 144 movements whose lowest voice is the tenor (§3.5.1 files those
under "tenor"; the two rows differ where they weigh, most in Aeolian).

Medians, semitones above the final (ceiling / floor), with the 10th–90th percentiles of all modes
in brackets:

| mode (movements) | top voice | internal voices | bottom voice |
|---|---|---|---|
| all modes (1,319) | **+24** [17..31] / **+12** [5..19] | +17 [12..24] / +3 [−2..11] | **+7** [5..14] / **−7** [−9..0] |
| Dorian (360) | +24 / +10 | +17 / +2 | +7 / −7 |
| Mixolydian (346) | +24 / +12 | +14 / 0 | +7 / −7 |
| Aeolian (223) | +22 / +10 | +17 / +3 | +8 / −7 |
| Lydian (174) | +26 / +12 | +19 / +5 | +9 / −7 |
| Phrygian (117) | +20 / +10 | +13 / 0 | +6 / −7 |
| Ionian (94) | +31 / +16 | +21 / +7 | +12 / 0 |

So, directly: **the top voice's movement ceiling lies a median two octaves above the final**
(Phrygian an octave and a minor sixth, Ionian two octaves and a fifth), its floor a minor
seventh to an octave above the final; **the bottom voice's floor lies a fifth below the final in
every mode but Ionian** (−7), and its ceiling 6 to 9 semitones above it; in Ionian its floor is
the final itself. The full decile rows for every cell are in report
§26.

**Verification, stated honestly:** the same rows as §3.5.1, which equal §3.5 row by row; the top
voice's medians equal §3.5.1's by mode. Not independently audited.

---

## 4. Dissonance treatment grammar

Definition: a note is dissonant when it forms interval-class 1 or 2 with any sounding voice, or
a 4th/tritone above the lowest sounding voice (the 4th between upper voices is consonant).
**223,184 events over 670,523 notes — 33.3 per 100 notes; 99,975 struck, 123,209 held.**

Metric position is measured at the tick the *dissonance* begins, not at the note's onset — for
a held note those differ, and it is the clash that has a metric position worth recording. Strong
and weak are the strong and weak minims of the 4/2 bar (see §4.0).

### 4.0 THE METRIC CLASSIFIER WAS WRONG UNTIL 2026-08-15 — ISS-163

The analyzer computed the quarter-beat within the bar correctly from the time signature and then
hard-coded **beats 1 and 3 strong, 2 and 4 weak, everything else off-beat**. That is right for
4/4 and wrong for everything else. In a 4/2 bar there are eight quarter-beats and the strong
minims are **1 and 5**; the old rule filed beat 5 — which carries 37% of all cadential arrivals
— as an off-beat. Every metric-placement number in the first merged run was wrong as labelled.

Fixed by deriving strength from the movement's own meter (`Movement.BeatStrengthAt`): positions
on a notated beat are tactus positions, every other one strong in a duple bar, only the first in
a triple bar, anything between beats off. **For 4/4 this reproduces the old behaviour exactly**,
verified by re-running the 37-movement corpus: 22 lines of the report moved, all by fractions of
a percent, all in the eight non-4/4 movements where the old rule genuinely was wrong.

**The corrected numbers agree closely with the 37-movement corpus, which is the real check** —
suspension on a strong beat 75.6% against the old 76.1%, cambiata 2.4% against 2.4%, passive-hold
0.1% against 0.1%. Two independent corpora, measured years apart by different encoders, landing
on the same figures.

### 4.0.1 THE THRESHOLDS WERE RESTATED IN NOTE VALUES ON 2026-08-16 — ISS-164

The classifier above was a wrong rule. This is the companion defect: **right arithmetic on
thresholds that had quietly stopped meaning what they were chosen to mean.** Every threshold in
both analyzers was a bare tick count picked when the corpus was a 4/4 transcription with the
quarter carrying the minim's function; in original values the same tick count is half the music
it was. They are now stated as note values in one place (`NoteValue`) and converted once. A bare
tick literal in analyzer code is treated as a defect from here on.

Most moved by translation, and two had to be **settled by measurement** because the words that
documented them described the NOTATION — "a whole note", "a semibreve" — and are true of the same
tick count in both corpora while the music halved underneath. Both were measured under each
reading and are published under both (`PALESTRINA_ANALYSIS.md` §1 and §5):

- **The chordal-block minimum: settled on the BREVE.** Three independent reproductions of the
  37-movement corpus decide it, and only the breve gives them — strict block share 25.5% against
  the old 25.6% (the semibreve gives 41.7%), blocks ending at a cadence 7.7% against the old 9%
  (semibreve 17.3%), and the tolerant-block share 46.6% against the old 50.0%. The semibreve is
  published beside it as the bound. It is also the musically defensible reading: a passage of
  homophony shorter than one bar of 4/2 is not a block, and the median block runs 11 quarters at
  the breve against 6 at the semibreve.
- **The cantizans final-pitch run limit: left at the SEMIBREVE, because the choice is inert.**
  Measured both ways over the whole corpus: **9,806 suspension cadences either way**; resolved
  arrivals 54,524 against 54,894 and evaded 16,727 against 16,719. Not one published figure
  depends on it.

Two more thresholds turned out to be insensitive and are recorded so nobody re-opens them: the
**phrase gap** (45,719 / 45,719 / 45,694 phrases at a fusa, semiminim and minim — left at the
semiminim) and the **joined-notes tolerance** used throughout the dissonance and cadence
detectors, whose doubling from a transcription eighth to a semiminim moved **five event
classifications out of 223,000**. This corpus simply has very few rests of that length inside a
formula.

The one threshold that was **dead and is now alive** is the tolerant-block bridge. It was to let
a passing semiminim not break a chordal block, and was written 96 ticks — a semiminim of the old
transcription, a fusa in original values, and fusae are 1.4% of the corpus's notes. The tolerant
measurement had collapsed onto the strict one (42.1% against 41.7%, saying nothing). At a
semiminim the two separate properly again: **46.6% of sounding time tolerant against 25.5%
strict**, close to the old corpus's 50.0% against 25.6%.

Finally, two thresholds needed **no** change and that is worth stating, because it is the same
phenomenon running the other way: `SemibreveTicks` and the two-semibreve block window were named
in real note values and their tick counts were wrong in the old transcription and are right now.
Every §13 Table 4 figure published before 2026-08-15 used a window twice as long as its own name
said. Both windows are now reported (§13.6).

| kind | n | med dur (q) | strong | weak | off |
|---|---|---|---|---|---|
| passive-hold (a passer sounds against a held note) | 56,995 | 1 | 0.1% | 4.6% | 95.3% |
| agent-of-suspension (the strike that dissonates a held note) | 53,241 | 1 | 36.4% | 4.1% | 59.4% |
| irregular-hold | 36,191 | 1 | 0.4% | 2.4% | 97.2% |
| **passing** | 32,025 | 1 | 7.6% | 9.9% | 82.5% |
| **suspension** (held, resolves down by step) | 30,023 | 2 | **75.6%** | 2.3% | 22.1% |
| **neighbor** | 7,944 | 1 | 20.8% | 10.0% | 69.2% |
| appoggiatura-shape (leap in, step out) | 2,279 | 2 | 59.9% | 34.4% | 5.8% |
| other-struck | 1,542 | 2 | 79.6% | 9.0% | 11.4% |
| escape (step in, leap out) | 1,502 | 2 | 91.9% | 4.1% | 4.0% |
| **cambiata** (step down in, leap 3rd down out, step up after) | 659 | 1 | 2.4% | 0.5% | 97.1% |
| anticipation | 460 | 2 | 72.8% | 1.5% | 25.7% |
| entered-from-rest | 323 | 2 | 49.5% | 50.5% | 0.0% |

The grammar in three rules, all of which survived the 20-fold enlargement:

1. **The regime split is metric.** Suspensions live on the strong minim (75.6%);
   passing, neighbour and cambiata figures live off the tactus (69–97%); **struck dissonance on
   the weak minim is the empty cell** — 5.3% of struck dissonant slices, the one place
   dissonance may not be struck.
2. **Dissonant slices are short**: 77.0% last a quarter or less, 6.7% an eighth or less, and
   none exceeds 4 quarters. (Contiguous dissonant slices merged into one stretch run longer: 127
   stretches exceed 4 quarters, the longest 10.) Struck dissonant slices are metrically bimodal — strong 27.7%, weak
   5.3%, off-beat 67.0%.
3. **Vocabulary against the bass** — and these barely moved at all: a 4th above the bass is
   present in **46.4%** of dissonant time (old 46%), the 4th+5th set alone 26.6% (old 26% — the
   4-3/cadential configuration), 2nd/9th **32.0%** (old 32%), 7th **28.5%** (old 28%),
   **tritone only 6.2%** (old 6.8%). A tritone sounding against the bass remains an exceptional
   event.

**The cambiata is no longer "rare"** in the sense the small corpus suggested: 659 events, not
42. As a rate it is still small (0.1 per 100 notes), but it is a stocked figure rather than a
handful of curiosities, and it is almost perfectly off-tactus (97.1%).

**Ornamental dissonance by voice position** (passing + neighbour + cambiata + escape, per 100
notes), measured 2026-08-16 when the ISS-162 repair reached this row:

| position | ornaments | notes | per 100 notes |
|---|---|---|---|
| outer-top | 9,852 | 145,872 | **6.75** |
| internal | 28,427 | 404,073 | **7.03** |
| outer-bottom | 3,851 | 120,578 | **3.19** |

**It is not a gradient. It is one step, at the bottom voice.** The top and the internal voices
ornament at the same rate — the internal voices very slightly more — and the lowest voice
ornaments at less than half that rate. The rank cut said something different and said it wrongly:
6.8 / 6.9 / 4.6 / 3.6 for ranks 0 / 2 / 4 / 6 reads as a fall through the lower ranks, because
ranks 4 and 6 exist only in large-scoring works and there they are inner voices lying low, not
the bass of an ordinary four-voice movement (§3.0). *(Until 2026-10-24 the rank figures read
6.8 / 6.4 / 4.4 / 3.1 and "a steady fall", which today's data do not give under any rank reading;
ISS-166 audit, ledger row DR-3.)* Any per-role ornament dial should carry two
values, not four: the same rate for every voice above the lowest, and about half of it for the
lowest.

---

## 5. Rhythm vocabulary

Durations here are **original note values** (§1.1): 2q = a minim, 4q = a semibreve, 1q = a
semiminim, 8q = a breve.

| duration | % of notes | % of sounding time | value |
|---|---|---|---|
| 2q | 40.0% | 29.0% | minim |
| 4q | 25.1% | 36.5% | semibreve |
| 1q | 20.2% | 7.3% | semiminim |
| 3q | 7.0% | 7.6% | dotted minim |
| 8q | 3.5% | 10.1% | breve |
| 6q | 1.9% | 4.1% | dotted semibreve |
| 0.5q | 1.4% | 0.3% | fusa |
| 16q / 12q | 0.8% | 4.4% | longa / dotted breve |

(The eight rows cover 99.9% of notes and 99.3% of time; the remaining 755 notes are rarer values,
507 of them 24 quarters long.)

**The minim is the corpus's unit of motion** (40% of notes) and the semibreve holds the most
time (36.5%). The eighth-note is genuinely marginal — 1.4% of notes and 0.3% of time — where
the halved transcription made it look like 19% of notes.

- **Duration is metrically stratified.** Eighths sit off the tactus (99.6%); semiminims mostly
  off it (65.7%); minims are on a tactus position all but 61 times in 268,209 (0.02%), split
  42.5% strong / 57.5% weak; anything of 3 quarters or more starts on a tactus position (all but
  19, every one in a single movement), 76.2% of them strong. *(Until 2026-10-24 both read
  "always"; ISS-166 audit, ledger rows DR-22 and MV-26.)*
- **Tactus syncope** (a note of a **semibreve or longer** beginning on a weak minim, so that it
  sounds through the whole of the strong minim that follows): **7.3 outer-top / 6.6 internal / 4.4
  outer-bottom** per 100 notes. A dotted minim on the weak minim also crosses the next strong
  minim's onset but is NOT counted; counting it gives 10.3 / 9.2 / 5.6. *(Until 2026-10-24 the
  definition read "onset on the weak minim, lasting across the strong one that follows", which
  admits the dotted minim the count excludes; ISS-166 audit, ledger rows DR-15 and PS-12.)* The old corpus gave
  7.0 / 7.8 / 6.4 / 4.4 across its four rank groups — the same phenomenon at the same rate, and
  the same top-to-bottom gradient now that the buckets are voice positions (§3.0).
- Sub-tactus syncope (onset off the tactus lasting a semiminim or more) runs 11–14 per 100
  notes. **This is not comparable with the old corpus's "essentially zero"**: the definition is
  "off-quarter onset of at least a quarter", which in a 4/4 transcription caught almost nothing
  and in 4/2 catches every semiminim on beats 2, 4, 6 and 8. It measures ordinary crotchet
  motion, not syncopation. Do not carry it into a style parameter without redefining it.
- Common successions: **2q→2q 22.9%** (minim chains dominate), 1q→1q 11.6%, 2q→4q 11.4%,
  4q→2q 9.5%, 4q→4q 7.8%, 3q→1q 6.9% (the dotted figure), 1q→2q 5.4%.
- Mean duration per movement decile: 2.87, then flat at 2.62–2.67 through the middle, then
  2.82 and **3.51 in the final tenth** — motion slows into the close, and the opening is also
  slower than the body. No long acceleration ramp.

---

## 6. Sonority and triads

### 6.1 Inventory (share of sounding time)
| class | share | slices |
|---|---|---|
| **T** complete triad | 58.2% | 157,152 |
| **X** dissonant set | 18.5% | 73,959 |
| **D-imperfect** 3rd/6th dyad | 14.6% | 42,187 |
| **D-open** bare 5th/4th | 4.9% | 14,653 |
| **U** single pitch class | 3.0% | 5,768 |
| D-dissonant dyad | 0.9% | 3,837 |

Complete triad **64.2% of the time when at least 3 voices sound** (old corpus 66.0%). Triad
quality by time: **major 59.6%, minor 36.6%, diminished 3.8%, augmented 0.1%**. Triad position
by time: **root 77.2%, first inversion 19.9%, six-four 2.9%**.

### 6.2 Quality is a function of the mode, not a style constant

**Re-cut by MODE on 2026-08-16, on his order — ruling D179.** Until then this section reported by the movement's
FINAL, and the final is not the mode. G with no flat is Mixolydian; G with one flat is Dorian
transposed. The by-final rows therefore averaged **300 movements of one mode with 202 of another**,
and those two modes sit on opposite sides of the largest quality difference in the corpus. That is
why the section could show a 45-point spread and no structure inside it.

**How mode is determined.** Final plus key signature, both read from the source. Every kern
movement declares one of two systems — `*k[]` cantus durus or `*k[b-]` cantus mollis — all spines
within a movement agree, and the reader now throws if they ever do not. Cantus mollis transposes
the system down a fifth. **F with one flat is mode 5/6 as actually practiced — Lydian with the
customary B♭ — by his ruling of 2026-08-16, not Ionian transposed to F.** That ruling moves 164
movements and is the difference between Lydian being the corpus's emptiest bucket and its
fourth-largest.

| mode | movements | works | finals carried |
|---|---|---|---|
| Dorian | 360 | 53 | G+1♭ ×202, D ×158 |
| Mixolydian | 346 | 56 | G ×300, C+1♭ ×46 |
| Aeolian | 223 | 54 | A ×154, D+1♭ ×69 |
| Lydian | 174 | 25 | F+1♭ ×164, F ×10 |
| Phrygian | 117 | 16 | E ×116, A+1♭ ×1 |
| Ionian | 94 | 28 | C ×94 |
| unclassified | 4 | 3 | E+1♭ ×3, B♭ ×1 |
| unknown (no signature stated) | 1 | 1 | the one MIDI movement |

#### The error on every figure, and why the movement is not the unit

Movements of one Mass are **not independent observations**. Measured over the 102 works by
one-way analysis of variance, the correlation between two movements of the same Mass is **0.668**
for triad quality, 0.289 for triad share and 0.119 for root motion (intraclass correlations of the
per-movement shares; independent recomputation reproduces all three to the second decimal under
several estimators, but no single estimator gives all three to the third); at 12.9 movements per
Mass (1,319 movements over 102 works) that inflates the variance of a mean by a factor of **8.97,
4.45 and 2.42** — each 1 + (1,319 / 102 − 1) × the correlation. So the corpus's 1,313 classified movements that have triad
time ⁽ᵃ⁾ carry, for triad quality, the information of about **146 independent
observations** — close to the number of works. Mode and work are crossed rather than nested (89 of
102 Masses span more than one mode), so this measures a Mass's own character, not its mode.

Every figure below therefore carries its movement count, its work count, and a
clustering-corrected standard error: the root of the design effect above, times the pooled
within-mode standard deviation of the per-movement shares, divided by the root of the bucket's
movement count. (Cluster-robust errors by work are smaller in 16 of 18 cells, so these are the
conservative choice.) Each per-mode figure is the unweighted mean of its movements' own shares;
pooling the ticks within a mode instead moves cells by up to 2.2 points — Phrygian's triad share
reads 61.5% pooled, 2.2 points above the next mode rather than 4.7.

The mov/works columns are the census counts, which govern the triad-share column. **Two cells are
computed on marginally fewer movements** and are footnoted: a movement with no triad time at all
cannot contribute a major share, and one with no adjacent triad pair cannot contribute a root
motion.

| mode | mov | works | major share of triad time | triad share of time | 5th-class root motion |
|---|---|---|---|---|---|
| Dorian | 360 | 53 | **51.4% ±1.8** | 57.1% ±1.6 | 49.4% ±1.1 |
| Mixolydian | 346 | 56 | **70.8% ±1.8** | 58.8% ±1.6 | 49.4% ±1.1 ⁽ᵇ⁾ |
| Aeolian | 223 | 54 | **48.7% ±2.3** | 57.5% ±2.0 | 49.0% ±1.4 |
| Lydian | 174 | 25 | **72.7% ±2.6** ⁽ᵃ⁾ | 58.6% ±2.3 | 46.1% ±1.6 ⁽ᵃ⁾ |
| Phrygian | 117 | 16 | **50.9% ±3.2** | 63.7% ±2.8 | 45.7% ±1.9 |
| Ionian | 94 | 28 | **69.7% ±3.5** | 59.0% ±3.1 | 47.2% ±2.2 |

⁽ᵃ⁾ Lydian: 173 movements / 24 works (one Lydian movement has no triad time, so every
major-share figure, including the family table below, rests on 1,313 of the 1,314 classified
movements). ⁽ᵇ⁾ Mixolydian: 345 movements. *(Added 2026-08-16 within
hours of the table being written: the counts had been pasted from the census beside figures
computed on a slightly smaller population — the same class of error as pairing a count with the
wrong quantity elsewhere in this document. It moves no figure; it makes the denominators true.)*

#### THE RESULT: two families, and nothing finer

| family | movements | works | major share |
|---|---|---|---|
| major-leaning — Lydian, Mixolydian, Ionian | 613 ⁽ᵃ⁾ | 63 | **71.2% ±1.4** |
| minor-leaning — Dorian, Phrygian, Aeolian | 700 | 73 | **50.5% ±1.3** |

**The gap between the families is 20.7 points against errors of 1.4 and 1.3 — about eleven
standard errors of the difference (√(1.4² + 1.3²) = 1.9), and unmissable.** *(Until 2026-10-24
this read "about fifteen standard errors", the gap against one family's error alone; ISS-166
audit, ledger row RP-16.)* **The differences INSIDE a family are 2 to 3 points against errors of
1.8 to 3.5, and are not resolvable at any bucket size this corpus can offer**: Dorian has more
movements than any other mode and still cannot be told from Phrygian on this quantity. The limit
is Palestrina's own variation between Masses, not our sample, so a larger corpus would not help.

**For the engine, that means: condition the major/minor mix on the FAMILY, at 71% and 51%.**
Reading a per-mode figure as a target is reading noise. The per-work rows are in
`PALESTRINA_ANALYSIS.md` §13 and the per-work spread remains 45 points, which is the real reason
the corpus mean (59.6%) must never be used as a constant — it is the midpoint between two
families and describes almost no individual work.

**The other two quantities are near style constants**, which is itself the finding. Triad share
runs 57.1–59.0% for five of the six modes, with only Phrygian standing apart at 63.7% ±2.8 — 4.7
points above the next, about 1.7 standard errors, so suggestive rather than established. Root
motion runs 45.7–49.4% with errors of 1.1 to 2.2; the extremes, Dorian/Mixolydian at 49.4 against
Phrygian at 45.7, are about 1.7 standard errors apart. **If only one quantity may be conditioned
on the mode, it is triad quality.**

The old corpus's six works land inside the per-work distribution rather than spanning it: Papae
Marcelli at 73.4% major was at about the 80th percentile (today 73.0%, against a p90 of 76.6%),
Nigra sum at 38.6% near the minimum. *(Until 2026-10-24 this read "near the p90"; ISS-166 audit,
ledger row DR-24.)* The small corpus
happened to sample the extremes, which is why it read the spread nearly right.

### 6.3 Position and inversion behavior
Root position **77.2%**, first inversion **19.9%**, six-four **2.9%** (tissue over a held bass,
never an independent chord). **First inversion is a weak-beat connective**: struck on a strong
minim only 29.8% against root position's 44.4%; its bass leaves by step **65.2%** where the
root-position bass holds 51.7% and leaps a 4th or 5th 19.6%. The diminished triad lives in
first inversion — **5,539 runs of 6,417 (86.3%), and 9,475 of 10,494 quarters (90.3%)** with
each run's time filed under the run's inversion (filed slice by slice it is 90.2%), against
382 runs in root position and 496 in six-four — and holds 3.8% of triad time. See §14 for the
full diminished-triad measurement.

*(Corrected 2026-08-16. This passage read "5,803 quarters … 385 … 507, 86.7%". Those three
numbers are SLICE counts, not quarters, and 86.7% is their share — a third quantity that answers
no question anyone asks, and one that made this section disagree with §14.1 while pointing at it.
Runs and time are the two readings that mean something, and both are now given.)*

Every figure here is within two points of the 37-movement corpus.

### 6.4 Doubling (4+ voices, time-weighted)
Root doubled **72.8%**, fifth **30.1%**, **third 24.4%** — third-doubling is ordinary practice,
in about a quarter of all four-voice triad time. Old corpus: 74.3 / 33.7 / 25.1.

### 6.5 Succession and root motion
- **Class succession**: a triad exits into dissonant tissue **70.8%** of the time (into a
  3rd/6th dyad 20.9%); a dissonant vertical returns to a complete triad **83.1%**. After
  silence (a moment inside a movement when every voice rests), a triad **96.3%** (129 of 134) — an
  entry after a rest arrives on a complete sonority.
- **Root motion** between consecutive triads (n = **59,546**): **5th-class 48.8%**
  (up-4th/down-5th 27.2 + up-5th/down-4th 21.6), steps 17.2% (up 9.1, down 8.1), down minor 3rd
  9.8%, up minor 3rd 6.7%, up semitone 5.4%, major 3rds 9.8% both directions, down semitone
  1.3%. The old corpus gave 5th-class 52.8% on 2,969 events; the fifth-relation is a little
  less dominant at scale but still nearly half of all root motion.
- **Quality succession**: maj→maj 29.4%, maj→min 23.2%, min→maj 21.2%, min→min 15.2%; the
  diminished triad participates in 10.9% of transitions and virtually never follows itself (4
  times in 59,546, 0.0%). *(Until 2026-10-24 this read "never follows itself"; ISS-166 audit,
  ledger row DR-12.)*
- **Metric**: triads are struck slightly more on the weak minim (48.5%) than the strong
  (41.4%) — the strong minims carry the suspensions — and rarely off the tactus (10.0% against
  a 26.1% baseline for all onsets).

---

## 7. Texture — the two-state machine

### 7.1 The states
Polyphonic flow (baseline) and **chordal blocks**. Runs of consecutive complete-triad slices:
**72,476 runs holding 58.2% of sounding time**, median run 2 quarters, p90 8, max 138. Runs of
at least a **breve** — one bar of 4/2, the blocks proper — number **9,026 and hold 25.5% of
sounding time**, median 11 quarters, max 138, about 7 per movement, median 3 chord changes each.

**The block minimum was settled on the breve on 2026-08-16 (ISS-164, §4.0.1).** It had been
written as 768 absolute ticks under the words "at least one whole note", which was a breve of
music in the old transcription and a semibreve here — so the requirement had silently halved.
Three reproductions of the 37-movement corpus decide it and only the breve gives them: **25.5%
of sounding time against the old 25.6%**, blocks ending at a cadence 7.7% against 9%, and the
tolerant share 46.6% against 50.0%. Under the semibreve the same corpus reads 24,532 blocks at
41.7%, which is published as the bound in `PALESTRINA_ANALYSIS.md` §5. **The chordal-block share
of Palestrina's sounding time is therefore a stable corpus quantity of about a quarter**, and
the 41.7% figure printed between 2026-08-15 and 2026-08-16 should not be quoted.

**The tolerant figure is alive again.** Bridging non-triad interruptions of up to a **semiminim**
— the documented intention, "a passing semiminim does not break a block" — gives **13,644
tolerant blocks spanning 46.6% of sounding time (net triad content 41.4%)**, median 14 quarters.
Against 25.5% strict, that is the large gap the old corpus showed as 50.0% against 25.6%. It had
collapsed to 42.1%-against-41.7% because "up to an eighth" was 96 absolute ticks, a semiminim of
the transcription but a fusa in original values, and fusae are 1.4% of the corpus's notes.
**Roughly a fifth of sounding time is chordal writing momentarily interrupted by one passing
note** — that is the perceptual figure, and it is now measurable again.

### 7.2 Texture inside vs around a block (7,761 blocks whose 2-semibreve windows before and after each hold at least one attack)
| | before | during | after |
|---|---|---|---|
| attack events per semibreve | 2.59 | **2.01** | 2.79 |
| voices attacking together (mean) | 2.31 | **2.85** | 2.30 |
| events with ≥ 3 voices together | 41.4% | **60.7%** | 41.4% |
| events with ≥ 4 together | 17.1% | **34.0%** | 17.1% |
| voices sounding (mean) | 3.96 | 4.20 | 4.08 |

**The switch property survives the enlargement, the block-minimum correction, and the drop from
23,192 blocks to 7,761 — and it is the important finding here**: before and after are equal
within noise, and the median per-block deltas are symmetric — simultaneity +0.50 going in, −0.50
coming out; attack density −0.50 in, +0.78 out. A block is an inserted state. No ramp in, no decay out;
the flow resumes at its prior character. The contrast is sharper at the breve minimum than it was
at the semibreve (≥3 voices together 60.7% inside against 41.4% outside, where the semibreve gave
56.0% against 39.3%), which is what one expects if the longer runs are the real homophony.

(The absolute attack densities are roughly half the old corpus's because they are events per
whole note and the whole note now holds half as much music — §1.1. The ratios, which are what
the finding rests on, are unaffected.)

### 7.3 Coupling of attack simultaneity and triadic completeness
P(struck sonority is a complete triad | k voices strike together):

| k | 1 | 2 | 3 | 4 | 5+ |
|---|---|---|---|---|---|
| P(complete triad) | 37.1% | 43.9% | 61.3% | **86.5%** | **94.8%** |
| n | 99,146 | 81,763 | 67,560 | 37,708 | 10,332 |

Old corpus: 39 / 47 / 63 / 84 / 94. **Rhythmic unison and triadic completeness are nearly the
same commitment** — the corpus's clearest single coupling, and it reproduced almost exactly.

### 7.4 Block placement and internals
- Blocks border dissonant polyphonic tissue on both sides — preceded by X **67.8%**, followed
  by X **58.4%**. **Only 7.7% end at a suspension cadence** (696 of 9,026), against the old
  corpus's 9% — the same figure, once the block minimum and the ±2-minim window are both stated
  in note values (§4.0.1). Blocks are text declamation, not cadence approach.
- Harmonic rhythm inside a block: **median 2.86 quarters per chord** (21.7% of blocks in the
  1–2q band, none under 1q); **chord changes favour the strong minim (61.5%, weak 33.7%, off
  the tactus 4.8%)**; the block bass moves by step 39.5%, by 4th/5th 32.5%, holds 16.6%, and
  descends in 55.6% of its moves.

### 7.5 Openings and saturation
**962 of 1,319 movements (72.9%) open on a single pitch class**, 271 (20.5%) on a complete
triad, 60 on a bare 5th, 26 on a 3rd/6th dyad. The first complete triad arrives a median of
**16 quarters** in (p90 = 36, max 58) — two 4/2 bars.

Triad share by movement decile, each slice filed under the tenth in which it starts: **39.5% in
the first tenth**, 57–60% through the body, 63.4%
and **68.6% in the last two tenths**; and **72.8% within a quarter of a suspension-cadence
arrival** against a 58.2% baseline. The music becomes more triadic as it closes and at every
cadence.

Bare-5th (D-open) sonorities are the mirror: **10.1% of the first decile against 3.4–4.9%
everywhere else**. 70.0% of D-open slices (68.6% of D-open time) have three voices or fewer
sounding *(until 2026-10-24 this read "70% of D-open time"; ISS-166 audit, ledger row TX-8)*, and
it is voiced as a
true 5th above the bass **85.2%** of the time against a 4th 14.8% — where the old corpus read
53% / 9% with the rest octave-doubled compounds, so the larger corpus resolves this much more
cleanly toward the plain 5th.

---

## 8. Voice relations

### 8.1 Crossing
| pair relationship | % of shared time inverted | unison | episodes | med length | med depth |
|---|---|---|---|---|---|
| **equal-named** (tenor/tenor, calto/calto …) | **36.0%** | 9.5% | 11,937 | 6q | 5 semis |
| unequal, adjacent | 5.8% | 5.5% | 11,824 | 4q | 4 |
| non-adjacent | 1.3% | 2.1% | 5,761 | 4q | 4 |

**The equal-named bucket was neither equal nor named until 2026-08-16, and its repair is part of
ISS-162.** The classifier tested a fixed list of rank pairs — (0,1), (2,3), (4,5), (6,7) — which
encoded the old MIDI corpus's channel scheme, where rank 0 and rank 1 really were the two Cantus
parts. On the kern corpus ranks are dense and assigned by mean sounding pitch, so that list
picked out nothing but the 1st-and-2nd and 3rd-and-4th voices of every movement. The bucket read
11.9% and the document had to warn that it was diluted. Pair kind is now decided by **the part
names the source gives**, compared with numerals stripped, so "Cantus I" and "cantus2" are equal.

**At 36.0% the aggregate reproduces the old corpus's 34.8%**, and it now agrees with its own
per-pair rows instead of contradicting them: calto/calto 37.9%, tenor/tenor 36.5%, cant/cant
35.5%, bass/bass 23.9%. Equal voices are one interleaved register — they invert more than a third
of their shared time, for a median of six quarters at a time.

Different-named adjacent pairs invert far less — 5.8% as a class, and the pairs the old document
listed hold: tenor over calto 34.9% and calto over cant 44.3% are same-register pairs the sources
happen to name differently, while tenor over barit is 12.3%. **The top voice essentially never
goes below the bass** — cant over bass 0.01% of shared time non-adjacent and 0.00% adjacent,
across 670,523 notes.

Crossings concentrate at the **end of the upper voice's phrase**: 27.4–29.4% of episodes fall
in its final tenth, against about 8% in each middle decile — the descent into a cadence tone
while the neighbour passes above. In the lower voice's phrase they sit at the **start** (9–13%
in each of the first two deciles) and again at the end (13–20%) — imitative entries at one end,
cadences at the other. This is a strong positional concentration, about three and a half times a
middle tenth's share, and it is strongest for equal-named pairs, whose episodes fall 29.4% in the
upper voice's last tenth and 20.2% in the lower's. *(Until 2026-10-25 this read "the sharpest
positional concentration anywhere in the corpus, and … sharpest of all for equal-named pairs". The
superlative held only under the midpoint reading below, and §15.3's suspension cell, twelve- to
twenty-three-fold, is far sharper. Withdrawn at his word; ISS-166 audit, ledger row VC-7, ledger
ruling 10.)* **"Position" here is the episode's MIDPOINT as a fraction of the
phrase's span from its first onset to its last onset**, capped at 1.0 — so an episode whose
middle falls during the phrase's final note counts as 1.0, and 20.4% of episodes (6,022) sit at
exactly 1.0 in the upper voice's phrase. Measured from where the episode starts, the upper
voice's last tenth holds about 21% instead of 27–29%; the last tenth is the largest under every
reading, the size of the concentration is not.

### 8.2 Motion types and parallels
Of **1,162,961** dyad transitions, **63.3% are oblique** (one voice moves). Of the 427,025
both-moved events: **contrary 56.5%**; similar motion 43.5%, of which **parallel 3rds/10ths
19.0%**, **parallel 6ths 4.9%**, parallel 4ths 2.3% and other similar motion 17.2%. "Parallel" here
is the ordinary sense: any third followed by any third in the same direction, major or minor.
Counting only same-size pairs (major to major, minor to minor) gives parallel 3rds 6.6% and 6ths
1.9%, and that narrower reading is what the 37-movement corpus was measured on and what every
figure was within a point and a half of. *(Until 2026-10-24 this paragraph printed the same-size
figures without saying so — 6.6% / 1.9%, and 32.7% "similar non-parallel" — so a reader taking
6.6% as the rate of parallel thirds was low by a factor of three; ISS-166 audit, ledger row
TX-10.)*

**Parallel perfect intervals: 76 fifths and 76 octaves — 152 events in 427,025 both-moved
motions, 0.036%, or 0.18 per thousand each.** The prohibition is essentially absolute and the
corpus is voice-leading-clean at a scale where that means something. The report lists every
occurrence by file and measure, so each can be inspected rather than taken on trust.

Distinct from both: **110 literal unison-doubling motions** — two voices deliberately carrying
one line — a declamatory texture device, counted apart from parallel octaves. Also counted:
**6,291 similar motions into a perfect interval with the upper voice leaping**, the "hidden
fifths" configuration, which the corpus does not treat as forbidden.

**Every chain count in this section runs across rests.** A chain is ended by an oblique motion,
a contrary motion, any other similar motion, or a parallel of the other family (a sixth after a
chain of thirds); it is NOT ended when either voice rests — the chain resumes when both sound
again and move in parallel. That is the audit's rule, and the figures below are the audit's.
Under the rule the analyzer's own section 10 uses, a rest in either voice ends the chain, and the
counts are slightly lower: 2,423 same-size chains (not 2,451) and 19,710 in the ordinary sense
(not 19,792), longest 21 (not 22) — the 2,423 is section 10's own count; the 19,710 is §8.4's
cross-check, which counts the ordinary sense under both rules and reproduces 19,792 exactly under
the audit's. No conclusion
below changes. *(Until 2026-10-27 this section did not say so; his word that day.)*

Same-size parallel 3rd/6th chains stay short: **2,451 chains of length ≥ 2** — length 2 ×2,117,
3 ×255, 4 ×71, 5 ×7, one of 6 or more, **max 7**. The small corpus said "never longer than 4"; at
scale the tail exists but is negligible. **In the ordinary sense the chains are longer and far
more numerous** — a passage sung in thirds alternates major and minor thirds and so breaks every
same-size chain at each change. Counting any third after any third (or sixth after sixth), an
oblique motion ending the chain and a rest not ending it: **19,792 chains of two or more** —
length 2 ×11,932, 3 ×3,670, 4 ×2,125, 5 ×924, 6 ×498, 7 ×321, 8 ×152, 9 ×90, 10 ×30, 11 ×21,
12 ×15, 13 ×9, 16 ×2, 17, 21 and 22 ×1 each. **89.6% run to four or fewer; 10.4% run longer, the
longest 22.** By his ruling of 2026-10-24 this ordinary sense is the reading the engine's
parallel-imperfect rule uses.

### 8.2.1 Soprano–bass contrary motion, by phrase and by movement (measured 2026-10-29; the counterpoint thread's C2)

For the relational goal his C94 third amendment names the commoner one — "the soprano moving in
contrary motion to the bass" — whose rate over a goal's span the planner needs (item C2 of the
counterpoint thread's list). Report §30, `PalestrinaAnalysis\OuterContrary.cs`,
`outer_contrary.csv` (one row per frame, regenerated, not committed).

**The reading, each choice named.** THE PAIR is the top and bottom voice by mean pitch (§3.0);
the written top and bottom staves are counted beside it. A TRANSITION is §8.2's, by the same loop:
at every note boundary where both voices sound, the pair's dyad changes (a rest in either breaks
the chain; a restruck pitch is no change). OBLIQUE = one voice changes pitch; BOTH MOVED = both
do, and then CONTRARY (EXPANDING = the top up and the bottom down, CONTRACTING the reverse),
PARALLEL IMPERFECT (a third after a third or a sixth after a sixth, major or minor — §8.2's
ordinary sense), PARALLEL PERFECT, or OTHER SIMILAR (parallel fourths included). A transition
belongs to the frame holding its tick. Frames: each PHRASE of the top voice (§3.3.1's, four notes
or more — the span of a goal set on the soprano); each SPAN between structural cadences (§17.9's);
the MOVEMENT. A frame's CONTRARY SHARE is contrary ÷ both-moved, given for frames with four
both-moved transitions or more (fewer give shares of 0, ⅓, ½ that say little).

**Pooled:** the outer pair makes 106,561 transitions; **59.4% are oblique**; of the 43,264 in
which both move, **contrary 55.6%** (expanding 30.0%, contracting 25.6%), parallel imperfect
26.9%, other similar 17.5%, parallel perfect 9 events. **This is the rate of every other pair
(56.6% contrary; §8.2's 56.5% over all pairs)** — the outer pair is not more contrary than the
rest. By voice count: three voices 57.5%, four 53.8%, five 57.2%, six and more 56.8%; the written
staves 55.9%.

**Per phrase of the top voice** (9,121 phrases):

| phrases | n | no both-moved transition | 1–3 | 4+ | contrary share, median (4+) | 10th–90th percentile | half or more contrary | all contrary | none |
|---|---|---|---|---|---|---|---|---|---|
| all | 9,121 | 14.5% | 30.5% | 55.0% | **0.58** | 0.25–0.86 | 67.4% | 6.8% | 3.0% |
| four voices | 3,769 | 9.9% | 29.7% | 60.3% | 0.56 | 0.21–0.83 | 64.1% | 5.8% | 3.4% |
| ending at a cadence | 5,350 | 12.4% | 29.9% | 57.7% | 0.60 | 0.25–0.86 | 68.5% | 7.4% | 2.6% |
| not | 3,771 | 17.5% | 31.4% | 51.1% | 0.56 | 0.22–0.83 | 65.7% | 5.8% | 3.6% |

A phrase of the top voice holds a median of **four** transitions in which both outer voices move.
Spans between cadences are shorter and sparser (a median of one; 25.2% have four or more; median
share 0.56 among those). **Per movement** (1,319): median contrary share **0.57**, 10th–90th
percentile 0.40–0.75; half or more contrary in 73.3% of movements; four-voice movements 0.56
(0.40–0.71).

So, directly: **when both outer voices move, they move in contrary motion a little over half
the time — 0.58 in the median phrase, 0.57 in the median movement — and the phrase-to-phrase
spread is wide** (a quarter to six sevenths between the 10th and 90th percentiles). The goal is a
rate, not a rule: about one phrase in three (of those with four both-moved transitions or more)
has more similar than contrary motion between the outer voices, and most of the pair's transitions (59%) are oblique, one voice holding. A soprano
goal "contrary to the bass" has few events to act on: a median of four both-moved transitions
per phrase, none at all in one phrase in seven. The phrase ending at a cadence is slightly more
contrary (0.60 against 0.56).

**One phrase read note by note:** Kyrie_82, the cantus from m.3 (§3.3.1's case), against the
bass, which enters on B♭2 at m.6: the cantus F4 G4 F4 E4 F4 over B♭2 B♭2 B♭2 C3 D3 gives four
oblique transitions (the cantus to G4, to F4, the bass to C3, the cantus to E4; the restruck
B♭2s are no change) and one in which both move — E4/C3 to F4/D3, a major tenth to a minor tenth
upward, parallel imperfect. The row says 5 transitions, 4 oblique, 1 parallel imperfect. *(The
first run read that motion as "other similar": the code had copied section 10's same-size test,
under which a major tenth after a minor is not parallel. Corrected the same day to the ordinary
sense of his 2026-10-24 ruling; the contrary figures did not move.)*

**Verification, stated honestly:** one round, by its author. The outer pair's both-moved,
contrary and oblique counts equal section 10's own count of that pair in all 1,319 movements; the
spans' transitions sum to the movements' (106,561); and the pooled contrary count reproduces
`Results\OUTER_MOTION_DIRECTION.md` (2026-08-31, a separate tool, `SonoritySequence`) exactly —
expanding 12,988, contracting 11,054 — with 43,264 both-moved events against its 43,263. The
phrase above read note by note; the run otherwise left every results file byte-identical. Not
independently audited.

### 8.3 Voice-subset sectioning

**Restated in note values on 2026-08-16 (ISS-164, §4.0.1).** All three constants here were bare
tick counts: a voice counts as active if it sounds within **one bar** either side (bridging
breaths, so a phrase gap does not read as leaving the ensemble), the timeline is sampled on a
**half-tactus** grid, and a section is a constant-subset span of **at least two bars**. Each was
half that in musical terms until the repair, so the figures below are not comparable with those
printed on 2026-08-15.

Full ensemble active **80.8%** of the time; one voice resting **11.7%**; two or more resting
**7.6%**. **1,805 reduced sections** of ≥ 2 bars, median 20 quarters, p90 33, max 224.

Who rests, by appearances across sections: **bass 1,022, tenor 1,018**, cant 549, calto 429,
barit 62. The low voices rest most and the inner alto least — the same ordering the small corpus
found. Commonest reductions are 4-of-5 (353) and 3-of-4 (344).

**83.8% of consecutive reduced sections use a different subset** — the resting voice rotates,
and more strictly than the small corpus's 73% suggested.

The wider activity halo is what moved the ensemble share from 67.0% to 80.8%: a voice that pauses
for a bar is no longer counted as having left. **Four fifths of Palestrina's time is full-ensemble
writing**, and a reduced section is a deliberate event of at least two bars — median 20 quarters, two
and a half bars of 4/2. *(Until 2026-10-24 this read "median five bars", the 20 quarters counted
in the old transcription's four-quarter bars; ISS-166 audit, ledger row RP-1.)*

### 8.4 Paired passages — which voices move as a pair, how often, how long, and in what rhythm (measured 2026-10-26; the counterpoint thread's Stage 3 commission)

The default rates of a voice design's PAIRED-MOTION goal (`WRITING_THE_VOICES_TOGETHER_PLAN.md`
§7.0, "How the relational goals are drawn"). §8.2 counts chains of parallel thirds and sixths
event by event and cannot say which voices make them or whether the two share a rhythm; this
does. Report §20, `PalestrinaAnalysis\PairedPassages.cs`, and three per-row CSVs
(`paired_passages.csv`, `paired_pairs.csv`, `paired_phrases.csv`, regenerated, not committed).

**The reading, each choice named so it can be changed.** Voices are paired in REGISTRAL order
within the movement (mean pitch, top first) — the engine's slots are registral, and pairing is
not crossing, so not score order. The pair is heard on the **minim grid**, the tactus. A
**passage** is a maximal run of consecutive minim beats at which both voices sound, with no rest
in either between them, and the interval folded to the octave stays in ONE imperfect family —
thirds (tenths included) or sixths. A unison, fifth, fourth, second or seventh at a beat ends it;
so does a switch of family. It must move: at least two beat-to-beat changes in which both voices
change pitch in the same direction, so three beats is the shortest passage. What happens between
beats is not judged — that is how a pair can differ in rhythm and still be a pair. **Same
rhythm** = every attack of either voice after the passage's first beat, up to its end, is also an
attack of the other; how the pair entered is not counted.

**How often.** **16,736 passages** in 1,319 movements — 12.7 per movement, 2.28 per 100
semibreves of a pair's both-sounding time, **6.0% of all pairs' both-sounding time**. At least
one pair is in a passage during **33.7% of the music**. Thirds 85.1% (a third of them tenths:
32.0% compound), sixths 14.9% (nearly all simple). 11.4% begin as a joint entry — both voices
entered from a rest at most a semibreve before the first beat.

**Per phrase — the unit a design draws a goal for.** Of 45,026 voice phrases of four notes or
more, **51.6% hold at least one passage**, and 18.7% of phrase time is paired; a phrase that holds
one holds 1.44 passages with 1.30 partners. The longer the passage, the rarer: a phrase holds one
of at least **5 beats 32.9%**, **7 beats 14.6%**, **9 beats 6.1%**, **13 beats 1.0%**. Nearly flat
by position (outer-top 55.4%, internal 50.0%, outer-bottom 52.6%); in four-voice movements S
58.6%, A 56.4%, T 54.7%, B 54.5%.

**Which pairs.** Four-voice movements (499):

| pair | passages per 100 sb of the pair's time | share of its time paired | tenths | sixths | same rhythm |
|---|---|---|---|---|---|
| S–B (outer) | 3.56 | 9.9% | 92.1% | 3.1% | 55.4% |
| A–T | 3.49 | 9.5% | 0.7% | 5.0% | 53.0% |
| S–A | 3.36 | 9.0% | 0.8% | 18.8% | 54.2% |
| T–B | 3.24 | 8.2% | 3.6% | 8.1% | 56.7% |
| S–T | 2.73 | 6.9% | 32.6% | 44.1% | 60.6% |
| A–B | 2.41 | 5.9% | 37.8% | 9.3% | 58.8% |

Pooled over every voice count the order holds: the adjacent pairs and the outer pair 2.35–2.91
per 100 semibreves (6.3–8.1% of their time), pairs that skip a voice 1.50–2.01 (3.9–5.1%).
**The outer pair pairs as often as any adjacent pair, and does it in tenths (92.9%).** The top
adjacent pair carries the sixths among adjacent pairs (17.5%, against 6.8–6.9% for the others);
the soprano–tenor pair is the sixths pair (44.1%). Equal-named pairs (Cantus I and II, two tenors)
pair at the general rate (2.35 against 2.28), nearly all in thirds (sixths 2.9%), never in
tenths. The rate PER PAIR falls as
voices are added — 4.29 with three voices, 3.13 four, 2.23 five, 1.69 six, about 1.05 seven and
eight — but PER VOICE it barely moves: the rate times the voice's partners is 8.6, 9.4, 8.9 and
8.5 for three to six voices (7.4 for eight). A voice is paired about as often whatever the
texture; more voices spread its pairings over more partners.

**How long.** Median **5 beats** (2.5 semibreves), p90 8, the longest 38. Three beats 21.9%,
four 23.9%, five–six 32.6%, seven–eight 13.0%, nine–twelve 7.3%, thirteen–sixteen 1.2%,
seventeen or more 0.1%. The decay is smooth — no break in the distribution separates incidental
pairing from a planned passage, so where a design draws that line is its own choice. The long
passages are thirds: 90–93% from seven beats up, against 76% at three.

**Same rhythm or not.** **56.7% of passages are in the same rhythm** (55.1% of passage time);
15.2% share 75–99% of their attacks, 24.7% half to three quarters, 3.4% less than half. The
shortest are the most homorhythmic (70.4% at three beats); from four to sixteen beats the share
is flat at 52–57% (the 21 passages of 17–24 beats, 43%), so length does not make a pair more or
less homorhythmic. Sixths 62.8%, thirds 55.7%.
Where the rhythms differ, the extra attacks are the upper voice's alone 45.9%, the lower's alone
35.8%, both 18.3% — the decoration is mostly in one voice, more often the upper.

**Where.** Pairing favours the opening (15.2% of passage time against 12.4% of pair time; 7.3%
of the opening's pair time is paired, against 6.6% in the body) and keeps off the cadence: in
the suspension and arrival cells of §13 only 2.8–2.9% of pair time is paired.

**Two passages read note by note.** The longest — Credo_58_c, m.14 — is the two cantus in
thirds in the same rhythm for 38 minims, exchanging places twice through a crotchet unison: where
a pair crosses, contrary motion inside a passage is possible, and the reading keeps it. A short
one — Benedictus_21_a, m.32, alto and tenor — is three beats of descending crotchet thirds, the
alto adding a neighbour crotchet on the last beat: a passage in different rhythm by one attack.

**The cross-check, and a fact about §8.2's count.** The same code counts §8.2's chains event by
event. Under section 10's own rule — a rest ends a chain — it finds 19,710. Under the audit's
rule (`IndependentAudit\round2\texture-voices-imitation\v04_motion.pl`, "generic
same_kind_only": a rest does NOT end a chain, a parallel of the other family does) it finds
**19,792 with the identical length distribution**, the audit's count exactly. So the figures
§8.2 prints (2,451 same-size, 19,792 ordinary) let a chain run across a rest; the analyzer's own
same-size count, a rest ending the chain, is 2,423 (report §10). 82 chains of 19,792; no
conclusion changes. §8.2 says so plainly since 2026-10-27, at his word.

**Verification, stated honestly:** one round, by its author — the exact reproduction of the
audit's 19,792 by this code, the two passages read note by note, and the run otherwise
byte-identical to the committed results. Not independently audited.

---

## 9. Imitation

Detector: phrase-entry heads (phrases ≥ 5 notes), first four intervals matching in direction
and within one semitone, clustered within an 8-bar window. Conservative by construction.

**The clustering window was restored to eight bars on 2026-08-16 (ISS-164, §4.0.1).** It had been
written 6,144 absolute ticks, which is eight bars of the old transcription and four bars of 4/2,
so this section's own words had been describing a window twice the one in force. The figures
below are measured at eight bars.

- **60.6% of entries participate in a point of imitation** (26,494 of 43,753); **7,330 points**;
  median 3 entries per point, max 28. At the four-bar window it read 56.4% and 7,190 points, so
  restoring the documented window adds four points of participation.
- Entry lags: **median 12 quarters**, and the common values are all multiples of four quarters
  — 4 ×2,829, 8 ×2,329, 12 ×2,198, 16 ×2,053, 20 ×1,303, 24 ×1,257. Four quarters is the
  semibreve: **entries land on the semibreve grid**, which is the same finding the small corpus
  expressed as "even numbers of transcription quarters" (§1.1).
- Entry pitch intervals: **unison/octave 37.3%, 4th-class 24.7%, 5th-class 23.7%, other 14.3%**
  — the old corpus gave 40.4 / 24.5 / 21.3 / 13.8, so the fourth and fifth are more nearly equal
  at scale.
- Rhythm of the head is preserved between paired entries **70.3%** of the time (old 67.3%) —
  the first three of the four stored durations equal between successive entries of a point; all
  four agree 61.4% of the time.
- Entry order within a point: **descending register 1,749, ascending 1,935, mixed 3,646** — no
  preference for entering from the top. (Order judged by rank, entries in time order with
  simultaneous ones in file order; two successive entries at the same rank do not break the
  direction, and the 270 single-voice points are filed as mixed. A strict order gives 1,672 /
  1,875 / 3,783 and the same conclusion.)

### 9.1 Subject census (re-measured 2026-08-16 at the restored eight-bar window)

How many DISTINCT soggetti the points reduce to, and where new subjects and repeats sit in the
movement (terciles of its tick span). Method unchanged:
`Tools\PalestrinaCorpus\subject-census.ps1` → `Results\subject_census.csv`; a point = a cluster
of ≥ 2 entries; two points carry the same subject when their representative heads match by the
detector's own entry rule, extended transitively. Caveat unchanged and now larger in absolute
terms: 5,395 of 7,330 clusters hold slightly differing heads, so a borderline grouping can shift
with the representative-head choice.

- **1,296 of 1,319 movements contain at least one point.** Points per movement: **median 4**
  (min 1, max 43). Distinct subjects per movement: **median 4** (min 1, max 39). The small
  corpus said 7 and 7 — its six works were unusually point-dense, or its movements longer.
- **A point nearly always carries a NEW subject: repeats are 362 of 7,330 (4.9%)** — the small
  corpus said 10.9%, and the four-bar window gave 9.9%. The wider window merges into one point
  what the narrow one counted as a repeat, which is the behaviour a widened clustering window
  must have; 4.9% is the figure at the documented window.
- **The repeat share RISES through the movement**: beginning 32/3,313 (**1.0%**), middle
  138/2,577 (**5.4%**), end 192/1,440 (**13.3%**). New-subject introduction falls steeply:
  3,281 → 2,439 → 1,248. The small corpus gave 2.0 / 10.9 / 22.5 — the same shape at half the
  level, and the shape is what the free-fabric plan consumes.
- **The opening subject returns in the end tercile in only 19 of 1,296 movements (1.5%)** —
  the small corpus's 1/37. **There is no rounded-return form.** The end's repeats echo nearby
  material, not the opening. This is now established on 1,296 movements and can be relied on.

### 9.2 Subject head shapes (re-measured 2026-08-16 at the restored eight-bar window)

The interval nature, ambitus, contour and opening rhythm of the 7,330 points' soggetto HEADS.
`Tools\PalestrinaCorpus\subject-head-shapes.ps1` → `Results\subject_head_shapes.csv`, one
representative head per point. LIMIT unchanged: the analyzer stores each entry's first up-to-6
intervals and up-to-4 durations, so this describes subject **openings** (5–7 tones), never whole
subjects.

- **Intervals** (43,075): whole step **42.4%**, half step **22.0%**, repeated note **13.7%**,
  minor third 9.5%, fourth 5.0%, major third 3.9%, fifth 3.0%, octave 0.4%, minor sixth 0.1%,
  and **zero tritones and zero sevenths**. Heads are more stepwise than the small corpus
  suggested (64.4% steps against 54.9%) and repeat less (13.7% against 19%).
- **Direction is not symmetric, and this reproduced exactly**: **fourths leap up** (1,501 up /
  648 down), **octaves up** (125/50), **the minor sixth is always up** (35/0); **major thirds
  lean down** (455/1,204) and **fifths down** (508/800); minor thirds and whole steps are
  balanced, and half steps lean slightly down (44.6% up). *(Until 2026-10-24 this read "minor
  thirds and steps are balanced"; ISS-166 audit, ledger row TX-19.)*
- **The opening gesture** (first interval of the head): whole step **32.5%** and **repeated note
  31.8%** are nearly tied — the small corpus put the restated opening first at 42.5%. Then
  half step 11.3%, minor third 10.1%, **rising fourth 6.1% (354 of 445 upward, 79.6%)**, major
  third 4.2%, fifth 4.0%, octave 0.1% (nine of the ten up). *(Until 2026-10-24 this read "all
  up"; ISS-166 audit, ledger row TX-17.)*
- **Head ambitus**: median **5 semitones**, p10 4, p90 9, max 16. **Exactly a fourth (39.5%) or
  exactly a fifth (27.4%) covers 66.9% of all heads** — the small corpus said 66%, which is as
  close as a 386-item sample and a 7,330-item one are likely to come. A third or less (span ≤ 4
  semitones): 11.9%; a full octave 3.6%. A span of exactly a tritone (6 semitones) is rare: 127
  heads, 1.7% — **the head covers a fourth or a fifth or a step-sized cell, and the tritone span
  between the fourth and the fifth is skipped.** A span of a sixth (8 or 9 semitones) is not
  rare: 895 heads, 12.2%, more than the octave. *(Until 2026-10-24 this sentence read the 127
  six-semitone spans as sixths and concluded "the sixth is skipped"; ISS-166 audit, ledger row
  TX-18.)*
- **Contour**: winding, not scalar. Within 5–7 tones, **67.5% change direction twice or more**,
  26.4% once, monotone 6.0%. First move up 37.5% / down 30.8% / repeat 31.8%.
- **Opening rhythm**: first tone median a **semibreve** (4 quarters; mean 3.57) against 2.52 for
  tones 2–4; **53.3% of heads open long-first** (first tone at least a minim and longer than its
  successor). The small corpus gave 50.8% — the long-first opening is a real and stable habit.

---

## 10. Consolidated constraint list (generator-ready)

**Durations are original note values** (§1.1): a minim is 2 quarters, a semibreve 4, the 4/2 bar
8, and its strong minims are beats 1 and 5.

Cadence:
1. A structural cadence is a suspension: dissonance struck on a strong minim (96.6%), one minim
   long (92.0%), resolving down by step, arriving on the next strong minim (99.3%).
2. Cantizans rise: semitone with subsemitonium **81.8%** unless the clausula is phrygian
   (14.5%); whole-tone rise without ficta **3.7%** only.
3. Resolution figure: plain **83.6%**, lower-neighbour ornament ~13%. The 14 commonest figures
   cover 98.2% of cadences — a small stock.
4. Bassizans under **59.3%** of cadences with a free bass; the deceptive alternative — the bass
   **steps up to the 6th degree instead of falling to the final — 20.3%**; enters from rest 9.7%;
   steps down 4.3%. A kernel voice is itself lowest 47.1% of the time, so the two-voice frame
   often suffices. **These are bass APPROACHES within completed cadences, not evasions** — until
   2026-08-16 this item called the 20.3% a "6th-degree evasion sonority", which would have filed
   a deceptive bass motion into the evasion mix. Evasion is item 5, at 0.63.
5. Evasion rate at the Palestrina corner: **0.63**, with the evasion-type mix of §2.7.
6. Degree plan: final **42.4%**, 5th **23.2%**, 4th **15.7%** (mode-adjusted per Mass — the
   per-Mass spread is large, §2.8).
7. Cadence spacing: median **4 bars (32 quarters)**; **2.0 per 100 quarters**. Consecutive
   cadences on the same degree 31.6%.

Line:
8. Interval budget per §3.1; corpus-wide **step 67.4%, repeat 11.5%, third 10.9%, 4th 5.3%,
   5th 4.0%, octave 0.85%**. Lower voices trade step for 4ths/5ths, but gently: outer-top 5.2%,
   internal 8.1%, **outer-bottom 18.4%** in fourths and fifths together, with step motion
   72.3 / 67.7 / 60.3. (Before ISS-162 this line read "rank 6: 27.6%", which described the
   seventh voice of large-scoring works, not the bass — §3.0.)
9. **No direct tritones or sevenths** — 4 events in 624,804 intervals. Minor sixths ascend
   (99.1%); major 6th ≈ never. Octave leaps prefer ascent 2.6:1.
10. After any leap: opposite direction **76.4%**; recovery by opposite step is strongest after a
    minor 6th (70.4%) and octave (58.8%), weakest after a 5th (33.2%) — the fifth is the one
    large interval the line carries on past.
11. Phrase peak: once (**57.6%**), early (median **0.286 of elapsed time**, 0.278 by note
    ordinal — two different measures, §3.4), left by step (**71.7%**). The lowest voice reaches
    its extremes by leap and its low point is often its cadence note (45.9% of its phrases end on
    their minimum — §3.4). (Until 2026-10-24 this read "its low point is its cadence note"; ISS-166
    audit, ledger row RP-16.)
12. Per-composition fixed ceiling/floor, revisited across movements (median 3 touches).
13. Voice compass ≈ an octave to a ninth per movement (median 14 semitones, 12 at the top);
    tessitura a fifth to a minor seventh (7–10 semitones). (Until 2026-10-24 this read "a 9th to a
    10th" and "a 5th–octave", the old corpus's names — §3.5, ledger row CL-10.)

Dissonance:
14. Struck dissonance lives off the tactus (passing/neighbour regime) or held into the strong
    minim (suspension regime, **75.6%**); **never struck on the weak minim** (5.3% cell).
15. Any dissonant slice is short: **77.0% ≤ a quarter**, none over 4 quarters (contiguous
    dissonant slices merged: 127 stretches over 4 quarters, the longest 10 — §4).
16. Vocabulary priority against the bass: 4th (**46.4%**) > 2nd/9th (**32.0%**) > 7th (**28.5%**)
    >> tritone (**6.2%**).
17. **The lowest voice ornaments about half as much as the others** — 6.75 outer-top, 7.03
    internal, **3.19 outer-bottom** per 100 notes. Two values, not a gradient: every voice above
    the lowest ornaments alike. (Before 2026-08-16 this line read "3.1 against 6.8" from the rank
    cut, which described ranks 0 and 6 and implied a four-step fall — §3.0, §4.)

Rhythm:
18. Duration–meter stratification of §5: fusae off the tactus (99.6%), minims on a tactus
    position (all but 61 of 268,209), anything of 3 quarters or more on a tactus position (all but
    19) and 76.2% strong.
19. **The minim is the unit of motion** (40.0% of notes); the semibreve holds the most time
    (36.5%). Tactus syncope 4.4–7.3 per 100 notes. **Do not use the sub-tactus syncope figure —
    it counts ordinary crotchet motion (§5, ISS-164).**
20. Slow the surface in the final tenth of a movement (2.62 → 3.51 mean quarters), and open
    slightly slow too (2.87).

Sonority:
21. Triadic saturation **58.2%** of time (**64.2%** at ≥ 3 voices). **Condition the maj/min mix
    on the mode FAMILY, not on the mode and not on the final: major-leaning (Lydian,
    Mixolydian, Ionian) 71.2% major, minor-leaning (Dorian, Phrygian, Aeolian) 50.5%** — a
    20.7-point split against errors of 1.4. Per-mode differences inside a family are 2–3 points
    against errors of 1.8–3.5 and are not resolvable at any bucket size this corpus offers.
    **Never use the corpus mean (59.6%) as a constant** — it is the midpoint between the two
    families and describes almost no individual work (§6.2).
22. Root position ~4:1 over first inversion (77.2 / 19.9); first inversion = weak-beat,
    stepwise-bass connective; six-four only as tissue; diminished almost only in first inversion
    (**86.3% of runs, 90.3% of run time** — 90.2% of slice time — §6.3, §14.1).
23. Doubling: root (72.8%) > fifth (30.1%) ≈ third (24.4%) — third-doubling is ordinary.
24. Root-motion prior: 5th-class **48.8%**, steps 17.2%, m3-down 9.8%.
25. Dissonant tissue resolves to a triad **83.1%** of the time; after a rest, a voice enters onto
    a complete triad 96.3% (129 of 134 silences inside a movement — §6.5).

Texture:
26. Two-state machine: flow ↔ chordal block. A block is a triad run of **at least a breve**
    (§7.1): **strict blocks 25.5% of sounding time** (median 11q, ~7 per movement, median 3 chord
    changes). Counting momentary interruption by one passing note, **46.6%** of sounding time is
    chordal writing — the tolerant figure, repaired and usable again (§4.0.1).
27. Enter/exit blocks as a switch: median per-block change in simultaneity **+0.50** voices/event
    inside, in attack density **−0.50**, exact restore after — no ramp in, no decay out.
28. Inside a block: one chord per ~2.86 quarters, changes favouring the strong minim (61.5%),
    block bass step 39.5% / 4th-5th 32.5% / held 16.6%.
29. **Blocks border dissonant flow, not cadences — only 7.7% end at one.**
30. If ≥ 4 voices strike together the sonority is a triad (**86.5–94.8%**) — and conversely,
    chordal declamation implies rhythmic unison.
31. Open movements thin (**72.9% on a single pitch class**; first triad ~16 quarters in; bare
    5ths at double rate in the first tenth); saturate toward the close (68.6% last decile;
    72.8% at cadences).

Voices together:
32. **Same-named pairs interleave freely** — **36.0%** of shared time inverted as a class
    (23.9–37.9% by pair), median episode 6 quarters, median depth 5 semitones; different-named
    adjacent pairs cross briefly (**5.8%** as a class, 1.3% non-adjacent, though same-register
    pairs the sources merely name differently run to 34–44%); **the top voice essentially never
    goes below the bass** (four episodes, 0.01% of shared time; until 2026-10-24 this read
    "never", ledger row VC-8); place crossings at the upper voice's phrase-end (27–29% of episodes
    in its last tenth, by the episode's midpoint — §8.1) or the lower's entry.
33. Contrary motion majority (**56.5%** of both-moved); **parallel 3rds 19.0% and 6ths 4.9%**
    of both-moved motions in the ordinary sense (any third to any third — §8.2; the same-size
    reading gives 6.6% / 1.9%); chains of parallel imperfects, counted in that ordinary sense,
    **89.6% of length 2–4, 10.4% longer, the longest 22** (19,792 chains, counted across rests
    — §8.2); **parallel perfect intervals forbidden absolutely — 152 events in
    427,025 both-moved motions, 0.036%**; unison doubling is a legal declamatory device distinct
    from parallel octaves.
34. Rest the low voices (bass and tenor most), **rotate the resting subset (83.8%)**, keep full
    texture **80.8%** of the time; one voice resting 11.7%, two or more 7.6%. A reduced section
    is a deliberate event of at least two bars — median 20 quarters, **two and a half bars**
    (until 2026-10-24 this read "five bars", a unit slip — §8.3). (Before 2026-08-16 this line read 88.7% and
    67.0%, the figures measured before ISS-164 restated the activity halo, the sampling grid and
    the minimum section length in note values — §8.3.)

Imitation:
35. **60.6%** of entries imitative (8-bar clustering window, §4.0.1); lags on the **semibreve
    grid** (median 12q); entry intervals 8ve 37.3% / 4th 24.7% / 5th 23.7%; preserve the head's
    rhythm **70.3%** of the time (its first three durations; all four 61.4% — §9); no fixed entry
    order (descending 1,749, ascending 1,935, mixed
    3,646).
36. **Subject heads span exactly a 4th or a 5th 66.9% of the time**, wind (67.5% change direction
    twice or more within 5–7 tones), and open long-first 53.3%. Fourths and octaves leap up,
    major thirds and fifths lean down (minor thirds are balanced; until 2026-10-24 this read
    "thirds and fifths", ledger row RP-16). Zero tritones and sevenths in any head.
37. **A point of imitation nearly always brings a NEW subject** (repeats 4.9%), and repeats
    concentrate at the end (1.0 / 5.4 / 13.3% by tercile). **There is no rounded-return form** —
    the opening subject returns in the end tercile in 1.5% of movements.

Position within the span (§13):
38. Condition on **distance to the next arrival**, not normalized position. Four regimes, all
    from the written reading (§13.2): **0–2 quarters** the arrival (semibreve+ 61.2%, syncope 0.1
    per 100), **2–4** the suspension (minims 75.0%, syncope 8.2, moving runs 0.7 per 100), **4–8**
    the approach (syncope peak 15.3 per 100, semibreve+ 47.4%), **8+** the body (semibreve+ 28.0%,
    minims 49.4%, syncope 5.9). (Re-cut 2026-10-24 after the analyzer's span lookup was fixed —
    §13.2, ledger row PS-7; the 0–2 and 8+ cells moved by up to 0.7 points, the rest not at all.) (Before 2026-08-16 this item read 60.5 / 75.7 / 47.7, taken from
    §13.2's pre-repair table, and mixed two different readings.)
39. Suspension preparations are **sung 87.7%** of the time, entered from a rest 11.9%.
40. At an arrival: elision **53.3% within a semibreve, 72.0% within a breve** (state which
    window you are working to — §13.6), general pause **0.6%** (the movement's own end not
    counted), nearest entry median **+2
    quarters**, and texture **rises** from 4.09 voices to 4.52 a minim later.

Voices in pairs (§8.4):
41. **Half of all voice phrases (51.6%) hold a paired passage** — two voices in thirds or sixths
    on every minim beat, moving together at least twice — but a long one is rarer: at least 5
    beats 32.9%, 7 beats 14.6%, 9 beats 6.1%. Pair adjacent voices and the outer pair (in
    tenths, 92.9%) most, voices that skip one least; thirds 85%, sixths 15% (the soprano–tenor
    pair 44% sixths). **Same rhythm 56.7%**; otherwise one voice decorates, the upper more often.
    Median passage 5 beats, the longest 38. Pair at openings, not at the cadence.

Register against the tenor (§3.5.1):
42. Set each voice's compass from the tenor's: **the top voice +12 at the floor, +10 at the
    ceiling; the altus +3 to +4 at both ends; the bass −7 at both ends** (four-voice: soprano
    +10 / +10, alto +2 / +3, bass −7 / −5). The top voice never sings above **A5** (movement
    ceiling median F5, 90th percentile G5). In every mode but Ionian the tenor's floor is the
    movement's final.

Peak above the final (§3.3.1):
43. **Put a phrase's peak a median fourth (5 semitones) above its final** — three or more
    semitones above it in 76.2% of phrases; end on the peak in 11.5% (top voice 9.4%). By role
    at a cadence: the tenorizans never ends on its peak (median 7 above); the cantizans does in
    19.3% (median 3 above). The bottom voice's peak sits a median fifth above its final.

Where the phrase closes in the range (§3.3.2):
44. **Close the top voice's phrase in the middle of its range, a median fifth below its
    movement ceiling** — on the ceiling only 1.9% (at a cadence 2.0%); a phrase that reaches
    the ceiling ends on it 5.0%. The bass closes low, on its floor 16.4% (22.5% at suspension
    cadences).

The close by voice (§2.10):
45. **The top voice does not always take the octave close.** At a cadence it sings the final an
    octave above the tenorizans 28.7%, the tenorizans itself 17.5%, the fifth or a third 30.2%,
    and rests 11.9%; where it ends its phrase there, the octave close is 47.5% (four-voice
    soprano 52.1%) and the final in any form 76.6%. The bass closes on the final 72.9% of the
    cadences at which it sounds.

The bass's floor (§3.3.3):
46. **Give the bass a level floor it returns to, not one late trough:** the next phrase's
    minimum is higher 29.7%, the same 35.6%, deeper 34.8% (median move 2 semitones); the lowest
    phrase is the movement's first in 41.6% of movements and its last in 69.4%; one phrase alone
    reaches the floor in only 33.4%.

The movement's register against the final (§3.5.2):
47. **Set the top voice's movement ceiling a median two octaves above the final** (the lowest
    note of the closing sonority; Phrygian +20, Ionian +31) and its floor a minor seventh to an
    octave above it; **the bottom voice from a fifth below the final** (Ionian: the final) **to
    6–9 semitones above it** (Ionian 12).

Crossing past the outer voices (§17.8):
48. **Let an inner voice cross above the soprano or below the bass briefly and shallowly, when
    the outer voices have drawn together:** about 3% of the edge voice's time each (the altus
    above the soprano, the tenor below the bass), a median dotted minim to a semibreve and a
    major third deep, while the written soprano and bass stand a median octave apart (16 over all
    the music); the gamut at the crossing stays at its usual 15 semitones. The effective soprano
    is another voice 23% of the time, mostly because the soprano rests.

The contour from the peak (§3.3.4):
49. **Derive the contour from the drawn peak.** Peak on the first note (a quarter of phrases):
    the phrase falls from it, coming back to it at the end 13%. Peak inside: an arch (86.5–96.5%),
    else a return to the peak on the last note, likelier the later the peak (4% early, 12–14% at
    0.7–0.9). **Open upward 95% for a peak in the first tenth, falling to 62% at mid-phrase and
    55–60% after.** Approach the final from below when the peak is low above it (ends on the
    peak: top voice step up 75%, bass leap up 64%) and from above when it is high (8+ semitones:
    top voice step down 54%, bass leap down 62%).

The texture's extremes and their owner (§17.9):
50. **Carry the extremum goals on the soprano and the bass.** The top voice owns the movement's
    ceiling in 99.2% of movements and the texture's high point within its own phrase in 96.4%
    of its phrases (four voices 97.3%); the bass owns the floor in 99.7% and 97.5%. An inner
    voice takes the high point from a sounding soprano in 0.2% of its phrases, the low point
    from a sounding bass in 0.6%. Transfer the goal to another voice only for an equal-voice
    pair (six voices and more: 9.0% of the top voice's phrases) or where the edge voice rests.

Soprano–bass contrary motion (§8.2.1):
51. **Aim the outer pair at a little over half contrary where both move** — 55.6% pooled, the
    same as every other pair; a median 0.58 per phrase of the top voice (10th–90th percentile
    0.25–0.86) and 0.57 per movement (0.40–0.75); more similar than contrary in about a third of
    phrases. 59% of the pair's transitions are oblique, and a phrase holds a median of only four
    in which both move (none in 14.5%). Of the rest: parallel thirds and sixths 26.9%, other
    similar 17.5%.

---

## 11. Where everything lives

- **Corpus — two sources, neither committed** (§1). `Corpus\Palestrina_Kern\` (1,318 kern
  movements) and `Corpus\Palestrina_Curated_MIDI\` (37 MIDI movements, of which the merge keeps
  1). Fetch them with `Corpus\fetch_palestrina_kern.ps1` and
  `Corpus\download_palestrina_curated.ps1`; the SHA-256 manifests beside those scripts are
  committed and are the record of which bytes produced the results here.
- **Analyzer** (standalone C# console project, committed, not referenced by the app):
  `Tools\PalestrinaCorpus\PalestrinaAnalysis\` — `dotnet run` regenerates everything
  deterministically in about 32 seconds. `CorpusModel.cs` is the format-agnostic model,
  `CorpusSources.cs` the reader registry, `Midi.cs` and `Kern.cs` the two readers, `Merge.cs`
  the overlap resolution. Removing a source is one deleted file plus one registry line.
- **Three auxiliary analyses are NOT driven by the analyzers** and must be re-run by hand after
  any campaign, or they silently keep the previous corpus's numbers:
  `subject-census.ps1` (§9.1), `subject-head-shapes.ps1` (§9.2),
  `internal-voice-line-battery.ps1` (§3.4). This caught the project out on 2026-08-15, and on
  2026-08-16 the line battery turned out to carry a defect of its own (§3.4) — a script nothing
  builds is a place a defect can live undisturbed.
- **Full statistical dump**: `Tools\PalestrinaCorpus\Results\PALESTRINA_ANALYSIS.md` (30
  sections; §20, paired passages, added 2026-10-26; §21, each voice's compass against the
  tenor's, 2026-10-27; §22, the phrase peak above the phrase's final, §23, where the
  phrase's final sits in the voice's range, §24, the cadence close by voice position, §25,
  the lowest voice's successive phrase minima, §26, the movement ceiling and floor against the
  final, and §27, crossing past the soprano and the bass with the gamut there, 2026-10-28;
  §28, the contour conditioned on the peak, §29, which voice sings the texture's highest and
  lowest note, and §30, soprano–bass contrary motion by phrase, 2026-10-29),
  `TENSION_ANALYSIS.md`, and `SONORITY_SEQUENCE_ANALYSIS.md` (§18's tool,
  `Tools\PalestrinaCorpus\SonoritySequence\` — a third tool project because it references
  `Zylafaun.dll` for the app's harmonic analyzer, which `PalestrinaAnalysis` deliberately
  does not), with `PALESTRINA_ANALYSIS_REPORT.pdf` as the printable combination of all
  three — since 2026-10-29 with about 77 charts drawn from the printed numbers by
  `Tools\PalestrinaCorpus\ReportCharts\` at every build (README, "The PDF report").
- **Only the aggregate CSVs are committed** (2026-08-15). At 1,319 movements `Results\` reaches
  154 MB, so every per-event file above about 1 MB — `notes.csv`, `slices.csv`,
  `dissonance_events.csv`, `cadences.csv`, `phrases.csv`, `phrase_extrema.csv`,
  `triad_runs.csv`, `imitation_entries.csv`, `body_saturation_figures.csv`,
  `tie_ambiguity_pairs.csv`, `diminished_triads.csv`, the larger `positional_*.csv`, the
  two `tension_*.csv`, `seventh_onsets.csv`, and §16.10/§17's `crossing_episodes.csv`,
  `crossing_rank_episodes.csv` (§3's rank-frame episodes, renamed 2026-08-19 when the C55
  battery took the plain name its spec states), `crossing_prevalence.csv`,
  `repetition_runs.csv`, §18's `skeleton_entries.csv`, `skeleton_exceptions.csv` and
  `oscillation_chains.csv`, §8.4's `paired_passages.csv`, `paired_pairs.csv` and
  `paired_phrases.csv`, §3.5.1's `voice_compass_vs_tenor.csv`, §3.3.1 and §3.3.2's
  `phrase_peak_above_final.csv`, §2.10's `cadence_close_by_voice.csv`, §17.8's
  `edge_crossings.csv`, §3.3.4's `phrase_contour_on_extremum.csv`, §17.9's
  `texture_edge_owners.csv`, and §8.2.1's `outer_contrary.csv` — is **regenerated rather than committed**. Tracked
  and committed:
  `corpus_overlap.csv`, `ambitus.csv`, `crossing_pairs.csv`, `oscillation_runs.csv`,
  `subset_spans.csv`,
  `movement_extrema.csv`, `gap_histogram.csv`, `body_saturation.csv`, `positional_spans.csv`,
  `positional_duration_mix.csv`, `positional_texture.csv`, `subject_census.csv`,
  `subject_head_shapes.csv`, `line_battery_by_voice_position.csv`, §15's four aggregates
  (`sonority_census.csv`, `sonority_census_by_bass_degree.csv`, `sonority_census_by_station.csv`,
  `sonority_transitions.csv`), and §18's seven aggregates (`sonority_class_census.csv`,
  `statement_histogram.csv`, `harmonic_rhythm.csv`, `change_positions.csv`,
  `figure_restatements.csv`, `slice_repeats.csv`, `root_motion_transitions.csv`), and §3.3.3's
  `bass_phrase_minima.csv`. Run the analyzers to get the rest.
  One data caveat, unchanged: `subset_spans.csv` lists only reduced-texture spans of ≥ 2 bars
  under the ±2-whole-note activity window, so the §8.3 activity shares cannot be re-derived
  from that file alone — they come from the full sampled timeline.
- **The three defects that touched the numbers here are all fixed**: **ISS-163** (metric strength
  hard-coded to 4/4 — §4.0), **ISS-162** (voice buckets were ranks labelled with MIDI channel
  names — §3.0), **ISS-164** (thresholds written in absolute ticks whose musical meaning changed
  with the notation — §4.0.1). Numbers printed between 2026-08-15 and 2026-08-16 for voice
  buckets, blocks, sectioning, imitation and elision are superseded; git history holds them.
- ISS-093 carries the running summary; this document is the distillation of record.

## 12. Body saturation (measured 2026-08-08; ISS-142, commissioned per the counterpoint thread's C32 §7d)

His order 2026-08-08 — "we need a proper body-saturation measurement from the corpus" —
answered that plan's §7d with its option (2): a real corpus measurement ahead of Phase B,
rather than loose orientation alone. Full machinery and procedure in
`Tools\PalestrinaCorpus\BODY_SATURATION_RUNBOOK.md`; this section carries the measured
numbers into the record. Cited by number only — the plan itself lives in the ctp tree.

**Definition.** Body saturation = the share of tones lying inside completed figure
statements. A statement = a window of n contiguous tones (n = 3–6; the 2-tone level was
found near-saturated in setup and dropped) inside one phrase whose shape — a signed
generic-interval contour (the working proxy for the engine's degree-offset transposition)
and a duration sequence, with exact 2:1 augmentation admitted as the same figure — recurs
in the same movement, either in another voice or on a disjoint span of notes in the same
voice. Contourless (all-unison) windows are excluded. The body of a phrase is its tones
minus the first 4 (the entry zone the engine's imitation planner pins) and the last 2 (the
cadential arrival). Mode "exact" matches contour plus rhythm — the statement identity the
C32 plan itself uses; mode "contour" drops the rhythm requirement and bounds what rhythm
variation alone adds. "top5" restricts credit to each movement's five most-stated figure
families — the closed-stock analog of the engine's small planned-per-piece vocabulary,
against the "exact" columns' open stock (any recurring shape, not a chosen few).

**Corpus-level coverage (all voices, all 1,319 movements) — re-measured 2026-08-15:**

```
  n tones   exact all%  exact body%  top5 body%   contour all%  contour body%   certified families / statements (exact)
        3        88.0        92.8       39.5          97.7          99.5       89719 / 418528
        4        69.3        74.2       25.6          95.3          98.1       76207 / 249424
        5        49.2        52.7       17.9          87.4          93.0       51354 / 145652
        6        34.2        36.1       14.5          74.9          82.5       33788 / 89156
```

The 37-movement measurement gave, in the same columns: 87.2/91.7/33.1, 69.6/75.0/20.8,
48.3/52.7/13.8, 33.1/35.7/10.1. **The exact-mode figures are essentially unchanged — n=5 body
coverage is 52.7% in both — and only the top5 column rose**, by 5–6 points at every length.

That rise is a scale artefact and must not be read as a finding about the music. "top5" credits
each movement's five most-stated families; a corpus of 1,319 movements has 89,719 certified
families at n=3 against the small corpus's 4,338, but each movement still contributes only five,
and the movements are on average shorter, so five families cover proportionally more of a
shorter body. **The open-stock columns are the comparable ones; the closed-stock column is
sensitive to corpus composition.**

**Per-movement spread of exact-mode body coverage:** n=3 med **92.5%**, p10 76.9%, p90 96.9%;
n=4 med **72.3%**, p10 50.5%, p90 83.8% (1,319 movements each). The medians are within a point
and a half of the 37-movement values (90.4% and 72.7%); **the p10/p90 band is much wider**
(50.5–83.8 against 65.1–80.9), which is what a 36-fold larger and more varied sample should do.
Use the wider band — the small corpus understated the spread between movements.

**The most-stated figures at n = 4 are scales.** Corpus-wide, the top families are
`[+2 +2 +2]` in even quarters (11,693 statements in 1,051 movements), the same descending
(6,302 in 758), and the descending scale with a long first note `[3 1 1 1]` (5,217 in 803).
Seven of the top eight are three-step runs, up or down, differing only in rhythm. The stock is
small and plain.

**Reading this against the Phase B gate.** The engine's Phase B statement pricing measures
tones-inside-completed-statements over ITS OWN generated output against a small, planned,
per-piece vocabulary (a closed stock) — the dimension "top5 body%" approximates here. The
"exact body%" columns are an open-stock ceiling: any recurring shape counts, not only a member
of a chosen vocabulary, so they read higher and bound the closed-stock number from above rather
than predicting it. Read the gate against the **n=4..6 band**: top5 body% **25.6/17.9/14.5**,
exact body% (the ceiling) **74.2/52.7/36.1**. n=3 is reported but is near-saturated (92.8% body)
and not informative as a target. **If the ctp thread has already tuned against the old top5
figures (20.8/13.8/10.1), those targets should move up — but see the scale caveat above before
treating the new numbers as a stricter standard.** The 60.6% §9 entry-participation figure
remains a neighbouring but different quantity (entries, not body tones) and is not superseded
by this section.

Open follow-ups deliberately not pursued yet: per-mass transposition normalization to a common
final; text-underlay-dependent statistics (unmeasurable from MIDI); the same battery over Byrd
and Lassus corpora for the triangle's other corners.

---

## 13. Position within the inter-cadence span (measured 2026-08-14; ISS-143, the counterpoint thread's C34 item 4)

His C34 diagnosis was that every table above is a **marginal frequency** — "we make our choices
statistically without the surrounding context that made them meaningful." This section conditions
seven of them on POSITION. The commission is
`Design, etc\PALESTRINA_POSITIONAL_MEASUREMENT_SPEC.md`; the tracking issue in the ctp tree is
ISS-143, and table 3 below is ISS-139's permanent number. Full dump: §15 of
`Results\PALESTRINA_ANALYSIS.md`.

### 13.1 The coordinate, and the three rulings behind it

**A span runs from one cadential arrival to the next.** The boundary is a suspension cadence that
is **not evaded** — his ruling 2026-08-14, taken on the reading of the practice: an evaded arrival
is one the music declines to stop on, so it does not end a span. The alternatives the
ruling chose between, per movement on today's data: every detected cadence 48.8 boundaries (median
span 1 measure); suspension cadences including evaded 17.7 (2 measures); **suspension, not evaded
7.7 (4 measures)**; phrase-final rows 12.9 (3 measures). The 16,633 evaded arrivals are still
measured, in their own row of table 5.

**Result (re-measured 2026-08-15):** **9,804 spans over 1,276 movements** — 7.7 per movement —
median **32 quarters**, p10 12, p90 92, max 368. **43 movements have no boundary at all** and are
excluded. The movement's first span runs from its first onset to its first arrival. Material
after the last arrival carries no position and is excluded everywhere — **9.3% of movement time**
(a total that includes the 43 boundary-less movements, 0.8% of time), where the 37-movement corpus
lost only 4.1%.

The median span of 32 quarters is four 4/2 bars, the same musical length the old corpus reported
as 18 quarters of a halved transcription (§1.1). The boundary ruling holds unchanged.

**The decile floor.** Deciles are published only for spans of **one bar or longer**: **365 spans,
3.7%**, fall below it and report only into the distance-to-arrival buckets 0–2, 2–4, 4–8, 8+
quarters. The floor was written as 4 absolute quarters, a full bar of the transcription and half
a bar of 4/2, and is now stated as a bar (ISS-164, §4.0.1) — so it excludes 3.7% where the
halved version excluded 0.1%, and where it excluded 3.9% of the small corpus. **That agreement
with the small corpus is the check**: the floor is doing the work it was designed to do again.

### 13.1.1 The restruck-versus-tied reading — NO LONGER AN INFERENCE

**The question this subsection existed to answer has been answered by the encoding.** It arose
because the MIDI transcriptions restrike where the practice ties, so a same-pitch contiguous pair
was ambiguous and had to be settled by inference. **Humdrum kern marks ties explicitly** — `[`
opens, `_` continues, `]` closes — and the reader merges them into single notes before anything
is measured. In 1,318 of 1,319 movements a same-pitch contiguous pair is therefore **two genuine
repeated notes because the source says so**, not because four discriminators pointed that way.

**D171's amendment chose the written reading. The encoding confirms it.** That is the strongest
possible outcome for a judgment call: the corpus that could not answer the question and the
corpus that can, agree.

The discriminators are re-reported below because they still measure something real — how often
the style genuinely restrikes a pitch — and because one of them changes materially:

**70,321 of 658,506 adjacent pairs (10.68%)** are the same pitch and exactly contiguous, close to
the old 12.06%.

1. **Metre.** The `Beat` column counts quarters, so in a 4/2 bar beats 1 and 5 are the strong
   minims, 3 and 7 the weak ones, and the even beats are off the tactus. Read that way, the second
   note of a repeated pair falls on a **strong minim 42.8%** of the time (22.2% at the barline
   itself), on a **weak minim 48.9%**, and **off the tactus 8.3%**. Repeated pairs follow the minim
   pulse like the music around them; they do not avoid the barline, and they do not cluster on it
   either. *(Until 2026-10-24 this item read beat 3 as a strong minim and the 49.9% "off-grid" share
   — mostly beats 5 and 7, the second half of the bar — as off the tactus, and concluded "not at a
   barline", which the 22.2% contradicts. The reading came from the old 4/4 frame. The section's
   conclusion, that the restrikes are genuine, rests on the kern encoding's explicit ties (§13.1.1)
   and does not depend on this item; ISS-166 audit, ledger row PS-5.)*
2. **Cadence arrivals.** The second note begins at a detected arrival in 11.7% of pairs, **below
   the 29.4% baseline for notes at large**; it is the cantizans of that arrival in 1.76% (1,236
   pairs). The restruck-arrival phenomenon is real and the cadence detector already absorbs it.
3. **Merged value.** Merging would produce a duration the corpus does not write in **11.8%** of
   pairs. The analyzer's own test treats the dotted breve (written 2,107 times) and the
   24-quarter value as unwritten and gives 15.1%, close to the old corpus's 17.2% under the same
   test. *(Until 2026-10-24 this item printed the 15.1% as the share of unwritten durations;
   ISS-166 audit, ledger row PS-6.)*
4. **Suspension.** The second note behaves as a suspension in **1.5%** of pairs (1,032), against
   the old 1.3% (55 pairs). **This is the one that matters now.** In a corpus with explicit ties,
   a restruck suspension is not a transcription artifact — it is what the encoder wrote. Table 3
   below recovers 1,020 such "hidden suspensions", 3.8% of the combined total. Whether Palestrina
   restruck those or Miller's edition did is a question about the edition, not about the notation,
   and it is not answerable from the files.

**CANONICAL: the written reading, with one conditioned exception.** A contiguous same-pitch pair
is two genuine repeated notes, except where the second note is a suspension, where it is read as
one sung note. Every headline figure in §13 is the written reading; **table 3 applies the
exception, which is why its combined row is the number to quote**. The fully tie-merged reading
stays published beside it as a **bound, not a candidate** — it shows how far the numbers could
move if this reading were wrong, and its shapes agree with the written reading throughout (the
same 2–4 quarter minim spike, the same 4–8 quarter trough); only absolute levels differ.
Per-pair evidence: `Results\tie_ambiguity_pairs.csv`.

### 13.2 Table 1 — duration mix by position

Share of notes in each cell, all voices, written reading. **Re-cut from the current analyzer on
2026-08-16**: the block printed here between 2026-08-14 and that date was from the run before the
ISS-164 threshold repair and no longer reproduced — its distance buckets covered 422,366 notes
where the current reading covers 625,169, and the whole table was abridged to six deciles. The
decile rows were and are correct to within a few tenths; **the four distance-bucket rows were
the stale ones**, and §10 item 38 was quoting them.

**Re-cut a third time on 2026-10-24**, after the ISS-166 independent audit found the analyzer's
span lookup PATH-DEPENDENT at arrival ticks (ledger row PS-7): a note struck exactly on an
arrival lies at the end of one span and the start of the next, and the lookup returned whichever
of the two its binary search met first — 723 arrivals sent such notes to the span they close, 521
to the one they open, never a mixture within one arrival, about 11,700 notes in all (1.9%). The
lookup now does what §13.1 states: the arrival tick belongs to the span it closes. Only deciles 0
and 9 and the 0–2 / 8+ buckets moved, in every table of this section; the middle deciles and the
2–4 / 4–8 buckets did not move at the printed precision. The one sentence it changed is the
"decile 0 is also slow" claim below.

```
  cell      n      semibreve+  minim  crotchet  quaver   mean dur(q)
  dec 0   35834      31.9     46.6     20.2      1.3       2.72
  dec 1   55505      28.9     50.0     20.0      1.1       2.61
  dec 2   60092      29.3     49.7     19.9      1.1       2.64
  dec 3   61779      27.7     50.0     21.2      1.2       2.57
  dec 4   53586      28.1     46.9     23.6      1.5       2.55
  dec 5   74198      28.1     50.3     20.5      1.1       2.59
  dec 6   66495      28.7     48.4     21.6      1.4       2.60
  dec 7   66784      27.5     48.3     23.0      1.3       2.54
  dec 8   67685      31.9     44.0     22.1      1.9       2.62
  dec 9   81221      46.4     40.0     11.7      1.9       3.53
  q0-2   38533      61.2     31.0      7.4      0.4       4.58
  q2-4   18604       8.4     75.0      9.9      6.7       2.00
  q4-8   59172      47.4     30.2     20.5      1.9       2.81
  q8+   508860      28.0     49.4     21.4      1.2       2.60
```

- **The mix is nearly flat across the deciles and sharply conditioned by distance to the
  arrival — the finding is unchanged and much stronger.** Mean duration sits at 2.54–2.64 quarters
  through deciles 1–8 and rises to 3.53 in the final tenth. Decile 0 is only a little slower than
  the body (2.72). *(Until 2026-10-24 this read "Decile 0 is also slow (3.05)": the analyzer's
  span lookup had sent the arrival notes of 521 arrivals into the NEXT span's first tenth instead
  of the span they close, and the held arrival notes made that tenth look slow. The lookup now does
  what §13.1 says; ISS-166 audit, ledger row PS-7. The small corpus's figure came from the same
  code.)*
- **The distance buckets carry the real signal, and it is far sharper than the 37 movements
  showed.** At 2–4 quarters before an arrival the **minim share reaches 75.0% against a 49.4%
  baseline** and semibreve+ collapses from 28.0% to 8.4% — that band is the suspension itself, and
  it is now unmistakable. At 0–2 quarters **semibreve+ more than doubles to 61.2%** and mean
  duration reaches 4.58 quarters — the arrival note, held. At 4–8 quarters semibreve+ rises again
  to 47.4%: the *approach* to the cadence is slow, the suspension band itself is uniformly minims.
- The old corpus read the 2–4 band as "minim share nearly doubles, 46.7% against 27.6%". The
  enlarged corpus says 75.0% against 49.4% — the same direction, a much larger effect.
- The tie-merged reading is retained in the report as a bound and leaves the shape unchanged.
- Excluding the **315 declamatory-opening movements** changes nothing structurally.
- By voice position (§3.0), share of crotchet-or-shorter across the ten deciles: outer-top runs
  23.0 → 26.6 → 15.5 (n=135,418), internal 21.6 → 25.6 → 14.8 (n=376,537), outer-bottom
  19.1 → 21.4 → 7.3 (n=111,224) — first decile, decile 4, last decile. **The bottom voice is the
  slowest at every position** (the lowest crotchet share in all ten deciles), not only at
  cadences — the small corpus's finding, confirmed, and now on the corpus's real bass rather than
  on rank 4. The top and internal voices trade places: by crotchet share the top voice is the
  quicker in most deciles (not in decile 3, level in decile 2), but on mean duration it is the
  slower in 8 of 10. The
  bottom voice's final decile is the slowest cell in the table. *(Until 2026-10-24 this read
  "lower voices are slower at every position"; ISS-166 audit, ledger row PS-25.)*

### 13.3 Table 2 — minim syncope by position

Tactus syncopes per 100 notes (the §5 definition: a note of a semibreve or longer beginning on a
weak minim; the dotted minim is not counted):

```
  written reading      deciles: 10.0  6.1  5.4  5.9  5.7  6.4  6.4  7.6  8.0  4.9
                       buckets:  0-2=0.1   2-4=8.2   4-8=15.3   8+=5.9
  tie-merged reading   deciles: 16.2  9.1  7.5  8.0  7.5  8.2  8.0  8.6  8.3  4.8
                       buckets:  0-2=0.2   2-4=9.8   4-8=13.5   8+=8.1
```

- **The syncope is a cadence-approach event, not a texture-wide rate — but the peak has MOVED.**
  The 37-movement corpus put it at 2–4 quarters before the arrival (14.4 against a 6.0 baseline).
  The enlarged corpus puts it at **4–8 quarters: 15.3 per 100 notes against a 5.9 baseline, a
  factor of 2.6**, with 2–4 quarters at 8.2 and the last two quarters at **0.1 — effectively
  zero**.
- **That relocation is musically coherent and is probably the correct reading.** In original
  values the suspension occupies the 2–4 band as a plain minim (table 1: 75.0% minims there),
  and the syncope that *prepares* it sits one tactus earlier, in the 4–8 band. The small corpus,
  in halved values with a quarter-based syncope test, could not separate the two. **Take the
  4–8 quarter band as the syncope's home and the 2–4 band as the suspension's.**
- The 0–2 figure of 0.1 is a genuine result, not a gap: nothing syncopates across the arrival.
- The decile view is nearly flat (5.4–8.0). **Position within the span does not predict syncope;
  distance to the next arrival does.** For the ctp tree the conditioning variable is the absolute
  distance, not the normalized position — the small corpus's conclusion, unchanged.
- The tie-merged reading raises the level and keeps the shape, as before.

### 13.4 Table 3 — suspension preparations: sung versus rest-entered (ISS-139's permanent number)

A suspension = a note already sounding when it becomes dissonant, dissonant through to its own
release, resolving down a semitone or tone (the §4 dissonance analyzer's own rule, reused
unchanged). Categories: *sung-moving* = the preparation was reached from a different pitch with no
rest; *sung-same-pitch* = reached from the same pitch with no rest (the restruck-or-tied case);
*rest-entered* = a rest of a quarter or longer stands before it. Sub-quarter articulation gaps
count as no rest (§1 caveat 3).

```
  written reading         n       sung-moving  sung-same-pitch  rest-entered  opening
  all suspensions       25499       73.2%          16.1%          10.3%       0.4%
  cadential             17074       71.0%          17.5%          11.2%       0.4%
  body (non-cadential)   8425       77.9%          13.1%           8.7%       0.4%
  outer-top              8056       72.2%          19.8%           7.8%       0.2%
  internal              15900       74.2%          15.2%          10.3%       0.4%
  outer-bottom           1543       69.0%           5.2%          24.6%       1.2%
```

**THE NUMBER, on the canonical reading of §13.1.1: 87.7% of suspension preparations are sung —
entered with no rest before them — against 11.9% entered from a rest.** That is the combined row:
the 25,499 suspensions of the written reading plus the 1,020 the conditioned exception recovers,
**26,519 in all**. On the written reading alone it is 89.3% against 10.3%; the exception moves the
headline by 1.5 points, so **the answer does not depend on the reading**.

**The 37-movement corpus gave 88.5% on 1,269 suspensions. The merged corpus gives 87.7% on
26,519.** ISS-139's permanent number is confirmed to within eight-tenths of a point on 21 times
the data. This replaces the C33 weight mirror: the corpus does not draw its suspension figure from
a rest, it sings into it, by roughly 7.4 to one.

Cadential and body suspensions agree (88.5% / 90.9% sung on the written reading), and the
*sung-moving* share is stable across voice positions at 69–74% — what varies is the split between
same-pitch and rest-entered. **The bottom voice enters its suspensions from a rest three times as
often as the top does** (24.6% against 7.8%) and restates a pitch a quarter as often (5.2%
against 19.8%). Only 1,543 of 25,499 suspensions are in the bottom voice at all.

**What the exception recovers.** A preparation restruck at the dissonance onset instead of tied
over it is invisible to the written reading — nothing is held across the onset, so under it the
figure is not a suspension at all but a struck dissonance resolving down by step, which this style
does not use. Those **1,020 events, 3.8% of the combined 26,519**, are where §13.1.1's exception
applies. In the kern corpus these are restrikes the encoder actually wrote (§13.1.1), so the
figure is a fact about the edition rather than about a transcription.

By position, share rest-entered (combined reading) — deciles 27.3, 19.3, 16.4, 13.7, 13.5, 15.4,
12.8, 10.9, 5.7, 10.3; buckets 0–2 = 32.3%, 2–4 = 40.8%, 4–8 = 6.0%, 8+ = 13.4%. **Rest-entered
preparations remain an opening-of-the-span phenomenon** — 27.3% in the first tenth against
5.7–10.3% in the last two. The bucket view now shows them concentrated in *both* the 0–2 and 2–4
bands (32.3% and 40.8%), where the small corpus saw only the 0–2 band: voices re-entering right
after the previous cadence, and the trough at 4–8 quarters is where the span's own material is
under way.

### 13.5 Table 4 — rests before entries

Every phrase entry in the 1,276 movements with a boundary (45,297 of the corpus's 45,719 phrases),
by the length of the rest immediately before it. ("no-rest" is structurally
impossible and is shown only to say so: a phrase boundary IS a rest of a quarter or longer, §1.)

```
                    n      <=minim  semibreve  breve  longer  movement-opening
  all entries     45297     36.2%      6.7%   12.4%   31.2%      13.5%
  imitative       26490     29.6%      5.8%   13.0%   35.1%      16.5%
  free            18807     45.4%      7.9%   11.7%   25.8%       9.2%
```

Median rest before a non-opening entry: **6 quarters** (imitative 6, free 2: half of free entries
follow exactly a minim's rest) — three minims, and in
the small corpus's halved values 3 quarters, so the same musical length. **Imitative entries wait
longer than free ones** — 48.0% of imitative entries follow a breve or more, against 37.5% of free
entries, a wider gap than the small corpus's 38.6 / 29.8. Entries cluster at the start of the span:
decile shares 16.9, 11.6, 9.7, 9.6, 7.6, 10.9, 8.9, 8.5, 7.2, 9.1 against a flat 10.0 — a stronger
opening concentration than the small corpus's 15.9.

### 13.6 Table 5 — the overlap rate (elision), the number that indicts our seams

Over the 1,276 movements with a boundary: all 9,806 resolved arrivals, and 16,633 of the corpus's
16,727 evaded ones.

```
                                            resolved (n=9806)   evaded (n=16633)
  an entry inside [-1 minim, +1 breve]            77.9%              66.5%
  an entry within one SEMIBREVE after it          53.3%              43.4%
  an entry within one BREVE after it              72.0%              62.1%
  nearest entry in [-2q, +4q], median quarters     +2.0               +0.0
  GENERAL PAUSE within a semibreve after            0.6%               0.1%
  voices sounding at the arrival (mean)             4.09               4.12
  voices one minim later (mean)                     4.52               3.85
```

*(Until 2026-10-24 the first row read 72.7% / 62.9%, which no window reproduces; the row's own
window, closed at both ends, gives 77.9% / 66.5%, agreeing with the analyzer's `QuartersToNearestEntry` column, which is
filled exactly when an entry lies in it; ISS-166 audit, ledger row PS-19.)* The median offset row
uses the commissioning spec's window, from two quarters before the arrival to four after — the
same-named column of `positional_arrivals.csv` uses the first row's wider window and gives +2 for
both.

- **Elision is common, and how common depends on the window — so both windows are now reported
  (ISS-164, §4.0.1).** Within one **semibreve** of a resolved arrival, 53.3% of them carry a new
  phrase entry; within one **breve**, 72.0%. The median entry falls two quarters — one minim —
  after the arrival.
- **The 37-movement corpus's 79.8% was measured at the breve, not the semibreve, though it was
  reported under the name "semibreve".** The code passed 768 ticks under that name and 768 ticks
  was a breve of music in the halved transcription. Compared like with like, the enlargement moved
  elision from **79.8% to 72.0%**, not to 53.3%. That is a modest fall in a figure the ctp seam
  planner consumes, rather than the collapse the 53.3% figure appeared to show.
- **Nearly three quarters of resolved cadences elide within a bar; about half within half a bar.**
  Either statement is true; the seam planner should be told which window it is working to.
- **A general pause after a cadence is very rare: 0.6% of resolved arrivals, 0.1% of evaded ones**
  — against the small corpus's 6.7%. The test is every voice silent at some instant in the CLOSED
  interval from the arrival to one semibreve after it, and the movement's own end is not a pause:
  57 resolved cases, every one a silence that begins exactly at the semibreve (strictly inside the
  semibreve there are none after a resolved arrival), and 18 evaded ones, all strictly inside.
  *(Until 2026-10-25 this read 0.7% / 0.3%, 73 and 56 cases, counting the 16 and 38 movements that
  end at or before the semibreve. The end of a piece does not count as a pause, his ruling; ISS-166
  audit, ledger row PS-22, ledger ruling 11.)* The spec expected "near zero", and on 9,806 arrivals the
  corpus says near zero. This is the target the ctp seam planner has to hit, and it is stricter
  than the small corpus made it look.
- **Texture does not thin across an arrival — it THICKENS**: 4.09 voices at the arrival, **4.52 one
  minim later**. The small corpus read a slight thinning (4.33 → 4.12). The larger corpus reverses
  it, and the evaded row behaves oppositely (4.12 → 3.85), which is coherent: a resolved cadence is
  where the next point of imitation piles in, an evaded one is where voices drop away.

### 13.7 Table 6 — texture density by position

Time-weighted sounding voices (silence counts 0), per decile of the span, over the 9,439 spans at
or above the decile floor:

```
  3.62  3.60  3.65  3.72  3.77  3.81  3.87  3.90  3.95  4.06     at arrival 4.09, one minim later 4.52
```

**The span fills up as it goes**: after a slight dip in the second tenth (3.62 → 3.60) it climbs
steadily to 4.06, peaking after the arrival at 4.52. *(Until 2026-10-24 the second cell read 3.61,
the file's 3.603 mis-rounded, and the curve was called "climbing monotonically"; ISS-166 audit,
ledger rows RP-15 and PS-23.)* Voices accumulate toward the cadence and the texture is at its fullest just past
it. The shape is exactly the small corpus's; the levels are about 0.15 voices lower throughout,
because the merged corpus contains many more three- and four-voice movements. Seam-plan targets
scaled by voice count should read from this curve, not from a single mean.

### 13.8 Table 7 — crotchet-episode placement by cadence distance

**Definition note.** The commission cites a "§5.1 episode detector"; **no such detector exists in
this document or in the analyzer** — the reference does not resolve, and the ctp tree should be
told so rather than shown a number as if it were the one it asked for. The definition used here is
this thread's, stated plainly: a maximal run of 3 or more consecutive notes inside one phrase, each
a quarter or shorter. **20,680 episodes, median 4 notes / 4 quarters.**

Rates are **per 100 notes in the same cell**, not shares of all episodes — the cells hold very
different amounts of music, so shares would only restate the time distribution:

```
  deciles:  3.0  3.3  3.2  3.4  3.7  3.4  3.3  3.3  2.8  1.9
  buckets:  0-2=2.8   2-4=0.7   4-8=1.0   8+=3.4
  by position: outer-top = 3.2, internal = 3.2, outer-bottom = 2.7
```

**Moving-note runs stop dead in the approach to an arrival** — 0.7 per 100 notes in the 2–4 band
and 1.0 in the 4–8 band, against a 3.4 baseline, a drop of about three quarters — and resume in
the last two quarters (2.8), which is the ornamented resolution figure, not free motion.

The small corpus saw this only in the 2–4 band (3.3 against 10.1). **The enlarged corpus shows the
whole 2–8 quarter approach is quiet**, which fits table 1's finding that the 4–8 band is
semibreve-heavy: the cadence approach slows down over a full bar, not over half of one. Across the
deciles the rate is flat at 2.8–3.7 and falls to 1.9 in the last tenth.

### 13.9 What this changes for the consumers

- **ISS-139 closes on table 3 when it reaches the ctp tree**: preparations are sung **87.7%** of
  the time (26,519 suspensions), confirming the small corpus's 88.5% to within eight-tenths of a
  point. The C33 mirror can be replaced by a measured ratio rather than a borrowed one.
- **Condition on distance-to-arrival, not on normalized position.** Every table that shows a
  strong effect shows it in the buckets; the decile views are close to flat. **The regimes are
  now: 0–2 quarters** (the arrival — semibreve+ 61.2%, syncope 0.1 per 100, episodes resume),
  **2–4 quarters** (the suspension — minims 75.0%, episodes 0.7 per 100), **4–8 quarters** (the
  approach — syncope peak 15.3 per 100, semibreve+ 47.4%, episodes 1.0), and **8+** (the body,
  semibreve+ 28.0%). That is
  four cells, not the two the small corpus proposed, and not a ten-cell curve.
- **The seam planner's targets have MOVED and the old ones were too loose**: elision within a
  semibreve **53.3%** (not 79.8%), general pause **0.6%** (not 6.7%), nearest entry median **+2
  quarters**, and texture **rising** from 4.09 at the arrival to 4.52 a minim later rather than
  falling. Anything already tuned to the 37-movement figures should be re-tuned.
- **The syncope peak sits at 4–8 quarters before the arrival, not 2–4.** The small corpus could
  not separate the suspension from its preparation; this one can.
- **The written reading is no longer an inference** (§13.1.1) — the kern encoding marks ties
  explicitly, and it agrees with the reading D171's amendment chose. Where a suspension is
  involved the exception still applies and table 3's combined row is the number.

---

## 14. How the corpus handles the diminished triad (measured 2026-08-14; ISS-135(b), the measurement D108.3 requires)

D108.2 settled the mechanism — the diminished triad is admitted through `HarmonicIdiomContext`,
not by raising a style's numeric ceiling. D108.3 then blocked the design itself until this was
measured, in his words: "for them to be musical the context of use of these diminished chords is
crucially important, so we just don't stick them in without a full understanding of how they are
handled in the corpus." This section is that measurement. Full dump: §16 of
`Results\PALESTRINA_ANALYSIS.md`; every row in `Results\diminished_triads.csv`.

**Where it was built.** ISS-135 guessed this belonged in the external tension analyzer "beside the
rest". It is here in the corpus analyzer instead: every quantity it asks for is corpus structure —
voice leading, doubling, metric placement, adjacent sonorities, cadence proximity — and none of it
touches the tension model, so putting it in the tension tool would have forced a Zylafaun build as
a dependency for nothing.

**The unit is a RUN, not a slice.** A slice ends whenever any voice anywhere attacks or releases,
so one sounding diminished triad routinely spans several slices; how each tritone tone is
approached and left is only meaningful on the maximal chain of contiguous slices carrying the same
diminished triad. **Re-measured 2026-08-15: 6,417 runs across 6,695 slices, in 1,187 of 1,319
movements** — 22 times the 292 runs the 37-movement corpus offered. Every conclusion below
survived the enlargement; several sharpened.

### 14.1 It is brief, weak, and almost always in first inversion

- 10,493.5 quarters, **3.8% of complete-triad time**, 2.2% of sounding time (confirming §6.3).
- **97.1% of runs last two quarters — one minim — or less**; 40.1% last a quarter or less; all
  but one last at most 4 quarters, and the one exception is a single breve-long slice (Credo_77_c,
  bar 17: C3 E♭4 A4 C5 struck together on the strong minim — odd enough to suspect the encoding).
  Nothing here is a chord that is dwelt on. *(Until 2026-10-24 this read "the longest is 4
  quarters"; ISS-166 audit, ledger row DR-9.)* (Read against §1.1: the old
  corpus's "98.6% last a quarter or less, longest 2 quarters" is the same musical statement in
  halved values.)
- Position: **first inversion 86.3% of runs, 90.3% of the time** (each run's time filed under
  the run's inversion; filed slice by slice, 90.2%); six-four 7.7% of runs (4.6% of
  time), root position 6.0% (5.1%). The old corpus gave 86.0% of runs — the same figure to within three-tenths of a point,
  on 22 times the data.
- Metric placement, against the baseline for all struck sonorities in parentheses: **weak minim
  59.2% (35.5), off-tactus 26.9% (26.1), strong minim 13.9% (38.4)**. The diminished triad is
  **less than half** as likely as an average sonority to fall on a strong minim. It is weak-beat
  connective tissue, exactly as §6.3 found first inversion generally to be.
- Voices sounding: 3v 33.1%, 4v 54.3%, 5v 11.6%, 6v 1.0%.

### 14.2 The tritone is kept off the lowest voice — but that is the inversion figure restated

**In 86.3% of runs neither tritone tone is the lowest sounding voice**; the tritone sounds only
between upper voices. Stated honestly, this is **not an independent finding**: in first inversion
the bass IS the third, so neither tritone tone can be the bass; in root position the bass is the
root and in six-four it is the diminished fifth, so in both the tritone necessarily sounds against
the bass.

**The larger corpus proves the identity outright**, where the small one only cross-checked it: the
report now splits "tritone over the lowest voice" by position and gets **first inversion 0.0%,
root position 100%, six-four 100%**. The two figures are one fact. The ctp tree must not count
them twice.

What the corpus does NOT do is avoid the vertical tritone against the bass entirely: 13.7% of runs
put it there.

As voiced, the pair stands as an **augmented fourth (the diminished fifth below the root) 61.4%**
of the time and as a **diminished fifth (root below) 38.6%** — where the small corpus read this as
close to even (53.8 / 46.2). The augmented-fourth voicing is the corpus's clear preference, and
that changes the reading in §14.4.

### 14.3 Doubling avoids the tritone pair less than expected

None (three voices only) 33.1%, **third doubled 29.7%, fifth 29.4%**, several 6.3%, root 1.5%.
**A tritone member — root or fifth — is doubled in 37.2% of runs** (old corpus: 38.7%). The
doubling rule that falls out of this is not "never double a tritone tone"; it is "**prefer the
third**", which in first inversion is the bass — and note that the fifth is now doubled almost as
often as the third, so the preference is weaker than the small corpus suggested.

### 14.4 Approach and departure of the two tritone tones

```
                        held-into   step down   step up   third   held   from-rest
  lower tone, approach     36.2%      31.7%      19.2%    5.6%    4.1%      2.2%
  upper tone, approach     35.1%      34.2%      23.9%    1.8%    3.1%      1.1%

                        step up   step down   held   third   to-rest   leap
  lower tone, departure    59.1%     18.2%    17.5%   1.8%     2.7%    0.55%
  upper tone, departure    47.8%     34.0%    13.7%   2.5%     1.7%    0.2%
```

- **Both tones are approached by step or held over; almost nothing leaps into a diminished
  triad.** Combined step approach is 50.9% (lower) and 58.1% (upper); held-into 36.2% / 35.1%;
  leaps of a fourth or more approach the lower tone in 0.9% of runs (57) and the upper in 0.75%
  (48), which with a handful of first notes fills the per cent the approach rows above leave
  unaccounted.
- **Both leave by step**: 77.3% (lower) and 81.8% (upper), with leaps at 0.55% and 0.2%. The lower
  tone's strong preference is upward (59.1%). *(Until 2026-10-24 these two bullets read "nothing
  leaps into a diminished triad … leaps are absent from the approach entirely", and the lower
  tone's departure leap read 0.3%; ISS-166 audit, ledger rows DR-10 and DR-11.)*
- Resolution of the pair: **similar motion 34.9%, one voice holds 28.7%, contraction 21.8%,
  expansion 10.1%, broken 4.5%.** Among the runs voiced as a diminished fifth, **55.9% contract**;
  among those voiced as an augmented fourth, **16.0% expand**.

**Read this carefully before wiring it.** The textbook expectation — the diminished fifth
contracts, the augmented fourth expands — holds only for the first half, and only just: the
diminished-fifth voicing contracts in 55.9% of cases (the small corpus said 56.3%), while the
augmented-fourth voicing expands in 16.0% (it said 12.1%). **And the augmented fourth is the
commoner voicing at 61.4%**, so the case where the textbook rule fails is the majority case.

The largest single class is similar motion, both tones moving the same way. That is what a
**passing** sonority does, and everything else in this section says the same thing: brief, weak
beat, first inversion, stepwise in and stepwise out. **The corpus's diminished triad is a passing
event in a moving texture, not a vertical that is prepared and resolved.** Twenty-two times the
data did not weaken that conclusion; it removed the last doubt about it.

### 14.5 Where it sits

- Preceded by a complete triad 47.2%, by dissonant tissue 46.4%; followed by a complete triad
  54.2%, by dissonant tissue 22.6%, by a 3rd/6th dyad 18.7%.
- Entered struck (two or more voices attacking together) 55.9%, arrived at by one voice moving
  44.1%. (The old corpus's 0.7% "by-release" category has vanished at scale.)
- **34.3% of runs lie within ±2 quarters of a resolved suspension-cadence arrival, against a
  14.2% baseline** — a **2.4× concentration**, where the small corpus measured 1.75×. The 34.3%
  is exact (a run counts when it overlaps the closed window, the `NearCadence` flag of
  `diminished_triads.csv`). The baseline is the share that would lie that near an arrival by
  chance: each diminished run, at its own length, placed at every quarter position of its own
  movement. Every other run-based baseline tried lands at 14–18%, so the concentration is
  1.9–2.5× whichever is taken. *(Until 2026-10-25 this read "against a 17.1% baseline — a 2.0×
  concentration". That baseline is not reproducible: what population it was a share of was not
  recorded, and no population built from today's CSVs gives it. Replaced at his word; ISS-166
  audit, ledger row DR-19, ledger ruling 9.)* (The
  baseline read 10.0% before ISS-164: the proximity window and the baseline are computed from the
  same tick constant, and only the baseline moved when it was restated, so the concentration
  figure printed on 2026-08-15 as 3.4× was inflated. On today's data 10.0% is what the share of
  sounding time within ±1 quarter of an arrival gives, 9.97%, and several other readings give
  10.1–10.2%. Two independent corpora now agree that the concentration is about double.) **65.7% of its occurrences are still not near a cadence**, so
  "it belongs to the cadence" remains the wrong rule.

### 14.6 What ISS-135(b) can now be designed against

The corpus admits the diminished triad under a joint condition, not a single permission: brief
(**a minim or less, 97.1%**), off the strong minim (**13.9% against a 38.4% baseline**), in first
inversion (**86.3%**), both tritone tones approached and left by step or held (leaps essentially
absent — 0.55% and 0.2% on departure, 0.9% and 0.75% on approach, about one run in 120 leapt
into), inside a moving texture. *(Until 2026-10-24 this read "0.3% and 0.2% on departure, none on approach"; ISS-166
audit, ledger rows DR-10 and DR-11.)*

`HarmonicIdiomContext` needs a bass-relative form to express even the first part of that, and the
section above says it needs metric and durational conditions as well. Two things the enlarged
corpus adds to the design brief:

1. **The augmented-fourth voicing is the majority (61.4%), and it does not expand** — it expands
   16.0% of the time. Any rule written as "the tritone resolves outward" would be wrong for most
   of the corpus's instances.
2. **Cadence proximity is a real 2.4× concentration** (§14.5; 1.9–2.5× against every baseline
   that can be reproduced), worth conditioning on and still far from a requirement.

**The design remains his**; this section is the evidence D108.3 held it for, not a proposal.

---

## 15. The vertical-sonority vocabulary and its transitions (measured 2026-08-16; ISS-156, Part 2 of the sonority-measurement commission)

Commissioned by the counterpoint thread in
`Design, etc\PALESTRINA_SONORITY_MEASUREMENT_SPEC.md` as the data for its ISS-156 modal-harmony
design session, to be held WITH the user together with C25.6's Phase-4 mechanism choice and
ISS-135(b)'s diminished-triad admission. **Measurement only — nothing here is wired into the
engine, and nothing here proposes a mechanism.**

Analyzer: `PalestrinaAnalysis\Vocabulary.cs`, report §17, five CSVs (`sonority_census.csv`,
`sonority_census_by_bass_degree.csv`, `sonority_census_by_station.csv`,
`sonority_transitions.csv`, `seventh_onsets.csv`).

### 15.0 Two readings, deliberately different, and why

**The census is BASS-RELATIVE.** A sonority is named by the intervals standing above its **lowest
sounding voice** — determined by pitch, per slice, never by a rank or a part name (§3.0). That is
the reading the idiom-context design needs, and it is the reading the corpus's own dissonance rule
already uses: a 4th or tritone is dissonant *above the lowest voice* and consonant between upper
voices.

**The transition table MERGES inversions and re-voicings**, by his ruling of 2026-08-16: the same
pitch classes over any bass are one sonority, and a re-spacing is not a transition. So a run in
§15.6 pools the 5/3, 6/3 and 6/4 rows of §15.1.

Names are **figured bass, computed rather than tabulated**: 248 distinct figures occur, and
hand-naming them would mean inventing labels for configurations the practice does not name. Figured
bass does not encode quality, so "7/5/3" covers 3,7,10 and 4,7,11 alike — **the Figure column, which
carries the exact semitones above the bass, is what disambiguates**, and it is in every table and
every CSV. The tritone is written TT rather than as an augmented 4th or diminished 5th because the
slice stream carries sounding pitches, not spellings; the kern corpus does carry spelling (§1.2) and
a later measurement could use it.

### 15.1 The census — what actually sounds, above the bass

**248 distinct figures occur.** The 17 holding at least 0.7% of sounding time, which is 87.66%
of it between them:

| figure | figured bass | share | slices | struck | one voice moves | med dur |
|---|---|---|---|---|---|---|
| 4,7 | 5/3 major | **29.02%** | 71,392 | 81.3% | 18.1% | 2q |
| 3,7 | 5/3 minor | **15.76%** | 45,523 | 82.7% | 16.9% | 2q |
| 4 | 3 major | 5.82% | 16,425 | 80.0% | 19.2% | 2q |
| 3 | 3 minor | 5.66% | 16,572 | 80.8% | 18.8% | 2q |
| **5,7** | **5/4** | **5.16%** | 14,475 | 87.7% | 12.3% | 2q |
| 3,8 | 6/3 major | 4.91% | 14,375 | 86.0% | 13.8% | 2q |
| 4,9 | 6/3 minor | 4.68% | 14,118 | 79.8% | 20.1% | 2q |
| 7 | bare 5th | 4.13% | 11,701 | 63.6% | 35.5% | 2q |
| (none) | unison/octave | 2.97% | 5,768 | 28.0% | 70.2% | 2q |
| 3,9 | 6/3 diminished | 1.97% | 5,803 | 63.5% | 36.5% | 2q |
| 9 | 6 major | 1.63% | 4,829 | 73.2% | 26.8% | 2q |
| 8 | 6 minor | 1.51% | 4,361 | 80.3% | 19.5% | 2q |
| 3,10 | 7/3 (minor 3rd, minor 7th) | 1.09% | 3,530 | 87.7% | 12.3% | 1q |
| 2,7 | 5/2 | 1.05% | 5,236 | 15.5% | 84.5% | 1q |
| 5,8 | 6/4 minor | 0.84% | 2,558 | 73.9% | 25.9% | 2q |
| 5,9 | 6/4 major | 0.74% | 2,364 | 68.7% | 31.0% | 2q |
| 5 | bare 4th | 0.72% | 2,952 | 39.2% | 60.7% | 1q |

**WHAT THE TABLE LEAVES OUT, stated rather than hidden.** The 231 unlisted figures hold **12.34%**
of sounding time, in two bands: **39 figures between 0.10% and 0.7%** holding **9.53%** — the
commonest are the two 7/5/3 spellings `3,7,10` (0.55%) and `4,7,11` (0.51%), the two 5/3/2
spellings `2,4,7` (0.49%) and `2,3,7` (0.49%), and `3,5` = 4/3 (0.43%) — and **192 figures below
0.10%** holding **2.81%**. (Until 2026-08-16 this table's caption claimed to show everything above
0.10%; it never did, and the middle band went unmentioned.) All 248 are in `sonority_census.csv`.

**Consistency check against §6.1, which is the point of running it this way.** Aggregating the 248
figures back onto §6.1's five classes gives T 58.2%, X 18.5%, D-imperfect 14.6%, D-open 4.9%,
U 3.0%, D-dissonant 0.9% — **§6.1 exactly, to the decimal, from a completely different
construction**. Ten figures make up T; 226 make up X.

Three things are worth saying plainly:

1. **Two figures are nearly half the style.** Root-position major and minor triads take 44.8% of
   sounding time between them. Add the two 6/3 triads and the two bare-third dyads and six figures
   hold 65.9%.
2. **The 6/4 is rare and the bare 4th is rarer** — 1.58% and 0.72%. The fourth above the bass is
   not a sonority this style rests on.
3. **`5,7` — a 4th and a 5th together over the bass — is the fifth most common figure in the
   corpus, ahead of both 6/3 triads.** 5.16% of sounding time, struck 87.7% of the time, median
   duration one minim. §15.3 shows what it is doing.

### 15.2 By the scale degree of the lowest voice, relative to the final

Share of each figure's own time, by the bass's degree above the final in semitones:

| figure | 0 | 2 | 3 | 4 | 5 | 7 | 8 | 9 | 10 |
|---|---|---|---|---|---|---|---|---|---|
| 4,7 (5/3 major) | **33.5** | 4.0 | 8.7 | 0.2 | 18.8 | 16.3 | 4.9 | 0.7 | 11.4 |
| 3,7 (5/3 minor) | **28.3** | 14.8 | 0.1 | 2.9 | 18.4 | **22.7** | 0.0 | 9.1 | 3.7 |
| 5,7 (5/4) | 24.8 | 16.8 | 2.7 | 1.4 | 7.3 | **39.2** | 0.3 | 2.8 | 4.6 |
| 3,9 (6/3 dim) | 11.5 | **30.9** | 0.1 | 2.2 | 14.5 | 17.6 | 0.0 | 17.3 | 5.7 |
| 3,10 (7/3) | 6.4 | **33.6** | 0.1 | 7.8 | 5.7 | 17.9 | 0.0 | 24.1 | 2.3 |
| 7 (bare 5th) | **40.1** | 6.0 | 4.2 | 0.9 | 19.0 | 15.8 | 2.1 | 3.4 | 7.7 |

Degrees 1, 6 and 11 are left out of the table, so the rows do not sum to 100: they hold 1.3% of
the major triad's time, 2.2% of the 7/3's (nearly all on degree 11), 0.7% of the bare fifth's
(on degree 1), and under 0.2% of each other row.

- **The consonant figures sit on the final, the fourth and the fifth**: for the root-position
  triads, degrees 0, 5 and 7 take 68.7% (major) and 69.4% (minor) of their time. *(Until
  2026-10-24 these read 68.6% and 69.5%, sums of rounded cells; the minor triad's degree-7 cell
  read 22.8, the file's 22.75 rounded a second time — exact 22.748; ISS-166 audit, ledger row
  SV-10.)*
- **The bare fifth is the most final-bound figure of all** — 40.1% of its time on degree 0.
- **The dissonant figures sit elsewhere, and specifically on degree 2**: the diminished 6/3 takes
  30.9% of its time with the second degree in the bass and the 7/3 takes 33.6%. Neither favours
  the final. This is the bass-relative fact an idiom context would need: **which degrees may carry
  a dissonant figure is not the same question as which degrees may carry a triad.**

### 15.3 By formal station — the strongest result in this section

Share of each **station's** sounding time, duration-weighted. Stations are §13's regimes: before
the first arrival, then by distance to the next one — body (8+ quarters), approach (4–8),
suspension (2–4), arrival (0–2).

| figure | opening | body | approach | **suspension** | **arrival** |
|---|---|---|---|---|---|
| 4,7 (5/3 major) | 22.1% | 28.5% | 19.6% | 7.5% | **57.7%** |
| 3,7 (5/3 minor) | 13.0% | 18.5% | 15.4% | 1.1% | 2.9% |
| **5,7 (5/4)** | 4.4% | 3.7% | 4.9% | **46.0%** | 0.1% |
| **3,10 (7/3)** | 1.0% | 0.6% | 0.8% | **13.3%** | 0.1% |
| **3,9 (6/3 dim)** | 1.6% | 1.4% | 1.5% | 0.8% | **18.1%** |
| 4,9 (6/3 minor) | 3.7% | 4.9% | 8.8% | 0.5% | 7.5% |
| (none) unison/8ve | **10.7%** | 1.6% | 0.5% | 0.0% | 0.0% |

Station shares of the whole corpus: opening 17.2%, body 59.6%, approach 6.8%, suspension 3.5%,
arrival 3.6%, after the last arrival 9.3% (which includes the whole of the 43 movements with no
arrival at all, 0.8% of sounding time).

**The suspension cell has a vocabulary of its own, and it is two figures.** `5,7` takes **46.0%**
of it against 3.7% of body time — a twelvefold concentration — and `3,10` takes another 13.3%
against 0.6%, about a twenty-three-fold concentration (13.40 against 0.583) *(until 2026-10-24
"twentyfold"; ISS-166 audit, ledger row SV-13)*. **Three fifths of the suspension cell is those two
figures.** They are the 4-3 and the 7-6 suspension seen vertically, and they are the sharpest
positional concentration measured anywhere in this document.

**The arrival cell has a different one.** The root-position major triad takes 57.7% of it — twice
its corpus share — and the diminished 6/3 takes 18.1% against 1.4% of body time. **The diminished
triad is a cadence-arrival sonority far more than it is anything else**, which sharpens §14's
finding that it concentrates near cadences at 2.4×: measured by station rather than by a ±window,
the concentration is thirteenfold.

**The opening is where the unison lives** — 10.7% of opening time against 1.6% of body time: the
staggered entries of §7.5 and T10, seen from the harmonic side.

### 15.4 How the non-triadic figures are entered, and how long they last

Shares are of each figure's sounding TIME, as in §15.1; the count column is slices. *(Until
2026-10-24 the count column was headed "events", which read as if the shares were of events too;
by slice count the struck shares run up to 13 points lower — `3,7,10` 45.9% rather than 58.7% — and
the two kinds below separate just as cleanly; ISS-166 audit, ledger row SV-2.)*

| figure | figured bass | slices | struck (≥2 attack), of time | one voice moves, of time | med | p90 | max |
|---|---|---|---|---|---|---|---|
| 5,7 | 5/4 | 14,475 | **87.7%** | 12.3% | 1 minim | 1 minim | 2 minims |
| 3,10 | 7/3 | 3,530 | **87.7%** | 12.3% | 1 crotchet | 1 minim | 2 minims |
| 2,7 | 5/2 | 5,236 | **15.5%** | **84.5%** | 1 crotchet | 1 crotchet | 2 minims |
| 3,7,10 | 7/5/3 (minor) | 2,087 | 58.7% | 41.3% | 1 crotchet | 1 minim | 2 minims |
| 4,7,11 | 7/5/3 (major 7th) | 1,982 | 56.4% | 43.6% | 1 crotchet | 1 minim | 1 minim |
| 2,4,7 | 5/3/2 (major) | 2,297 | 23.5% | 76.5% | 1 crotchet | 1 crotchet | 1 minim |
| 3,5 | 4/3 | 2,181 | 27.6% | 72.4% | 1 crotchet | 1 crotchet | 1 minim |
| 4,5,7 | 5/4/3 (major) | 1,794 | **9.7%** | **90.3%** | 1 crotchet | 1 crotchet | 1 minim |

**Essentially no non-triadic figure in the corpus is formed by a release alone** — the held share
is 0.0% for every row. Of the 73,959 dissonant slices exactly one is a figure made by voices
leaving: Agnus I of Mass 73, bar 28, where two voices release out of 2,4,7 and leave 2,4 (a second
no-attack slice, Kyrie 65 bar 50, keeps its figure unchanged). A dissonant vertical is made by
something moving. *(Until 2026-10-24 this read "not one … ever" and "always made"; ISS-166 audit,
ledger row SV-3.)*

**The dissonant figures split cleanly into two kinds, and the split is the useful fact:**

- **Struck ones**, where two or more voices attack together: `5,7` and `3,10` at 87.7%. These are
  the prepared suspension dissonances — they arrive as an event, last a minim, and belong to the
  suspension cell (§15.3).
- **Moved-into ones**, where a single voice moves and the rest hold: `2,7` at 84.5%, `4,5,7` at
  90.3%, `2,4,7` at 76.5%. These are the passing tissue — they last a crotchet and belong to the
  body.

**A generator can tell the two apart by rhythm alone**: a dissonant figure a minim long entered by
a simultaneous attack is a suspension; a dissonant figure a crotchet long entered by one voice is
a passer.

### 15.5 Sevenths above the lowest voice — the question the spec asked directly

**22,996 onsets** of a sonority carrying a 7th above the bass, 5.53% of sounding time.

- **A seventh over the bass never stands at a movement opening. Not once, in 1,319 movements.**
- It stands at a **phrase** opening 444 times — 1.9% of its onsets — counting an onset at which
  any attacking voice begins a phrase; the seventh-forming voice itself begins a phrase there only
  9 times.
- **43.9% are struck with the seventh-forming voice attacking at that instant** (10,102 of them).
  Every one is listed with movement and tick in `seventh_onsets.csv` (`Unprepared=True`), as the
  spec requires. That file is 2.5 MB and is a row-per-event file, so under the standing Results
  policy (§11) it is **regenerated rather than committed** — `dotnet run` in
  `Tools\PalestrinaCorpus\PalestrinaAnalysis` writes it, and the corpus it needs is not in git
  either, so anyone reading it is regenerating regardless.
- **They live off the tactus: 16,472 of 22,996 onsets fall on the crotchet**, 5,297 on the strong
  minim, 1,227 on the weak minim.

**The raw count is misleading on its own, and the ornament-removed reading settles it.** Applying
§15.6's removal — passing, neighbor, cambiata, escape and anticipation tones deleted, suspensions
kept — the time carrying a 7th over the bass falls from 5.53% to **3.79%**: the removal takes away
31.4% of it. **Two thirds of the corpus's sevenths survive the removal of every ornament**, and
what survives is dominated by the 7-6 suspension figure `3,10` of §15.3. So the answer to the
spec's question is in two parts: **a seventh is never an opening sonority, and an unprepared
struck seventh is common but is a passing artifact — the sevenths that remain when the passers are
gone are prepared suspensions.**

### 15.6 The transition table

Construction, in the spec's order. **Ornament removal**: tones the §4 grammar classifies as
passing, neighbor, cambiata, escape or anticipation are deleted — the whole note, not merely the
span over which it clashes, because an ornament tone is not part of the harmony for any of its
length. **Suspensions are not ornaments and stay in the sonority.** Removed:

| passing | neighbor | escape | cambiata | anticipation | total |
|---|---|---|---|---|---|
| 32,025 | 7,944 | 1,502 | 659 | 460 | **42,590 tones** |

**Run construction**: contiguous slices collapse into runs of identical pitch-class content, with
inversions and re-voicings equal. **Sandwich collapse**: A–X–A becomes one A where the flanking
runs hold the same pitch classes and X lasts a minim or less — **21,696 collapses**. **Counting**:
one transition per adjacent run pair inside one movement, never across a movement boundary; where
every voice rests between two runs the transition is counted into and out of a general-pause class
rather than joined across the silence (146 such crossings). Event-counted, not time-weighted.

Result: **205,432 runs and 204,259 transitions** canonically; 220,109 and 218,924 without the
ornament removal (the sandwich collapse still applied — §15.7); 267,289 and 266,104 with neither.

**Where each class goes next** (rows normalized; the eight commonest classes; full matrix with raw
counts in `sonority_transitions.csv`, both readings):

| from \ to | major triad | minor triad | 3rd/6th maj | 3rd/6th min | bare 5th | add-2 | unison | dim triad | other | n |
|---|---|---|---|---|---|---|---|---|---|---|
| **major triad** | 28.1% | 23.5% | 9.5% | 6.7% | 7.8% | 4.1% | 2.0% | 1.5% | 16.7% | 53,877 |
| **minor triad** | 27.2% | 19.3% | 5.3% | 8.9% | 10.0% | 5.2% | 0.9% | 4.5% | 18.7% | 41,793 |
| **3rd/6th maj** | 23.9% | 15.3% | 7.2% | 11.0% | 11.7% | 5.2% | 7.3% | 0.8% | 17.6% | 20,589 |
| **3rd/6th min** | 16.3% | 16.0% | 12.1% | 8.6% | 14.4% | 6.0% | 9.3% | 1.1% | 16.4% | 18,983 |
| **bare 5th/4th** | 20.1% | 14.9% | 25.1% | 19.6% | 4.3% | 6.3% | 3.4% | 0.7% | 5.7% | 18,663 |
| **add-2 set** | **60.7%** | 23.9% | 3.4% | 2.9% | 5.5% | 0.1% | 0.2% | 0.6% | 2.7% | 8,911 |
| **unison/octave** | 14.0% | 10.9% | 16.5% | 17.0% | 20.5% | 2.8% | 11.0% | 0.3% | 7.0% | 7,668 |
| **diminished triad** | **33.3%** | 21.7% | 14.8% | 4.7% | 13.1% | 4.2% | 0.4% | 0.1% | 7.7% | 5,874 |

- **Everything goes to a triad.** Every row but one sends at least 32% of its transitions to a
  major or minor triad, and the dissonant classes send more, not less: the add-2 set goes to a
  major triad **60.7%** of the time and the diminished triad to a triad 55.0%. The exception is
  the unison at 24.9% — a unison is a texture state, not a harmony, and it resolves into dyads
  (33.5% to a third or sixth, 20.5% to a bare fifth) as the voices re-enter.
- **The diminished triad virtually never follows itself** (0.1%) and neither does the add-2 set
  (0.1%). §6.5 found the same for the diminished triad on a different construction (4 times in
  59,546). *(Until 2026-10-24 this read "never follows itself"; ISS-166 audit, ledger row DR-12.)*
- **The bare 5th is the one class that prefers a dyad next** — 44.7% to a third or sixth — which is
  the thinning of the opening texture (§15.3) rather than a harmonic move.

**Root motion between adjacent complete triads**, canonical reading, n = 53,339: **5th-class
46.1%**, step 24.6%, 3rd-class 27.9%, tritone 1.2%, same root 0.1%. The augmented triad counts as
a complete triad here (144 of the pairs), rooted on its lowest pitch-class number; without it n is
53,195 and the fifth-class share 46.2%. Raw runs (no ornament removal, the sandwich collapse
applied — §15.7), n = 52,265: 5th-class
46.8%. *(Until 2026-10-24 the raw figure was labelled "raw slices"; its unit is runs; ISS-166
audit, ledger row SV-8.)*

**Against §6.5's cross-check figure of 48.8% on 59,546 events**: close, and the residual difference
is a unit difference rather than a disagreement. §6.5 counts adjacent triad **slices**; this counts
adjacent triad **runs**, which merge re-voicings and are the unit his ruling names. Both readings
say the same thing — **the fifth-relation is a little under half of all root motion, and steps and
thirds divide most of the rest evenly.**

**Split by MODE** — re-cut 2026-08-16, having been split by the movement's final until then. The
final is not the mode (§6.2): the old G row pooled 300 Mixolydian movements with 202 Dorian ones,
so its 21,705 transitions were two modes averaged. **A bucket is reported when it holds at least
15 distinct works**, the floor decided 2026-08-16 — the movements of one Mass are not independent
evidence, so works, not movements and not events, are what set the error.

| mode | mov | works | n | 5th-class | step | 3rd-class | tritone |
|---|---|---|---|---|---|---|---|
| Dorian | 360 | 53 | 14,405 | **47.2%** | 23.9% | 27.3% | 1.4% |
| Mixolydian | 346 | 56 | 13,729 | **47.5%** | 24.4% | 26.9% | 1.1% |
| Aeolian | 223 | 54 | 9,327 | 45.2% | 24.5% | 28.7% | 1.4% |
| Lydian | 174 | 25 | 6,831 | 44.2% | 25.3% | 29.6% | 0.8% |
| Ionian | 94 | 28 | 4,483 | 46.6% | 24.6% | 27.7% | 1.2% |
| Phrygian | 117 | 16 | 4,343 | **42.8%** | 26.8% | 29.2% | 1.0% |

**NOT REPORTED, under the work floor:** unclassified 4 movements / 3 works / 120 transitions, and
the one movement whose source states no key signature / 101 transitions.

The spread across the six modes is **4.7 points** on the fifth-relation, Mixolydian highest and
Phrygian lowest. Read against the standard errors §6.2 measures for the same buckets — 1.1 points
for Dorian and Mixolydian, 1.9 for Phrygian — the extremes are about two standard errors apart:
**at the edge of what this corpus can resolve, and an order of magnitude smaller than the 20.7-point
family split in triad quality.** The conclusion the by-final table reached survives the re-cut and
is now properly qualified: **root motion is close to a style constant; triad quality is not.**

### 15.7 The bound, and what the removal costs

The "raw" table published beside the canonical one in `sonority_transitions.csv` and in report
§17f is the slice stream **without the ornament removal but WITH the sandwich collapse** (23,590
collapses applied to the unfiltered stream). It therefore isolates what the removal costs, on the
§13.1.1 pattern: **where the two disagree is where the ornament tissue lives.** Those differences
are modest and in the expected direction — the raw reading has 7% more runs, sends 23.6% of
major-triad transitions to "other" against the canonical 16.7% (24.4% like for like, counting
"other" against the canonical eight classes rather than its own eight), and promotes the 4/2 set into the
eight commonest classes, where canonically it is not. Nothing in the canonical reading is an
artifact of the removal. **What the sandwich itself costs is not shown by that table:** the
stream with neither filter has **267,289 runs and 266,104 transitions, 30% more than the
canonical reading**; the A–X–A collapse is the larger of the two reductions. *(Until 2026-10-24
this paragraph described the raw table as "no removal, no sandwich", which it is not; ISS-166
audit, ledger row SV-1.)*

**Reconciling with §14**: the ornament removal dissolves **260 of the 6,417 diminished-triad runs,
4.1%** — a small number, and by construction the ones it takes are root-position instances built
with a passing tone. §14's first-inversion majority is untouched. The two sections stay
reconcilable.

### 15.8 Known limitations, carried in the text as the spec requires

1. **The canonical table inherits the §4 dissonance grammar's classifications wholesale.** If a
   tone is misclassified as passing, it is removed here without appeal.
2. **Consonant ornaments survive both filters.** A consonant passing tone in the A–X–B shape is not
   an ornament by the §4 grammar and is not a sandwich, so it stands as two transitions.
3. **The vocabulary deliberately contains dissonant classes.** Suspensions are kept, so the
   transition table's states are not all consonances — that is the ruling, not an oversight.
4. **Figured bass does not encode quality**, so two rows can share a name; the Figure column of
   exact semitones is the identifier. The tritone is written TT because slices carry sounding
   pitches, not spellings.
5. **The station table is duration-weighted by overlap, not by the slice's start tick.** Binning a
   slice by where it starts put the held cadential resolution — which commonly begins exactly one
   minim before the arrival — in the suspension cell and left the arrival cell holding 0.3% of
   sounding time instead of 3.6%. The analyzer carries a second, independent computation of the
   station shares (a sampled timeline) and prints both; they agree to a tenth of a point.

---

## 16. Melodic values — duration patterns and interval by note value (measured 2026-08-18; the ISS-152 / ISS-170 commission)

Commissioned by the counterpoint thread in
`Design, etc\PALESTRINA_MELODIC_VALUE_MEASUREMENT_SPEC.md` (written 2026-08-17 from the
seed-1984 audition — six consecutive fusas carrying a fifth, a minor sixth and two further
leaps). **Measurement only — nothing here is wired into the engine, and nothing here proposes
a mechanism.** Battery A (16.2–16.4) is the data for the ISS-152 design session — the
shape-to-slot-length admission mapping, chosen WITH the user. Battery B (16.5–16.8) is the
data for the ISS-170 design session — admission rule versus value-conditioned price, and the
`successive-leap-limit` decision on 16.7's numbers. Both sessions are HIS, in the counterpoint
tree, after the merge.

Analyzer: `PalestrinaAnalysis\MelodicValue.cs`, report §18, seven CSVs
(`value_run_lengths.csv`, `value_span_divisions.csv`, `fusa_dossier.csv`,
`interval_by_value.csv`, `leap_recovery_by_value.csv`, `successive_leaps_by_value.csv`,
`leap_value_absence_inventory.csv`).

**Verification standard, stated honestly (the ISS-166 rule):** one round by this measurement's
own author, PLUS an independent re-derivation of every headline from `notes.csv` alone by
separate code sharing nothing with the analyzer but the file (a PowerShell script re-grouping
phrases from the CSV's own columns). Every re-derived figure agreed exactly: 624,804 intervals,
9,178 fusas, the full fusa run-length distribution, leap recovery 76.4% on 54,651, successive
leaps 3,788, absence counts 46 and 2,333, and the fast rows of the cross table. The
re-derivation's first run keyed voices on File+Voice and disagreed everywhere — this corpus
has many tenor/tenor and calto/calto pairs, the same trap that once merged the line battery's
phrases (§3.4); the key must include Rank. The duration-blind checksums against §3.1, §3.2 and
§5 all reproduce to the digit, so these cuts partition exactly the populations those sections
published.

### 16.1 Value classes, and the checksums

A value class covers the plain value plus the dotted and triplet prolongations that do not
reach the next plain value: "semiminim" is anything above a fusa up to a dotted semiminim,
"minim" anything above that up to a dotted minim, and so on. (The boundary is "above a fusa": the
corpus's two triplet notes of two-thirds of a quarter are filed as semiminims.) The exact durations inside each
class are printed in report §18 so the grouping hides nothing — the corpus is overwhelmingly
plain values (semiminims 270,272 of the semiminim class's 270,388 flank appearances).

Checksums against the duration-blind sections, all exact: within-phrase intervals 624,804
(§3.1); pooled leap recovery 76.4% opposite / 51.9% by step / 45.3% opposite step on n=54,651
(§3.2); successive same-direction leaps 3,788 (§3.2); fusas 1.37% of notes, 99.6% off the
tactus (§5).

### 16.2 Run lengths of fast values (battery A(a))

A run = a maximal chain of consecutive notes at or below the value — the next note attacks the
tick this one ends, so any rest breaks the chain, and so does any longer note.

- **Fusas run in pairs and in almost nothing else.** 4,562 fusa runs: 98.4% of all fusas stand
  in a pair, 0.1% alone, 1.4% in a run of 3+. **Runs of 3 or more: 33 in 1,319 movements, every
  one of them exactly four fusas**, every one listed in report §18a — and **14 of the 33 live in
  one movement** (`Benedictus_60.krn`). Outside it, a four-fusa run occurs about once per 70
  movements. **No run longer than four exists, so seed-1984's six consecutive fusas are a figure
  the corpus never writes.** *(Until 2026-10-24 this bullet counted 54 runs, 21 of them and the
  longest, 7, in Sicut cervus, and said the corpus wrote six consecutive fusas three times. All of
  that was the motet's transcribed eighths read as fusae — §1.1. The corpus's fusa runs stop at four.)*
- **Semiminim-or-below runs come in even lengths.** Length 4 matches or beats length 3 in
  the outer-top and internal positions (outer-top 1,707 vs 1,707; internal 4,990 vs 4,967; not in
  the outer-bottom, 1,230 vs 1,320), length 6 beats 5 (2,008 vs 1,421 pooled), 8 beats 7 — crotchet motion fills whole minims. Half the runs are
  a single semiminim (the ordinary passing crotchet). Longest: 14.
- Run lengths per voice position in `value_run_lengths.csv`; the outer-bottom runs fusas
  least (536 runs against the internal voices' 2,924).

### 16.3 The span-division census (battery A(b)) — the shape-on-slot table's direct counterpart

Every grid-aligned minim span and semibreve span of every voice, from the span holding the
voice's first onset to the end of its last note (spans before a voice enters are not counted),
classified by the attack pattern inside it. Tokens: `A` a note attacked in the span, `H` a note held over the span's
start (the syncopated case), `R` rest; the number = quarters of the span, truncated at its end
— the division OF THE SPAN is the measured thing.

**Minim spans (n = 1,096,202): the practice divides a minim into at most two sung parts** (all
but about 0.4% of spans).

| pattern | share | reading |
|---|---|---|
| A2 | 48.0% | one sustained minim |
| H2 | 27.8% | held through — the syncope/tie case |
| R2 | 15.7% | rest |
| A1A1 | 4.1% | two equal semiminims |
| H1A1 | 4.0% | held half, then a semiminim |
| H1A0.5A0.5 | 0.3% | held half, then a fusa pair |
| all other | 0.1% | 13 patterns |

**Three sung parts inside a minim ≈ 0.4% of spans** (a held half and a fusa pair, `H1A0.5A0.5`,
0.32%, or three attacks proper, `A1A0.5A0.5`, 0.09%); **FOUR attacks (`A0.5A0.5A0.5A0.5`) occur 33
times in 1,096,202 spans — one in 33,000.** The dotted division `A1.5A0.5` is rarer than the
fusa-pair patterns (12 occurrences). This is the direct answer to ISS-152's founding
complaint: the engine's FourNotes shape on a minim slot realizes a division the corpus writes
once per 33,000 minims, and ThreeNotes one it writes once per 250. *(Until 2026-10-24 the 0.4%
was called "three attacks", which by the legend's own `A` is 0.09%; ISS-166 audit, ledger row
MV-8.)*

**Semibreve spans (n = 548,542) divide freely up to four attacks:** A4 30.4%, A2A2 20.2%,
H2A2 8.9%, A3A1 (the dotted figure) 4.7%, three-attack patterns (H1A1A2, A1A1A2, H2A1A1,
A2A1A1) ~6.4% together, and the four-semiminim `A1A1A1A1` a real 1.7%. So the four-part
division is legitimate AT THE SEMIBREVE and vanishing at the minim — the admission boundary
the ISS-152 session needs sits between those two slot lengths.

**By station (§13's regimes):** the suspension cell suppresses division (A1A1 falls to 0.5%
of its minim spans against 4.4% in the body; A4 rises to 43.0% of its semibreve spans) and
the arrival cell is held-note country (H2 = 50.7% of its minim spans, H2A2 40.0% of its
semibreve spans). Division is body-and-approach behavior; the cadential regimes sustain. (A span's
station is the regime holding most of its ticks, a tie going to the regime at the span's start. A
semibreve span can never lie wholly inside the two-quarter arrival regime, so the semibreve
arrival cell — 762 spans — exists only by that tie rule: ties to the farther regime leave it 5
spans, ties to the nearer 41,216, with H2A2 at 0% or 19.2%. Read the 40.0% as a convention, not a
measurement; the minim-span 50.7% holds under every rule.)

### 16.4 The fusa dossier (battery A(c)) — the "cadential ornament" claim made quantitative

All 9,178 fusas (1.37% of notes), each with its metric placement, run standing, approach,
departure and station in `fusa_dossier.csv`.

- **Metric placement re-verified on this cut: 99.6% off the tactus** (§5's stratification
  reproduced exactly); 0.3% strong, 0.1% weak.
- **A fusa is entered by step 99.9% of the time and left by step 98.9%.** Of fusas with both
  neighbors in the phrase, **98.9% are stepwise through** — step in AND step out; 69.9% pass
  (same direction), 29.0% turn (neighbor shape), and the other 1.1% leap in or out. *(Until
  2026-10-24 this read "30.1% turn", the whole complement of the passing share; ISS-166 audit,
  ledger row MV-10.)* Direction: fusa motion descends — only 28.9%
  of fusa-class non-repeat intervals move up.
- **By station, fusas concentrate in the cadential approach**: the suspension regime holds
  11.5% of fusa onsets against 3.5% of sounding time (3.3×), the approach regime 10.4%
  against 6.8% — and the arrival cell 1.6% against 3.6% (0.4×: the ornament decorates the
  suspension far more than the resolution). *(Until 2026-10-24 this read "never the resolution";
  1.6% of fusae do sit in the arrival cell; ISS-166 audit, minor pass.)* Still, 57.1% of fusas sit in the open body against
  59.6% of time — "cadential ornament" is a concentration, not an exclusivity. Median
  distance to the next suspension-cadence arrival: 17 quarters. (The station time shares here
  and in §16.10 are of each movement's single timeline from first onset to end, the §15.3
  basis; summed over each voice's own sounding time they read body 60.3%, approach 7.1%,
  suspension 3.7%, arrival 3.9%. The stations include an opening — everything before the
  movement's first arrival, 17.2% of the timeline — which §13.1 folds into the first span; the
  body shares exclude it.)
- **No semifusa (0.25q) exists in the corpus.** *(Until 2026-10-24 eight were reported, all in
  Sicut cervus: the motet's transcribed sixteenths, which are fusae in original values — §1.1.)*

### 16.5 Interval by value (battery B(d)) — the cross table

Canonical conditioning: the value class of the SHORTER of the two flanking notes;
first-note conditioning published beside it as the bound (the D171 pattern). Direction and
station detail in `interval_by_value.csv`; the folded table (canonical):

| class | n | repeat | step | 3rd | 4th | 5th | 8ve | 6ths/7th/TT |
|---|---|---|---|---|---|---|---|---|
| fusa | 13,740 | 0.0% | **99.3%** | 0.4% | 0.2% | 0.1% | 0.0% | 0.0% |
| semiminim | 197,026 | 7.9% | **85.3%** | 4.6% | 1.1% | 0.9% | 0.3% | 0.0% |
| minim | 335,583 | 14.0% | 58.6% | 15.0% | 6.5% | 4.5% | 1.2% | 0.2% |
| semibreve | 72,508 | 10.6% | 55.5% | 11.3% | 11.6% | 9.8% | 1.0% | 0.2% |
| breve+ | 5,947 | 24.3% | 41.4% | 9.2% | 13.0% | 11.7% | 0.4% | 0.1% |

- **The gradient is monotone and steep: leap share (4th and larger) runs 0.3% → 2.3% → 12.4%
  → 22.6% → 25.1% from fusa to breve+.** §3.1's pooled 10.3% leap share is an average over a
  spread of about 76-fold from fusa to breve+ (about 11-fold from the semiminim) that the
  duration-blind cut could not see. *(Until 2026-10-24 this read "a 20-fold spread", which no
  pair of these figures gives; ISS-166 audit, ledger row MV-14.)*
- **Where the two conditionings disagree is the mixed pair.** First-note conditioning gives
  the semibreve class 152,336 intervals at 15.3% leap; requiring the SHORTER flank to be a
  semibreve leaves 72,508 at 22.6%. The difference is the long-note-to-short-note pair, which
  behaves like its shorter member: **the faster flank governs the interval.** That is the
  regularity an ISS-170 rule should condition on, and it is why the shorter-flank
  conditioning is canonical.
- Per position the fast classes are uniform (fusa step 99.1–99.6% everywhere; semiminim leap
  share 1.5% outer-top / 2.4% internal / 3.0% outer-bottom) — **the value rule does not need
  a voice-position term.**

### 16.6 Leap recovery by value (battery B(e))

The leaping pair's class = its shorter flank; per-size detail in `leap_recovery_by_value.csv`.

| class | n | opposite direction | by step | opposite step |
|---|---|---|---|---|
| fusa | 43 | 60.5% | 46.5% | 27.9% |
| semiminim | 4,365 | **90.1%** | **82.5%** | **76.3%** |
| minim | 38,783 | 75.9% | 52.8% | 46.2% |
| semibreve | 10,845 | 72.7% | 38.3% | 31.4% |
| breve+ | 615 | 73.7% | 19.8% | 13.5% |

**The 76.4% pooled figure is NOT uniform: a semiminim-class leap is recovered by opposite
step 76.3% of the time — a fast leap is almost always healed at once — while a breve-class
leap recovers by step only 19.8% (it recovers by opposite LEAP or continues instead).**
Opposite-direction share is flat (73–76%) from minim upward; what changes with value is
whether the recovery is a step. The fusa row is 43 events — too thin to condition on, and
mostly the ornamental figures of 16.8.

### 16.7 Successive same-direction leaps by value (battery B(f))

Class = the shortest value among the triple's three notes; per-1000 rate against that class's
note triples. A leap here is a third or larger, as in §3.2's 3,788 (counting only fourths and
larger gives 659). Full outline inventory in `successive_leaps_by_value.csv`.

| class | n | per 1,000 triples of the class |
|---|---|---|
| fusa | **0** | 0.00 |
| semiminim | 350 | 1.44 |
| minim | 2,804 | 9.81 |
| semibreve | 601 | 19.39 |
| breve+ | 33 | 16.18 |

**The spec's expectation is confirmed with a 13× gradient: triad outlines live in minims and
longer.** No fusa-class triple outlines anything, ever; the semiminim rate is one seventh of
the minim rate. The outlines themselves are the same triad outlines at every value: −3,−4
leads in every class, and −4,−3 / +4,+3 / −5,−7 complete the top four at the minim and the
semibreve (at the semiminim +4,+3 is fifth, behind −7,−3; at breve+ −4,−3 does not occur) —
value scales the RATE, not the vocabulary. *(Until 2026-10-24 this read "−3,−4 / −4,−3 / +4,+3 /
−5,−7 lead everywhere"; ISS-166 audit, ledger row MV-17.)* This is the
`successive-leap-limit` design data: the limit can be a per-value rate, not a new shape list.

### 16.8 The absence inventory (battery B(g)) — measured absences, not assumptions

Every occurrence in `leap_value_absence_inventory.csv`; nothing truncated. A pair flanked by
a fusa that also leaps a 5th+ appears under both rules — they are the spec's two rules, not a
partition.

- **A leap of a 4th or larger against a fusa: 46 in 624,804 intervals (0.007%).** By size: 23
  fourths, 20 fifths, 3 octaves — **no sixth of either kind, and no seventh, ever**.
  Seed-1984's minor sixth on fusas is a measured zero. Shape: **43 of the 46 rise into a note
  of a minim or longer** — the figure is a fusa leaping UP into a long goal tone (D4(0.5q) →
  G4(2q+) and its transpositions dominate the list), an ornamental entry, not running-figure
  motion. None of the 46 is in Sicut cervus.
- **A leap of a 5th or larger against a semiminim-class note: 2,333 (0.37%).** By size: 1,740
  fifths, 583 octaves, 9 minor sixths, 1 seventh. Shape: **1,402 of the 2,333 are a LONGER
  note falling onto the semiminim** (the octave or fifth dropping into moving crotchets); 603
  are the rising fast-into-long entry; the remainder mixed. So "a semiminim leaps a fifth" is
  mostly "a fifth lands ON a semiminim from a longer note" — direction and flank order carry
  most of the licence.
- Engine-facing reading, for the ISS-170 session to weigh (data, not a proposal): at the
  fusa the corpus behaves as an admission rule (leaps of any size effectively absent outside
  one ornamental entry figure); at the semiminim as a priced shape condition (5ths/8ves at
  0.37%, 60% of them entered from the longer note). *(Until 2026-10-24 this read "overwhelmingly";
  1,402 of 2,333 is 60%; ISS-166 audit, minor pass.)*

### 16.9 Known limitations

1. **The corpus has no slots.** The span census measures grid-aligned minim and semibreve
   spans as the observable counterpart of the engine's slot divisions; a slot that is not
   grid-aligned has no direct corpus counterpart here.
2. **Span patterns truncate at the span's end.** A note crossing the boundary contributes its
   inside portion to this span and an `H` to the next — the division of the span is the
   measured thing, not the note's own length.
3. **Value classes group dotted and triplet prolongations with their plain value.** The exact
   membership is printed in report §18; the corpus is plain-value-dominated, so no headline
   moves under a finer cut.
4. **The fusa leap-recovery row (n=43) and the m6/7th cells of the absence inventory are
   small-count cells** — read them as inventories, not rates.
5. **One verification round by this measurement's own author** plus the independent
   from-CSV re-derivation described above; NOT the two adversarial rounds by independent
   agents that the pre-enlargement sections had (ISS-166's standing warning applies).

### 16.10 Battery R — repetition runs and the oscillation figure (measured 2026-08-19; the C55 commission's addendum)

Commissioned in `Design, etc\PALESTRINA_VOICE_CROSSING_MEASUREMENT_SPEC.md` (Battery R) as
the data for tuning the C53 `avoid-immediate-repetition` per-class prices and for deciding
whether repetition RUNS and the oscillation figure need their own rule — **his call on the
numbers; nothing wired.** §16.5's cross table counted SINGLE repetitions; this measures
chains. Analyzer: `PalestrinaAnalysis\CrossingBattery.cs`, report §19g–19h,
`repetition_runs.csv` + `oscillation_runs.csv`.

**Definitions.** A repetition run = a maximal chain of consecutive same-pitch notes in one
voice; a rest of any length breaks it, and a tie is ONE note, not a repetition — the kern
reader merges every tie chain at load (the §13 / D171 written-reading convention), so every
repetition counted here is a re-attack. Value class of a run = the class of its SHORTEST
note (§16.1's classes). Station of a run = the §13 regime holding the majority of its span
(overlap-split, the §15 lesson), a tie going to the tied regime the run enters first — ties are
common, since most runs are two notes and many straddle a regime boundary, and other tie rules
move the small cells by up to two points (body 64.6–67.8%) without changing any conclusion. The
oscillation chains of (h) use the same rule.

**Verification, stated honestly (ISS-166):** one round by this measurement's own author,
plus an independent re-derivation from `notes.csv` by a separate scanner sharing no code
with the analyzer — run count 54,444, the full per-class length distribution, and the
oscillation count 11,904 all reproduced exactly (voices keyed with Rank, the tenor/tenor
trap).

**(g) Repetition runs — repeated-note declamation is a real and common texture.**
54,444 runs; 125,968 notes stand inside a run, **18.8% of the corpus's notes**. By class
(share of the class's runs at each length):

| class | runs | len 2 | len 3 | len 4 | len 5+ | longest |
|---|---|---|---|---|---|---|
| fusa | 3 | 100.0% | 0.0% | 0.0% | 0.0% | 2 |
| semiminim | 12,513 | 72.4% | 19.5% | 5.7% | 2.4% | 10 |
| minim | 34,846 | 74.8% | 19.9% | 3.9% | 1.4% | 11 |
| semibreve | 5,943 | 89.4% | 8.9% | 1.4% | 0.2% | 9 |
| breve+ | 1,139 | 91.7% | 7.3% | 0.7% | 0.3% | 8 |

The expectation stated in the spec holds: runs live in minims (64% of all runs) with the
semiminim class second, and they sit in declamation stations — body 65.7% of runs against
59.6% of sounding time, while the suspension and arrival cells hold 1.8%/0.7% of runs
against 3.5%/3.6% of time. **The cadential half-bar is where repetition is NOT written; the
body is where it is at home.**

**Seed-1984's figure placed:** three consecutive repeated minims = a minim-class run of
length 3. Minim-class runs of length 3 or more are **25.2% of minim-class runs** — the
figure itself is ordinary corpus behavior, roughly one run in four. What the C53 price
should charge is therefore not the run's existence; §16.5 already showed the single minim
repeat idiomatic at 14.0% of minim-class intervals, and this extends it: chains are normal.

**(h) The oscillation figure — common, but tightly bounded in length.** A chain
alternating between exactly TWO pitches a step apart, 4+ notes: **11,904 chains**
(1,775 per 100,000 notes). Length: 4 = 10,461, 5 = 1,348, 6 = 88, 7 = 6, 8 = 1 — the
distribution dies by roughly an order of magnitude per added note (ratios 7.8, 15.3, 14.7,
6.0), and **nothing in 670,523 notes exceeds 8**. Class: semiminim 7,556 / minim 2,907 / fusa
1,205 / semibreve 208 / breve+ 28. Station: a majority in the body, 64.1% — about in proportion
to the body's 59.6% of time; what stands out is their near-absence from the cadential cells (1.8%
of chains against 7.1% of time). *(Until 2026-10-24 this read "a factor of ~8 per added note" and
"overwhelmingly body"; ISS-166 audit, ledger rows MV-23 and MV-25.)* So the corpus DOES write A–B–A–B beyond the ordinary
neighbor-tone pair, routinely at length 4–5, and essentially never past 6 — seed-1984's
E–F–E–F–D–E noodling contains a 4-note oscillation, which is common practice; a rule aimed
at "the line stands still" has corpus support only from length 6 upward.

**Limitations.** (1) Chains are counted within one voice with contiguous attacks; an
oscillation resumed after a rest is two chains. (2) The oscillation definition is strict
two-pitch alternation — E–F–E–D–E answers to §3's contour statistics, not to this count.
(3) Single verification round, own author (ISS-166).

## 17. Voice crossing in score order (measured 2026-08-19; the C55 commission)

Commissioned by the counterpoint thread in
`Design, etc\PALESTRINA_VOICE_CROSSING_MEASUREMENT_SPEC.md` (written 2026-08-18 from the
seed-1984 phrase-1 finding: the top-ranked voice a full semibreve below the tenor at the
cadential approach, and nothing in the engine reading two free voices' relative order).
**Measurement only — nothing wired; the `no-voice-crossing` rule-form design session is
HIS, in the counterpoint tree, on these numbers (ruling C55).** Analyzer:
`PalestrinaAnalysis\CrossingBattery.cs`, report §19, `crossing_prevalence.csv` +
`crossing_episodes.csv`.

**The reference frame is the WRITTEN SCORE ORDER** (`VoicePart.ScoreIndex`, stamped by the
readers: kern spine order reversed — this corpus writes its lowest voice leftmost — MIDI
by its channel scheme). Crossing is the disagreement between written order and sounding
order, so written order is the frame; sounding rank CANNOT serve, because rank was computed
from mean pitch and so cannot show the voices it ranked interleaving. Report §3 (rank
frame) stands beside this section as a different measurement. The frame check: written
order and mean-pitch rank order agree in only **816 of 1,319 movements** — the corpus
itself says the two orders are different facts. CROSSED is strict (written-upper sounding
BELOW written-lower); a unison is its own row. An episode = a maximal continuously-crossed
span of one score-adjacent pair; a rest in either voice ends it.

**Verification, stated honestly (ISS-166):** one round by this measurement's own author,
plus independent re-derivation of every headline from the CSVs by separate code — pooled
and per-class prevalence, the equal-named split (with its own independently written name
normalization: 0 rows disagree), episode count, the duration buckets, the entry/exit
totals, the (f) shares — all exact; and a grid-sampling walker (32-tick grid, its own
sounding-note lookup) reproduced the analyzer's crossed share to the basis point on all 15
sampled movements. The station split, entry/exit classification, and episode segmentation
inside the analyzer had one author.

### 17.1 Prevalence (a) — and the one cut that governs how it is read

Pooled over score-adjacent pairs: **crossed 13.4%** of both-sounding time, unison 5.6%,
written order 81.0%; 23,855 episodes; **1,300 of 1,319 movements contain crossing**. But
the pooled number is NOT the design number, because it pools two different relationships:

| pairs | crossed | unison | written order |
|---|---|---|---|
| **equal-named** (Cantus I/II, tenor & tenor — §8.1's relationship) | **44.4%** | 8.2% | 47.5% |
| **differently-named** (written order states a registral intent) | **5.8%** | 5.0% | 89.2% |

§8.1 prints 36.0% for the same relationship, and both are right: §8.1 measures inversion
against mean-pitch rank over all 1,250 equal-named pairs, this table crossing against written
order over the 1,093 score-adjacent ones. Read in the rank frame, those 1,093 pairs are inverted
36.7%; the frame accounts for 7.6 of the 8.4 points (in 497 of the pairs the rank order is the
reverse of the written order, so their usual state counts here as crossed) and the pair set for
the other 0.8.

For two voices carrying the same part name, written order is barely a fact — they stand
crossed almost half of their shared time; that is register-sharing, not disorder. Where
the names differ, crossing is a 5.8% event. By pair class, differently-named only:
internal/internal **10.1%**, outer-top/internal **3.1%**, internal/outer-bottom **2.7%**.
**The engine's voices are differently-named voices — 5.8%, not 13.4%, is the base rate the
design session prices against, and the equal-named 44.4% is the number for paired-voice
scorings if the engine ever writes Cantus I/II textures.**

### 17.2 Episode duration (b) — seed-1984's figure is ordinary, not extreme

All adjacent episodes: median **4 quarters (one semibreve)**, p90 15q, max 102q; up to a
minim 27.9%, minim–semibreve 24.5%, semibreve–breve 23.9%, **longer than a breve 23.8%**
(5,671 episodes, every one in `crossing_episodes.csv`; the longest is 102 quarters —
tenor under tenor for 12¾ bars). Differently-named pairs alone: median 4q, p90 9.5q,
longer than a breve 10.9% (1,283 of 11,807) — shorter than the corpus as a whole, which is the
section's point. *(Until 2026-10-24 this read median 3q, p90 12q and 18.6%, figures no reading of
the data reproduces; ISS-166 audit, ledger row VC-1.)* **A full-semibreve episode (seed-1984's) sits above only 32.3%
of corpus episodes — at the median, not in the tail; even a two-semibreve stretch is only
at the 68th percentile.** The corpus objection to seed-1984's phrase 1 is therefore NOT
the crossing's duration; if the seed's figure offends, what offends is either its pair
(top voice under an unequal neighbor: a 3.1%-of-time state) or something other than
crossing.

### 17.3 Which voices cross (c)

Crossing lives between the internal voices as expected — internal/internal holds 16,478 of
23,855 episodes (and 20.4% of its time crossed, equal-named pairs being mostly internal).
An episode involving the **written outer-bottom** voice: 2,530 episodes, **4.8%** of that
class's time (differently-named: 2.7%) — uncommon but far from never; a crossed bass is a
real corpus event, and the treatment grammar's real-bass question is live. Non-adjacent
crossing (voice 1 under voice 3 and worse): **3.0%** of non-adjacent both-sounding time,
9,576 episodes, longest 78q — the aggravated case exists at about half the adjacent
differently-named rate.

### 17.4 Entry and exit shape (d) — the state, not the mover

Entry (which voice attacked at the episode's first tick): both-move 8,404, re-entry 8,325,
upper-moves 4,232, lower-moves 2,894. Re-entry takes precedence: an episode is re-entry when ANY
voice attacking at its first tick begins after a rest (a voice's first note counts as such an
entry), and only otherwise both-move or single-mover — so 4,615 of the 8,325 re-entries (55.4%)
have both voices attacking. Testing both-move first would give both-move 13,019 and re-entry
3,710; the conclusion below holds either way. *(Until 2026-10-24 re-entry was defined only as
"the attacking voice began after a rest"; ISS-166 audit, ledger row VC-4.)* Exit:
both-yield 8,588, rest 8,571, lower-yields 3,350, upper-yields 3,346. Of single-mover
entries not ended by a rest, the SAME voice returns 23.9%, the OTHER yields 19.4%, both
move 56.7%. **No mover-owns-the-repair convention exists in the corpus: entries are
mostly joint or new entries, exits are mostly joint or by rest, and when one voice did
cause the cross it is nearly as often the other that undoes it.** For the rule form this
says: charging the MOVER has no corpus warrant; the crossed STATE (priced by pair kind and
duration) is what the practice actually bounds. Exit state: back to written order 30.1%,
to a unison 34.0%, into a rest 35.9%.

### 17.5 Station conditioning (e) — crossing is station-indifferent

Crossed share WITHIN each §13 regime (each regime its own denominator): opening 12.7%,
body 13.7%, approach 12.7%, suspension 13.1%, arrival 12.8%, after-last-arrival 13.4%.
**Flat.** The corpus does not clean crossing up at cadences and does not license it
specially anywhere — the seed-1984 case (crossed through the cadential approach) is not
station-deviant in the corpus's terms; what varies is the pair, not the station.

### 17.6 Imitative-entry crossing (f) — real but not the whole story

Episodes beginning within one semibreve after the written-LOWER voice's entry from a rest:
**30.7%**; after the written-upper voice's entry 23.0%; after either voice's **48.7%**.
So about half of all crossing begins at or just after a new entry — the classic licensed
figure is the single biggest identifiable class — but the other half arises mid-line. A
rule with ONLY an entry exception would still face half the corpus's crossings; the (a)
split says most of those are equal-named pairs interleaving.

### 17.7 Known limitations

1. **Pair class is stated from score positions** (outer-top = the written top staff), not
   from §13's registral positions; the two coincide except where whole movements
   interleave.
2. **The equal-named split rides on part-name normalization** (§8.1's rule: name minus
   numeral). A source that named two register-sharing voices differently would count as
   differently-named; the 0-disagreement check covers the rule's implementation, not its
   musicology.
3. **Entry/exit reads the attack at the boundary tick only** — melodic context (did the
   upper voice DESCEND onto the cross) is recoverable from the CSVs but not classified
   here beyond who moved.
4. **`outer-top/outer-bottom` is the two-voice-movement class and holds 3 both-sounding
   bars corpus-wide** — no evidence, ignore it.
5. **Single verification round, own author, per ISS-166** — the independent re-derivations
   above cover the arithmetic and the walker, not a second reading of the definitions.

### 17.8 Crossing past the soprano and the bass, and the gamut there (measured 2026-10-28, his order)

His order: how and where voices cross above the soprano or below the bass, and the gamut of all
the voices — the distance between the topmost voice (the effective soprano) and the effective
bass — at those crossings. Report §27, `PalestrinaAnalysis\EdgeCrossing.cs`, `edge_crossings.csv`
(one row per episode, regenerated, not committed).

**The reading, each choice named.**
- THE SOPRANO and THE BASS are the top and bottom voices in WRITTEN score order, this section's
  frame; movements of three voices or more (1,318).
- An EPISODE is a maximal span in which the soprano sounds and ONE other voice, the CROSSER,
  sounds strictly above it (a unison is not a crossing); below the bass likewise. Two voices past
  the edge at once are two episodes. A rest of the soprano or the bass is not a crossing.
- Written names do not always follow register — written order and mean-pitch order agree in only
  816 of 1,319 movements (report §19's order check) — so each crosser is classed by register: an
  INNER voice lies 3 or more semitones inside the edge voice on average over the movement
  (duration-weighted mean pitch); nearer than that, the two SHARE A REGISTER (most of these are a
  second cantus or a second bass). The inner-voice rows are the crossings in the ordinary sense.
- THE GAMUT at an instant is the highest sounding pitch minus the lowest, wherever two voices or
  more sound.

**Who holds the texture's edge** (of the time two voices or more sound): the highest sounding
voice is the written soprano **76.7%**, another voice while the soprano rests 15.4%, another
voice crossing above it 7.9%; the lowest is the written bass **70.6%**, another voice while the
bass rests 25.5%, another voice crossing below it 3.9%. **The effective soprano is someone other
than the written soprano a quarter of the time, and mostly because the soprano is resting, not
because a voice crosses it.**

**How much.** Some voice is above the soprano for **9.3%** of the soprano's sounding time — an
inner voice **2.7%**, a voice of its own register 6.6% — and below the bass for **5.3%** of the
bass's — an inner voice **3.0%**, a voice of its register 2.2%. Four-voice movements: 7.7% and
5.9%. Episodes: 6,282 above (3,437 by an inner voice) in 1,066 movements; 3,925 below (2,985 by
an inner voice) in 1,018. The crossed share is nearly flat across §13's stations (above: 7.8–10.9%
in every station; below: 4.5–5.9%) — station-indifferent, as §17.5 found for crossing in general.

**How an inner voice crosses above the soprano** (3,437 episodes):
- **Who:** the altus 83.2%, the tenor 14.3%; the voice written next below 67.6%, two below 28.8%.
- **How long:** short — median **3 quarters**; a minim or less 47.1%, a semibreve or less 77.7%,
  longer than a breve 5.3%, the longest 32 quarters.
- **How far:** shallow — median **4 semitones** past the soprano; 3–4 semitones 65.1%, 5–7 28.9%,
  8 or more 2.1%.
- **How it begins:** both voices move at once 40.8%; the soprano moves down past the altus 22.3%;
  the altus moves up past the soprano 13.5%; the altus enters from a rest above it 13.2%; the
  soprano enters from a rest below it 10.2%.
- **How it ends:** both move 46.6%; the soprano moves back up 19.3%; the crosser moves back 15.4%;
  the soprano stops 13.3%.
- **Where:** in the body 69.0%, the opening 15.6%, the suspension and arrival cells 3.2%; spread
  through the soprano's phrase (median position 0.52), a little more at its first and last tenths
  (14.0% and 16.3%).

**How an inner voice crosses below the bass** (2,985 episodes):
- **Who:** the tenor 69.6%, the altus 24.3%; the voice written next above 59.3%, two above 33.4%.
- **How long:** median **4 quarters**; a minim or less 40.4%, a semibreve or less 74.3%, longer
  than a breve 5.1%, the longest 36 quarters.
- **How far:** median **4 semitones**; 3–4 48.5%, 5–7 43.5%, 8 or more 4.6%.
- **How it begins:** both move 33.3%; the crosser moves down past the bass 29.6%; the bass
  enters from a rest above it 14.4%; the crosser enters from a rest below it 13.0%; the bass moves
  up past it 9.7%.
- **How it ends:** both move 43.7%; **the crosser stops (rests) 32.3%**; the bass moves back down
  11.9%.
- **Where:** in the body 69.2%; **early in the bass's phrase** — its first tenth 24.1%, its last
  tenth 4.2%, median position 0.34.

Crossings by a voice of the same register are a different thing: longer (median 7.5 quarters
above the soprano, 6 below the bass), deeper (median 5 semitones above; 11 below — a second bass
an octave down), and 40% of those above the soprano last longer than a breve. They are the
interleaving of equal voices that §8.1 and §17 describe.

**The gamut.** Over all the music (two voices or more sounding, time-weighted) the gamut has
median **15 semitones** (10th–90th percentile 7–24); the written soprano minus the written bass,
wherever both sound, median **16** (9–24). At the first instant of an inner-voice crossing:

| crossing | gamut at its first instant | the instant before | written soprano − bass there |
|---|---|---|---|
| above the soprano, inner voice | **15** | 15 | **12** |
| below the bass, inner voice | **15** | 12 | **12** |
| above the soprano, inner voice, four-voice movements | 12 | 12 | 12 |
| below the bass, inner voice, four-voice movements | 12 | 10 | **8** |

Below the bass the crossing widens the gamut at its first instant in 59.4% of episodes (it
narrows it in 16.8%); above the soprano it widens it in 44.7% and narrows it in 25.8%.

So, directly: **a voice crosses past the soprano or the bass when the written outer voices have
drawn together** — their distance at the crossing is a median octave (12 semitones), against a
median of 16 over all the music, and in four-voice movements the soprano and bass are a minor
sixth apart (8) when a voice drops below the bass. **The crossing then holds the gamut at about
its usual size** (15 at the crossing, 15 over all the music): above the soprano it mostly keeps
the gamut as it was; below the bass it mostly widens it, an inner voice dropping beneath a bass
that has risen. Inner-voice crossings are brief (a median dotted minim above the soprano, a
semibreve below the bass), shallow (a major third), spread through the phrase above the soprano
and early in the phrase below the bass, and indifferent to the station: the crossed share of the
edge voice's time is about the same in every station, the cadence cells included.

**One episode read note by note:** Credo_16_a, m.13 (six voices) — the cantus I on A4, the altus
steps A4 to B4 at the first instant (it moves past), rises to C5, holds B4 while the cantus drops
to G4 (4 semitones, the deepest point), and the crossing ends when the altus steps back down to
A4 in unison with the cantus: 7 quarters, "crosser moves past" … "crosser moves back". The second
cantus, entering on E5 meanwhile, is its own episode. (The first version of the code kept one
episode per side and credited this whole 33-quarter stretch to the altus; caught by this reading
and corrected before anything was recorded.)

**Verification, stated honestly:** one round, by its author — the episode above read note by
note, and the run otherwise byte-identical to the committed results. Not independently audited.

### 17.9 Which voice sings the texture's highest note, and its lowest (measured 2026-10-29; the counterpoint thread's B4)

For his factor that with voice crossing the extremum belongs to the texture's edge, not to a
slot (item B4 of the counterpoint thread's list; its plan §7.7). This counts the extremum's
OWNER — not the share of time a voice holds the top, which the top-line tenure plan puts at 76%
for the top voice. Report §29, `PalestrinaAnalysis\TextureEdgeOwner.cs`,
`texture_edge_owners.csv` (one row per frame and side, regenerated, not committed).

**The reading, each choice named.** THE EDGE VOICE is the top voice (outer-top) for the ceiling
and the bottom voice (outer-bottom) for the floor, by mean pitch (§3.0); the written top and
bottom staves are reported beside them. In a FRAME a voice sounds when one of its notes overlaps
the frame (a note held in from before counts); the texture's CEILING there is the highest pitch
any voice sounds, its FLOOR the lowest, and its OWNERS every voice sounding that pitch. Three
frames: the whole MOVEMENT (1,319); each PHRASE of the edge voice (§3.3.1's phrases: the top
voice's 9,121 for the ceiling, the bottom voice's 9,368 for the floor); each SPAN between
structural cadences (§2's 16,707 arrivals, one per instant; 18,026 spans, a median 20 quarters).
Where another voice owns the extreme without the edge voice, the owner nearest the edge by mean
pitch is an INNER voice when it lies 3+ semitones inside the edge voice on average (§17.8's
test), otherwise a voice of the SAME REGISTER (most often the second of an equal-voice pair — two
cantus, two altus).

| frame | side | n | the edge voice alone | with another | another voice only: an inner voice | same register | the edge voice silent |
|---|---|---|---|---|---|---|---|
| movement | ceiling | 1,319 | 85.0% | 14.3% | 0 | 0.8% (10) | — |
| movement | floor | 1,319 | 90.7% | 9.0% | 0.2% (2) | 0.2% (2) | — |
| the edge voice's phrase | ceiling | 9,121 | 87.9% | 8.5% | **0.2%** (17) | 3.5% | — |
| the edge voice's phrase | floor | 9,368 | 90.1% | 7.3% | **0.6%** (58) | 1.9% | — |
| span between cadences | ceiling | 18,026 | 83.7% | 7.8% | 1.7% | 4.6% | 2.2% |
| span between cadences | floor | 18,026 | 79.4% | 10.2% | 2.7% | 2.3% | 5.3% |

By voice count (report §29a–c): the scorings of six voices and more account for most of the
rest — another voice tops the top voice's phrase in 9.0% of their phrases (four voices 2.7%, five
1.4%) and shares the movement's ceiling in 35.6% of their movements (four voices 13.2%). Four-voice
movements: the soprano's phrase ceiling is the soprano's own in 97.3% (alone 90.7%), an inner
voice's alone in 0.2%. Where another voice tops the edge voice's phrase, it lies a median 3
semitones above the top voice's own peak (1–2: 38.9%, 3–4: 37.7%, 5+: 23.5%), and a median 5
below the bass's own low note. The opposite outer voice owns the other edge's extreme in three
frames of the whole corpus, all of them the floor (Kyrie_59 m.35, Sanctus_47_b m.17 and m.26).
The written top staff's voice is the top voice by mean pitch in
90.2% of movements, the written bottom staff's the bottom voice in 96.4%.

So, directly: **the texture's highest note is the top voice's, and its lowest the bottom
voice's, far more often than their time on the edge suggests.** The top voice owns the
movement's ceiling in 99.2% of movements and its own phrase's texture ceiling in 96.4% of its
phrases; the bottom voice owns the floor in 99.7% and 97.5%. **A true inner voice takes the
texture's high point from a sounding soprano in only 0.2% of the soprano's phrases** (1.7% of
the spans between cadences), and the low point from a sounding bass in 0.6% (2.7%). Where
another voice owns the extreme it is mostly a voice of the SAME register — the equal-voice pairs
of the larger scorings — or the edge voice is resting (2.2% of spans for the top, 5.3% for the
bottom). For the planner: carry the extremum goals on the soprano and the bass; a transfer is
needed for equal-voice pairs, and for spans where the edge voice rests, not for inner voices in
four-voice writing.

**One case read note by note:** Credo_53_a, m.71–75 (four voices) — the cantus, the top voice by
mean pitch (64.9 against the altus's 60.7), sings C4 C4 C4 B3 A3 G3 G3 A3 while the altus sings
G4 A4 G4 F4 G4 G4 F♯4 above it, and the tenor, E4 F4 E4 D4 E4, above it too: the texture's ceiling in the
cantus's phrase is the altus's A4 at m.72, 9 semitones above the cantus's own peak, an inner voice
(4.2 semitones inside the cantus on average). The row says so; it is the corpus's largest such
case.

**Verification, stated honestly:** one round, by its author. Two identities the definitions force
hold everywhere: the spans tile each movement, and the highest (lowest) span extreme equals the
movement's in all 2,638 movement-sides; the top voice's own peak in each of its 9,121 phrase
frames equals §3.3.1's peak for that phrase. The case above read note by note; the run otherwise
left every results file byte-identical. Not independently audited.

## 18. The sonority sequence by dissonance reduction — M1–M5 and root motion (measured 2026-08-19, re-run 2026-10-25; the counterpoint thread's sonority-sequence commission, extended by his rulings the same day)

Commissioned 2026-08-19 (settled in the counterpoint thread, same day); the execution
decisions were put to him and he ruled the same day: **the reduction's shape list is
EXTENDED beyond the commission's literal list, the extension is the canonical reading, and
the commission-literal reduction is published beside it as the bound; the root-motion
matrix — which the commission had deferred — is run, with a graded root-basis tag on every
endpoint (§18.7).** Measurement only — nothing wired; the C53 avoid-immediate-repetition
price tuning and the modal-harmony design sessions consume these numbers in the
counterpoint tree after the next merge. Analyzer:
`Tools\PalestrinaCorpus\SonoritySequence\` (its own tool project — it references
`Zylafaun.dll` for the app's Hindemith harmonic analyzer, which the main corpus analyzer
deliberately does not). Full tables: `Results\SONORITY_SEQUENCE_ANALYSIS.md`; CSVs:
`skeleton_entries.csv`, `skeleton_exceptions.csv`, `oscillation_chains.csv` (regenerated,
over 1 MB each) and `sonority_class_census.csv`, `statement_histogram.csv`,
`harmonic_rhythm.csv`, `change_positions.csv`, `figure_restatements.csv`,
`slice_repeats.csv`, `root_motion_transitions.csv` (tracked).

**The class definition (the commission's, exactly):** a sonority's identity is its
pitch-class set — octave placement, voicing, ordering and doubling erased — named by the
root-position form the app's own Hindemith analyzer assigns
(`HarmonicAnalysisService.TotalAnalysis`, pristine Default asset, C-major spelling
substrate; the analyzer as-is, no second root-finder). Inversions of one triad are one
class by construction. A dyad is the interval the analyzer names, rooted where it roots it
({E,G} = "E Minor Third"), never attributed to a containing triad. A single pitch class is
"X alone", no analyzer call. Where the analyzer's name table has no name for a combination
it answers "?", and there the class keeps its pitch-class set as its identity, so two
different unnamed sets stay two classes. Since the re-run of 2026-10-25 no set is unnamed: the
analyzer as it now stands names every set the skeleton holds (§18.2).

**The sequence extraction (dissonance reduction; canonical = the EXTENDED shape list, his
ruling 2026-08-19):** every vertically dissonant tone is classified by the shared §4
grammar (`Dissonance.cs`, compiled into this tool by source). Canonically: passing,
neighbor and escape tones on ANY metric position, cambiatas and anticipations are DELETED;
a suspension on any position, and an appoggiatura (a struck dissonance resolving by step —
a suspension without the preparation; substitution is his ruling), has its RESOLUTION TONE
SUBSTITUTED at the moment of the dissonance; every dissonant tone matching NO shape in the
reduction is KEPT SOUNDING and written to `skeleton_exceptions.csv`. The commission's
literal shape list (passing/neighbor only when weak, suspensions only when strong, no
escape, no appoggiatura) runs beside it as THE BOUND (report §8): where the two disagree is
where the added shapes' tissue lives — and it barely moves M1/M2 (report §8's side-by-side
tables; the M2 histogram shifts by under 0.1% in every row). The skeleton's class entries
begin wherever its pitch-class set changes class; runs never join across a general pause.

**Execution decisions, put to him 2026-08-19 and ruled the same day:**

1. **Portamento has no separate class in the §4 grammar** — its fixed shape is what the
   grammar labels "anticipation"; counted there. ACCEPTED.
2. **The excluded shapes are included in the reduction** (HIS ORDER, replacing the
   commission-literal reading executed first): escape deleted, appoggiatura substituted by
   its resolution (his choice over deletion), strong-position passing/neighbor deleted,
   weak-position suspensions substituted. The commission-literal reduction stands as the
   published bound. A residue remains visibly: 155 neighbor and 94 passing events sit on
   notes that ALSO carry a substitution shape — the substitution takes the note, and the
   ornament event on the same note is filed as an exception rather than silently absorbed.
3. **Two grammar kinds are neither removed nor exceptions**: agent-of-suspension and
   passive-hold — the tone on the OTHER side of a handled configuration; counting them
   would double-count every device. ACCEPTED.
4. **M2's counting unit is the STATEMENT**: the distinct ticks inside one entry at which at
   least one skeleton voice sounds a real attack (suspension-substitution split points
   excluded — an appoggiatura substitution keeps its onset, which WAS sounded; an entry
   entered by release alone is one statement). A–A = 2 statements. The entry stream itself
   cannot show A–A adjacently — a new entry exists only where the class CHANGES — so
   restatement must be read at the attack level; same class on both sides of a general
   pause occurs 52 times corpus-wide and never joins a run. ACCEPTED.
5. **The movement final** is stamped by the same construction the main analyzer uses (the
   lowest pitch of the concluding sonority at the last attack), so D179 mode grouping here
   matches every other section's.

**Verification, stated honestly (ISS-166):** one round by this measurement's own author,
plus independent re-derivation of every headline from the raw CSVs by separate code — its
own CSV parser, its own M1 chain scanner, its own short-sonority-rule implementation, its
own duration binning, its own root-motion binning, and its own M4/M5 scanners over
`notes.csv` — all exact, run once for the commission-literal execution and again after the
extension ruling (M1 and M2 histograms both variants, the 15,461 absorption count, M3
bins, the 38,238 exception total and its by-kind split, the strong-root motion
distribution to the transition, M4's 67, M5's 0 and 111). A regression check besides: the
bound's every figure reproduces the first execution's canonical figures exactly. The
grammar classifications and the analyzer's class names had one author and are inherited
wholesale (§4's and the app's respectively). The ISS-166 audit (2026-10-24) checked §18 against
these files in two independent rounds; on the 2026-10-25 re-run the auditors' own scripts were run
again over the new files, and they reproduce every figure below from the raw CSVs. Their checks
against the tool's own files (histogram rows, census rows, recomputed chains and transitions)
agree, except six Mixolydian cells of the change-position table (92 of 231,612 change points, a
beat-class convention), which disagreed the same way in August.

### 18.1 The reduction itself

Over 1,319 movements, canonical (extended) reduction: **42,341 ornament tones deleted**
(passing 31,931, neighbor 7,789, escape 1,502, cambiata 659, anticipation 460); **31,785
substituted by their resolutions** (suspensions 29,506, appoggiaturas 2,279).
**Exceptions — dissonant tones matching no shape: 38,238**, now almost entirely
irregular-hold (36,124: a tone held into dissonance that neither resolves down by step nor
is released by the other voice moving first; the rest: other-struck 1,542,
entered-from-rest 323, plus the 155 + 94 substitution-note residue of decision 2). The
skeleton keeps every one sounding, so tissue the grammar cannot name shows up as dissonant
classes in the census rather than disappearing. Skeleton entries: **233,072** ("plain");
the short-sonority rule (an entry under a minim between two same-class entries is
absorbed — reported both ways, HIS to confirm before wiring) absorbs **15,467**, leaving
202,138 ("short-absorbed"): each absorption also merges the two same-class neighbours into one
entry, so it removes two entries, not one (233,072 − 2 × 15,467 = 202,138). The bound
(commission-literal): 36,759 deleted, 22,689 substituted, 53,489 exceptions, 232,981 entries.

**Vintage: re-run 2026-10-25 at his order.** Until then §18 rested on its 2026-08-19 files. Two
things had changed since, and the re-run takes in both. (1) **The data:** the MIDI motet is now
read in its original values (§1.1), so it spans 117 breves where the August files had it at half
scale, 58.5. It is one movement of 1,319 and holds 424 of the 233,072 entries. (2) **The app's
harmonic analyzer**, which names the classes, was changed by the Hindemith thread between
2026-09-08 and 2026-10-18 (the unison reduction, diminished triads and sevenths named, the root
by his rule, the tonal / non-tonal switch). It now names every set the skeleton holds, so the
190 unnamed classes of August are gone (§18.2). The roots hardly moved: every root-motion share
in §18.7 is unchanged at printed precision. Outside the motet, about 22,000 entries changed
class name (9.5%), nearly all formerly unnamed sets taking a name. The grammar side moved by two
passing tones. The figures changed by this re-run are named with their old values below; the
ones not marked did not move at printed precision. §4's suspension count is 517 higher than
§18's for a different reason: §4 counts events and §18 substituted notes, and 516 notes are both
an appoggiatura and a suspension, substituted once. *(Until 2026-10-25: 42,339 deleted, passing
31,929; 233,100 entries, 15,461 absorbed, 202,178 left; the bound 36,757 deleted and 233,018
entries. The paragraph also read the August counts against that day's `dissonance_events.csv`
and expected 1 more suspension and 67 more irregular-holds; the re-run finds the 2 passing tones
only, so those two differences lie between §4's event file and this tool's per-note count, not
in the data.)*

### 18.2 The class census

The skeleton is triadic to the bone: eight of the top nine classes are major/minor triads,
jointly 52.0% of skeleton sounding time (C Major Triad 10.0%, G Major 8.5%, D Minor 8.3%,
F Major 8.1%, A Minor 6.5%, G Minor 4.5%, D Major 3.1%, B♭ Major 3.0%); the first
non-triad class is the bare third ("C Major Third" 3.1%, eighth by time). Zero analyzer
refusals, and since the 2026-10-25 re-run **zero unnamed classes**: the analyzer returned a root
and a name for every set. The census holds **229 classes**. Every class carries its root-basis
tag in `sonority_class_census.csv` (§18.7). A class is identified by its name TOGETHER with that
tag: three names stand under two tags — "C Major Seventh" (a dyad class of 57 entries, apparently
the bare major seventh C–B, and a triad-or-larger class of 886), "C Minor Seventh" (67 and 1,454)
and "C♯ Minor Seventh" (4 and 3) — so the 229 classes carry 226 names. *(Until 2026-10-25, on the
August files: 190 classes were unnamed — 176 filed by their pitch-class set ("X unnamed {…}") and
14 with a "?" inside the name ("G ? + Db") — holding 21,014 entries, 9.0% of entries and 6.31% of
skeleton time; the census held 355 classes carrying 354 names. The analyzer's changes since
(§18.1, "Vintage") name them all. A set that kept its own identity while unnamed now takes a name,
and the name can be one another set already bears, so classes merge: 355 became 229, and "C Major
Eleventh", for one, grew from 125 entries to 1,491. The top classes' shares above did not move.)*

### 18.3 M1 — period-2 oscillation

**Sustained A–B–A–B oscillation is rare and dies fast.** Plain variant: 24,658 maximal
alternation chains of length ≥ 3, but 22,050 of them (89.4%) are the minimal A–B–A return;
length ≥ 4 (2 full repetitions) is 2,608 chains corpus-wide (~2 per movement); length 6 is
83; the maximum is 13 entries (6 repetitions), once. The short-absorbed variant thins the
short chains but keeps most of the tail (length ≥ 6: 115 vs 143). **The
oscillating pairs are the functional pillars** — ranked here by chains of length ≥ 4: C
Major↔G Major (282 such chains, 866 of all lengths, and the single length-13 chain), C
Major↔F Major, A Major↔D Minor — root motion by fifth between
the mode's two reciting sonorities; in the plain variant triad↔its-own-suspension-dyad
pairs (G Major↔"G Perfect Fourth", D Minor↔"D Perfect Fifth") also rank, which is the
4–3 alternation over a pedal bass read as oscillation. Now that more sets take its name,
"C Major Eleventh"↔C Major ranks as well (65 chains). Per mode the rate is flat: 1.1–1.4
length-≥4 chains per 100 entries in every mode, differences at the error floor. (This range, and the
per-mode ranges of §18.4 and §18.7, are means of each mode's movements' own rates; pooling each
mode's counts first gives 0.99–1.24 here, and the conclusion is the same.) *(Until 2026-10-25, on
the August files: 24,648 chains, 22,208 minimal (90.1%), 2,440 of length ≥ 4, 73 of length 6, the
tail 114 vs 128 "almost unchanged", per mode 1.0–1.3, pooled 0.95–1.15. Most of the change is the
naming of §18.2: sets that were unnamed and distinct now share a name, and a run that alternated
among three classes can read as two.)*

### 18.4 M2 — period-1 restatement

Plain variant: **82.5% of entries are stated once**; 14.5% twice; 2.2% three times; ≥ 5
statements is 0.2% (482 entries). Short-absorbed: 76.0% / 18.2% / 4.1%; ≥ 5 is 955. Per
mode: share of entries restated at all runs 16.8–18.2% (movement means; pooled 17.0–18.0%),
flat across modes. **For C53: an immediate exact restatement of the standing sonority is
normal ONCE (about one entry in six is struck twice), already uncommon twice, and exactly four
statements is a one-in-two-hundred event** (1 in 194 plain entries; four or more, 1 in 138).
*(Until 2026-10-25: 82.6%, per mode 16.8–18.1%, four or more 1 in 139.)*

### 18.5 M3 — harmonic rhythm

Entry durations (plain): minim-to-three-semiminims is the mode of the distribution
(39.7%), half-to-minim 37.5% (37.6% until 2026-10-25), semibreve-class 12.3%; under half a minim only 2.7%; longer
than a breve 1.7%. Mean entry duration per mode: 1.0–1.1 minims, flat; class changes per
breve: 3.6–3.9, flat. **The tactus of harmonic change is the minim, in every mode.**
Change points are NOT metrically frozen but strongly graded: quarters 1 and 5 (the strong
minims of the 4/2 bar) carry 23.8% + 22.8%, quarters 3 and 7 (weak minims) 15.0% + 14.5%,
the even quarters 4.4–7.2% each, off-grid 1.6% *(until 2026-10-25 22.7% and 4.4–7.3%)*. As beat classes: strong 45.7%, weak
30.3%, off 24.0% — the semibreve level leads, the minim level is fully alive, the
sub-minim level exists.

### 18.6 M4/M5 — literal repetition on the surface

**M4 (per voice, actual surface):** immediate exact restatement of a rest-delimited figure
occurs **67 times in 670,523 notes** (66 of them a single restatement, one A–A–A; internal
voices 33, outer-bottom 25, outer-top 9). Window-based (3/4/5-note windows inside one
rest-delimited group): 572 / 37 / 23 occurrences, every one a single restatement. Rate per
mode: 0.0–0.2 per 1,000 notes. **Exact melodic self-repetition at distance one is a
per-mille event in every voice and every mode.**

**M5 (all voices, actual surface):** a breve-long passage in which every voice literally
repeats the preceding breve: **0 in the whole corpus**. A semibreve-long literal repeat:
**111** (104 movements — one per twelve movements; every occurrence cited in
`slice_repeats.csv`), and 36 of the 111 stand in measures 1–3, the homophonic declamation
of an opening. **The C53 intuition is measured: whole-texture literal repetition at the
breve does not exist, and at the semibreve it is a deliberate declamatory gesture, not
fabric.** The M5 rule: a window of the given length may begin at ANY note boundary (an onset or
a release in any voice), and it repeats when every voice's content in it — pitch, onset within
the window, duration clipped to the window, attacked or held — equals that voice's content in the
window of the same length just before. Windows taken only at the semibreve grid of the bar find
103 of the 111; the breve count is 0 on every grid.

### 18.7 Root motion, tagged by root basis (his order 2026-08-19)

The transition matrix the commission had deferred, run on his order with the safeguard he
named: **every endpoint carries a ROOT-BASIS tag, because root authority differs by
construction** — a transition read between two triads is a solid root-motion fact, while a
"root motion" read from a bare second is close to noise (his formulation, confirmed). The
tag is graded (his acceptance of the finer granularity): triad-or-larger; fifth-dyad;
fourth-dyad; third-or-sixth-dyad; second-or-seventh-dyad; tritone-dyad (rootless in the
Hindemith system); single-tone. STRONG-ROOTED = triad-or-larger, fifth-dyad, fourth-dyad.
Transitions are event-counted between adjacent canonical skeleton entries, never across a
general pause. Full matrix by mode, tag pair and motion: `root_motion_transitions.csv`.

- **59.6% of the corpus's 231,612 transitions are strong-rooted at both ends** (138,124; until
  2026-10-25 231,639 and 138,146; every share in §18.7 is unchanged at printed precision) —
  so two fifths of all transitions would have laundered weak roots into the statistics had
  the matrix been pooled. Triad↔triad alone is 49.4%; the biggest weak classes are
  triad↔third-or-sixth-dyad (11.6% + 11.3%), which is mostly a voice dropping out of or
  entering into a triad.
- **The strong-rooted motion distribution**: same root 22.7% (the form changes over a
  standing root — a triad thinning to its own fifth, an added tone arriving); **down a 5th
  21.9% vs up a 5th 16.7%** — the fifth-class carries 38.6% and leans descending; up a 2nd
  11.1% vs down a 2nd 8.4%; down a 3rd 10.0% vs up a 3rd 8.6%; root motion by tritone
  0.6%.
- Including weak-rooted endpoints shifts the picture toward seconds (up-2nd 13.9%,
  down-2nd 10.7%) — exactly the noise the tag exists to quarantine: a dyad's analyzer
  root moves by step whenever the dyad slides, whatever the harmony is doing.
- **Per mode the fifth-class share is flat**: 37.6–39.6% (means over each mode's movements;
  pooling each mode's transitions, as the per-mode rows of `root_motion_transitions.csv` do,
  gives 37.1–39.7%), with standard errors of the movement mean of 0.4–0.9 — about 0.7–1.4 once
  §6.2's root-motion design effect (2.42) is applied for movements of one Mass — root motion is
  a style constant across modes here as it was across finals in §15.6; condition root-motion
  pricing on nothing. *(Until 2026-10-24 this read "with errors of 0.7–1.3", an error model not
  stated and not reproducible under any standard model; ISS-166 audit, ledger rows SS-1 and
  SS-2.)*
- Comparability caution: §15's transition table was built on runs of the slice stream with figured-bass
  classes and sandwich collapse; this one is built on the reduced skeleton with
  analyzer-root classes. The two agree qualitatively (fifth-class dominant among real
  motions, tritone near zero) and are not expected to agree numerically.

**Known limitations, carried in the section text:** the skeleton inherits the §4 grammar's
classifications wholesale; consonant ornament tones (an A–X–B shape that is consonant) are
not dissonant and so survive into the skeleton as real entries; the exceptions kept
sounding mean the census's dissonant classes mix genuine held verticalities with tissue
the grammar could not name; the Hindemith analyzer's root for a dyad or an unnamed set is
the analyzer's assignment, not a corpus fact — the root-basis tag (§18.7) is the measure
of how much weight each such root can bear; and M1 chains overlap by one entry at their
joints (a chain's last entry may open the next chain).
