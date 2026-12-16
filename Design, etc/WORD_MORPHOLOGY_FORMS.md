# WORD_MORPHOLOGY_FORMS — the per-kind form digest (Phase 0 of ISS-226 / D294)

Assembled 2026-09-06 from the accumulated descriptions and the encoded
registries, per D294: these forms are the FORM half of the word-morphology
profiles; the corpus will supply only the NUMBERS (Phase 1). Sections are one
per `MelodicSegmentKind`. Every statement is cited; nothing is invented; where
sources disagree the conflict is stated, not resolved — the conflicts are
collected at the end for his rulings.

(D297, 2026-09-07: the kind this digest calls Opening is named Initium — this
reviewed record keeps its original text; read Opening as Initium throughout.)

**Citation key.** PTIR = PsalmToneInitiumReference.md; MAML =
MelodicArchitectureAndModalLogic.md; MS1/MS2 = Gregorian_Simulation_Master_
Specification Parts 1–2; OBL = GregorianChant_Obligations.md; PC2 =
PhraseComponentsPart2.txt; AT = ArsisThesis_DimensionalDials.md; MCS =
More_on_Chant_Simulation.md; DCSE = DCSE_Further_Considerations.md; GCF =
gregorian_chant_computational_framework.md; G = Grammar.md; F =
ZylafaunMelodicGrammar_Final.md; M = "Modes other Properties.txt"; S =
StochasticChant.md; P = PhraseType_FunctionAndManner_Plan.md; C =
GregorianCentonizationCentos.md; DUCT = BuiltInModalDuctusCatalogue.cs; PTR =
PhraseTypeRegistry.cs; PPPR = PhrasePitchProfileRegistry.cs; GPC =
GenrePhraseConfiguration.cs; SP = StochasticProfile.cs; MSBR =
MelodicSegmentBehaviorRegistry.cs; MSK = MelodicSegmentKind.cs.

**Degree conventions — TWO are in use and every table below is labeled:**
- **SD (1 = finalis):** the document formulas (PC2, MS1, MS2, OBL). SD 1 is
  the final, SD 7 the subfinal, SD 5 typically the authentic tenor.
- **deg (0 = finalis):** the encoded layer and the phrase-contract windows
  (SP, MSBR, PTR, P). Named windows: Finalis (0,0); SubFinalis (−1,0);
  Confinalis (2,3); Tenor (4,5); UpperAmbitus (6,8); ModalAmbitus (−1,8);
  NonFinalis (1,8) (P § contract table; BoundaryConstraint statics).
- Ductus offsets are diatonic offsets FROM THE TARGET PITCH, not from the
  finalis (Ductus.cs § Offsets).

**What he is reviewing at this gate:** (1) each kind's stated form — correct
or corrected; (2) the per-kind functional anchors; (3) the conflicts list —
each needs his ruling or his "measure it in Phase 1"; (4) the proposed
dimension set at the end — his cut, and which dimensions are first-class
versus reported-only.

---

## GLOBAL — obligations and mechanics binding every word kind

- Interval compensation: any interval ≥ a perfect fourth obligates stepwise
  continuation (next interval ≤ 2 semitones), inversion preferred not
  required; consecutive same-direction leaps ≥ P4 forbidden; thirds carry no
  compensatory obligation (OBL § Rule 1).
- Tritone prohibition: direct F–B leap absolute; ascending stepwise traversal
  F…B forbidden unless B♭; B♭ available when B approached from above (OBL §
  Rule 2); Mode V B♭ only descending (GCF § X.C).
- Required structural visits in order: incipit pitch → Tenor → Mediant →
  Finalis; the Finalis is the sink; motion outside modal ambitus forbidden
  (OBL § Rule 4).
- Leaps max fifth/sixth; seconds default, leaps mark structural events (GCF §
  II.B laws 6–7).
- Arsis/thesis debts: an ascent owes relaxation; motion away from final/tenor
  owes return; melisma owes syllabic gathering-in at cadence; an opened
  division owes its close; a denied obligation is expressive, never a fault
  (AT § 1–2).
- Every word: TargetDegreeCount = clamp(round(Duration), floor(kind), 10);
  per-kind floors below; never emitted under its floor unless explicitly
  elided into a neighbor (F § FUNC-MIN-01).
- The mutable B-step may not open a phrase, close a phrase, anchor a cadence,
  or substitute for final or tenor; inflection never touches a word's first or
  last note (F § MOD-BSTEP-03, INFLECT-BSTEP-04).
- Mid-section words may pass through the final but not repose on it; repose is
  reserved to the terminal phrase and sanctioned internal cadences (F §
  OBL-FINAL-04).
- Formula-vs-free weight by position: high at openings, mediations,
  terminations; medium in connective interiors (F § SCORE-FORMULA-04).
- Encoded category defaults (deg; SP § ForCategory + MSBR § CreateBehavior):
  Opening start subfinal-or-0 → target tenor, bias +0.6, 2–4 notes; Sustained
  tenor→tenor, bias 0.0, 8–15 notes; Body mediant→tenor, +0.1, 3–6;
  Inflection tenor→mediant, −0.3, 3–5, internal cadence; Terminal mediant→0,
  −0.5, 3–5, forced finalis cadence; Appendage 0→0, 0.0, 4–8. Texture:
  Recitative ×0.75; Ornate = Sustained ×1.5, others +1/+2 (SP § GetNoteRange).
- Contract biases when a fine phrase type applies (deg; SP §
  WithContourContract): Ascent +0.6, Descent −0.6, Progressive +0.25,
  Recitation 0.0, Cadential −0.5, HalfCadence −0.25; Melismatic/Formulaic/
  Iterative/Metric/Virtuosic not yet consumed (Stage 3b/3c).

---

## Opening (Initium, Intonation, incipit, OpeningCell)

- FUNCTION: modal establishment — opens with characteristic intervals defining
  the mode's ethos, fixes final and ambitus, signals authentic vs plagal (PTIR
  § Identificatory function; M § Modal Establishment); the melodic on-ramp to
  the reciting tone (MS1 § Philosophy; PTIR § Intended usage); the First
  Colon's seed, establishing mode initialization, differentia target, prosodic
  template (DCSE § 1, § 4); must make modal contact — touch or clearly
  approach a mode-defining structural degree within ModeLockWindow 5; no
  first-note doctrine (F § FUNC-INIT-02, § 0.5); a wide opening posts a
  containment obligation on the rest (OBL § 1, § Rule 3).
- ENTRY: SD — psalm-tone initium one standardized sequence per mode; Introit
  initia per mode (m1 [1,4,5,5]; m2 [7,1,2,3] subfinalis start; m3 [4,5,6];
  m4 [3,4,5,6]; m5 [1,3,5] triadic; m6 [3,4,5,4]; m7 [1,5,5,6]; m8 [1,4,4])
  (MS1/MS2 § Introit Mapping; PC2 § 1). Proper opening families per mode with
  weights (m1 [1,5,5,6,5] .50 …; m5 [1,3,5,5] .80; m8 [1,4,3,2,1] .50) (MS2/
  PC2 § Proper Opening Map). deg — fine-type entries: Intonation/MetricHead/
  MelismaticIntonation SubFinalis; DeepIntonation −1..1; FinalisIntonation/
  FormulaicInitium/MetricOpening Finalis; Exclamatory UpperAmbitus;
  DirectRecitation Tenor (P § contract table). Plagal incipits often ascend
  from the cofinal; authentic descend from the reciting tone or leap up from
  the final (PTIR § Ethos).
- BEHAVIOR: stepwise or small leaps predominate; complexity avoided (PTIR §
  Melodic economy); drawn from shared mode-specific stock (PTIR §
  Centonization); ascent is graded, net-upward with local slack, not a
  staircase; a bridging pickup of n preparatory pitches, n from syllables/
  density, NOT a fixed count; leap-vs-fill ≈ f(gap, budget), the intonation's
  leap is the licensed one — it lands on the tenor (P § Stage 3a). CONFLICT
  C1: fixed formulaic array (PC2/OBL) vs indeterminate stabilization state
  (min 3, cap 12 neumes, CV threshold 0.90) (MCS § 2, 8.2).
- EXIT: the tenor — all nine Initial fine types target Tenor (P § contract
  table); tenor gravity activates immediately after the last opening note
  (MS2 § Implementation Rules 2).
- SHAPE: predominantly ascending; named shapes include triadic, iterative
  fifth, plagal arch, subfinalis dip (PC2 § 1, § II); Exclamatory is the one
  descending opening (UpperAmbitus → Tenor) (P § contract table).
- LENGTH/TEXTURE: formulaic arrays 3–5 notes; floors Opening 3, Initium 3 (F §
  FUNC-MIN-01); encoded base 2–4 notes, the 2-note draw = the rare direct
  fifth (SP § GetNoteRange); notes ~1.2× base duration (GCF § VI.B).
- OBLIGATIONS: psalm-tone formula forced for Verse objects, weighted family
  selection for Proper objects (MS2/PC2 § Object Gating); Office initium first
  verse only vs Introit every verse (MS1 § Psalmody Variance; PC2 § 1);
  subtonic avoidance in the opening window (G § 5D); may not open on the
  B-step (F § MOD-BSTEP-03); on failure regenerate opening before downstream
  (F § FUNC-INIT-02).
- MODE-DEPENDENCE: characteristic opening intervals and ethos per mode (M/PTIR
  § Characteristic intervals — m1 D–F or D–A; m3 E–G or E–C with the E–F
  semitone; m5 F–A or F–C, tritone avoided; m7 G–B or G–D; plagals from the
  cofinal); per-mode cento opening formulas ([C] per-mode tables); psalm-tone
  initium tables (MS1 § Psalmody; PTIR § Table) — see CONFLICT C2 on their
  disagreements. ENCODED: per-mode initium ductus entries, source-attested
  office rows locked non-expandable (DUCT § initium families).

## HighOpening (VerseInitium)

- FUNCTION: opens the Gradual/Alleluia verse, which sits higher than the
  respond (MS2/PC2 § Gradual Verse Formulae).
- ENTRY: SD — gradual verse initium m1 [1,5,5,6,5]; m2 [7,1,2,1]; Alleluia
  verse begins with a centonized verse-initium in the high register (MS2/PC2 §
  F, § III.2). ENCODED (deg): start pinned +2 above finalis; ascent bias 0.45
  (MSBR § HighOpening).
- OBLIGATIONS: entered through the RegisterShift — Ambitus.Max raised (e.g. SD
  4 → 6), tenor gravity moved from lower to upper tenor (PC2 § IV Register
  Gating).
- LENGTH/TEXTURE: floor VerseInitium 2 (F § FUNC-MIN-01).
- MODE-DEPENDENCE: sequences per mode; m1/m2 given ([C]; MS2 § F). No
  HighOpening-specific ductus family exists (DUCT).

## Tenor (reciting tone, tuba, recitation)

- FUNCTION: text declaimed on the reciting tone; the medial center of gravity
  (OBL § 2.1, § 6); maximum information density with minimal melodic energy
  (MAML § Recitative Logic); the temporal spine — isometric flow (DCSE § 3);
  must assert the tenor as a prolongational axis, not merely pass near it (F §
  FUNC-TENOR-03).
- ENTRY: at the tenor, after the opening's ascent; the tenor is an enumerated
  per-mode constant: m1 A, m2 F, m3 C, m4 A, m5 C, m6 A, m7 D, m8 C (OBL §
  2.2; MAML § Octoechos) — see CONFLICT C4.
- BEHAVIOR: monotone or near-monotone; repercussio = repeated return to the
  tenor as a frequency weight, not a structural pitch (OBL § 2.1); inflected
  recitation = neighbor figures returning to the tenor (PTIR § Basic
  recitation); allowed forms Tenor–Tenor, Tenor–Neighbor–Tenor,
  Approach–Tenor–Tenor, Tenor–Neighbor–Resolution; MinTenorOccurrences 2 (F §
  FUNC-TENOR-03); the five-note double-turn hover (A–G–A–B♭–A shape) is
  licensed ON the reciting tone only, exact-degree (F § CONTOUR-CIRC-01);
  tenor gravity ramps down near the cadence (F § SCORE-TENOR-02).
- EXIT: first recitation runs into the Mediatio, second into the Terminatio
  (OBL § 6); fine types: StableRecitation → NonFinalis, DirectRecitation/
  FormulaicRecitation → Tenor (P § contract table).
- SHAPE: level plateau with subtle inflection (DCSE § 3; PTIR §
  Recitation-hold); in authentic modes a recitation must not overshoot below
  the final by leap — gap-fill corrective; the stepwise cadential dip to the
  subfinal is idiomatic, not an overshoot; rule self-disables in plagal modes
  (F § FUNC-FLOOR-01).
- LENGTH/TEXTURE: length rides the text (OBL § 6); floor Tenor 3 (F §
  FUNC-MIN-01); encoded base 8–15 notes, Ornate ×1.5 (SP § GetNoteRange);
  strictly syllabic in Credo-type recitation, NPS 1:1 (PC2 § 3).
- OBLIGATIONS: required graph visit before the Mediant (OBL § Rule 4); B-step
  may not substitute for the tenor (F § MOD-BSTEP-03).
- MODE-DEPENDENCE: per-mode tenor table (above); tonus peregrinus has two
  reciting tones switching at the flex (GCF § II.A, X.A); plagal verses may
  recite on the finalis (GCF § V.E); per-mode recitation centos with flexes
  ([C] R-tables). ENCODED: tenor ductus identical shape in all modes —
  recitation_repetition [0,0,0] attested + flex_and_return [0,−1,0,0], both
  expandable, demonstrably consumed in production (DUCT § TenorRecitation).

## Body (Respond, Corpus, MedialCell, StrophicModule)

- FUNCTION: the respond/corpus — choral, lower-register half of the
  responsorial pair; a modal bridge; strophic modules are the iterated theme
  units of Ordinary genres (module B often the theme transposed to the fifth)
  (MS2/PC2 § Responsorial, § Ordinary; MAML § Responsorial Dependency);
  interior zones allow more invention — formula weight medium (F §
  SCORE-FORMULA-04).
- ENTRY/REGISTER: lower or mid register, focused on the finalis and lower
  tenor (MS2/PC2 § Responsorial I); SD respond families per mode (m1
  [1,2,3,2,1], [1,4,3,2]; m2 [1,7,6,1], [1,3,2,1]) (MS2/PC2 § families);
  ENCODED start mediant (deg; SP § Body).
- BEHAVIOR: syllabic/neumatic opening becoming melismatic; centonized from
  register-specific families, never free-composed (MS2/PC2 § Responsorial I);
  semi-ornate: neighbor-tone decoration of structural anchors without moving
  the modal center, 2–4 notes per syllable (MAML § Semi-Ornate Logic); the
  melismatic toggle alternates textual state and injected-fragment state (PC2
  § 5); weighted ambitus contracts over the phrase even where absolute ambitus
  stays wide (MCS § 3); medial expansion precedes terminal compression in
  longer chants (OBL § 3.2).
- EXIT: ENCODED target tenor (SP § Body); Introit corpus must end on the
  finalis — genre-level, the phrase's own close (PC2 § 1).
- LENGTH/TEXTURE: respond corpus ≈ 2:1 notes per syllable; offertory body up
  to 10:1 (MS2/PC2); encoded base 3–6 (SP).
- OBLIGATIONS: stay inside the mode's ambitus (PC2 § 1); Mode 2 span within a
  sixth above / third below the final (PC2 § 3).
- MODE-DEPENDENCE: families per mode and register; tract medial cells m2/m8
  (MS1 § Tract); Ordinary modules per Mass cycle (MS1 § Ordinary). ENCODED:
  phrase-body ductus identical across modes — tenor_field [0,0,0] and the two
  neighbor fields (DUCT § PhraseBodyFamilies).

## WideBody (VerseCorpus)

- FUNCTION: the soloist's verse — a virtuosic expansion of the respond's
  structural pitches; the plagal mode often behaves authentic in the verse
  (MAML § Responsorial Dependency; MS2/PC2 § Responsorial intro).
- ENTRY/REGISTER: upper tenor focus, often touching the octave; entered only
  through the RegisterShift (MS2/PC2 § Responsorial I, § IV).
- BEHAVIOR/SHAPE: highly melismatic; SD families m1 [5,8,7,5,6,5] "peak",
  [5,4,3,5,4,3,2,1] "grand descent"; m2 [1,4,5,4,3], [3,5,4,2,3,1]; internal
  climax m1 [5,8,9,8,7,8,5] (MS2/PC2 § families, § F).
- LENGTH/TEXTURE: gradual NPS 15:1–40:1, alleluia 10:1+ (MS1 § Genre
  Component Mapping); may exceed normal ambitus by a third (GCF § X.E).
  ENCODED: body base 3–6 with neutralized bias 0.0 (MSBR § WideBody) — the
  encoded constants do not carry the described register or density.
- MODE-DEPENDENCE: families per mode (MS2/PC2).

## Flexa

- FUNCTION: minor release of tension during recitation; breath point at a
  textual colon in long verses; not a cadence (MAML § Recitative Logic; PTIR §
  Flex formulas; MS2/PC2 § E; GCF § VI.B).
- ENTRY: departs from the reciting tone (PTIR § Flex; PC2 § E).
- BEHAVIOR/EXIT/SHAPE: PTIR gives return patterns (simple A–G–A; extended
  A–G–F–G–A; rare melodic C–D–C–B–A–B–C) — MS2/PC2 give drop-only [n,−2] or
  [n,−3] (CONFLICT C5); drop size by mode group: modes 1/4/6/7 a major second,
  modes 2/3/5/8 a minor third (MS2/PC2 § E) — PTIR's mode-3 whole-step flex
  contradicts the grouping (CONFLICT C5). ENCODED: closing anchor TenorMinusOne
  — "the one Inflection kind whose closing degree is specified by tradition";
  descent bias −0.45; ductus simple_lower_inflection [0,−1] and
  lower_inflection_and_return [0,−1,0], both attested (MSBR § Flexa; DUCT §
  FlexFamilies) — the encoded pool holds BOTH the drop and the return.
- LENGTH/TEXTURE: two-element formula (PC2 § E); floor Flexa 2 (F §
  FUNC-MIN-01); encoded inflection base 3–5 (SP).
- OBLIGATIONS: optional; tonus peregrinus switches tenors at the flex (MS1 §
  Genre Mapping; GCF § X.A); demotion rule when not the phrase's principal
  division (MSBR § ForRoleAdjusted).

## Mediatio (Mediant, medial cadence)

- FUNCTION: the half-cadence at the verse midpoint — suspended expectation,
  ending on a note that is neither final nor dominant (PTIR § Cadence
  hierarchy); an interior articulation to a sanctioned intermediate degree,
  never a false close on the final — mediation and termination are distinct
  events (F § FUNC-MED-04); a fixed checkpoint preserving modal integrity
  (DCSE § 5).
- ENTRY: from tenor recitation; triggered by a comma in prose genres (OBL § 6;
  PC2 § 2.A). ENCODED entry tenor (SP § Inflection).
- BEHAVIOR: often oscillating turns around the tenor (office sequences like m1
  [5,5,5,6,5]) (MS1 § Psalmody); deceleration on approach (DCSE § 3); formula
  weight high (F § SCORE-FORMULA-04).
- EXIT: CONFLICT C6 — four claims: descending cadence shapes (PTIR tables);
  oscillating landings on/near the tenor (MS1 office tables); rests on
  dominant or third (GCF § V; II.B law 9); encoded stochastic target mediant
  with soft anchor Tenor (SP/MSBR); and [C]'s authored mode-2/mode-8 mediant
  formulas end on the FINALIS, which F § FUNC-MED-04 forbids. His ruling
  owed.
- LENGTH/TEXTURE: floor Mediatio 3 (F § FUNC-MIN-01); encoded 3–5 (SP).
- OBLIGATIONS: obligatory structural node (OBL § Rule 4); MustRemainInterior;
  CadenceReachabilityWindow 4; reclassify as Terminatio if terminal closure is
  genuinely required (F § FUNC-MED-04); only one Mediatio per phrase carries
  the principal medial division — others demoted (MSBR § ForRoleAdjusted);
  comma → mediatio-level cadence alignment (OBL § 7.2).
- MODE-DEPENDENCE: office and introit mediatio sequences enumerated per mode
  (MS1/MS2/PC2); per-mode cento mediant formulas ([C]); ENCODED per-mode
  mediatio ductus — upper/lower-neighbor and circumscriptive families, all
  source-attested (DUCT § mediatio lists).

## InternalMelisma

- FUNCTION: ornamental expansion inside a body — prolongation of a structural
  nucleus, "pure music" (MAML § Ornate Logic); decorative, centonized,
  mapped to accented syllables (MS1 § Domain Constraints).
- ENTRY: accented syllables only (MS2/PC2 § Assembly, § Final Phase 2).
- BEHAVIOR: injected as a predefined array on one syllable, gravity suspended
  until exhausted (MS1 § Algorithmic Model; PC2 § 5); built from mode-specific
  stock centos chained stepwise, highpoint on/near the dominant, pattern
  repetition at different pitch levels (GCF § II.B laws 11–14).
- LENGTH/TEXTURE: 5–60+ notes per syllable in the ornate state (MAML § Ornate
  Logic); melismatic (10+ notes) — text accent irrelevant at that scale (GCF §
  I.A.3). ENCODED: routed to Appendage profile 0→0, base 4–8, bias 0.0, no
  internal cadence (MSBR § InternalMelisma) — the encoded constants do not
  carry the described accent placement or density.
- OBLIGATIONS: extended melismas on theologically significant words (GCF §
  II.B law 17); melisma owes syllabic gathering-in at cadence (AT § dim. 6).
- MODE-DEPENDENCE: per-mode gradual melisma arrays (MS1 § Ornate
  Responsorial); ~20–30 standard centos per mode (GCF § IV.D).

## Preparatio

- DOCUMENTATION: none — no document describes a Preparatio word form; the
  term appears only as a rejected naming candidate (AT § 1). The kind is
  registry-defined.
- ENCODED: terminal-positioned but behaves as a transitional internal cadence
  — "its job is to lead into the next word, not to land on a closing degree";
  entry tenor (routed Inflection), descent bias −0.35, closing anchor
  explicitly None (descent bias plus the NEXT word's opening hint drive the
  close), ClosurePolicy DeferClosure, no final cadence; a Preparatio with no
  closure kind after it is "stranded" (MSBR § Preparatio; MSK §
  IsCadentialClosure).

## Termination (Terminatio, final cadence)

- FUNCTION: the full cadence — descent to the finalis, the mode's most stable
  resolution (PTIR § Cadence hierarchy; MAML § Finalization); the terminal
  phrase reaches the finalis within its terminal window; the final governs
  closure even when sounded only at the end (F § FUNC-TERM-05).
- ENTRY: on the final words, after the second recitation (OBL § 6); fine-type
  entries separate the closes by where the descent starts — Cadential
  ModalAmbitus, DirectCadence/FormulaicCadence/HalfCadence Tenor,
  FormulaClosure Finalis, DescentMelisma UpperAmbitus (P § contract table).
  ENCODED entry mediant (SP § Terminal).
- BEHAVIOR: mode-specific descent formulas (m1 A–G–F–E–D standard, F–E–D
  simple, c–a–G–F–E–D elaborate; m3 avoids B; m5 requires B♭; plagal closes
  simpler, sometimes from below — m2 C–D ascending) (GCF § V); subtonium as
  springboard for the resolution (MAML § Finalization); cadence formulas are
  degree sequences with ornament-prefix length and approach direction (S §
  3.3); ritual-weight grading: [2,1] syllabic minimal → [3,2,3,1] neumatic →
  [4,3,2,3,1,7,1] melismatic maximal (SD; MS2/PC2 § Taxonomy).
- EXIT: the finalis (or an approved genre terminal); HalfCadence lands
  Confinalis (P § contract table; F § FUNC-TERM-05).
- SHAPE: converging, predominantly descending, TerminalWindow 4 (F §
  FUNC-TERM-05); encoded bias −0.5, target 0, ForceFinalis (SP/MSBR).
- LENGTH/TEXTURE: floor Terminatio 3 (F); base 3–5 (SP); penultimate
  lengthening 1.3–1.5×, final 2.0–2.5× (GCF § IV.D.6).
- OBLIGATIONS: terminal ambitus lock to the lower tetrachord SD [1,4]; final
  gravity → ∞, tenor gravity → 0; melismatic closes pull from cadence
  datasets, never a random path (MS2/PC2 § Terminal State Switching); ends
  with no unresolved obligation (leap-heal, B-step, tritone, reachability) (F
  § FUNC-TERM-05); cadence reachability by lookahead 4, max legal approach
  interval a third; the approach re-routes, the target never moves (F §
  OBL-REACH-03, § 7); period → terminatio-level alignment (OBL § 7.2); cursus
  patterns influence formula choice (GCF § I.B).
- MODE-DEPENDENCE: 3–5 final variants per mode (GCF § VIII.A); per-mode cento
  termination formulas ([C] T-tables); offertory melodic rhyme cached and
  repeated exactly (MS1 § Domain Constraints). ENCODED: terminatio ductus is
  the ONLY family whose target is the mode FINAL, not the tenor:
  descending_stepwise [+2,+1,0], simple_upper_step [+1,0], lower_neighbor
  [−1,0] (absent in mode 2), circumscriptive [+1,−1,0]; mode 8 emits against
  G (DUCT § Terminatio families).

## ConjunctiveClosure (Differentia)

- FUNCTION: the psalm tone's variable terminal formula — a junction whose
  final pitch prepares the following antiphon's opening; a dependent variable
  forced into compliance by what follows (OBL § 2.1, § 6; DCSE § 1; MAML §
  Level 1).
- EXIT: look-ahead — select the variant ending on the next opening's pitch or
  its closest modal relative; keyed (mode, antiphon-incipit-pitch); never a
  generic smoothing formula (MS2/PC2 § Look-Ahead; OBL § 9).
- LENGTH/TEXTURE: 6–10 variants per mode (GCF § VIII.A.3); floor Differentia 3
  (F § FUNC-MIN-01); SD variant tables with frequencies per mode (m1 four
  variants .20/.35/.23/.12 …) (MS1 § Psalmody & Differentiae).
- OBLIGATIONS: mandatory in Office psalmody; last element of the psalmodic
  sequence (MS1 § Psalmody Variance; MS2 § Assembly). ENCODED: terminal
  defaults but ClosurePolicy DeferClosure — the registry's own note says
  conjunctive handling is "deferred until explicit handling is implemented"
  (MSBR § ConjunctiveClosure).

## SoftDescentClosure (VerseTermination)

- FORM: closes the gradual verse; SD m1 [5,4,3,2,1,1], m2 [3,2,1,1] —
  stepwise descents landing on a repeated finalis (MS2/PC2 § F). ENCODED:
  terminal defaults with softened descent −0.35 (MSBR § SoftDescentClosure).

## FinalisLandingClosure (FinalCell)

- FORM: closes the Tract (opening cell → medial cells → final cell); Tract
  restricted to modes 2 and 8 — hard constraint; SD final cells m2
  [3,2,4,3,2,1,1], m8 [4,3,5,4,2,1,1] (MS1 § Tract; MS2/PC2 § Checklist).
  ENCODED: opening anchor Finalis, target pinned 0, bias −0.6 (MSBR §
  FinalisLandingClosure).

## EmphaticFinalisLandingClosure (Amen)

- FORM: terminal fragment closing Hours/Mass sequences; SD Amen [2,1] or
  [1,7,1] all modes; Benedicamus ferial [1,2,1] syllabic, solemn/festal
  melismatic (m2 [1,3,2,4,3,2,1,7,1]; m5 [1,3,5,6,5,4,3,2,1]); Ite Missa Est
  per Mass cycle; thematically linked to the same cycle's Kyrie (MS2/PC2 §
  G, § I); floor Amen 2 (F § FUNC-MIN-01). ENCODED: opening anchor Finalis,
  target 0, bias −0.45 — CONFLICT C7: prose says "stronger" than
  FinalisLandingClosure but the constant is the weaker descent (MSBR; MSK).

## Cauda

- DOCUMENTATION: none of the descriptive documents names a Cauda form; the
  grammar and registries carry it.
- ENCODED/CONTRACT: entry Tenor, behavior Melismatic, target Finalis (P/PTR §
  Cauda); always last, one per phrase (MSK § Cauda); floor Cauda 4 (F §
  FUNC-MIN-01); stochastic base 4–8 vs phrase-tooltip "5–15 notes" (CONFLICT
  C10); genre pitch profiles all close Melismatic→Finalis, entries varying by
  genre (Tenor; Responsory ModalAmbitus; Gradual UpperAmbitus) (PPPR).
- OBLIGATIONS: gesture-scale mirror symmetry avoiding the final is rejected —
  final anchoring (endpoint or centre on the final, any octave) licenses the
  figure (F § CONTOUR-SYM-02).

## TerminalMelismaAppendage (Jubilus)

- FUNCTION: the Alleluia respond's wordless terminal melisma on the final
  vowel; autonomous — gravity suspended; dissolves the structural arch into
  pure melodic energy (MS1 § Domain Constraints, § Algorithmic Model; MAML §
  Ornate Logic; OBL § 7.3).
- FORM: often 30–60 notes (GCF § X.E); NPS 10:1+ (MS1); centonized from
  mode-specific clusters; drawn from the Jubilus dataset at the terminal
  phase, never a computed path (MS2/PC2 § Terminal State Switching); floor
  Jubilus 4 (F § FUNC-MIN-01). ENCODED: start and target both pinned to the
  finalis, terminal cadence weight, bias 0.0, base 4–8 (MSBR §
  TerminalMelismaAppendage) — the encoded pin to the finalis at ENTRY is not
  stated by any document (documents place it after the corpus, register
  unstated).

## CadentialExtension

- FORM: the Ordinary's appended melismatic close — final iteration only
  (Kyrie's extended last module; "Finalis Ext" optional component) (MS1 §
  Genre Mapping; MS2/PC2 § Ordinary, § Final Phase 1); drawn from its dataset
  at the terminal phase (MS2/PC2 § Terminal State Switching). ENCODED: start/
  target pinned 0, terminal cadence weight, bias 0.0, base 4–8 (MSBR §
  CadentialExtension).

## Inventio

- DOCUMENTATION: none — a deliberate free slot. ENCODED/CONTRACT: contract
  identical to Intonation (SubFinalis/Ascent/Tenor) as a customization handle
  (P § Special); word-kind constants body-routed, neutral bias, preserve
  generated ending (MSBR § Inventio); floor Inventio 3 (F § FUNC-MIN-01);
  default sequence for UndefinedChant [Inventio, MediatioInventa, Terminatio]
  (GPC).

## Transitus

- DOCUMENTATION: none beyond the connective family. ENCODED/CONTRACT: bridge
  with light transitional descent and no cadence (bias −0.15, DeferClosure)
  (MSBR § Transitus); phrase-contract Transitus is ModalAmbitus/Progressive/
  ModalAmbitus (+0.25 under the contract path — sign-opposite to the word
  kind's −0.15; the contract override replaces the kind bias when applied)
  (P § Special; SP § WithContourContract); connective interiors carry medium
  formula weight (F § SCORE-FORMULA-04).

## Unmapped fine phrase types (contract layer only, for completeness)

Exclamatory (UpperAmbitus/Descent/Tenor), Parenthetical (2..4/Formulaic/2..4),
Climactic (UpperAmbitus/Virtuosic/UpperAmbitus), HalfCadence
(Tenor/HalfCadence/Confinalis), StrophicRepeat (Finalis/Iterative/Finalis),
Transitional (ModalAmbitus/Progressive/0..4) (P § contract table).

---

## CONSUMPTION STANDING (the ISS-044 gap, restated from the code's own words)

1. The fine-phrase-type contract path is staged: Stage 3a consumes ONLY the
   behavior→bias mapping; the Entry/Target windows are registered but NOT
   applied ("Stage 3a-2/3a-3"); Melismatic/Formulaic/Iterative/Metric/
   Virtuosic behaviors return the profile unchanged ("Stage 3b/3c")
   (PhraseRealizationContract; SP § WithContourContract).
2. Ductus ObligationTags are reserved, unconsumed; every entry marked DEFERRED
   (parametric) is never registered (Ductus.cs; DUCT class doc).
3. ConjunctiveClosure's conjunctive handling is explicitly deferred (MSBR).
4. The closing-anchor property doc says anchors stay None until a later pass,
   but the registry populates them today (CONFLICT C9).
5. Two parallel phrase-profile stores exist, keyed differently:
   PhraseTypeRegistry by PhraseTypeKind, PhrasePitchProfileRegistry by
   PhraseComponentKind (PPPR § GetProfile).

## CONFLICTS FOR HIS RULING (or his "measure it in Phase 1")

C1. Opening length model: fixed formulaic array (PC2/OBL/MS2) vs
    indeterminate stabilization state, min 3 / cap 12 (MCS).
C2. The psalm-tone initium tables disagree per tone across PTIR's two tables
    and MS1's office set (e.g. mode 1: [4,5] vs F–G vs D-F-A; mode 7's tenor
    destination E vs D inside PTIR itself).
C3. Mode 2 Proper opening family weights: .45/.40/.15 vs 45/30/25 (MS2's two
    tables).
C4. Mode III tenor: B (PTIR's psalm-tone hold) vs C (every other source);
    mode VII tenor destination E (PTIR table) vs D (all else).
C5. Flexa: return-to-tenor shapes (PTIR) vs drop-only (MS2/PC2); and PTIR's
    mode-3 whole-step flex vs the mode-group minor-third assignment. The
    encoded pool holds both drop and return.
C6. Mediatio landing: descending-cadence shapes (PTIR) vs oscillating
    tenor-landings (MS1) vs dominant-or-third (GCF) vs encoded
    mediant-target/tenor-anchor split (SP/MSBR) vs [C] formulas that end on
    the finalis, which F § FUNC-MED-04 forbids.
C7. EmphaticFinalisLandingClosure: "stronger" in both prose sources, but the
    encoded bias (−0.45) is the weaker descent vs FinalisLandingClosure
    (−0.6).
C8. Opening note counts: document arrays 3–5 and grammar floor 3 vs encoded
    base 2–4 (the 2-note direct fifth deliberately licensed).
C9. Closing anchors: property doc ("stays None until stage 6c") vs registry
    populating them now.
C10. Cauda length: 4–8 (stochastic constants) vs 5–15 (phrase tooltip).
C11. Description gaps: Preparatio, Cauda, Inventio, Transitus have no
    documentary description (registry-only); WideBody's and InternalMelisma's
    encoded constants do not carry their described register/density.

## PROPOSED DIMENSION SET (from the descriptions; his cut is final)

Per word kind × mode, the profile records distributions over:

1. Note count (per texture; respecting the FUNC-MIN floors).
2. Entry window — degrees relative to the kind's FUNCTIONAL ANCHOR (D294:
   tenor for Tenor-category words, landing tone for cadential kinds, final
   elsewhere).
3. Exit window — same anchoring; conjunctive kinds (ConjunctiveClosure,
   Preparatio) carry a look-ahead relation instead of a fixed window.
4. Contour class (ascent, descent, arch, trough, level, oscillation) with
   graded bias, plus apex position and apex target degree.
5. Ambitus within the word, and register band (lower/mid vs upper — the
   Body/WideBody and Respond/Verse distinction; register-shift gating).
6. Interval-class shares, including the licensed structural leap (the
   intonation's leap to the tenor) and leap-compensation debts.
7. Repeated-note (repercussion) share.
8. Formula-vs-free weight (high at openings/mediations/terminations, medium
   interior).
9. Seam relation to the next word (conjunction; the Preparatio lead-in).
10. Mode-dependence: which of the above carry per-mode values (formula
    families, characteristic intervals) vs global values.

First-class versus reported-only per dimension: HIS call at this review.

## COVERAGE

Richly described: Opening, Tenor, Mediatio, Termination, Flexa,
ConjunctiveClosure, InternalMelisma, Body, WideBody, TerminalMelismaAppendage,
EmphaticFinalisLandingClosure, SoftDescentClosure, FinalisLandingClosure,
CadentialExtension, HighOpening. Registry-only (thin per limitation 8c):
Preparatio, Cauda, Inventio, Transitus.
