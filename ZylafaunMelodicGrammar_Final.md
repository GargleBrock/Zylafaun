# Zylafaun Chant Melodic Grammar — Final (reconciled)


1. **Maximum interval.** Draft A (this author's earlier draft) admitted the fifth as an
   ordinary leap and kept the minor sixth / octave as live (if rare) intervals; Draft B
   rejected everything above the fifth outright. **Settled toward B.** The hard ceiling
   is the fifth; the sixth and octave are *not* in the ordinary grammar and ship behind a
   default-OFF allowance whitelist. By default the generator behaves exactly as B
   demands (rejects > P5); the knob exists only for an explicitly licensed, reviewed
   gesture. The ascending minor sixth and the boundary octave are genuine but exceptional
   idiom; default-closed is the honest setting.

2. **The fifth.** Draft A treated the fifth as freely available but requiring healing;
   Draft B restricted it to structurally privileged modal pairs and required
   stabilization. **Settled toward B, and B is musically more correct:** the bare
   perfect fifth between arbitrary degrees is not ordinary chant motion. The fifth is a
   *gated structural* interval (final↔tenor/dominant or a `ModeProfile`-approved pair) and
   must stabilize. Draft A's compensation machinery survives as the *mechanism* of that
   stabilization.

3. **Consecutive leaps.** Draft A permitted triad-outlining same-direction leaps and
   flagged a collision with the existing flat-ban tests; Draft B set its large-leap
   threshold at the fourth, which already permits stacked thirds. **The two converge.**
   Consecutive *thirds* (the modal-triad arpeggiation 0→2→4) are permitted; any chain of
   consecutive leaps is span-capped at the fifth, must land on / outline structural
   degrees, and must heal at its end; two consecutive intervals each ≥ a fourth are
   rejected unless mode/function-whitelisted. **Consequence:** the existing
   `ConsecutiveLeapRejectionTests` must be relaxed from a flat ban to this form, or they
   will reject authentic intonations. Flagged, not silently resolved.

4. **Authored material (cells/corpus).** Draft A proposed grandfathering cell interiors;
   Draft B refused grandfathering entirely. **Withdrawn in favor of B.** Grandfathering
   would create the two-tier legality the briefing's single-authority requirement (§6.1)
   forbids, and it would suppress useful signal — an authentic cell that fails a hard
   rule is evidence of a *rule* defect worth surfacing. All four sources answer to the
   same hard grammar. Source trust is expressed only as a soft scoring bonus. The one
   disciplined exception is an explicit, **reviewed** mode/function whitelist: a genuinely
   authentic pattern that trips a rule is named and admitted as a whitelisted formula —
   never granted blanket immunity.

5. **The "opens on B♭" defect / first-note doctrine.** Draft A imposed a hard
   anchor-set constraint on the incipit *head*; Draft B rejected any first-note doctrine
   and diagnosed the defect as a *mutable-B-step* problem. **Settled toward B — it is the
   more precise diagnosis.** The defect is caught by barring the mutable B-step from
   structurally exposed positions (opening, closing, cadence anchor, tenor substitute),
   not by constraining the first note in general. A chant may legitimately open on many
   degrees; the opening's job is modal *contact within a window*, with the first note not
   decisive.

6. **Repair vs. regenerate on a bad join.** Draft A preferred minimal junction repair;
   Draft B preferred regenerating the right-hand segment first, repair last.
   **Settled toward B** (regeneration yields better-formed material than a local patch),
   made seed-safe by Draft A's contribution — a **fixed** retry budget plus a
   deterministic terminal fallback, so regeneration cannot desynchronize the seeded
   stream for downstream words.

The musical framing throughout follows Porterfield's melodic-functional account of mode
as a final/tenor dyad with the final logically prior and governing closure even when
sounded only at the end (Porterfield 2014). Formulaic-zone weighting is grounded
narrowly: Lanz & Hajič (2025) show whole-melody centonisation is empirically *unlikely*,
while characteristic patterns still describe repertoire structure and segmentation
outperforms music-theoretic features at mode classification — so formulae are weighted as
*bias*, never as a generative theory of the whole line. See §12.

---

## 1. Representation

```text
Degree : int
  0  = modal finalis
  +n = n diatonic steps above the finalis
  -n = n diatonic steps below
  membership tests (is-this-the-dominant?) use degree mod 7
  interval-size tests use the UNREDUCED difference (a ninth must not collapse to a second)

Interval size  delta = next - prev ;  size = abs(delta)
  0 unison   1 step    2 third   3 fourth
  4 fifth    5 sixth   6 seventh 7 octave
  step  = size 1
  leap  = size >= 2
```

Accidental state is **not** embedded in `Degree`. The mutable B-step is governed in two
distinct layers that do not subsume one another:

```text
Degree layer      : where the mutable B-step may stand structurally  (MOD-BSTEP-03)
Inflection layer  : whether a sounded B renders B♭ or B♮             (INFLECT-BSTEP-04)
```

Word output remains a `ChantSchematic` (`Degrees`, `NoteFlags`, `AccentWeights`,
`SemitoneAdjustments`, `CentoReference`, `SegmentKind`, `Mode`, `FinalisMidi`,
`ClosurePolicy`, `EstimatedChronons`). The melody is the tree
Suite → ChantUnit → Phrase → Word.

---

## 2. Governing decisions

**2.1 Integration model — hybrid now, grammar-as-generator as the target.**
Immediate: assemble candidate material → validate the *complete* surface (every seam) →
regenerate / select-alternate / repair. Target: per-note `propose → hard-filter →
soft-score → seeded-select`, with a full-surface validation backstop retained
permanently. The backstop is non-negotiable: it is what closes the unguarded
phrase→phrase, unit→unit, and cell-splice seams (briefing §3).

**2.2 Canonical engine.** `ConstraintFilter` + `ScoringModel` + `LeapPolicy` +
`CandidateProposer` is promoted to the single grammar engine. `ObligationScorer` becomes
a thin compatibility adapter and is then removed; its hard checks are redundant with
`ConstraintFilter`, its soft obligation logic migrates into `ScoringModel` fed by
`ObligationState`/`ChantSectionObligationState`.

**2.3 Canonical modal data.** `ModeProfile` is authoritative (`Dominant`, `CoDominants`,
`PreferredDegrees`, `AvoidedDegrees`, `CadenceLibrary`, `RecitingTonePolicy`, ambitus).
`ModalContract` is regenerated as a read-only projection of `ModeProfile`, not maintained
independently.

**2.4 Authored material — no grandfathering.** Cells, cento, corpus, and stochastic
candidates all pass the same hard grammar. Source provenance buys a soft scoring bonus,
never immunity. Genuinely authentic patterns that trip a rule are admitted only through a
reviewed mode/function whitelist (§0.4).

**2.5 No first-note doctrine.** There is no first-note-on-tenor rule. A segment may begin
on the tenor when legal; the grammar's concern is whether the segment fulfils its
function (Initium, Tenor, Mediatio, Terminatio, Flexa, Cauda, …). The "opens on B♭"
defect is handled at the mutable-B-step layer (MOD-BSTEP-03), not by constraining the
opening pitch in general.

**2.6 Minimum substance is budgeted upstream.** Per-function note floors are enforced
where the target note count is assigned, not at a downstream gate — a one-note Opening
cannot be healed after the fact.

---

## 3. Hard rule layer

```yaml
Id: LEAP-MAX-01
Name: Maximum emitted interval
Category: A. Interval / leap
Scope: note | word | phrase | join
Severity: Hard
Parameters:
  OrdinaryLeapMax: 3          # third and fourth are the ordinary leaps
  StructuralLeapMax: 4        # the fifth, only under LEAP-STRUCT-02
  SixthAllowance: 0           # size 5, default OFF (whitelist only)
  OctaveAllowance: 0          # size 7, default OFF, phrase-boundary only
Statement:
  Reject every adjacency with size > 4, EXCEPT (a) size 4 under LEAP-STRUCT-02,
  (b) size 5 only if SixthAllowance>0 and whitelisted, (c) size 7 only if
  OctaveAllowance>0 at a phrase boundary. Size 6 (seventh) and size >= 8 (ninth+)
  are rejected unconditionally.
Rationale:
  Catches the observed generated sixth, seventh, ninth. Default behavior rejects
  everything above the fifth; the sixth/octave knobs ship closed.
EnforcementPoint:
  Candidate filter; word/phrase/join/cell-splice validators; full-surface backstop.
ConflictResolution:
  Regenerate the later note or segment. A cadence target never legalizes an over-ceiling approach.
ReusesExisting:
  LeapPolicy.MaxAllowedLeapSize; ConstraintFilter; CandidateProposer.GetIntervalSize.
```

```yaml
Id: LEAP-STRUCT-02
Name: Structural fifth (gated)
Category: A. Interval / leap
Scope: note | phrase | join
Severity: Hard gate + Soft preference
Parameters:
  AllowedPairs: [Final<->Tenor, Final<->Dominant, ModeProfile-approved]
  RequireStabilization: true   # repetition | neighbor | contrary stepwise recovery
Statement:
  A fifth (size 4) is legal only between structurally privileged modal degrees AND only
  if stabilized within LEAP-HEAL-03's window. A fifth between non-structural degrees is rejected.
Rationale:
  The bare fifth is not ordinary chant motion; it is the final/tenor modal pillar
  (Porterfield 2014). Stabilization prevents it from reading as a naked jump.
EnforcementPoint:
  Candidate filter; join validator; phrase validator.
ConflictResolution:
  Non-structural fifth -> reject. Structural-but-unstabilized fifth -> heal or reject.
ReusesExisting:
  ModalContract.TenorDegree; ModeProfile.Dominant; ModeProfile.CoDominants.
```

```yaml
Id: LEAP-HEAL-03
Name: Leap healing obligation
Category: A. Interval / leap
Scope: note | word | phrase | join
Severity: Hard for fourths and fifths; thirds exempt
Parameters:
  HealThreshold: 3        # fourth or larger sets the obligation
  HealWindow: 2
  RequireContraryDirection: true
  RequireStepwiseMotion: true
Statement:
  If size >= 3, set a pending obligation: within the next two emitted intervals the line
  must move stepwise in the contrary direction, UNLESS the leap lands on a cadence target
  or a stabilized tenor/final. The structural Final<->Dominant intonation/cadence gesture
  may discharge by repetition or cadential context instead of contrary step.
Rationale:
  Prevents uncompensated fourths/fifths and runaway contour.
EnforcementPoint:
  Candidate filter; ObligationState; phrase + cross-boundary validators.
ConflictResolution:
  A pending heal obligation outranks soft scoring and contour preference.
ReusesExisting:
  LeapPolicy.RequireImmediateHealing; ConstraintFilter; ObligationState.
```

```yaml
Id: LEAP-CONSEC-04
Name: Consecutive-leap discipline
Category: A. Interval / leap
Scope: word | phrase | join
Severity: Hard
Parameters:
  StackedThirdsAllowed: true        # 0->2->4 modal-triad arpeggiation
  ChainSpanCap: 4                   # cumulative size of any consecutive-leap run <= fifth
  RequireStructuralLandings: true   # chain lands on / outlines {0, mediant, dominant}
  RejectTwoLeapsEachGE: 3           # two consecutive intervals each >= a fourth -> reject
  RejectForeignTriadOutline: true   # two disjunct intervals (incl. mixed third+fifth, any
                                    # direction) arpeggiating a tertian triad off the modal
                                    # triad -> reject (ISS-051, the "angular chord outline")
Statement:
  Consecutive thirds are permitted when they outline the modal triad and the cumulative
  span <= a fifth. Any consecutive-leap chain must land on or outline structural degrees,
  is span-capped at a fifth, and must heal at its end (LEAP-HEAL-03). Two consecutive
  intervals each >= a fourth are rejected unless mode/function-whitelisted. More generally,
  ANY two consecutive disjunct intervals (each a third or larger) whose three pitch classes
  stack in thirds — a tertian triad — are rejected UNLESS that triad is the mode's own
  (final/mediant/tenor); this catches the mixed-contour arpeggio (a third up then a fifth
  down, melody-8 m6 A-C-F outlining F major in mode 1) the same-direction-thirds clause
  alone missed. Direction- and inversion-independent (it tests the pitch set).
Rationale:
  The triad arpeggiation is authentic intonation ONLY on the modal triad; a chord on any
  other root is an angular, harmonic (tonal) outline, not a modal line. Stacked large
  leaps are not permitted at all.
EnforcementPoint:
  Walker candidate filter; analyzer (MelodicGrammarAnalyzer); cell-splice seam guard; and
  the cento/corpus authored-material gate (ISS-051: a foreign-triad arpeggio in a picked
  fragment, syllabic word, or corpus word is rejected so the chain falls through to the
  grammar-clean walker — the "no grandfathering" settlement, §4).
ConflictResolution:
  Regenerate the offending second leap / re-walk the authored word. NB: relax existing
  flat-ban consecutive-leap tests to this form.
ReusesExisting:
  ModalContract.OutlinesForeignTriad / IsTriadDegree (single shared predicate);
  ConstraintFilter consecutive-leap; CandidateProposer.IsLeap/GetMotionDirection.
```

```yaml
Id: MOD-AMBITUS-01
Name: Ambitus containment
Category: C. Modal / pitch
Scope: note | word | phrase | section
Severity: Hard (band) ; Soft (edge dwelling)
Parameters:
  Floor: ModeProfile.AmbitusLow
  Ceiling: ModeProfile.AmbitusHigh
  HardOvershoot: 1     # reject more than one step beyond either bound
  EdgePenaltyZone: 1
Statement:
  Reject notes more than one step beyond the mode/genre ambitus; soft-penalize dwelling
  at the edge. Authentic vs plagal bands from ModeProfile/ModeClass.
Rationale:
  Ambitus is a primary modal identifier alongside final and tenor.
EnforcementPoint:
  Candidate filter; phrase + full-surface validators.
ConflictResolution:
  Ambitus overrides all soft melodic preference (yields only to OCTAVE allowance at a boundary).
ReusesExisting:
  ModalContract ambitus; ModeProfile.AmbitusLow/High.
```

```yaml
Id: MOD-TRITONE-02
Name: Tritone rejection
Category: C. Modal / pitch
Scope: note | join
Severity: Hard
Parameters:
  EvaluateOnRenderedPitch: true   # after inflection, because B-flat is the avoidance
Statement:
  Reject any adjacency forming a modal tritone on the rendered pitch, at every scope
  including word/phrase/unit/cell-splice joins.
Rationale:
  mi-contra-fa. The B-flat inflection (INFLECT-BSTEP-04) is the sanctioned avoidance.
EnforcementPoint:
  Evaluated post-inflection at emission; full-surface backstop on all joins.
ConflictResolution:
  Never yields; resolved by inflecting B-flat, not by admitting the tritone.
ReusesExisting:
  ModalContract.IsTritone; AccidentalInflectionPass.
```

```yaml
Id: MOD-BSTEP-03
Name: Mutable B-step structural restriction (degree layer)
Category: C. Modal / pitch
Scope: note | word | phrase | join
Severity: Hard
Parameters:
  ForbidAsPhraseOpening: true
  ForbidAsPhraseClosing: true
  ForbidAsCadenceAnchor: true
  ForbidAsTenorSubstitute: true
  AllowAsPassingOrNeighbor: true
Statement:
  The mutable B-step may not serve as phrase opening, phrase ending, cadence anchor,
  final substitute, or tenor substitute unless an explicit mode/function formula
  whitelists it. It may pass or neighbor freely.
Rationale:
  Inflection is applied after degree generation; the degree layer must prevent
  structurally exposed B-step faults before emission. This is the precise locus of the
  "phrase opens on B-flat" defect.
EnforcementPoint:
  Degree grammar before AccidentalInflectionPass; post-inflection audit.
ConflictResolution:
  Degree-layer legality outranks inflection-layer convenience.
ReusesExisting:
  AccidentalInflectionPass; ModalContract.TritoneDegrees.
```

```yaml
Id: INFLECT-BSTEP-04
Name: B-flat / B-natural inflection (inflection layer)
Category: C. Modal / pitch
Scope: note (rendered)
Severity: Hard procedure
Parameters:
  FlatByDefaultModes: [1,2,5,6,7,8]
  RaiseContexts: [tritone-defeat, leading-tone-to-C-cadence]
  NeverTouchFirstOrLastNoteOfWord: true
Statement:
  B renders flat by default in the listed modes; raised to B-natural only to defeat an
  F-B tritone (MOD-TRITONE-02) or as a leading tone into a C cadence; never on a word's
  first or last note. Preserve existing AccidentalInflectionPass behavior.
Rationale:
  The soft hexachord is idiom; the flat is not the defect. The structural fault is
  handled one layer up (MOD-BSTEP-03).
EnforcementPoint:
  Emission (AccidentalInflectionPass), at the degree->semitone boundary.
ConflictResolution:
  Subordinate to MOD-TRITONE-02 (raise to defeat a tritone).
ReusesExisting:
  AccidentalInflectionPass; SemitoneAdjustments.
```

```yaml
Id: FUNC-MIN-01
Name: Minimum musical substance by function
Category: D. Functional / zone
Scope: word | phrase
Severity: Hard
Parameters:
  Floors:   # priors; calibrate against the corpus (GEN-CORPUS-03)
    Opening: 3
    Initium: 3
    VerseInitium: 2
    Tenor: 3
    Mediatio: 3
    Flexa: 2
    Terminatio: 3
    Differentia: 3
    Amen: 2
    Cauda: 4
    Jubilus: 4
    Inventio: 3
    Default: 2
Statement:
  A functional segment is not emitted with fewer degrees than its floor, unless explicitly
  marked elided and merged into an adjacent function. Enforced by raising the lower bound
  of TargetDegreeCount: clamp(round(Duration), floor(kind), 10).
Rationale:
  Eliminates the one-note Opening and two-note Tenor. A floor cannot be enforced
  downstream; it must be budgeted into the note count.
EnforcementPoint:
  StructuralTimelineViewModel.FinishTree; ProjectorPipelineUnitStrategy target assignment.
ConflictResolution:
  Increase target count or merge the function; never emit a malformed function. A floor may
  lend a note to a cadence approach but never drops below itself.
ReusesExisting:
  MelodicSegmentKind; PhraseComponentKind; TargetDegreeCount.
```

```yaml
Id: FUNC-INIT-02
Name: Initium modal claim
Category: D. Functional / zone
Scope: phrase
Severity: Hard (contact) + Soft (shape)
Parameters:
  ModeLockWindow: 5
  RequiredContact: [Final, Tenor, Mediant, ParticipatingTone, ModeProfile-characteristic]
Statement:
  Within the opening window the phrase must touch or clearly approach at least one
  mode-defining structural degree. The first note alone is not decisive (2.5).
Rationale:
  Openings are modal-functional gestures, not arbitrary starts (Porterfield 2014).
EnforcementPoint:
  Opening word projection; phrase validator.
ConflictResolution:
  Regenerate opening material before any downstream phrase material.
ReusesExisting:
  ModeProfile.PreferredDegrees; ModalContract.TenorDegree/MediantDegree.
```

```yaml
Id: FUNC-TENOR-03
Name: Tenor-function assertion
Category: D. Functional / zone
Scope: word | phrase
Severity: Hard (floor) + Soft (gravity, see SCORE-TENOR-02)
Parameters:
  MinTenorOccurrences: 2
  AllowedForms: [Tenor-Tenor, Tenor-Neighbor-Tenor, Approach-Tenor-Tenor, Tenor-Neighbor-Resolution]
Statement:
  A segment labeled Tenor must assert the tenor as a prolongational axis, not merely
  contain a short fragment near it.
Rationale:
  Tenor is a reciting/prolonging function, the tenor-function line that proceeds toward
  the final (Porterfield 2014).
EnforcementPoint:
  Word + phrase validators.
ConflictResolution:
  Extend or regenerate the tenor segment.
ReusesExisting:
  ChantSectionObligationState; RecitingTonePolicy.
```

```yaml
Id: FUNC-MED-04
Name: Mediatio interior articulation
Category: D. Functional / zone
Scope: phrase
Severity: Hard
Parameters:
  MustRemainInterior: true
  ForbidTerminalClosureUnlessTerminalPhrase: true
  CadenceReachabilityWindow: 4
Statement:
  Mediatio articulates an interior pause or turn to a sanctioned intermediate cadence
  degree (ModeProfile.CadenceLibrary); it does not falsely close the phrase/section on the
  final, which is reserved (OBL-FINAL).
Rationale:
  Mediation and termination are distinct functional events.
EnforcementPoint:
  CellPlacementPlanner; CellResolver; phrase validator.
ConflictResolution:
  If terminal closure is genuinely required, reclassify as Terminatio; else reject the cell/approach.
ReusesExisting:
  BuiltInFunctionalCellSets; CadentialEventRole; ModeProfile.CadenceLibrary.
```

```yaml
Id: FUNC-TERM-05
Name: Terminal closure
Category: D. Functional / zone
Scope: phrase | section
Severity: Hard
Parameters:
  TerminalWindow: 4
  FinalRequiredInTerminalWindow: true
  PendingObligationsMustBeClear: true
Statement:
  A terminal phrase reaches the finalis (or an explicitly approved genre terminal) within
  its terminal window by a converging, predominantly descending approach, and ends with no
  unresolved leap-heal, B-step, tritone, or cadence-reachability obligation.
Rationale:
  The final governs closure even when sounded only at the end (Porterfield 2014).
EnforcementPoint:
  Phrase + section validators.
ConflictResolution:
  Terminal target outranks soft contour but cannot override hard interval legality
  (the approach is re-routed, never the target).
ReusesExisting:
  ClosurePolicy; EndAnchorDegree; BuiltInFunctionalCellSets.
```

```yaml
Id: JOIN-ALL-01
Name: Universal join validation
Category: E. Cross-boundary
Scope: join
Severity: Hard
Parameters:
  ValidateWordJoins: true
  ValidatePhraseJoins: true
  ValidateUnitJoinsWhenContinuous: true
  ValidateCellSplices: true
Statement:
  Every boundary is an adjacent melodic interval subject to LEAP-MAX-01, LEAP-STRUCT-02,
  LEAP-HEAL-03, LEAP-CONSEC-04, MOD-TRITONE-02: word->word, phrase->phrase,
  unit->unit (when continuous), approach->cell, cell->following material.
Rationale:
  The listener hears one melody; the per-phrase reset (briefing §3) currently leaks here.
EnforcementPoint:
  ChantPhraseOrchestrator.ProjectPhrase; GenerateChantUnit; full-surface backstop.
ConflictResolution:
  Regenerate the right-hand segment first; then select an alternate cell/corpus fragment;
  repair only as last resort (all within the SYS-DET-01 retry budget).
ReusesExisting:
  previousTailDegree; ObligationState.LastEmittedDegree.
```

```yaml
Id: CELL-VALID-01
Name: Authored cell validation
Category: E. Cross-boundary
Scope: word | join
Severity: Hard
Parameters:
  ValidateInternalCellIntervals: true
  ValidateApproachToCell: true
  ValidateCellExit: true
Statement:
  Cadential cells are not pasted verbatim unless their internal intervals and both splice
  seams pass the full grammar. No grandfathering (2.4). A bona-fide authentic cell that
  fails is escalated: either it reveals a rule needing a reviewed mode/function whitelist
  clause, or it is a malformed cell to be corrected.
Rationale:
  Authored material is vocabulary, not an exemption; a failing authentic cell is signal,
  not noise.
EnforcementPoint:
  ChantWordProjectionEngine, after approach+cell merge, before emission.
ConflictResolution:
  Try alternate approach; then alternate cell; then regenerate the phrase.
ReusesExisting:
  CellResolver; CellPlacementPlanner; BuiltInFunctionalCellSets.
```

---

## 4. Soft stylistic layer

```yaml
Id: SCORE-MODAL-01
Name: Structural-degree preference
Category: C. Modal / pitch
Scope: note | phrase
Severity: Soft
Parameters:
  PreferredDegreeWeights: ModeProfile.PreferredDegrees
  AvoidedDegreePenalties: ModeProfile.AvoidedDegrees
Statement:
  Prefer degrees that reinforce the current mode/function (final, tenor, mediant,
  participating tone, cadence tones, approved co-dominants). Legal notes are not equally functional.
EnforcementPoint: ScoringModel.
ConflictResolution: Cannot override hard legality.
ReusesExisting: ModeProfile.PreferredDegrees/AvoidedDegrees.
```

```yaml
Id: SCORE-TENOR-02
Name: Tenor gravity
Category: C/D
Scope: phrase | section
Severity: Soft (genre-modulated)
Parameters:
  RecitationalWeight: high
  MelismaticWeight: medium
  TerminalWeight: low      # ramps down toward the cadence in favor of final-directed closure
Statement:
  In recitational zones reward approach to, repetition of, or neighbor prolongation of the
  tenor; near the cadence reduce tenor gravity in favor of the final (centripetal ramp).
Rationale:
  Tenor is a functional axis, not a universal landing command.
EnforcementPoint: ScoringModel; ChantSectionObligationState (phrase-progress fraction).
ConflictResolution: Terminal closure overrides tenor attraction.
ReusesExisting: RecitingTonePolicy; ChantSectionObligationState.
```

```yaml
Id: SCORE-CONTOUR-03
Name: Contour sanity
Category: B. Contour
Scope: word | phrase
Severity: Soft, with hard caps
Parameters:
  MaxDirectionalRun: 4        # hard cap; soft penalty before it
  MaxABABCycles: 2            # recitation exempt up to its FUNC-TENOR band
  RepeatedNGramSize: 3
  SmoothHillPenalty: medium
Statement:
  Penalize excessive scalar runs, ABAB oscillation, repeated n-grams, and over-regular
  arches, except where a function or formula licenses them. Distinguish accidental n-gram
  repetition (penalized) from commanded motivic recurrence (the out-of-scope §10 feature,
  which this rule defers to when active).
Rationale:
  Prevents mechanical output while preserving recitation and formulaic repetition.
EnforcementPoint: ConstraintFilter (hard caps); ScoringModel (penalties).
ConflictResolution: Formulaic license reduces penalty but never overrides interval/modal hard rules.
ReusesExisting: ConstraintFilter directional-run, smooth-hill, oscillation, repeated-pattern.
```

```yaml
Id: CONTOUR-SYM-01
Name: Mirror-symmetry prohibition (added 2026-06-12, ISS-048)
Category: B. Contour
Scope: word | join
Severity: Hard at generation; Review at detection
Parameters:
  MirrorSpan: 5                # X-Y-Z-Y-X; longer odd mirrors contain a 5-mirror
  RequireStrictMotion: true    # every interval in the window nonzero
  RequireFigureBoundary: true  # X must be a contour extremum (or the sequence start);
                               # passing-tone windows inside a longer arch are exempt
  RepetitionExempts: true      # pressus / recitation shapes stay legal
  FinalAnchorExempts: true     # endpoint or center on the final (any octave) licenses
Statement:
  A strictly-moving five-note mirror palindrome (X-Y-Z-Y-X with every interval sounding)
  whose endpoints and center all avoid the final is rejected at the walker and at the
  cell-splice seam, and surfaced for Review by the analyzer. The contour turning at its
  exact center makes the figure formally symmetric — a static ornament rather than a
  directed gesture (the hard extreme of SCORE-CONTOUR-03's over-regular arch) — and in
  its all-step form the figure makes the X–Z third prominent. Final anchoring licenses
  it: D-E-F-E-D (endpoints on the final) or F-E-D-E-F (center on the final) assert the
  final and are idiomatic; the rule cannot ban the stepwise peak-retrace that pervades
  the repertoire. Interior repetition exempts the figure — the repetition articulates it.
Rationale:
  Specimen (melody-2 mm. 4–5, mode 1): A-G-F-G-A — symmetric turn suspending the
  mediant–tenor third with the final absent: the prominent tones project a tertian
  (harmonic) rather than modal frame. The same shape anchored on the final is ordinary
  chant motion, so anchoring, not symmetry alone, is the licensing condition.
EnforcementPoint:
  Walker candidate filter; cell-splice seam guard (straddling windows); analyzer (Review).
ConflictResolution:
  Detection is Review, not Hard — authored cells/corpus may carry a licensed arch; an
  authentic figure that trips the rule is signal per the no-grandfathering settlement (§4).
ReusesExisting:
  WouldRepeatCell-family window scan in StochasticWordGenerator; splice straddle scan.
```

```yaml
Id: CONTOUR-SYM-02
Name: Gesture-scale near-mirror prohibition (added 2026-06-12, ISS-048 follow-up)
Category: B. Contour
Scope: word (per strictly-moving RUN)
Severity: Hard at generation (with re-walk fallback); Review at detection
Parameters:
  MinLength: 6                 # 5-note strict mirrors are CONTOUR-SYM-01's window rule
  RunSegmentation: repetition  # a repetition ARTICULATES a gesture boundary; each
                               # strictly-moving run is tested on its own (melody-6:
                               # A-G-E-F-G-A before a repercussion tail — the whole-word
                               # form let the tail disarm the test)
  CentreElisionTolerance: 1    # even length: the doubled centre may elide to a passing STEP
  FinalAnchorExempts: true     # endpoint or centre on the final (any octave) licenses
Statement:
  Each maximal strictly-moving run of a word (repetitions bound runs) that mirrors
  itself around its centre — every pair d[i]/d[m-1-i] exact, except that an even-length
  run's centre pair may differ by a single step (the palindrome's doubled centre elided
  into a passing tone) — with endpoints and centre all avoiding the final, is rejected
  at generation and surfaced for Review by detection. Enforcement is at the realization choke point
  (DefaultMelodicSegmentBehavior.Generate, AFTER the opening clamp and BEFORE the
  formula-memory store), so the centonization and corpus paths answer to the rule, not
  only the walker (single-authority settlement §4): an offending word is re-walked
  stochastically and the re-walk kept when clean; otherwise it falls through unchanged
  with an Inspector GrammarCheck log. The walker additionally refuses, at EVERY
  position, the candidate that would complete such a run at the source (melody-6
  proved a mirror run can complete mid-word, before a repercussion tail).
Rationale:
  Specimen (melody-5 mm. 35–36, mode 1): Cauda F-A-G-F-E-G-A-F — outer pairs mirror
  exactly (the last three notes are the first three in retrograde), the nadir sits at
  dead centre, and the pitch inventory never touches the final. Symmetry at the gesture
  scale is parseable: the ear catches the rhyme and the figure becomes a designed
  MOTIVE — verse, not chant's musical prose. The conjunct-dominance budget at dial 1
  provably excludes this figure from the walker, so it arrived via a fragment — the
  enforcement locus must therefore be path-independent.
EnforcementPoint:
  DefaultMelodicSegmentBehavior.Generate (all realization paths); walker per-note
  candidate filter (run ending at the candidate); FunctionalConformanceAnalyzer
  (word-scoped Review detection).
ConflictResolution:
  Re-walk replaces the word (cento provenance cleared); an unresolvable word is kept
  and logged, never silently mutated. The formula-memory store happens after the gate,
  so recurring roles never memorize a mirror.
ReusesExisting:
  MelodicGrammarAnalyzer.IsUnanchoredMirrorGesture (single shared predicate);
  TryStochastic terminal fallback; ClampOpeningLeapAfterFinalisLanding re-applied.
```

```yaml
Id: CONTOUR-CIRC-01
Name: Circling prohibition off the reciting tone (added 2026-06-12, ISS-050)
Category: B. Contour
Scope: word | join
Severity: Hard at generation (walker filter + gate re-walk); Review at detection
Parameters:
  Window: 5                    # X-a-X-b-X — the same tone struck at positions 1, 3, 5
  MaxInterjection: 2           # interjections conjunct (step or third)
  RequireOppositeSides: true   # same-side interjections are the period-2 wobble
  TenorLicence: true           # centred ON the reciting tone = recitation vocabulary
Statement:
  A five-note double turn — the same tone struck three times with conjunct
  interjections on opposite sides (D-C-D-E-D) — re-strikes its centre the way
  recitation re-strikes the tenor. It is licensed ON the reciting tone only
  (A-G-A-B♭-A is the hover idiom); anywhere else it is a turn ORNAMENT
  (figuration, not prose). Centred on the FINAL it is worst: each strike is a
  micro-arrival on the tone of repose, and repeated mid-word grazes spend the
  final's cadential authority before the cadence comes (the Porterfield framing:
  the final governs closure). Enforced in the walker (the rejected third strike
  deflects to a neighbour — exactly the manual correction the user applied),
  in the all-paths gesture gate, and at the cell-splice seam (straddling windows);
  surfaced as Review by the analyzer, including across joins via concatenation.
Rationale:
  Specimen (melody-7 mm. 24–25, mode 1): mid-word D-C-D-E-D inside
  A-G-F-D-C-D-E-D-F-G. The user's surgical fix — lift the third D to E or F —
  is what the candidate filter produces naturally.
EnforcementPoint:
  Walker candidate filter; DefaultMelodicSegmentBehavior gesture gate (all paths);
  cell-splice seam guard; MelodicGrammarAnalyzer (Review detection).
ConflictResolution:
  The tenor licence is exact-degree (the mode's reciting tone), so plagal modes
  license their own low tenor and not the authentic shape. Same-side double
  visits remain the anti-oscillation rules' business.
ReusesExisting:
  MelodicGrammarAnalyzer.ContainsUnlicensedCircling (shared predicate);
  the gesture gate's re-walk fallback; SplicedAt straddle scan.
```

```yaml
Id: FUNC-FLOOR-01
Name: Recitation sub-final overshoot prohibition (added 2026-06-13, ISS-053)
Category: B. Contour / Functional
Scope: word (recitation / Sustained category)
Severity: Hard at generation (walker filter + recitation gesture gate + cento gate); Review at detection
Parameters:
  DescendingLeap: 3            # a fourth or wider, descending, in the last two intervals
  Floor: 0                     # the finalis — a recitation hovers at/above the tenor
  AuthenticOnly: true          # plagal modes seat the final mid-ambitus; below-final motion is native
Statement:
  A recitation (Sustained word) hovers at or above the tenor; it must not
  OVERSHOOT below the final by way of a leap. Two forms, one fault: the descending
  leap (a fourth or wider) itself crosses below the final, OR a leap lands on/near
  the final and a further step overshoots past it to the subfinal (the specimen's
  G→D fourth onto the final, then D→C). The corrective is gap-fill: floor the
  valley on the final and the framing leaps collapse to steps/thirds — raising the
  inner descent-nadir-ascent by one scale degree, so the turning point lands on the
  structural final rather than the sub-structural subfinal. Authentic modes only
  (in the plagal modes the final sits mid-ambitus and below-final recitation is
  idiomatic, so the rule self-disables) and LEAP-GATED (a stepwise cadential dip to
  the subfinal, …1→0→-1, is the idiomatic inflection and is NOT an overshoot — this
  is what keeps the rule clear of the cadence path). A soft homing floor below the
  final (the downward twin of the register-ceiling trespass decay) additionally
  discourages stepwise wandering below the recitation register.
Rationale:
  Specimen (melody-2 mm. 35–36, mode 1): a Tenor/StableRecitation word
  A-G-D-C-D-E-F-A (4,3,0,-1,0,1,2,4) — the user's preferred reading A-G-E-D-E-F-G-A
  (4,3,1,0,1,2,3,4) is the inner valley raised one degree so its nadir is the final,
  filling the G→D fourth to a third and the F→A third to a step. A register sibling
  of FUNC-TEN-01 (recitation must recite on the tenor) and the highest-leverage
  recitation-centering family (ISS-044).
EnforcementPoint:
  Walker candidate filter (recitation words) + soft floor; DefaultMelodicSegmentBehavior
  recitation gesture gate (all paths) and cento/corpus authored-material gate
  (ViolatesHardCentoGrammar, recitation-scoped); FunctionalConformanceAnalyzer
  (FUNC-FLOOR-01, Review). Deliberately NOT the cell-splice seam guard: that path is
  the cadence splice, a different functional context where the subfinal is idiomatic.
ConflictResolution:
  Recitation-scoped (the subfinal is licit outside a Sustained word); authentic-only
  (plagal recitation untouched); leap-gated (clean cadential descents untouched).
ReusesExisting:
  ModalContract.IsSubfinalOvershoot (single shared predicate);
  MelodicGrammarAnalyzer.ContainsSubfinalOvershoot (list-level twin);
  the gesture gate's re-walk fallback; the register-ceiling trespass-decay pattern.
```

```yaml
Id: SCORE-FORMULA-04
Name: Formulaic-zone weighting
Category: B/D/G
Scope: phrase | section
Severity: Soft
Parameters:
  OpeningFormulaWeight: high
  MediatioFormulaWeight: high
  TerminatioFormulaWeight: high
  InteriorFormulaWeight: medium
  SourceTrustBonus: small     # provenance bonus; never immunity (2.4)
Statement:
  Prefer corpus/cell/formula material most strongly at openings, mediations, and
  terminations; allow more invention in connective interior zones.
Rationale:
  Characteristic patterns describe repertoire structure and beginnings/endings are the
  most formulaic zones; whole-melody centonisation is NOT assumed (Lanz & Hajič 2025).
  Formulae are bias, not a generative theory of the line.
EnforcementPoint: Fragment scorer; ScoringModel.
ConflictResolution: Source-trust bonus never overrides hard grammar.
ReusesExisting: CentoFragmentPicker; CantusIndexCentoFragmentSource; future FormulaMemory.
```

---

## 5. Two-tier obligation grammar

```yaml
Id: OBL-LOCAL-01
Name: Phrase-local obligations
Category: F
Scope: phrase | join
Severity: Hard where pending
TrackedObligations: [LeapHealing, CadenceReachability, AmbitusDecay, BStepResolution, TritoneAvoidance]
Statement:
  Local obligations remain active until discharged. Phrase boundaries DO NOT clear them
  (the leap-heal carry across phrase joins fixes the current per-phrase reset).
EnforcementPoint: ObligationState; phrase + join validators.
ConflictResolution: A pending hard obligation blocks candidate selection.
ReusesExisting: ObligationState.
```

```yaml
Id: OBL-SECTION-02
Name: Section-scoped modal obligations
Category: F/G
Scope: section
Severity: Soft or Hard by genre
TrackedObligations: [TenorVisited, MediantOrParticipatingToneVisited, FinalClosureAchieved, TerminalPhraseResolved]
Statement:
  The chant section tracks whether modal-functional landmarks have been asserted.
  Distributional and functional, not first-note rules. Final closure is reserved to the
  terminal phrase and sanctioned internal cadences (OBL-FINAL).
EnforcementPoint: ChantSectionObligationState; chant-section validator.
ConflictResolution: Genre profile decides hard rejection vs weighted penalty.
ReusesExisting: ChantSectionObligationState; MelodicMorphologyProfile.
```

```yaml
Id: OBL-REACH-03
Name: Cadence reachability (lookahead)
Category: F/D
Scope: phrase
Severity: Hard
Parameters:
  LookaheadWindow: 4
  MaxLegalApproachInterval: 3
Statement:
  If the remaining notes cannot legally reach the required cadential target, reject the
  current candidate before the phrase paints itself into a corner. This is the mechanism
  by which "the cadence target holds, the approach is re-routed" (FUNC-TERM-05) is realized.
EnforcementPoint: Candidate filter with lookahead; CellPlacementPlanner.
ConflictResolution: Earlier non-cadential notes yield to cadence reachability.
ReusesExisting: EndAnchorDegree; CellPlacement.
```

```yaml
Id: OBL-FINAL-04
Name: Final-degree reservation
Category: F
Scope: section
Severity: Hard (rest on final mid-section) + Soft (incidental touch)
Statement:
  Cadencing/resting on the finalis is reserved to the terminal phrase and sanctioned
  internal cadences; mid-section words may pass through the final but do not repose on it.
Rationale:
  Premature repose on the final dissipates the close (Porterfield 2014).
EnforcementPoint: CellPlacementPlanner; phrase + section validators.
ConflictResolution: Overrides FUNC-MED-04 target selection (mediation may not pick the final).
ReusesExisting: ChantSectionObligationState; CadenceLibrary.
```

---

## 6. Genre and mode parameterization

```yaml
Id: GEN-MODE-01
Name: Mode profile binding
Category: G
Scope: section
Severity: Hard
Statement:
  Each ChantUnit binds exactly one ModeProfile; all rules read final, tenor, mediant,
  ambitus, preferred/avoided degrees, cadence library, and reciting-tone policy from it.
EnforcementPoint: Grammar initialization (GrammarContext construction).
ConflictResolution: A missing ModeProfile fails generation.
ReusesExisting: ModeProfile; ModalContract bridge.
```

```yaml
Id: GEN-STYLE-02
Name: Genre rule profile
Category: G
Scope: section
Severity: Configuration
Parameters:
  Syllabic:    {MaxMelismaLength: low,    TenorGravity: high,   LeapAllowance: strict}
  Neumatic:    {MaxMelismaLength: medium, FormulaWeight: high,  LeapAllowance: strict}
  Melismatic:  {MaxMelismaLength: high,   FormulaWeight: high,  TenorGravity: medium, AnchorEveryNNotes: 5}
  PsalmTone:   {RequiredFunctionOrder: [Intonation, Tenor, MediatioOrFlexa, Tenor, Terminatio]}
Statement:
  Genre changes weights, floors, and obligations, not the basic hard grammar.
ConflictResolution:
  A genre profile cannot permit sixths, ninths, unhealed fifths, exposed mutable-B-step
  faults, or invalid joins except under an explicit reviewed experimental override.
EnforcementPoint: MelodicMorphologyProfile; PhraseStructureTransform; ScoringModel.
ReusesExisting: MelodicMorphologyProfile; PhraseStructureTransform.
```

```yaml
Id: GEN-CORPUS-03
Name: Corpus-derived calibration
Category: G
Scope: global | mode | genre
Severity: Calibration
Statement:
  Use CantusLeapStatistics and the CorpusDerived providers to tune default weights and
  floors: interval frequency, ambitus behavior, opening/ending distributions, cadence-cell
  frequency, per-function note floors, formula preferences.
ConflictResolution:
  Corpus statistics tune SOFT weights and FLOORS first. Relaxing any HARD rule requires an
  explicit reviewed whitelist entry, never a silent statistical override.
EnforcementPoint: Grammar config load.
ReusesExisting: CantusLeapStatistics; CorpusDerived*Provider.
```

---

## 7. Conflict-resolution order

When rules collide, resolve highest-priority first:

```text
 1. Mode identity and final-relative coordinate validity
 2. Ambitus
 3. Tritone avoidance
 4. Mutable B-step structural legality
 5. Maximum interval
 6. Leap healing
 7. Cadence reachability
 8. Functional minimum substance
 9. Terminal closure
10. Section obligations
11. Soft modal preference
12. Soft contour preference
13. Source / corpus / formula bonus
```

Invariant consequence: **a cadence target never legalizes an illegal approach.** The
approach is regenerated or re-routed earlier; the target does not move.

---

## 8. Enforcement map

```text
StructuralTimelineViewModel.FinishTree
  - assign function labels and preliminary target lengths
  - enforce FUNC-MIN-01 by raising the TargetDegreeCount floor per function

ProjectorPipelineUnitStrategy
  - bind ModeProfile; build GrammarContext; set genre/mode rule profile

ChantPhraseOrchestrator.ProjectPhrase
  - carry phrase-local ObligationState ACROSS phrase joins (no reset)
  - validate word->word and phrase->phrase joins; enforce cadence reachability

ChantWordProjectionEngine.Project
  - candidate generation -> hard filter -> soft score -> seeded select
  - cell approach + exit validation; post-splice validation (no verbatim trust)

DefaultMelodicSegmentBehavior
  - cento / corpus / stochastic candidates all pass the same grammar

CellResolver / CellPlacementPlanner
  - select only cells legal for mode/function/context; validate interior + joins

SchematicSurfaceEmitter / SchematicProcessor
  - apply inflection; post-inflection B-step + tritone audit
  - SurfaceWellFormednessPass: re-walk EVERY adjacency across all boundaries (backstop)

TraceLogger
  - log every rejection, repair, regeneration, and selected candidate
```

---

## 9. Determinism

```yaml
Id: SYS-DET-01
Name: Deterministic grammar execution
Severity: Hard
Requirements:
  - no Random.Shared; no unseeded Random
  - no hash-order-dependent iteration (sort dictionary keys before scoring/selection)
  - deterministic candidate sorting before scoring; seeded tie-breaking only
  - structural-index keyed seed derivation: subStream = f(suiteSeed, structuralIndex)
  - FIXED retry budget R (default 8) for regenerate/select-alternate/repair, consumed
    from the same sub-stream, so two runs with one seed consume identical stream length
    regardless of how many candidates were rejected
  - on budget exhaustion, a deterministic terminal fallback: nearest legal stepwise
    candidate toward the current centripetal target
TraceFields: [RuleId, Severity, CandidateDegree, PreviousDegree, SegmentKind, Mode,
              PhraseIndex, WordIndex, Reason, Action]
Note:
  The fixed budget is the subtle invariant: a variable-length retry loop desynchronizes
  the seeded stream for every downstream word. Budget + deterministic fallback prevents it.
```

---

## 10. Minimal test suite

```text
RejectsAscendingSixthInsideWord
RejectsDescendingNinthAcrossPhraseJoin
RejectsUncompensatedDescendingFifth
RejectsNonStructuralFifth
AllowsFinalTenorStructuralFifthWhenStabilized
AllowsStackedThirdsOutliningModalTriad
RejectsTwoConsecutiveFourthsUnlessWhitelisted
RejectsPhraseOpeningOnMutableBStep
RejectsPhraseClosingOnMutableBStep
AllowsMutableBStepAsPassingOrNeighbor
ValidatesApproachToCadentialCell
ValidatesInternalCadentialCellIntervals
RejectsIllegalCellEvenIfAuthored
WhitelistedAuthenticCellAdmittedViaReviewedClause
OpeningRequiresMinimumSubstance
TenorRequiresMinimumSubstanceAndProlongation
MediatioCannotMasqueradeAsTerminatio
TerminatioClearsPendingObligations
PhraseBoundaryDoesNotClearLeapHealingObligation
UnitJoinValidatedWhenContinuous
CorpusFragmentReceivesBonusButNotImmunity
ModeProfileDrivesModalContractBridge
SameSeedProducesSameSurface
SameSeedProducesSameSurfaceUnderHeavyRejection   # stream-desync regression guard
HashOrderShuffleDoesNotChangeOutput
TraceLoggerRecordsEveryHardReject
```

---

## 11. The grammar in one sentence

```text
A generated chant surface is well-formed iff every emitted degree, every adjacent interval
(including every word, phrase, unit, and cell-splice join), every functional segment, and
every cadence cell is legal under the active ModeProfile, the active GenreProfile, the
live ObligationState, and the section-level modal obligations; the finalis governs closure;
the mutable B-step never stands in a structurally exposed position; and no realization
source -- cento, corpus, cell, or stochastic -- is exempt from that single grammar.
```

---

## 12. Sources

- **Porterfield, R. (2014).** *Melodic Function and Modal Process in Gregorian Chant.*
  PhD diss., CUNY (adv. W. Rothstein). Grounds the final/tenor functional dyad as
  essential to modal cognition (the "Re-la, re-fa" mnemonic), the final as logically
  prior, the tenor-function line proceeding through modal degrees toward the
  final-function point of rest, and the finalis governing closure even when sounded only
  at the end. https://academicworks.cuny.edu/gc_etds/92/
- **Lanz, V. & Hajič jr., J. (2025).** *Gregorian melody, modality, and memory:
  Segmenting chant with Bayesian nonparametrics.* arXiv:2507.00380. Used narrowly:
  whole-melody centonisation is empirically *unlikely*, yet characteristic segments
  describe repertoire structure and segmentation outperforms music-theoretic features at
  mode classification — hence formulae are weighted as bias at openings/mediations/
  terminations, not assumed as a generative theory. https://arxiv.org/abs/2507.00380
- **Cantus Index / CantusCorpus + the project's own CANTUS Volpiano working set
  (~2,300 chants).** Calibration source for GEN-CORPUS-03 (interval, ambitus, opening/
  ending, and cadence-cell distributions). Treat all numeric defaults in this document as
  priors pending that calibration. https://cantusindex.org/
```
