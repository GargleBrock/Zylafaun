# The Soggetto / Imitation Presentation Engine — implementation plan

Status: **Stage 1 BUILT 2026-08-04** under ruling C20 (Vorimitation against
the retained cantus; the C20.5 entry-space switch defaults to Form B; every
value user-settable in the studio's "Cadence & Imitation Plans" drawer per
C20.6). Implementation: `Services/Generators/Counterpoint/Imitation/
ImitationPlanning.cs` + the engine's entry rests, breath columns, pins and
per-voice abandonment. **Stage 2 (the dissolved cantus, §4 below) BUILT
2026-08-04 the same day, on his order after ruling C21** (four-voice
retained-cantus deployments dead-ended every time; Palestrina practice uses
the chant as material). The C17 generalization it rides on is the SILENT
SCAFFOLD reading (§4.1): the cantus stays the request's first fixed voice
and keeps supplying the rhythm grid, the phrase structure, the phrase-final
tones and the subjects — it stops SOUNDING (`FixedVoiceSpec.Sounding =
false`): no pair judging, no sonority participation, no side gate, no
register rank, no channel in the assembled piece. The free voices' florid
slot lists are built on the scaffold's spans, so the union grid IS the
union of the voices' planned rhythms. The retained-cantus deployment stays
a specifiable option (the drawer's "Cantus firmus sounds as a voice"
switch; default OFF per C21). This is the corpus's
Phase-1 engine 8, "Soggetto/imitation presentation engine"
(`HISTORICAL_POLYPHONY_RULES_SOURCE_AUDITED_V1.md` §IV), and the historical
finding behind it stands in RULINGS C17: strict chant-following is the
exception in the practice — chant ordinarily contributes as MATERIAL for
imitation. This engine is how that contribution enters the machinery.

## 1. Why

Every phrase today opens with all voices attacking together on the chant's
first tone and closes with all voices stopping together — block texture,
no entries, every phrase boundary a general pause. The practice the corpus
describes opens a phrase as a POINT OF IMITATION: a subject derived from
the chant phrase, stated by the voices in succession, dissolving into free
counterpoint that the cadence plan then closes. Imitation is the largest
single absence the corpus names for the mature styles (its Josquin module:
"the STYLE is gated on the imitation planner").

## 2. Corpus grounding

- §12.A (point-of-imitation engine): derive a concise soggetto from a text
  phrase, CHANT SEGMENT, solmization device, or borrowed model [R]; pairs of
  voices may enter together or in paired imitation [R]; a new phrase takes a
  new or transformed soggetto [R].
- §11.B.2: imitation may preserve only the opening contour, interval
  skeleton, or rhythmic impulse [R]. §11.B.4: imitative material overlaps
  free continuation — perceptible without becoming a discrete exposition.
- II.13.E.1–3: start from a soggetto; define transpositions through the
  MODAL/HEXACHORDAL environment, not modern key equivalence [T/R]; strict
  canon, stretto fuga, periodic entries, free imitation, paired imitation,
  and non-imitative counterpoint are separate procedures [T/R].
- §11.C.4 / §12.C.4 [G]: soggetto plan, cadence plan, and texture plan are
  interacting but independent layers — a point of imitation OPENS a phrase;
  the cadence plan CLOSES it. The two engines are the two halves of phrase
  construction.
- §IV Phase 3: entry order, delay, and exactness are to be MEASURED from
  the repertory later; V1 values are [DESIGNER] drafts.

## 3. The model

### SoggettoExtractor (service)

Input: one chant phrase (the normalized semibreve tones) and a style level.
Output: a Soggetto — the phrase's opening K sounding tones as mode DEGREES
(not pitches), plus a rhythmicization at the free voices' level (the
species vocabulary: an opening long, then halves/quarters; the corpus
allows preserving "only the opening contour" — V1 keeps exact degrees and
frees only the rhythm). K is a style value ([DESIGNER] draft: 4, range 3–6).
Deterministic in (phrase, style, seed).

### EntryPlan (data, one per phrase = one point of imitation)

    EntryPlan(
        Phrase,
        Entries: [ (Slot,
                    EntryColumn,     // when the voice enters
                    Interval,        // vs the chant statement: unison/8ve/5th/4th,
                                     // as a DIATONIC DEGREE offset in the mode
                    ToneCount) ],    // how many soggetto tones are pinned
        )

Degree-offset transposition is what the corpus means by modal/hexachordal
transposition: a fifth-answer re-sung on the mode's degrees adjusts itself
(the tonal answer) with no extra machinery, and no ficta is ever pinned.

### The planner (ImitationPlanner, a service)

Per phrase: entry order alternates registers (or enters as a pair — corpus
[R]); delays are 1–2 semibreves ([DESIGNER]); each entry pins its soggetto
tones (transposed into the voice's window) and then the voice CONTINUES
FREELY under the ordinary search until the cadence plan takes over at the
phrase's close. Deterministic in (piece, style, seed).

## 4. Stages

### Stage 1 — imitative openings against the retained cantus (Vorimitation)

The chant stays the fixed, sounding voice; only the free voices' PHRASE
OPENINGS change. At each phrase start the free voices no longer all attack
at the first column: each enters at its planned column, states its pinned
soggetto tones, and dissolves into the ordinary search.

Machinery, all engine-adjacent and bounded:
- per-phrase per-voice ENTRY OFFSETS (a voice rests until its entry column
  — resting machinery already exists at phrase gaps);
- PINNED PREFIXES (the soggetto tones as pinned candidates at the entry
  slots — the same pin/fallback mechanism the cadence plan uses; an
  unrealizable pin abandons that voice's entry, one Inspector line);
- the entry SPACE ([DESIGNER] decision 4 below):
  - **Form A — the chant leads:** free voices enter 1–2 semibreves after
    the chant phrase begins. No timing change anywhere.
  - **Form B — pre-imitation (recommended):** the first entry begins IN the
    phrase-breath measure (the silent semibreve before the phrase), so a
    voice pre-states the subject and the chant answers — the historical
    Vorimitation shape, and it uses the existing silent measure instead of
    retiming anything. The general pause stops being universal (corpus:
    points overlap cadences; today every phrase boundary is a full stop).

Interaction with C18.2/C14.4: a pinned entry is an opening, not a close —
none of the cadence-attack rules touch it; the melodic gates (chromatic
step, banned intervals) still judge the pinned tones, and a pin that a gate
refuses is abandoned (fallback), never forced.

### Stage 2 — the dissolved cantus (true paraphrase texture) — BUILT 2026-08-04

The chant phrase becomes ONLY material: every voice (no fixed carrier)
enters with the rhythmicized subject; free continuation to the planned
cadence; the next phrase is the next point.

#### 4.1 The silent-scaffold reading of C17 (as built)

The fixed-voice premise is removed by degree, not by rewrite: the cantus
remains `FixedVoices[0]` and keeps every SCAFFOLD duty — the semibreve
spans the florid slot lists are built on, the union-grid columns, the
phrase membership and cadence flags, the phrase-final tones, the chromatic
pairs, the breath bridging, the note-end clamps. What it loses is every
SOUNDING duty: `FixedVoiceSpec.Sounding = false` excludes it from
SoundingOthers (no pair judging, no whole-sonority participation), from
the cantus-side tessitura gate, from the register ranking (the
bottom-register free voice is now the texture's bass — piece-final
refusal, cadence roles, spacing allowances all follow), and from the
Search Replay trace. The assembled piece carries no cantus channel
(`MultiVoicePiece.CantusFirmus` is empty; the assembler creates no lane).

#### 4.2 The Stage 2 point of imitation (as built)

With no chant statement, the LEADER makes the first statement: entry order
still alternates registers phrase by phrase; the leader enters at the
phrase's first given note (pre-stating in the breath measure when the
C20.5 switch is on and the one-semibreve breath exists), and each follower
enters at successive entry delays with real entry rests. Transpositions
stay degree-offset through the mode's scale, now with the PRIME (offset 0)
tried first on both sides — some voice should state the subject in the
chant's own register. Verification drops the side-vs-chant and
consonance-vs-chant tests (nothing sounds there) and gains the
CROSS-ENTRY test: a planned strong-position tone must be consonant with
every earlier-planned pinned tone sounding at the same time (statements
overlap at the entry delay; a fifth-answer against the subject can strike
a strong seventh — truncate, never pin a defect). Weak tones stay the
grammar's (entered by step, judged in the search). The cadence planner
gets the same `cantusSounds` switch: the bass role is planned FIRST so
the cantizans suspension's strike-dissonance test reads the planned bass
approach tone instead of the chant's penultimate.

## 5. Tests

Extractor determinism and degree-transposition pins (D-Dorian fifth answer
adjusts diatonically); entry plans deterministic; pinned prefixes realized
or cleanly abandoned; free continuation legal after the last pinned tone;
a no-plan deployment stays byte-identical; Form B: the breath measure
carries exactly the planned entry and nothing else.

## 6. Open [DESIGNER] decisions (numbered for his ruling)

1. Subject head length K (draft 4; range 3–6) and whether V1 keeps exact
   degrees (draft yes; contour-only variants later per corpus §11.B.2).
2. Entry delays (draft: 1 semibreve between entries; a pair may enter
   together per the corpus's paired imitation).
3. Entry intervals (draft: alternate octave and fifth by register; unison
   admitted for adjacent registers).
4. Entry space: Form A (chant leads) or Form B (pre-imitation in the
   breath measure — recommended).
5. Whether Stage 1 applies to EVERY phrase or a style-set fraction
   (Palestrina profile: imitation ALTERNATES with homorhythm — draft:
   every phrase for the first audition, the alternation dial after).
