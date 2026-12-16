# The Classical Rhythm Catalog, mapped onto the Rhythm Studio

**Written 2026-08-23 (RHYTHM thread, branch `wip/rhythm-generator`).** The source is
`Classical_Western_Rhythm_Catalog.md` in this folder — the "Implementation-Ready Catalog
v1.0" of rhythms in Western classical music, a companion to
`Parameterized_Rhythm_Templates_Implementation.md` (v1.1). This document is the
transformation of that catalog into work on the Rhythm Studio as it stands: every entry
is placed against the studio's actual data types and given one disposition.

The catalog restates much that the v1.1 document already holds (the rhythmic modes, the
metric feet, Scotch Snap, Alla Zoppa, the dance-template names, the process list). What it
adds is (a) per-entry MATURITY, (b) the dotted families as pattern families, (c) the
accompaniment families of the Classical era, (d) explicit pickup policies, (e) a six-layer
accent model and phrase functions, (f) validation rules and unit tests, (g) an
implementation order. Sections 1–4 below are the map; section 5 is what is HIS to decide;
section 6 is the phased plan.

---

## 1. The studio's data types, literally

The catalog's five kinds (FixedCell, PatternFamily, StyleTemplate, Process,
NotationSystem) land on five things the studio already holds:

| Studio type | Where | What it is, literally |
|---|---|---|
| **Rhythm cell** (`RhythmCell`) | `Models/Resources/Rhythms/RhythmCell.cs`; shipped set in `Services/SystemRhythmCells.cs` (27 cells) | An ordered list of event lengths in normalized units (Short = 1, Long = 2, …). No meter, no accents, no unit value — the unit value is chosen when the cell is PLACED on the Cellular Rhythms line (D213). Cells are compiled-only; not authorable yet (ISS-181). |
| **Traditional rhythm** (`RhythmAsset` in `SystemTraditionalRhythms`) | `Services/SystemTraditionalRhythms.cs` (17 rhythms) | One or more whole bars with a time signature, a grid resolution per bar, attack positions, and which attacks are accented. Shown in the Traditional Rhythms tab; joined end to end into a sequence. |
| **Rhythm template** (`RhythmTemplate`) | `Services/Generators/Periodicity/RhythmTemplates.cs`; shipped set `SystemRhythmTemplates.All` (Waltz only) | A named meter (signature + units per beat + bars), strong positions, a syncopation range, ROLES (each with pattern sources — a named cell, an explicit onset list, or periodic interference — plus density range, prefer/avoid/require/forbid positions, attack-count bounds, rotation allowed), and pairwise role relations (coincide / avoid coincidence). Realized by `RhythmTemplateRealizer` with a seed into per-role onset tracks; accents today are a placeholder (2 on a strong position, else 1). |
| **Pipeline step** (`RhythmTransformStep`) | `Services/Generators/Periodicity/RhythmTransforms.cs`; the closed step table in `RhythmStudioWindow.xaml.cs` | A deterministic operation on one `Rhythm` (a list of events, each a duration and an accent). Eighteen steps today: rotate, retrograde, permute, permute-by-seed, split, merge, scale, scale-selected, repeat, repeat-to-length, truncate, keep-a-run, keep-listed-events, append-the-seed, set-accents, accent-every-Nth, rotate-accents, clear-accents. Run in order on the generator's seed rhythm; the recipe (sources + steps + constraints + seed) is saved with the asset. |
| **Generator source** (`RhythmSourceSet` / `PeriodicSourceSpec`) | `Services/Generators/Periodicity/RhythmRecipe.cs`, `PeriodicityRhythm.cs` | The seed rhythm the pipeline starts from: today, periodic clocks (periods and a span) whose strikes are unioned — the resultant, with coincidence depth as accent. |

There is no sixth type: nothing in the studio holds PITCH, and nothing holds a SEQUENCE
OF METERS inside one rhythm (the traditional sequence chains rhythms of different
meters, but a generated or drawn rhythm has one signature).

Disposition codes used below:

- **BUILT** — already in the studio as the catalog describes.
- **DATA** — goes in as data into an existing type, no new machinery.
- **STEP** — a new pipeline step (deterministic, one rhythm in, one out), same shape as the eighteen.
- **MODEL** — needs a change to a data type; the shape is HIS to decide (section 5).
- **OUT** — not this studio's scope; named where it belongs.

---

## 2. Fixed cells and pattern families (catalog §3, §4, §5, §9.1)

| Catalog entry | Disposition | Where it lands |
|---|---|---|
| `Medieval.Mode1`–`Mode6` | BUILT | the six "Rhythmic Mode" cells |
| `Foot.Iamb` … `Foot.Paeon4` (18 feet) | BUILT | the 18 metric-foot cells (Cretic ships as "Amphimacer") |
| `Figure.ScotchSnap` `[1,3]` | BUILT | the "Scotch Snap" cell |
| `Figure.AllaZoppa` `[1,2,1]`, accent on the middle | BUILT | the "Alla Zoppa" traditional rhythm (2/4, accent on position 1) |
| `Figure.Dotted` `[3,1]`, `ReverseDotted` `[1,3]`, `DoubleDotted` `[7,1]`, `ReverseDoubleDotted` `[1,7]` | DATA | four new cells. A cell is unit-free, which is exactly the catalog's "scaling is allowed." Note `ReverseDotted` `[1,3]` has the Scotch Snap's geometry; the catalog keeps both names, as §62 does for the modes and feet — ship both. |
| Aliases: Scottish Snap / Lombard / Lombardic → Scotch Snap; Cretic → Amphimacer | DATA | `SystemRhythmCells.ByName` compares exactly and ships no aliases. Add an alias table on the cell library (`ByNameOrAlias`) so the Cellular palette's search and any catalog lookup resolve them. Case-insensitive (catalog test 17). |
| `Family.AlbertiBass`, `MurkyBass`, `BrokenChord`, `Tremolo`, `RepeatedChordPulse`, `OomPah`, `WaltzBassChord`, `DrumBass` | OUT (except the Waltz) | These are identified by CHORD-TONE ORDER and REGISTER, not by onset geometry — the catalog says so itself ("chord-tone order is semantic and must not be reduced to onset geometry alone"). Their rhythm is a plain even subdivision. They belong to an accompaniment / texture layer that holds pitch roles, which the studio does not. `Family.WaltzBassChord` is the shipped Waltz template's bass + chord roles — BUILT as rhythm. |

---

## 3. Processes (catalog §6, §7, §11, §12)

The catalog's "transformation kinds" (§12) against the step table:

| Catalog | Disposition | Studio |
|---|---|---|
| Augment / Diminish / `Process.Proportion` / `Augmentation` / `Diminution` | BUILT | `scale` (rational numerator/denominator) and `scaleSelected` |
| Rotate / `Process.Rotation` | BUILT | `rotate` |
| RetrogradeDurations / `Process.Palindrome` (reflection) | BUILT | `retrograde` |
| PermuteDurations / `Process.Permutation` | BUILT | `permute`, `randomPermute` |
| SplitDuration / FuseAdjacentDurations | BUILT | `split`, `merge` |
| DeleteOptionalOnset | BUILT | `selectEvents` / `subsequence` (keep lists) — deletion is keeping the rest |
| Reaccent / `Process.CrossAccent` (accents regroup an unchanged meter) | BUILT | `setAccents`, `accentEvery`, `rotateAccents`, `clearAccents` |
| `Process.Talea` (duration sequence repeated) / `Process.Ostinato` / `Process.TaleaModern` | BUILT | `repeat`, `repeatToDuration` |
| `Process.Resultant` / `Process.Interference` / `Process.Polyrhythm` (as onset union) | BUILT | the generator's periodic clocks; catalog test 15 (periods 5 and 3, horizon 15 → `[0,3,5,6,9,10,12,15]`) is checkable against `PeriodicityRhythm` today |
| `Process.DivisiveRhythm` (span ÷ N, accent grouping) | BUILT | one clock of period span/N plus `accentEvery` |
| `Process.AdditiveRhythm` (ordered duration list) | BUILT | the Keypad / Cellular line IS an ordered duration list; as a generator seed it is the cell source |
| Displace / `Process.MetricDisplacement` | STEP | **`displace(offset)`**: the whole rhythm shifted `offset` grid positions later within its span — a rest opens at the start and the tail past the span is dropped (or, by a flag, wraps — which is `rotate`). Distinct from `rotate`, which is cyclic. |
| `Process.NonRetrogradable` (construct) | STEP | **`mirror(includeAxis)`**: the rhythm followed by its own retrograde, with or without repeating the middle event — produces a palindrome from any seed. |
| `Process.Hemiola` / `Hemiola.Cadential` / Regroup / `Process.Sesquialtera` | STEP | **`regroup(groupUnits, phase, level)`**: accents every event that FALLS ON a multiple of `groupUnits` grid positions (3×2 ↔ 2×3 over six units). `accentEvery` counts ATTACKS, not positions, so it cannot do this. The catalog's rule — "a reinterpretation of grouping and accent, not a changed time signature" — is met by leaving the meter alone. Sesquialtera as 3:2 proportion is `scale(3,2)`; as regrouping it is this step. |
| `Process.Syncopation` / TieAcrossBoundary / `SuspensiveSyncopation` (rhythm half only) | STEP | **`syncopate(strongPositions…)`**: merges the event before each named strong position with the event on it (the tie across the beat). The dissonance/resolution half is counterpoint and stays there. |
| `Process.Phase` (source, increment, schedule) | STEP | **`phase(increment, repeats)`**: the rhythm repeated `repeats` times, each repeat rotated `increment` further than the last — Reich-type phase as a written-out rhythm. |
| `Process.Phasing` (two streams at slightly different rates) | OUT | a tempo relation between two performers; it is not a rhythm on one grid. |
| `Process.Isorhythm` / `Process.Color` | OUT (rhythm half BUILT) | talea = `repeat`; COLOR is a pitch sequence and the independence of the two is a composition-level property. Belongs where pitch meets rhythm (the sketch / tree), not here. |
| `Process.Hocket`, `Process.RhythmicCanon` | OUT for the pipeline; possible later as TEMPLATE machinery | both produce several voices from one rhythm. The pipeline is one rhythm in, one out. The template realizer DOES hold several role tracks, so a canon or hocket could later be a template whose second role is derived from the first (delay, partition) — that is a MODEL change to `TemplateRole` (a "derived-from role" source kind). |
| `Process.Coloration`, `System.Mensural` | OUT | a notation system for interpreting durations; the studio's events are already absolute. Belongs to the notation window and any mensural import. |
| `Process.MetricModulation` | OUT | a tempo relation (pivot duration); playback, not rhythm data. |
| `Process.MixedMeter`, `ChangingMeter`, `AdditiveMeter`, `IrrationalMeter`, `Polymeter` | MODEL | one rhythm, one signature today. Additive meter (2+2+3) is already expressible as a METER ASSET with an additive beat map, so `AdditiveMeter` is DATA in the Meters asset, not here. Changing meter inside one rhythm needs a per-bar signature on `RhythmAsset` — section 5, item 5c. Polymeter is two rhythms in two meters sounding together — the studio has no second rhythm; OUT until it does. |
| `Process.MetricDissonance` | partly STEP | displacement dissonance = `displace`; grouping dissonance = `regroup`. The catalog's "analysis object" (which kind, against which reference meter) is analysis and is OUT for a generator. |
| `Process.DensityTransform` | MODEL/later | a target density curve along the rhythm. The generator has a flat density as a constraint bound; a curve along the span is new parameter shape. Not now. |
| `Process.DurationSerialization`, `AttackPointSerialization` | MODEL/later | an ordered duration row as a generator SOURCE (a third `PatternSourceKind` beside explicit and periodic): a row of duration classes with P/I/R/RI forms. It is the 12-tone Row Studio's domain applied to durations; the Row Studio thread should be asked before building it here. |
| `Process.Indeterminacy` | OUT | Skeleton in the catalog; no parameters given. |
| `Process.HypermetricAccent`, `CadentialAcceleration`, `CadentialLiquidation`, `SequenceRhythm`, `GroundBass` | OUT | phrase- and form-level processes acting over several bars of a piece; they belong to the tree / sketch, not to a one-rhythm studio. |

---

## 4. Style templates (catalog §8, §9, §10)

The template type exists; ONE template ships (Waltz). Each catalog template is DATA into
`RhythmTemplate` — roles with sources, preferred/required positions, relations — EXCEPT
where the catalog's defining trait has no field to land in. Those traits are the MODEL
items:

| Trait the catalog requires | Field today | Gap |
|---|---|---|
| Pickup policy per dance (Gavotte: half-bar pickup; Bourrée: one-beat; Rigaudon, Passepied: anacrusic) | none — a realization starts on the downbeat and fills whole bars | **5a** below |
| Style accent by position (Sarabande: beat 2 weighted; Mazurka: beat 2 OR 3, subtype-dependent; Polonaise: first-beat activity) | `StrongPositions` (one flat list) and the placeholder accents 2/1 | **5b** below |
| Maturity (Executable / Functional / Skeleton / CatalogOnly) and the rule that a Skeleton template "cannot claim high-fidelity generation" | none | **5d** below |
| Subtype required (Mazurka → Mazur / Kujawiak / Oberek; Hornpipe, Pastoral, Tarantella …) | none — the name is the identity | ship each subtype as its own template name ("Mazurka — Kujawiak"); "Mazurka" alone is then not offered. DATA, once 5b exists. |
| Meter families ("triple / compound", "duple or quadruple") | one exact signature per template | ship one template per concrete signature (Gigue 6/8, Gigue 12/8). DATA. |
| Tempo (slow sarabande, fast corrente) | none; the studio's tempo is the Play slider | OUT — tempo is a performance value; the template can carry a suggested tempo as a NUMBER for the help text, nothing more. |

Templates by catalog maturity, which is what decides what is worth authoring now:

- **Functional in the catalog (data can be authored from the traits given):** French
  Overture (dotted families on a slow duple), Sarabande, Gavotte, Bourrée, Minuet,
  Siciliana, Classical Minuet, Waltz (BUILT), Mazurka ×3 subtypes, Polka, March, Funeral
  March. Twelve, needing 5a and 5b for Gavotte/Bourrée and Sarabande/Mazurka to be
  themselves rather than generic duples and triples.
- **Skeleton in the catalog ("corpus still required"):** Allemande, Courante, Corrente,
  Gigue, Giga, Passepied, Rigaudon, Loure, Ciaccona, Passacaglia, Hornpipe, Pastoral,
  Musette, Polonaise ×2, Scherzo, Ländler, Galop, Tarantella, Saltarello, Spanish Bolero,
  Fandango, Seguidilla, Jota. Twenty-four. Per the catalog's own rule these may be
  REGISTERED but must not be offered as generators of that dance — see 5d.

---

## 5. What is HIS to decide (data-model shape; brought with alternatives, not settled)

**5a. Anacrusis / pickup.** A rhythm today is whole bars from the downbeat; the asset, the
strip, the display lane, the percussion line and Save all assume it. A Gavotte is not a
Gavotte without its half-bar pickup. Alternatives:
  - (i) The template realizer emits the rhythm starting INSIDE bar 1 (leading rest of
    `UnitsPerBar − pickupUnits`), the bar count grows by one, and nothing else changes —
    the pickup is a rest-then-attacks at the start of bar 1. Cheapest; the notation
    would show a bar of rests before the pickup rather than a true partial bar.
  - (ii) `RhythmAsset` gains an `AnacrusisUnits` field: the first bar is partial, and
    every consumer (lane, line, strip, Save, playback, the tree when it takes rhythms)
    learns to draw and count a partial first bar. Correct; touches every surface.
  - (iii) Both: (i) now, carrying the pickup length in the recipe so (ii) can be done
    later without re-authoring.

**5b. Style accent by position.** Today a realized attack is accent 2 on a strong position,
1 elsewhere. Alternatives:
  - (i) A per-template `AccentByPosition` table (position-in-bar → level 1..8) replacing
    the 2/1 rule — one layer, fits the strip's eight levels directly.
  - (ii) The catalog's six layers (metric, cell, style, role, phrase, performance) with
    weights — a `CombinedAccent` sum. Fuller; five of the six have nothing to feed them
    in this studio today (no phrase position, no performance), so it would be mostly
    empty fields.
  - My recommendation if asked: (i) now, named so that (ii) can replace it.

**5c. Changing meter inside one rhythm.** The traditional sequence already chains rhythms
of different meters. Whether a single generated or drawn rhythm may change meter
mid-way (a per-bar signature list on `RhythmAsset`) is a deeper change touching the
strip (one grid), the lane (one signature), Save, and the tree. Not needed by any of
the twelve Functional templates. I would file it, Low.

**5d. Maturity on a template, and what the picker shows.** Alternatives:
  - (i) Ship only templates with enough authored data to be themselves (the Functional
    twelve, once 5a/5b exist). The Skeleton names are not in the picker at all.
  - (ii) Ship every name with a maturity mark in the picker and in its tip card; a
    Skeleton template realizes as its meter's generic pattern and the card says so.
  - The catalog's own rule favours (i) or a very plain (ii). I would do (i) and keep
    the Skeleton list in this document, not in the program.

**5e. Where the accompaniment families go.** Alberti bass and the rest are pitch-role
patterns. Whether a future accompaniment layer is a Rhythm Studio tab, a sketch-side
tool, or part of the texture work is not a rhythm-studio decision; it only needs to be
filed so the names are not lost.

---

## 6. The phased plan

Each phase is independently shippable and auditable. Nothing in a later phase is
started before the earlier one is confirmed, and 5a/5b/5d are asked BEFORE phase 3.

**Phase 1 — Data into existing types (no decisions needed).**
  1a. Four dotted-family cells in `SystemRhythmCells` (§46 of v1.1 lists them; catalog
      §5.3 gives the lengths).
  1b. Cell aliases (`ByNameOrAlias`, case-insensitive) — Scottish Snap, Lombard, Lombardic,
      Cretic — and the Cellular palette's name lookup using it.
  1c. Tests from catalog §18: 1–4 (cells round-trip; inter-onset sums; the six modes; the
      snap and zoppa keep their accent), 15 (periods 5 and 3 reproduce the stated onsets
      through horizon 15), 17 (aliases).

**Phase 2 — Five new pipeline steps (no decisions needed; the step table is closed and
these are added to it the same way as the eighteen).**
  2a. `displace(offset)` — metric displacement.
  2b. `regroup(groupUnits, phase, level)` — hemiola / cross-grouping by position.
  2c. `syncopate(strongPositions)` — tie across the named beats.
  2d. `mirror(includeAxis)` — palindrome construction (non-retrogradable).
  2e. `phase(increment, repeats)` — written-out phase rhythm.
  Each with its row in the Rhythm Generator's step list, its tip card, its help-page
  entry, and a determinism test. The recipe format gains five step names; saved recipes
  stay readable.

**Phase 3 — Templates (AFTER his answers to 5a, 5b, 5d).**
  3a. Build whichever of 5a/5b he chooses.
  3b. Author the twelve Functional templates as data: French Overture, Sarabande, Gavotte,
      Bourrée, Minuet, Siciliana, Classical Minuet, Mazurka (Mazur / Kujawiak / Oberek),
      Polka, March, Funeral March — each with roles, sources (cells and explicit patterns
      from the catalog's traits), positions, relations, and pickup/accent where 5a/5b
      provide the field. Catalog tests 5, 6, 9, 10 as unit tests (Gavotte ≠ Bourrée
      pickups; Courante ≠ Corrente ids; Waltz seed; Mazurka needs a subtype).
  3c. The Rhythm Templates picker lists them; each template's tip card states its
      maturity in plain words.

**Phase 4 — Filed, not built (ISS entries at Low, per the "not now" rule), on his word:**
  4a. Changing meter inside one rhythm (5c).
  4b. Duration rows as a generator source (ask the Row Studio thread first).
  4c. Hocket / canon as template machinery (derived-from role).
  4d. Density curve along a rhythm.
  4e. The accompaniment-family layer (5e) — where it lives is not this thread's call.

**LIMITATIONS**
  - L1. Nothing here adds pitch; Alberti bass, isorhythmic color, and the like stay out of
    the Rhythm Studio by that fact alone.
  - L2. A Skeleton template cannot be made Functional by authoring from the catalog's one
    line of traits; only a corpus does that, and the corpus does not exist. The
    twenty-four Skeleton names stay as names.
  - L3. Phase 2's five steps change no existing output; a saved recipe that does not name
    them realizes as before. Phase 3's accent change (5b) DOES change the accents every
    template realization produces, the Waltz included; its stored auditions are not
    invalidated (the asset stores onsets and accents), but re-realizing the same seed
    gives different accents. Stated so it is decided, not discovered.
  - L4. The six-layer accent model and phrase functions are not built in any phase; the
    plan leaves them as the catalog describes them, for a day when the tree supplies
    phrase position.
  - L5. How often the catalog's named processes actually occur in the repertoire, and
    the parameter ranges that make a Sarabande read as one, are not measurable from
    the catalog; they are the author's judgment until a corpus is measured.
