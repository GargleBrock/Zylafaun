# Synthetic-top-line and phrase-contour measurement commission: the relay of the highest sounding voice, its hand-offs, and their relation to imitation entries

**Written 2026-08-20 in the counterpoint thread (Zylafaun-ctp) under the
user's order of the same day ("If this is verified data from the corpus,
then I think we'd want it in the corpus record. Yes."), during the
lines-first design discussion (ISS-138, rulings C61/C62). The measurements
below were RUN that day in the counterpoint session as post-passes over the
analyzer's existing `Results\` files, with two perl scripts now placed in
`Tools\PalestrinaCorpus\` (`phrase-contour-classes.pl`,
`synthetic-top-line.pl`). RECORDING BELONGS TO THE PALESTRINA-STATISTICS
THREAD** (folder `E:\ZylaphonX\Zylafaun-palestrina`, branch
`wip/palestrina-statistics`): that thread reproduces the numbers with its
own run, applies the verification steps in §5, and writes them into
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` (proposed homes: §3.6 phrase
contour classes, §8.4 the synthetic top line, §9.3 arrivals against
imitation entries — the thread's numbering decision) plus CSVs in
`Tools\PalestrinaCorpus\Results\`. The numbers reach the counterpoint tree
at the next merge. Measure and record only; wire nothing into the engine.

**Setup.** Both scripts read only `Results\notes.csv` (File, Voice, Rank,
Position, OnTick, DurTicks, Pitch, Name, Measure, Beat, PhraseIndex,
ScoreIndex; 192 ticks per quarter), `Results\positional_entries.csv` (the
Imitative and MovementOpening flags per entry) and
`Results\imitation_entries.csv` (File, Voice, Rank, Tick, ..., Cluster).
No score is re-read. **Voice identity is File + Rank**, never File +
Voice-name (the ISS-162 lesson: tenor/tenor and calto/calto pairs
abound; keyed by name, the first pass collapsed 7,836 internal phrases —
keyed by rank the phrase counts match the analyzer's by-position rows
exactly, 9,121 / 26,537 / 9,368 = 45,026). The perl on this machine is
Git for Windows' (`C:\Program Files\Git\usr\bin\perl.exe`, perl 5.42): it
is `perl` inside Git Bash but NOT on the PowerShell PATH, so from
PowerShell call it by that full path (`& 'C:\Program Files\Git\usr\bin\perl.exe' .\synthetic-top-line.pl`).
The scripts locate `Results\` relative to their own folder and run in
about three and ten seconds respectively; the second writes
`Results\arriving_above_points.csv`.

## 1. Definitions

**Phrase contour classes** (script 1). A phrase is the analyzer's
rest-delimited line (notes sharing File, Rank, PhraseIndex), four or more
notes. Let p0 be its first pitch, pL its last, M its highest. Class:
- **arch** — p0 < M and pL < M (rises, then falls);
- **falls-from-first** — p0 = M (starts at its peak);
- **rises-to-last** — pL = M, p0 < M (ends at its peak);
- **level-ends** — p0 = pL = M.
Peak position is reported BOTH as a share of elapsed time (first peak
onset against the span first-onset..last-onset) and by note index
(ordinal / (count − 1)) — the §3.4 distinction. Rise = M − p0, fall =
M − pL, in semitones. Direction changes are counted over the non-repeat
moves. Groups: all phrases; by voice position (outer-top / internal /
outer-bottom); MOVEMENT-OPENING entries (positional_entries
MovementOpening = True), with and without Imitative = True; imitative
entries anywhere; non-imitative phrases.

**Synthetic top line** (script 2). At every instant of a movement the
highest sounding pitch among all sounding voices, held notes counting.
Its OWNER is the voice (rank) supplying that pitch. A TRADE is an instant
at which the owner changes with no silence between. **Tie rule (his rule
1, 2026-08-20):** when a voice attacks the very pitch another voice is
holding as the top, the NEW ATTACK takes the top (a unison transfer);
otherwise the voice already holding the top keeps it; two simultaneous
attacks on the same top pitch go to the higher-ranked voice. A TENURE is
one voice's unbroken hold of the top (ended by a trade or by silence).
The synthetic line's NOTES are the maximal spans of one note owning the
top; its intervals are measured between consecutive notes, separately AT
trades and WITHIN tenures.

**Trade kinds**, by what happens at the trade instant, old owner r1, new
owner r2:
- **A** — r2 attacks ABOVE r1, which is still sounding (held);
- **B** — r2 attacks as r1 falls silent at that instant;
- **C** — both attack; r2's new note is higher;
- **C0** — both attack the same pitch; r2 wins the tie;
- **D** — r2 attacks the SAME pitch r1 is holding (unison transfer, rule 1);
- **E1** — no new attack: r1 falls silent and the next-highest held voice inherits;
- **E2** — no new attack: r1 attacks a lower note beneath the held r2.
"A new voice ARRIVING ABOVE" = kinds A, C, D, C0 (r2 attacks and takes the
top). Kind B is the old top voice LEAVING and is reported but excluded
from arrivals (see §3: its entry rate equals the base rate).

**Imitation entry** = a row of `imitation_entries.csv` whose cluster has
two or more members (singletons are entries that matched nothing). Entry
START = its tick; entry HEAD = its first four notes in that voice. **The
detector's labels are a LOWER BOUND on entries** (it requires the first
four intervals to match within a semitone inside its window; bar 3 of
*Sicut cervus*, the Countertenor's answer, is unlabeled because one
interval differs by two semitones) — the phrase-start column is the upper
envelope.

## 2. The battery

**(a) Contour classes** — the table of §1 groups × {class shares, peak
position both ways, share of peaks in the first and last tenth, rise and
fall medians and means (all phrases and arches only, share with fall >
rise), ends lower/higher/same, first move up/down, direction changes per
phrase and per 10 notes}.

**(b) Ownership** — share of top-line sounding time by rank (0 = highest
mean pitch); share NOT rank 0; per movement: distinct owners, rank-0
share, largest owner's share; share of movements where one voice holds
the top ≥ 90 / 75 / 50 %. Pooled and by voice count 3–8 (the eight-voice
movements are the double-choir proxy — the corpus carries no choir labels).

**(c) Trades** — count; share of synthetic-note boundaries; per movement
(median, mean); per 100 semibreves of sounding top line; tenure length in
quarters and in synthetic notes (median, mean, buckets: under a quarter /
to under a minim / to under a semibreve / to under a breve / to under two
breves / two breves or more).

**(d) Mechanism** — shares of kinds A, B, C, C0, D, E1, E2; and the phrase
relation at the trade: new owner begins a phrase / old owner ends its
phrase / both / neither.

**(e) Intervals** — the synthetic line's interval class (unison, step,
third, fourth, tritone, fifth, sixth, seventh, octave, beyond) and
direction AT trades, per kind, and WITHIN tenures.

**(f) Arrivals against imitation** — per kind: share whose new-owner
attack is an imitation-entry START, within an entry HEAD, a phrase start;
base rates over all attacks (entry start, entry head). The CONVERSE: of
all imitative entries, the share owning the top at their first note /
within their first four notes / within a breve / at any note of the entry
phrase; by the entering voice's rank (0, 1, 2, 3+); and how a first-note
arrival is achieved (both attack / above the held old owner / unison
transfer / first sound of the movement / old owner rests / after a
general pause).

**(g) The located points** — one row per arrival: File, Measure, Beat,
Tick, entering voice, new and old rank, kind, interval class, delta,
entry-start flag, entry-head flag, phrase-start flag →
`Results\arriving_above_points.csv`.

## 3. Provisional results (counterpoint session, 2026-08-20; to be reproduced)

**(a) Contour.** 45,026 phrases: arch 67.0%, falls-from-first 21.5%,
rises-to-last 8.3%, level-ends 3.2%; peak median 0.286 of elapsed time
(0.280 by note index), 29.8% of peaks in the first tenth; rise median 3,
fall median 5 semitones; ends lower 49.9%; first move up 52.1%; direction
changes median 4. Outer-top 9,121: arch 71.1%; internal 26,537: 66.9%;
outer-bottom 9,368: 63.5% (fall median 7). **Movement-opening imitative
entries (4,373): arch 76.6%, falls-from-first 12.7%, rises-to-last 8.3%;
peak median 0.400; first move UP 60.8%; rise median 5, fall median 5;
ends lower 41.4% / higher 32.4% / same 26.2%; direction changes median
6.** Imitative entries anywhere (26,487) match the general run (arch
68.9%, peak 0.280); non-imitative 64.4%.

**(b) Ownership.** Rank 0 holds the top 76.1% of sounding time, rank 1
17.4%, rank 2 5.1%, ranks 3+ 1.3% → NOT rank 0: 23.9%. Per movement:
median 3 owners; rank-0 median share 79.7%; one voice ≥ 90% in 12.6% of
movements, ≥ 75% in 66.9%, ≥ 50% in 94.9%. By voice count — not-rank-0 /
trades per 100 semibreves (median) / rank-0 median share / one voice ≥ 75%:
3 voices (75) 20.9% / 20.7 / 82.1% / 72.0%; 4 (499) 20.9% / 20.0 / 81.5% /
75.8%; 5 (477) 21.8% / 20.0 / 80.1% / 71.9%; 6 (215) 30.1% / 23.9 / 73.6%
/ 48.4%; 8 (47) **51.5% / 32.2 / 48.2% / 2.1%** (rank 0 48.5% + rank 1
39.9%: the two choirs' cantus parts relaying).

**(c) Trades (first tie rule, incumbent keeps a unison): 26,745** — 15.1%
of synthetic-note boundaries; median 17 per movement; 21 per 100
semibreves; tenure median 10 quarters / 4 notes; 22% of tenures under a
semibreve, 39% two breves or more. **Under his rule 1: 29,611 trades**, of
which 26,935 (91.0%) have the new owner attacking at the trade instant.

**(d) Mechanism (rule 1 in force, n = 29,611):** C 32.5%, A 18.9%, B
18.5%, D 15.7%, C0 5.4%, E1 4.7%, E2 4.3%. Phrase relation (first tie
rule, n = 26,745): new owner begins a phrase 34.9%, old owner ends its
phrase 29.5%, both 1.4%, neither 34.2%.

**(e) Intervals.** Within tenures: step 72.9%, repeat 12.9%, third 9.7%,
fourth 3.2%, fifth 1.0%. At trades (first tie rule): step 24.7%, repeat
15.8%, third 17.8%, fourth 16.5%, fifth 10.5%, sixth 6.9%, seventh 2.7%,
octave 2.9%, beyond 1.7%; up 50.2%, down 34.0%. Per kind: A step 24.6%,
third 26.2%, fourth 18.3%, fifth 13.1%, sixth 9.8%, octave 5.9%; C step
40.7%, fourth 21.0%, third 11.6%, fifth 10.7%.

**(f) Arrivals against imitation.** Base rates: 4.0% of all 670,523
attacks are entry starts, 15.8% within an entry head. Entry start / entry
head / phrase start by kind: **A 38.9% / 45.3% / 61.4%; C 40.3% / 46.3% /
57.8%; D 23.0% / 29.6% / 39.3%; C0 14.7% / 21.9% / 22.7%; B 3.8% / 22.2% /
6.5%.** Kinds A+C+D+C0 pooled (21,468 points): entry starts 34%, entry
heads 41%. Converse (26,497 imitative entries): top at the first note
32.3%, within four notes 39.7%, within a breve 40.1%, at some note of the
entry phrase 49.7%; by entering rank — rank 0 (6,016): 92.7% / 98.2% /
99.8%; rank 1 (5,278): 38.3% / 55.6% / 79.5%; rank 2 (5,544): 11.6% /
21.6% / 38.5%; rank 3+ (9,659): 3.2% / 4.9% / 8.7%. A first-note arrival
is achieved by: both attack 48.2%; above the held old owner 25.4%; unison
transfer 12.5%; first sound of the movement 11.0%; old owner rests 2.4%;
after a general pause 0.5%.

**Composition of each kind (added the same day, answering "how serious are
the limitations"):** share of the kind's trades at which ALL sounding
voices (three or more) attack at that instant (a chordal moment) / share
where the NEW owner is rank 0 (the top voice resuming the top) / share
where the OLD owner was rank 0: **A 0.0% / 70.8% / 15.6%; C 47.8% / 64.7%
/ 17.6%; D 0.0% / 27.7% / 57.9%; C0 30.6% / 45.6% / 34.9%; B 42.4% / 8.2%
/ 84.8%; E1 0.0% / 4.5% / 89.4%; E2 0.0% / 29.3% / 54.1%.** Reading: two
thirds of the A and C arrivals are the TOP VOICE itself re-entering above
the voice that held the top meanwhile; the lower-voice takeover signature
is D (72% lower voice, onto the top voice's held pitch) and the remaining
third of A and C. About half of kind C sits in chordal moments; kind A
(no chordal cases) shows the same entry and phrase-start rates, so the
entry relation does not rest on them.

## 4. What the numbers say (for the design session; the stats thread need not restate)

The synthetic soprano is a RELAY: one voice holds the top for a median of
two and a half semibreves (four notes), then hands off — about once every
five semibreves; two thirds of hand-offs are crossings with both voices
sounding, one third the top voice resting; two thirds sit on a phrase
boundary of one of the two voices; the hand-off is heard as a leap more
often than not, upward half the time. Arrivals above are imitation
entries a third of the time (eight to ten times chance) and phrase
beginnings more than half the time; whether an entry is HEARD arriving
above is set by which voice enters. Opening imitative lines are arches
three times in four, open upward, peak near 0.40, and rise and fall the
same distance; the general run of phrases rises fast (3 semitones), peaks
at 0.29, and falls long (5), with 30% starting at their peak.

## 5. Verification owed before recording

1. Reproduce both scripts' counts from a fresh run in the stats tree
   (phrase counts must equal 9,121 / 26,537 / 9,368; trades 26,745 under
   the incumbent-keeps rule and 29,611 under rule 1; arrivals 26,935).
2. Spot-check the located points against a score the thread knows:
   *Sicut cervus* — Countertenor takes the top at bar 3 beat 1 (kind C,
   a fourth up), Treble at bar 4 beat 3 (kind C, entry); Treble arrivals
   at bars 15, 26, 34, 40, 44, 49, 52, 59, 65, 71, 75 (kinds A/C, all
   entries); Countertenor unison transfers at bars 46 and 55 (kind D);
   Treble drop-outs at bars 14, 24, 40, 48, 65 (kind B).
3. VERIFIED 2026-08-20 (ctp session): the kern reader MERGES ties —
   `PalestrinaAnalysis\Kern.cs` emits one `CorpusNote` from the tie's
   opening to its close ("the note is emitted only when its final segment
   closes"), and MIDI notes are whole events — so no tie reads as an
   attack. Nothing to quantify.
4. VERIFIED 2026-08-20 (ctp session): every one of the 26,497 imitative
   entries joined to a note onset of its File + Rank (the converse table's
   n equals the entry count), so `imitation_entries.csv`'s Rank is
   `notes.csv`'s Rank.
5. Decide the thread's tie policy for the record (rule 1 is the user's
   ruling for the engine; record both counts, as §3(c) does).

## 6. LIMITATIONS

1. Imitation-entry labels are the detector's lower bound (§1); the
   phrase-start shares bracket them from above.
2. Rank is mean-pitch rank within the movement, not the part name; in
   double-choir movements ranks 0 and 1 are the two cantus parts.
3. Multi-choir structure is known only by voice count.
4. The corpus carries no tempo and no dynamics: rates are per 100
   semibreves, and the expressive half of "arsis and thesis" is
   unmeasurable here.
5. "Phrase" is the analyzer's rest-delimited line; a soggetto shorter than
   its phrase is not separated (the soggetto HEAD alone is §9.2).
6. Provisional numbers came from scratchpad passes in another thread's
   session; they stand in the record only after §5.
