# Texture and triads: the program's pieces against Palestrina's, all eight modes (2026-11-25)

**Ruling C156 first amendment**, the first stage of `TEXTURE_PLANNER_AND_TRIAD_LAYER_PLAN.md` (§3): the
user's "yes, measure first". Nothing in the composing changed.

**Whose is whose in this document:** "Palestrina's" = his movements in the corpus; "the program's" = the
pieces the program composed. The user's own things (his agents, his melody store) are named as the
user's.

**How measured.** `Tests/Zylafaun.Tests/TextureAndTriadMeasureProbe.cs` measures Palestrina's movements
and the program's pieces with ONE piece of code, the corpus tool's own: `SonorityAnalyzer` (sonority
slices of sounding time, triad runs, doubling) and `SectionAnalyzer` (voice-subset sections, a voice
active if it sounds within one bar either side), with the definitions of the corpus report (Program.cs
§5, §11) repeated where that report computes inline. Checked first on Palestrina's whole corpus: it
gives back every published figure exactly (triads 58.2%, root position 77.2%, root doubled 72.8 / fifth
30.1 / third 24.4%, root moves by fifth or fourth 48.8%, dissonance to triad 83.1%, strict blocks 25.5%,
tolerant 46.6%, full ensemble 80.8%, rotation 83.8%, first complete triad 16 crotchets in).

**What was measured.** Palestrina's side: his four-voice movements of each mode, authentic or plagal by
the tenor against the final (`MeasuredCorpusByMode`, C152); 499 four-voice movements in all. The
program's side: seeds 1 to 30 in each of the eight modes, by the app's own path (the user's stored agent
"Friday the 13th, #1" deployed as the Studio's Audit deploys it, on a commissioned chant), under each
writing technique: "By rhythm figure first" (the one the user's agents use; 231 of 240 pieces written)
and "By length pitch together" (238 of 240), 60 seconds allowed a piece. Probe chants from the user's
melody store as saved 2026-11-22 22:35. The run scripts and the eight per-mode tables are in the
session's scratchpad only; the probe and its switches reproduce them. These pieces were composed BEFORE
the refit of C156's second amendment (evasion 58%, seam rest rate 0.27).

**Deviation** = (the program's − Palestrina's) / Palestrina's. "Within a tenth" = a deviation between
−10% and +10%.

## What it shows

1. **The program's triads fall short of Palestrina's in every mode, by both techniques.** By the
   corpus's own measure (time), the program's complete triads stand 10 to 16% below Palestrina's under
   the first technique and 34 to 48% below under the second. Where Palestrina has triads, the program's
   pieces have bare fifths and fourths (3 to 3.7 times Palestrina's share under the first technique) and
   unisons or octaves. The program doubles the third about twice as often as Palestrina and the root
   about 30% less; its root moves by a fifth or fourth about half as often; its dissonances go on to a
   complete triad about a third less often; diminished triads are almost absent from its pieces. Under
   the first technique the program's dissonant sonorities are a fifth of Palestrina's.
   This disagrees with the Harmonic Flow window's comparison (complete triads: the program 49.3%,
   Palestrina 50.1%). That comparison counts root events after reducing ornaments, in four authentic
   modes, on pieces of an earlier date; this one counts sounding time, as the figures in the style were
   counted. Both are true of their own construction; the plan's targets are this construction's.
2. **The program's chordal blocks are about half Palestrina's or fewer** (strict blocks 46 to 87%
   below), and the rise of complete triads toward the end, which Palestrina has, is absent (the last
   tenth 36 to 55% below).
3. **The opening.** Under the first technique all four of the program's voices begin together on a
   complete triad (Palestrina's first sonority holds one pitch class in 77% of his movements; his first
   complete triad comes about 24 crotchets in). Under the second technique the program's first triad
   comes about 7 crotchets in.
4. **The texture.** Under the first technique no voice of the program's rests alone: there are no
   reduced sections at all, all four voices sound 73% of the time (Palestrina 49%), three voices 11%
   (Palestrina 38%), and all voices are silent together 8% of the time (Palestrina 0.1%): the breath
   between points. The share of a line's time spent resting is near Palestrina's (15 against 16.5%), but
   the program spends it with all voices at once. Under the second technique the program's voices rest
   about as much as Palestrina's and more often alone, but reduced sections of two bars or more are
   still rare and two voices sound twice as often as in Palestrina.

## Summary over the eight modes

| Figure | First technique: modes within a tenth | its deviations, lowest to highest | Second technique: modes within a tenth | its deviations |
|---|---|---|---|---|
| Complete triad, share of sounding time | 0 of 8 | -16% to -10% | 0 of 8 | -48% to -34% |
| Dissonant sonority (or four or more pitch classes) | 0 of 8 | -81% to -75% | 0 of 8 | -29% to -16% |
| Bare third or sixth | 6 of 8 | -13% to +14% | 0 of 8 | +41% to +73% |
| Bare fifth or fourth | 0 of 8 | +214% to +270% | 0 of 8 | +125% to +159% |
| Two pitch classes, dissonant | 0 of 8 | -72% to -50% | 0 of 8 | +14% to +92% |
| One pitch class (unison or octaves) | 0 of 8 | +27% to +151% | 0 of 8 | +32% to +98% |
| Complete triad, share of the time 3 or more voices sound | 0 of 8 | -24% to -15% | 0 of 8 | -42% to -31% |
| Root position, share of triad time | 2 of 8 | -24% to -9% | 0 of 8 | -21% to -16% |
| First inversion, share of triad time | 0 of 8 | +36% to +91% | 0 of 8 | +32% to +51% |
| Six-four, share of triad time | 0 of 8 | -58% to -21% | 0 of 8 | +69% to +162% |
| Major, share of triad time | 2 of 8 | -23% to +22% | 4 of 8 | -23% to +9% |
| Diminished, share of triad time | 0 of 8 | -98% to -93% | 0 of 8 | -89% to -77% |
| Root doubled (4 or more voices, share of triad time) | 0 of 8 | -42% to -17% | 0 of 8 | -48% to -41% |
| Fifth doubled | 3 of 8 | -4% to +55% | 0 of 8 | +53% to +88% |
| Third doubled | 0 of 8 | +61% to +127% | 0 of 8 | +80% to +129% |
| Root moves by a fifth or fourth (share of root changes) | 0 of 8 | -69% to -50% | 0 of 8 | -53% to -43% |
| Root moves by a step | 0 of 8 | +66% to +169% | 4 of 8 | -4% to +47% |
| Root moves by a third | 5 of 8 | -11% to +18% | 0 of 8 | +49% to +91% |
| A dissonant sonority goes next to a complete triad | 0 of 8 | -34% to -24% | 0 of 8 | -42% to -35% |
| Strict blocks, share of sounding time | 0 of 8 | -72% to -46% | 0 of 8 | -87% to -63% |
| Tolerant blocks (a crotchet's interruption bridged), share of sounding time | 3 of 8 | -20% to -5% | 0 of 8 | -75% to -61% |
| Strict blocks per movement | 0 of 8 | -59% to -15% | 0 of 8 | -79% to -35% |
| Strict block, median length in crotchets | 5 of 8 | -18% to +0% | 0 of 8 | -27% to -18% |
| First complete triad, crotchets from the first note (median) | 0 of 8 | -100% to -96% | 0 of 8 | -82% to -65% |
| The first sonority holds one pitch class | 0 of 8 | -100% to -96% | 0 of 8 | -100% to -84% |
| Complete triad, share of sounding time in the first tenth | 0 of 8 | +12% to +142% | 3 of 8 | -19% to +76% |
| Complete triad, share of sounding time in the last tenth | 0 of 8 | -55% to -36% | 0 of 8 | -51% to -42% |
| Full ensemble, share of time | 0 of 8 | +16% to +20% | 4 of 8 | +8% to +12% |
| One voice resting | 0 of 8 | -100% to -100% | 0 of 8 | -64% to -42% |
| Two or more voices resting | 0 of 8 | -100% to -100% | 0 of 8 | -75% to -59% |
| Reduced sections of 2 bars or more, per movement | 0 of 8 | -100% to -100% | 0 of 8 | -100% to -84% |
| Reduced section, median length in crotchets | 0 of 0 | +0% to +0% | 1 of 7 | -32% to +0% |
| Consecutive reduced sections with a different set of voices | 0 of 0 | +0% to +0% | 1 of 4 | +0% to +50% |
| Who rests: the top voice, share of resting appearances | 0 of 0 | +0% to +0% | 0 of 7 | -100% to +287% |
| Who rests: an inner voice | 0 of 0 | +0% to +0% | 0 of 7 | -100% to +200% |
| Who rests: the bottom voice | 0 of 0 | +0% to +0% | 0 of 7 | -100% to -17% |
| Four voices sounding, share of time | 0 of 8 | +42% to +59% | 0 of 8 | +11% to +38% |
| Three voices sounding | 0 of 8 | -75% to -62% | 0 of 8 | -57% to -44% |
| Two voices sounding | 0 of 8 | -76% to -51% | 0 of 8 | +33% to +136% |
| One voice sounding | 0 of 8 | -43% to +131% | 0 of 8 | -71% to -30% |
| No voice sounding | 0 of 7 | +3471% to +19770% | 0 of 7 | -100% to -100% |
| Share of a line's time spent resting, all lines | 3 of 8 | -22% to +10% | 6 of 8 | -23% to +8% |
| The top voice | 3 of 8 | -19% to +37% | 1 of 8 | -48% to +29% |
| The inner voices | 3 of 8 | +1% to +31% | 1 of 8 | -15% to +48% |
| The bottom voice | 0 of 8 | -60% to -32% | 2 of 8 | -33% to +0% |

Where a figure has no value in a mode (no reduced sections were written), it is counted out of the
modes that have one ("0 of 0"; the deviation range then reads +0% to +0% and means nothing).

# All eight modes together: Palestrina's 499 four-voice movements against the program's 231 and 238 pieces

## Triads (sonority slices of sounding time)

| Figure | Palestrina | By rhythm figure first | deviation | By length pitch together | deviation |
|---|---|---|---|---|---|
| Complete triad, share of sounding time | 50.4% | 43.6% | -13.6% | 29.3% | -41.8% |
| Dissonant sonority (or four or more pitch classes) | 16.6% | 3.6% | -78.4% | 13.0% | -21.5% |
| Bare third or sixth | 21.1% | 21.4% | +1.5% | 32.7% | +55.0% |
| Bare fifth or fourth | 7.0% | 23.9% | +242.6% | 16.5% | +136.7% |
| Two pitch classes, dissonant | 1.4% | 0.6% | -58.9% | 2.2% | +57.8% |
| One pitch class (unison or octaves) | 3.6% | 7.0% | +95.7% | 6.3% | +75.9% |
| Complete triad, share of the time 3 or more voices sound | 58.1% | 47.4% | -18.4% | 37.7% | -35.0% |
| Root position, share of triad time | 73.4% | 62.4% | -14.9% | 59.9% | -18.4% |
| First inversion, share of triad time | 23.0% | 35.7% | +55.2% | 32.7% | +42.2% |
| Six-four, share of triad time | 3.7% | 1.9% | -48.0% | 7.4% | +103.9% |
| Major, share of triad time | 55.6% | 51.0% | -8.2% | 52.4% | -5.7% |
| Diminished, share of triad time | 4.4% | 0.2% | -96.1% | 0.7% | -83.4% |
| Root doubled (4 or more voices, share of triad time) | 65.7% | 47.2% | -28.2% | 36.2% | -44.9% |
| Fifth doubled | 17.3% | 20.0% | +15.7% | 28.0% | +62.4% |
| Third doubled | 17.0% | 32.8% | +93.2% | 35.7% | +110.3% |
| Root moves by a fifth or fourth (share of root changes) | 46.2% | 18.6% | -59.9% | 23.2% | -49.8% |
| Root moves by a step | 16.5% | 38.0% | +130.6% | 20.2% | +22.5% |
| Root moves by a third | 29.8% | 31.2% | +4.9% | 50.5% | +69.8% |
| A dissonant sonority goes next to a complete triad | 75.5% | 53.3% | -29.4% | 47.5% | -37.1% |

## Chordal blocks (runs of complete triads of at least a breve)

| Figure | Palestrina | By rhythm figure first | deviation | By length pitch together | deviation |
|---|---|---|---|---|---|
| Strict blocks, share of sounding time | 18.6% | 7.9% | -57.7% | 4.6% | -75.1% |
| Tolerant blocks (a crotchet's interruption bridged), share of sounding time | 31.7% | 27.7% | -12.7% | 10.0% | -68.4% |
| Strict blocks per movement | 5.74 | 3.13 | -45.4% | 2.14 | -62.7% |
| Strict block, median length in crotchets | 10 | 9 | -10.0% | 8 | -20.0% |

## The opening and the close

| Figure | Palestrina | By rhythm figure first | deviation | By length pitch together | deviation |
|---|---|---|---|---|---|
| First complete triad, crotchets from the first note (median) | 24 | 0 | -100.0% | 7 | -70.8% |
| The first sonority holds one pitch class | 77.4% | 0.4% | -99.4% | 8.8% | -88.6% |
| Complete triad, share of sounding time in the first tenth | 31.3% | 42.3% | +35.1% | 29.5% | -5.9% |
| Complete triad, share of sounding time in the last tenth | 62.4% | 36.2% | -42.1% | 34.1% | -45.3% |

## Sections (a voice active if it sounds within one bar either side)

| Figure | Palestrina | By rhythm figure first | deviation | By length pitch together | deviation |
|---|---|---|---|---|---|
| Full ensemble, share of time | 86.3% | 100.0% | +15.9% | 93.6% | +8.5% |
| One voice resting | 9.4% | 0.0% | -99.9% | 4.8% | -49.0% |
| Two or more voices resting | 4.3% | 0.0% | -100.0% | 1.6% | -63.7% |
| Reduced sections of 2 bars or more, per movement | 1.14 | 0 | -100.0% | 0.1 | -91.1% |
| Reduced section, median length in crotchets | 21 | – | – | 16 | -23.8% |
| Consecutive reduced sections with a different set of voices | 81.6% | – | – | 100.0% | +22.5% |
| Who rests: the top voice, share of resting appearances | 20.2% | – | – | 27.6% | +36.6% |
| Who rests: an inner voice | 38.1% | – | – | 55.2% | +44.7% |
| Who rests: the bottom voice | 41.7% | – | – | 17.2% | -58.6% |

## Moment by moment

| Figure | Palestrina | By rhythm figure first | deviation | By length pitch together | deviation |
|---|---|---|---|---|---|
| Four voices sounding, share of time | 49.2% | 73.4% | +49.4% | 59.2% | +20.5% |
| Three voices sounding | 37.6% | 11.3% | -70.0% | 18.5% | -50.7% |
| Two voices sounding | 11.4% | 4.5% | -60.5% | 21.3% | +87.0% |
| One voice sounding | 1.8% | 3.0% | +65.9% | 0.9% | -48.4% |
| No voice sounding | 0.1% | 7.9% | +7734.7% | 0.0% | -100.0% |
| Share of a line's time spent resting, all lines | 16.5% | 15.1% | -8.4% | 16.0% | -3.3% |
| The top voice | 14.8% | 15.8% | +6.3% | 12.6% | -15.1% |
| The inner voices | 13.9% | 16.0% | +14.7% | 16.0% | +14.7% |
| The bottom voice | 23.5% | 12.9% | -45.1% | 19.4% | -17.2% |


## After the refit of C156 second amendment (the same day)

The same 480 seeds were composed again after the old-sample figures were refitted (evasion 58% to 63%, the seam rest rate 0.27 to 0.192, rotation 0.73 to 0.838, the evasion kinds to the corpus counts). Pieces written: first technique 231 of 240 before, 232 after; second technique 238 before, 237 after. No figure of the tables above moved by more than 0.8 of a percentage point (complete triads, first technique: 43.6% before, 43.8% after; four voices sounding: 73.4% before, 74.1% after). The tables above therefore stand for the program as it is after the refit.
