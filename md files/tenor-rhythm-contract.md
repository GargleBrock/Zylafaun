# Tenor → Rhythm: Decoupling Contract

## Scope
The tenor = the reciting tone (dominant), the sustained recitation over many syllables in psalmody and its kin. This contract governs its **rhythm** (timing / duration), which is the *primary* axis of school disagreement: the equalist↔mensuralist quarrel is fundamentally durational, and dynamics is the least-notated, least-disputed dimension because almost no one claims it from the sources. The dynamics contract (`repercussio-dynamics-contract.md`) is therefore downstream of this one. **Rhythm owns duration; dynamics owns only weight.** See §6.

Zylafaun is a generative modal playground, not a reconstruction engine. Recitation timing is generated under settings, not extracted. Two independent budgets:
- **Recitation-core timing — loose.** How the plateau syllables are spaced is the regime's business.
- **Boundary loci + cadential reach — strict.** Where the plateau ends and the cadence begins is structural. See §5.

## 1. Rhythmic anatomy of the tenor
A recitation line is not uniform; it is a flat core bracketed by measured junctions:
- **Intonation / initium (preparatio):** fixed rising formula leading up to the tenor. Measured approach. Applied per rite rule (first verse only, or every verse).
- **Recitation core:** the plateau — same-pitch puncta, possibly strophic (re-struck), rhythmically neutral and fast. Variable length: it stretches to the syllable count. Text-divorced → length is a generative parameter (tie to `PhraseLength_Spec`), not text-derived.
- **Flexa (optional):** a minor intra-core drop on long lines; a secondary articulation interrupting the plateau.
- **Mediatio:** mid-verse cadence. Accent-counted; reaches *back* a determinate number of syllables into the core (the preparatory syllables). The reach-back count is structural.
- **Terminatio + differentia:** verse-end cadence and its modal variant. Accent-counted.

The rhythmically load-bearing fact: the plateau is neutral; **the rhythm lives at the boundaries.** The cadential reach-back determines where neutral recitation ends and measured cadence begins. Wrong reach → not psalmody, under any regime.

## 2. Source reality (Volpiano)
Present (→ substrate): pitch, neume grouping, reiteration count, the *positions* of the structural junctions insofar as melodic formula reveals them.

Absent (→ NOT substrate; generated, never extracted):
- all durational information — Volpiano encodes no note lengths
- the significativae (`c`, `t`) and episemata that a mensuralist or semiologist would read as long/short
- therefore: every rhythmic value is generated. The corpus teaches *placement* of junctions and *reiteration pattern*, nothing of *timing*.

## 3. Substrate (regime-blind, computed once)
The substrate is the rhythmic **skeleton**, carrying NO durations:
- pitch, neume-group membership + position-in-group
- `rhythmic_role ∈ { intonation, core, flex, cadence_approach, cadence_point }`
- `is_reiteration`, `reiteration_index`, `reiteration_count`
- `cadence_reach : int` — syllables of approach reserved before each cadence point
- `provenance` per field (see §3a)

No IOIs, no note values, no proportional weights, no ictus, no agogic lengthening. If any appears here, a regime premise has leaked.

### 3a. Provenance caveat (carried from the dynamics contract, sharper here)
`rhythmic_role`, junction positions, and `cadence_reach` presuppose a **resolved phrase-form** (psalm-tone structure). In a generator that form is generated, so these fields are *not* cleanly Primary. Tag the skeleton `provenance = Derived` where it issues from generated form, reserving `Primary` for what is literally Volpiano-borne. Do not let the convenience of a flat "Primary substrate" hide that the rhythmic skeleton is itself an inference.

## 4. Decoupling invariant (hard constraint)
The three rhythmic methods are **pluggable timing functions over an unchanged skeleton.** Same skeleton in; three distinct timing streams out; skeleton never mutated.

    time_R : Skeleton × Context → IOI_stream   // inter-onset intervals / note values
    R ∈ { Solesmes, Semiological, Mensuralist }

The three over the *same* recitation core:
- **Solesmes (Mocquereau equalist):** notes nominally equal (indivisible *temps premier*); grouped binary/ternary by ictus; rhythm = arsis↔thesis undulation, not metrical accent; no lengthening except cadential ritardando and doubled notes. *Internal sub-option:* Pothier oratorical — drop the ictic grid, time by Latin accent/quantity (speech-rhythm). Expose as a flag of this function, not a fourth regime.
- **Semiological (Cardine):** core = *currens*, light, fast, undifferentiated, quicker than equalist; lengthening only at the cadence approach (and at signs, which Volpiano lacks → the generator must inject the broadening the absent sign would have marked).
- **Mensuralist (Vollaerts / Murray):** core puncta take determinate long/short values (~2:1); the plateau is metrically scanned, not uniform.

Generated overlay tagged `provenance = Derived`, keyed to neume position. Generator→blackboard one-way dependency holds: timing functions read skeleton, write IOI stream, mutate nothing upstream.

Forbidden failure mode: any premise (proportional value, ictic grid, equal-note assumption) baked into the skeleton. Invisible until the regime switch is flipped and the *other* regimes are found already scanned. Capability loss masked as simplification.

## 5. Tolerance budget
- **Recitation-core timing — loose.** Equal (Mocquereau) vs. speech-paced (Pothier) vs. currens-light (Cardine) vs. proportionally scanned (mensuralist): décor. The plateau reads as recitation regardless. Wide tolerance.
- **Boundary placement + cadential reach — strict.** Intonation attachment, mediant locus, terminatio locus, and `cadence_reach` are the load-bearing structure. A cadence reaching the wrong number of syllables back, or a mediant on the wrong locus, stops reading as psalmody and no timing function redeems it.

Generator rule: constrain junction placement and reach to the phrase-form (strict); leave core IOIs to the regime function (wide tolerance).

## 6. Duration ownership (seam with the dynamics contract)
Two sources of truth for note length is the bug to forbid. **The rhythm function owns duration outright.** The dynamics function consumes the IOI stream and adds only a weight envelope; it must never independently re-time a note.

Agogic case: cadential broadening is *simultaneously* a durational fact (longer) and a dynamic percept (accent). The rhythm function performs the lengthening; the dynamics function may read it and add *congruent* weight, but must not re-lengthen. The agogic accent is therefore a rhythm-owned event with a dynamics-side echo, never a dynamics-side cause.

## 7. Generative obligations (not extractions)
Recitation length, flex placement, the cadential ritardando, the intonation application rule: the generator places these under modal / phrase-form logic, `provenance = Derived`, never read from Volpiano. Determinism preserved via the stored PRNG seed.

## 8. Acceptance
- Identical skeleton, three regimes → three distinct IOI streams with **identical junction placement and identical `cadence_reach`.**
- Skeleton object bit-identical across the three runs (no regime mutated it).
- Removing the Solesmes timing function alters neither the skeleton nor the other two regimes' output.
- No proportional-value / ictic-grid / equal-note / agogic-length field present on the skeleton.
- The dynamics function, given the IOI stream, changes no note's duration (duration ownership holds).
