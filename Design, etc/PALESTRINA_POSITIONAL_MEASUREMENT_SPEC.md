# Positional-conditional measurement commission (C34 item 4 + ISS-139's permanent number)

**Written 2026-08-09 in the counterpoint thread (Zylafaun-ctp) under
ruling C34. EXECUTION BELONGS TO THE PALESTRINA-STATISTICS THREAD**
(folder `E:\ZylaphonX\Zylafaun-palestrina`, branch
`wip/palestrina-statistics`) — that tree holds the corpus, the analyzers
(`Tools/PalestrinaCorpus`), and the document of record
(`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md`). This spec says WHAT to
measure; the how is that thread's. Results land as a new section of
their heuristics document (plus CSVs in `Analysis\out`), and reach this
tree at the next merge. This tree's tracking issue is ISS-143.

## Why (one paragraph)

His C34 diagnosis: our tables are marginal frequencies — "we make our
choices statistically without the surrounding context that made them
meaningful." The repair's measurable half is conditioning the tables on
POSITION. The shared coordinate for every table below: position within
the INTER-CADENCE SPAN (from one suspension-cadence arrival to the
next, the §2.9 spacing units), normalized 0–1 and also bucketed as
absolute distance-to-next-arrival in quarters (0–2, 2–4, 4–8, 8+).
Reuse the existing detectors and definitions exactly (§1 phrase
definition, the §2 suspension-cadence detector, the §9 imitation-entry
detector) so the new numbers compose with the old.

## The tables

1. **Duration mix by position.** The §5 note-duration mix
   (semibreve/minim/crotchet shares, per voice group), per decile of the
   inter-cadence span. Expected use: position-conditioned figure-shape
   weights in the ctp style chooser.

2. **Syncope rate by position.** Minim syncopes per 100 notes (the §6
   definition) per decile AND per distance-to-arrival bucket. Expected
   use: the same conditioning; also the C33 overshoot gets its
   positional shape.

3. **ISS-139's permanent number — preparations sung vs rest-entered.**
   For every suspension (cadential AND body): was the preparation tone
   entered contiguously (previous note in the same voice ends exactly
   where the preparation begins, no intervening rest) or entered from a
   rest? Report the two counts overall, split cadential/body, and by
   voice group. THIS REPLACES THE C33 WEIGHT MIRROR: the ctp tree's
   `TwoNotesTied` vs `SuspensionAttack` draw weights get re-fitted from
   it and ISS-139 closes on its arrival.

4. **Rests before entries.** For every phrase entry (§1 definition),
   the length of the rest immediately before it, bucketed (≤ minim,
   semibreve, breve, longer), split: imitative entries (§9 detector)
   vs free entries. Expected use: the seam planner's rest scheduling —
   rests as entry preparation, not cadence aftermath.

5. **The overlap rate (elision) — the number that indicts our seams.**
   For every suspension-cadence arrival: (a) the time to the EARLIEST
   phrase entry in any voice within [arrival − 2 quarters, arrival + 4
   quarters] (distribution + the fraction with an entry ≤ 1 semibreve
   after arrival); (b) whether ALL voices are simultaneously silent at
   any instant within one semibreve after the arrival (the
   general-pause-after-cadence rate — expected near zero; our current
   output does it at essentially every seam).

6. **Texture density by position.** Sounding-voice count (the §8.3
   machinery) per decile of the inter-cadence span, plus at the arrival
   instant itself and one minim after. Expected use: seam-plan targets
   scaled by voice count.

7. **Crotchet-episode placement by cadence distance.** The §5.1 episode
   detector, re-binned by distance-to-next-arrival (the existing number
   is per PHRASE; the planner plans in inter-cadence spans).

## Caveats to carry on every table

- The transcriptions restrike arrivals rather than tie them (heuristics
  preamble, note 4). Tables 2 and 3 must state how restruck-vs-tied
  ambiguity was handled and how many events it touches — the ISS-139
  refit needs that error bar.
- Movements that open declamatorily (13/37) dilute early-position
  deciles for tables 1, 2, 6; report each table with and without the
  declamatory openings if the split is cheap.

## Consumers (this tree, on merge)

Table 3 → ISS-139 close + C33 mirror replaced. Tables 4, 5, 6 → the
item-1 seam planner's targets. Tables 1, 2, 7 → position-conditioned
StyleProfiles blocks (item 4's wiring half). Nothing here blocks items
1–3; they proceed on the numbers already in hand and re-tune when these
arrive.
