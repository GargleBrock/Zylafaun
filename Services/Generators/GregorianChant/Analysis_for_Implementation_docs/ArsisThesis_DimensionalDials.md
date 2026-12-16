# Arsis / Thesis — Dimensional Dials

*Foundation note for the chant generator's obligation model and its control surface.*

---

## 1. Term

The governing pair is **arsis / thesis** — *élan* and *repos*, impulse and settling.

It was chosen over two rejected and one partial alternative:

- **Implication / realization** (Narmour) was rejected. It is *descriptive and probabilistic* — it predicts what a listener expects. The generator is *deontic*: a gesture posts a debt a later gesture must satisfy. Expectation and obligation are different modal categories (prediction vs. requirement). Narmour is adjacent, not closest.
- **Preparation / resolution** was rejected as contrapuntal (it is suspension treatment) and as carrying the non-psalm-tone term *preparatio*.
- **Protasis / apodosis** is retained but *only at the syntactic level* (§2.5), where the suspended conditional is the right figure. It is not the system-wide name.

The single insight imported from Narmour is not vocabulary but stance: **a denied obligation is expressive, not erroneous.** An evaded cadence, a neighbour held across a phrase boundary — intentional. This makes `Violated` a first-class, scoreable outcome, never a fault state.

---

## 2. The Seven Dimensions

These are **parametrically orthogonal**, even where they co-arc in practice. Each posts obligations under its own arsis pole and discharges them at its thesis pole. Each is a subtype of one `MelodicObligation` mechanism.

Phase-alignment is the expressive estate: all seven arsing together → maximal culmination; phase-offset (a registral thesis under a textural arsis; a cadence evaded while the dynamic still swells) is where the line stops being a waveform and acquires rhetoric.

| # | Dimension | Arsis pole | Thesis pole | Obligation posted |
|---|-----------|-----------|-------------|-------------------|
| 1 | **Rhythmic** | *élan*, durational impulse | *repos*, ictus + *mora vocis* | an impulse owes its settling |
| 2 | **Registral** | ascent toward *culmen* | descent to repose | an ascent owes a relaxation |
| 3 | **Modal-centric** | departure from final/tenor (incl. b-fa/b-mi inflection) | cadential return | motion away owes a return; a penultimate owes its final |
| 4 | **Prosodic** | tonic syllable's lift | post-tonic *clausula* | the accent owes a settling — and its negotiation with the melodic gesture is where text-setting lives |
| 5 | **Syntactic** | open division (*incisum*, *membrum*, *mediatio*) — the **protasis** | close (*periodus*, *terminatio*, *differentia*) — the **apodosis** | an opened period owes its close |
| 6 | **Textural** | accumulation per syllable; *melisma*, *jubilus* | return to syllabic settling | an outpouring owes an eventual gathering-in at cadence |
| 7 | **Dynamic** | swell toward culmination | subsidence | (unnotated, interpretive; parametrically free though often phase-locked to 1–3) |

**Non-reductions worth holding:**
- Prosodic (4) is *not* rhythmic (1). The accent is a lift more often realised as height than as length — precisely the ground the three rhythmic methods (Solesmes / semiological / mensuralist) contest.
- Textural (6) is *not* registral (2). A sustained high note is registrally arsed but texturally flat; a low melisma is the reverse.
- Dimension 3 is **modal-centric, not tonal.** Its pull is toward the finalis and tenor, and its b-fa/b-mi (B♭/B♮) inflection is a modal *color* — there is no functional harmony here to be "tonal" about. The term was corrected from "modal-tonal" for this reason; "tonal" is reserved for its strict harmonic-functional sense and does not apply to chant.

---

## 3. Adopted and withheld

Recorded here so the inclusions and omissions are deliberate, not oversights.

- **Arsis↔thesis bias dial** (signed −1.00…+1.00: at rest, does a dimension *lean* toward impulse or repose) was originally withheld — only weight and violation-tolerance were established — and is now **adopted** as the third control (§4). It is the most literal possible knob and the one the model's own §7 Q1 left open; the answer is that weight + tolerance do *not* suffice, because neither expresses a resting *direction*. Weight scales how loudly a dimension speaks and tolerance how readily it leaves a debt unpaid, but a dimension at weight `1.0` and tolerance `0.0` still needs to be told whether, all else equal, it favours posting (élan) or discharging (repos). The bias supplies exactly that one signed degree of freedom. Default `0.00` reproduces the prior two-control behaviour byte-for-byte, so adoption is non-breaking.
- **Centonic / formulaic succession** (*initium → tenor → terminatio*) is **denied axis-status.** It is the *vehicle* — the concrete formulae through which dimensions 3 and 5 are realised — not an independent parameter. Granting it an axis would re-fuse content with container. *Reject this judgment only if a parameter it carries is found that none of the seven carry.*

---

## 4. The Dial

Each dimension carries one **Dial** — its controllable policy. **Two** grounded controls (a third — *violation* — was originally per-dimension here but has moved to the unit-level `ThesisViolationProfile` sculpt; see §10):

- **Weight** ∈ `[0, 1]` — strength of this dimension's obligations *and* its arbitration priority when dimensions conflict. `0` = inert (posts no effective obligations).
- **Bias** ∈ `[−1.00, +1.00]`, default **`0.00`** — the signed resting lean between the dimension's two poles. **`+1.00` = full arsis lean (impulse / élan favoured); `−1.00` = full thesis lean (repose / settling favoured); `0.00` = neutral**, the documented default that leaves the dimension's posting/discharge balance exactly where weight alone would place it. Operationally the bias shifts the resting equilibrium: a positive bias makes the dimension *post* and *sustain* obligations more readily (hold the arc open), a negative bias makes it *discharge* and *settle* more readily (seek repose sooner). It is a lean, not a law — it never forces a pole, only tilts the default; weight still gates whether the tilt is heard.

These two controls are **orthogonal**: weight is an unsigned magnitude in `[0, 1]`; bias is signed and centred on `0`. A strong obligation may still be deliberately violated (the most expressive case, not an error) — but *whether* it is (how often, and across which dimensions) is governed at the unit level by the violation profile (§10), not by a per-dimension tolerance here.

The complete per-dimension control surface is exactly one Dial — `{ Weight, Bias }`, immutable, value-equal, enum-ordered, serialising deterministically.

---

## 5. Architectural Placement

This follows from the generator being **strictly deterministic** and at arm's length from the blackboard.

- **The dials are generator INPUT**, alongside the seed. The blackboard's only lever is *call → evaluate → recall with altered inputs*; it cannot nudge a single obligation mid-pass. Therefore **any obligation policy the orchestration must influence has to be in the input contract, or it is a constant** buried where the loop can never reach it. The per-dimension weights and biases, and the unit-level violation profile (§10), all live on the input surface for exactly this reason.
- **The obligation ledger is OUTPUT**, not on the board. "Discharge" is the generator marking its own internal state during a deterministic pass — *not* Rete fact-retraction. The word "retract" belongs to the orchestration layer and does not cross over.
- **The ledger is a derived artifact.** Same inputs + seed → same resolution every time, so it falls under `DerivedProvenance` with the notes. It can be serialised as the generator's own account of which obligations it posted and how each resolved; the blackboard reads that account *after the fact* without reaching into the live process.
- Determinism *strengthens* the violation insight: a `Violated` obligation is a stable, reproducible property of the asset given inputs and seed — scoreable precisely because it is stable. Likewise the phase-relationships among the seven dimensions are reproducible, hence serialisable.

---

## 6. The Object Model (target shape)

The mechanism, named honestly, carrying the full lifecycle — *not* the perceptual layer's `Implication`/`Realization`, and *not* a cadence-only name (registral obligations are not cadential). `Realization` is avoided outright: it already means *render-to-sound* and *figured-bass realization* in audio software, and this system emits MIDI.

```
abstract  MelodicObligation        // the debt; "Deferred" sense — outlives the event that posts it
  ├─ RhythmicObligation
  ├─ RegistralObligation
  ├─ CadentialObligation           // modal-centric
  ├─ ProsodicObligation
  ├─ SyntacticObligation
  ├─ TexturalObligation
  └─ DynamicObligation

enum ObligationState { Pending, Discharged, Transformed, Cancelled, Violated }

ObligationOutcome( Obligation, State, ResolvedAtEventId? )

readonly record struct Dial(           // one per dimension, phrase-floored
    double Weight,                     //  [0, 1]
    double Bias = 0.0 )                //  [-1, +1], 0 = neutral (default)

ArsisThesisControls( … seven named Dials … )          // generator INPUT; suite→unit→phrase cascade

// Violation is NOT a per-dimension-per-phrase knob; it is an among-phrases
// statistic, authored suite→unit only (§10):
readonly record struct ViolationSculpt( … seven [0,1] weights … )  // per-dimension participation
ThesisViolationProfile( double Rate, ViolationSculpt Sculpt )       // suite default → unit override
```

**UI seam:** WPF binds to a mutable, observable view-model (per dimension: a weight slider `[0,1]` and a **bias slider centred on `0`** spanning `[−1,+1]` — the centre detent is the default); on commit it emits one immutable `ArsisThesisControls` for the generator. The violation profile (§10) is a **separate, unit-level surface** — a rate slider plus seven per-dimension sculpt weights — not part of the per-phrase dial view. The mutable binding layer and the immutable contract stay apart — the same layer-separation discipline as the generator/blackboard boundary.

---

## 7. Open Questions

1. ~~Does the model need the signed **bias** dial, or do weight + tolerance suffice?~~ **Resolved (§3, §4): adopted.** Weight and tolerance carry magnitude and forbearance but not resting direction; the signed bias supplies that one degree of freedom, defaulting to `0.00` so adoption is non-breaking.
2. Is `Dynamic` (7) truly a posted-obligation dimension, or only an interpretive overlay phase-locked to 1–3? If the latter, it may be a *rendering* parameter rather than a generator obligation — in which case its Dial (bias included) governs an interpretive overlay rather than a posted debt.
3. Conflict arbitration: is `Weight` alone sufficient as priority, or is an explicit precedence order among dimensions needed when two discharge-events compete for the same note? (Bias does not arbitrate — it sets resting lean, not priority; weight remains the arbitration term.)

---

## 8. Relationship to the current engine (absorption plan)

This is the *target* obligation model. The engine that ships today runs a deliberately simpler **two-scalar** obligation field — `ObligationState(Close, Link)` in `Obligation/ObligationState.cs`, with per-component generation/discharge vectors in `Obligation/PhraseComponentDefinition.cs` and a subtle Tier-2 accent-weight nudge governed by `Obligation/ObligationBiasParameters.cs` — and, separately, a velocity-domain "arsis/thesis" swing on `ChantSuiteNode.ArsisThesisStrength` (`[0,100]`, with a unit-level override and an `…VariabilityByPhrase` flag).

**Decision (2026-06-19): the seven-dimension model *absorbs* both of these, it does not sit beside them.** They are not parallel systems wearing the same name — they are partial, pre-unification realisations of two of the seven dimensions:

- **`ArsisThesisStrength` (velocity swing) → the Dynamic dimension (7).** Its `[0,100]` magnitude maps onto the Dynamic Dial's `Weight`; its by-phrase variability flag is subsumed by the per-node cascade (§9). This is the very dimension §7 Q2 flags as possibly interpretive-only — folding it in here is what settles that question in practice.
- **The Tier-2 `ObligationBiasParameters` nudge → discharge-shaping detail of the Modal-centric (3) and Syntactic (5) dimensions.** Its cap/scale record stops being a standalone control and becomes an implementation detail of how those two dimensions discharge; `Close`/`Link` themselves collapse into Syntactic (5) and Modal-centric (3) respectively.

So when the seven-dimension model is built, `ArsisThesisStrength` (+override +flag) and the standalone `ObligationBiasParameters` control are **retired into** the unified surface — the per-dimension `Dial` `{ Weight, Bias }` (§4) plus, for violation character, the unit-level `ThesisViolationProfile` sculpt (§10) — not preserved as separate knobs. Their current storage/UI sites are migration targets, not coexisting features. *(The signed per-dimension `Bias` from §4 remains distinct from the old Tier-2 nudge — the nudge is absorbed as discharge mechanics, the `Bias` is the new resting-lean control.)*

This note also deliberately supersedes the terminology aside in `GregorianChant_Obligations.md` ("Arsis/Thesis … belongs to Solesmes rhythmic doctrine; substitute *tensio/remissio*"). The reasoning in §1 adopts arsis/thesis as the **system-wide** deontic pair across all seven dimensions, not as a Solesmes-specific rhythmic claim about dimension 1.

---

## 9. Structural placement & inheritance

§5 fixed the dials as generator *input*; this section fixes *where in the chant's own structure they are authored*. The requirement is that a dial be settable at every level **from the root down to the phrase**.

### The tree

The active hierarchy is a "Russian Doll" of `ChantTimelineNode`:

- **Level 0 — `ChantSuiteNode`** (root) — concrete global defaults.
- **Level 1 — `ChantUnitNode`** — the chant unit.
- **Level 2 — `PhraseNode`** — **the authoring floor for these dials.**
- **Level 3 — `WordNode`** — leaf; *below* the floor.

The Dial is **policy**, authored no finer than the phrase. This is deliberately coarser than the *posting* grain: a Prosodic (4) obligation fires per-syllable and a Syntactic (5) one per-phrase, but the control that governs them need not live where they fire. (Word/leaf authoring is left out by decision; revisit only if a per-word policy need appears that the phrase cannot express.)

### The cascade — nearest-ancestor-wins

Resolution is the pattern the tree already uses three times — `PropagateMode`, `PropagateRealizationHint`, and the seed derivation (`EffectiveSeedForChild`): a value flows down and stops where a descendant carries an explicit one.

- **Suite** holds a *concrete, never-null* `ArsisThesisControls` (all seven Dials) — the floor of the cascade.
- **Unit and Phrase** each hold **one nullable override bag** — `ArsisThesisControls?` — where `null` (and an all-inherit bag) means *inherit*, byte-for-byte. **Not** twenty-one loose nullable properties per node.
- **Effective dial at a phrase** = walk phrase → unit → suite, first explicit value wins, per dimension and per field.

This is the existing two-level `override ?? suite-default` rule (the walk dials: `ChantSuiteNode.ConjunctDominanceDial` + `ChantUnitNode.ConjunctDominanceDialOverride`) generalised to arbitrary depth.

### Reuse the proven override-bag idiom

`PhraseContourOverrides` (stored on `PhraseNode`, applied by `PhraseContourScope`, captured into `ChantGenerationRecipe`) is exactly the shape to copy: a record of nullable fields with an `IsEmpty` ⇒ *no-op / byte-identical* safety contract. That contract is what makes a 7×3 control surface tractable — the suite sets sensible defaults **once**, and a unit or phrase overrides only the one or two dials it actually cares about. Authoring twenty-one numbers per node is a non-starter; sparse inheritance is the whole point.

Determinism rides along for free: the override bags are captured by **structural position** into the recipe (the seed-reproducibility invariant), so same seed + same effective dials → identical output.

### Decisions (all settled 2026-06-19) — ready to wire

- **Decision 1 — absorption (settled, see §8).** The new dials absorb `ArsisThesisStrength` (→ Dynamic 7) and the `ObligationBiasParameters` nudge (→ discharge detail of 3/5); their present node fields are migration targets, so the cascade is authored on the *unified* control surface, not bolted onto the legacy fields.
- **Decision 2 — discipline: EXPLICIT INPUT.** The resolved per-phrase dial-set (suite → unit → phrase, nearest-ancestor-wins) is assembled by walking ancestors and passed to the generator as one explicit, immutable `ArsisThesisControls` value (note §5). The new control surface does **not** use the process-global ambient-static `PhraseContourScope` save/restore mechanism. *Scope:* this governs the arsis/thesis controls only (including the two absorbed under Decision 1); the unrelated walk dials (`ConjunctDominanceParameters`, `RepercussionParameters`) keep their existing ambient-static path unless separately migrated later.
- **Decision 3 — authoring floor: PHRASE.** Settable at suite, unit, and phrase; not at the word/leaf level. A dimension's obligations may still *post and discharge* below the phrase (e.g. Prosodic per-syllable); only the *policy* (the Dial) is floored at the phrase.

---

## 10. The breath, and thesis-violation

A phrase **breathes**, and that breath is a *gestalt* — the emergent whole of every abstraction the system has drawn over the phrase (duration, register, distance from the final, accent, texture, syntactic openness, dynamics), not any single parameter. Two consequences follow.

**Arsis strength is fungible across dimensions.** An arsis is one magnitude, but it can be sourced by **length** (the durational dimension — Rhythmic), by an **intensity** curve (the dynamic dimension — Dynamic), by **register** (climb — Registral, added §11), or by any mix — a phrase can arse strongly with no crescendo, purely by duration. The model must not equate arsis with loudness. *(This was originally phrased "fungible across channels"; harmonized to "dimensions" 2026-06-22 — see §11's terminology note.)*

**The thesis is inversely coupled to the arsis — by a *tunable preference rule*, not a fixed "loose default".** As a preference the thesis trades off against the arsis *in the same dimension* (a long arsis → a short thesis; an intense arsis → a soft, quick subsidence), and *how strongly that is preferred is itself controllable*, per dimension. The thesis may **violate** the preference for expressive effect, consistent with the §1 stance that a denied obligation is expressive, not an error.

### Violation is statistical, and sculptable across the abstractions

Violation is governed by one control, **`ThesisViolationProfile`** — both parameters statistical, *among phrases*, never a per-phrase magnitude:

- **Rate** `[0,1]` — the frequency with which a phrase's thesis violates the coupling, across the population of phrases. Seeded, hence reproducible (the same seed selects the same phrases).
- **Sculpt** — *seven weights*, one per dimension, each `[0,1]`: **how much each dimension participates** when the thesis departs. A violation is **not monolithic** — it must not raise or lower all abstractions at once; it is sculptable across them (the thesis may refuse to settle *registrally* while still settling *rhythmically*, and so on).

Three things collapse into that single per-dimension sculpt weight:

1. **Shape (sharp ↔ spread) is *which dimensions participate*, not a separate knob.** A violation carried by the intensity (Dynamic) dimension is sharp; one carried by the durational (Rhythmic) dimension is spread — same magnitude, opposite rhetoric — now expressed by the sculpt, so the earlier standalone `ShapeBias` is retired. (A violation's temporal extent is also latent in the obligation ledger: the lifespan from posting to the Violated mark.)
2. **The coupling preference is the sculpt read backwards.** A sculpt weight of `0` for a dimension = "always honours the coupling here" (strong preference); `1` = "free to depart" (no preference). So the *tunable preference rule* is **subsumed** by the sculpt — preference = 1 − participation — not a separate control.
3. **It absorbs the old per-dimension `ViolationTolerance`.** That field was removed from the `Dial` (§4, §6) and reappears here as the sculpt — which also corrects its authoring floor (below).

**Magnitude is deliberately deferred** — the depth of a single departure — to keep the control from ballooning.

### Placement — the floor follows the semantics

A control's authoring floor follows what it *means*: per-phrase magnitudes (the dials) floor at the phrase (§9), but an **among-phrases statistic cannot live on a single phrase** (one sample is not a population). So `ThesisViolationProfile` is authored at the **suite** (concrete default) and overridable at the **chant unit** — and **never at the phrase or word**. The unit is the scope that contains a population of phrases — and this is exactly why the per-dimension violation tolerance had to leave the phrase-floored `Dial`.

### Status

Implemented as a stored, persisted, suite→unit-cascaded value — `ThesisViolationProfile { double Rate, ViolationSculpt Sculpt }` on `ChantSuiteNode.ThesisViolation` + `ChantUnitNode.ThesisViolationOverride`, captured into the recipe — and **inert** until the generator wires it, like the dials. The per-dimension `Dial` is now `{ Weight, Bias }`; the violation reconciliation §4 left open is **settled** by this fold.

---

## 11. The realization dimensions — the breath's voicing

*(Decided 2026-06-22, in design dialogue. Refines §10's fungibility and §6's UI seam; it is the answer to "the controls are diffuse — hard to know where to put them.")*

The breath is the *gestalt* of the seven dimensions (§2); each contributes an **intensity curve over the phrase** — an arsis rise to its apex, a thesis settling. §10 called the arsis "fungible," and three of the seven dimensions carry a **direct physical realization** — they are the ones that render today:

- **Registral (pitch).** A phrase can arse purely by *climbing* — ascent toward the *culmen* with no crescendo and no agogic stretch. Until now this drove nothing: Stage 3a's computed breath reached only the velocity layer. Making the breath **"reflected in the selection of pitches"** (the user's requirement, 2026-06-22) means the registral dimension must reach the **walker's trajectory engine** (§13).
- **Rhythmic (duration).** The Solesmes arsis-shortening / thesis-lengthening agogics.
- **Dynamic (velocity).** The swell — today's `ArsisThesisStrength`.

The other four (Modal-centric, Prosodic, Syntactic, Textural) post obligations but have no independent render mechanism yet; they enter the picture as their mechanisms appear (§8, and ISS-070 Stage 4's "expose only the live dimensions" rule).

> **Terminology (2026-06-22).** An earlier draft called these three realization streams "channels." That word is reserved in the codebase (voice / MIDI channels), so they are named **dimensions** throughout — which they already are (Registral, Rhythmic, Dynamic of §2). There is **no separate "channel" layer**; the breath is voiced *through the dimensions themselves.*

### Per dimension: depth + phase (over and above weight + bias)

Each dimension's intensity curve is shaped by, beyond the §4 Dial's **Weight** and **Bias**:

- **Depth** — the amplitude of the curve (how strongly this dimension voices the breath; the §10 fungibility split, made explicit). **Its default is a setting** — a per-dimension global baseline (decided 2026-06-22) — overridable per node via the cascade. Depth at baseline = inert; a phrase that arses by length alone is Rhythmic-depth high, Dynamic/Registral-depth low.
- **Phase** — the offset of this dimension's apex from the breath's canonical *culmen* (§12). **Continuous — a slider, not detents** (decided 2026-06-22). `0` = aligned (crest with the others).

*(Open for Stage 4: with the "channel" layer gone, **Depth** and **Weight** now sit close — Weight is obligation strength + arbitration priority, Depth is rendered amplitude. They may stay distinct or fold together; settled when the domain types are cut.)*

### The unified surface (supersedes the three scattered dialogs)

The control home is **fully unified** (decided 2026-06-22), with two parts:

- **Breath layer — the *shape*.** Per-dimension weight + bias (§4), the **apex position** (§12), and the unit-level violation profile (§10, suite/unit-floored — so it appears in the breath layer only at those scopes). Domain-neutral, so it earns its own dedicated dialog rather than living inside any one engine's panel.
- **The intensity plot — the *voicing*.** The target control (the user's "ideally," 2026-06-22) is a **visual plot of each dimension's intensity vs. time over the phrase**: one smooth curve per dimension, its amplitude = depth, its peak position = phase/apex, its skew = bias. Direct manipulation — you see the breath and shape each dimension's arc — rather than a wall of sliders. The **Segue slider** (§12) is the quick control for the same phase the plot shows.

The three present authoring sites — the `DynamicsDialog` velocity swing, the `SolesmesRhythmTuningDialog` arsis-shortening / thesis-lengthening agogics, and the `ContourShapeTuningDialog` continuity bias — **retire into this home**, becoming engine-side *transfer functions* parameterised by the breath + the dimension's depth/phase, no longer independently authored. This completes the §8 absorption and is the UI half of Stage 3c. The rhythmic agogics *belong* to the rhythm engine as math — but they stop being *authored* there; the breath is authored once.

---

## 12. The segue — cross-dimension phase

The *segue* the control surface was missing (raised 2026-06-22) is **not** the arsis→thesis turn within a single breath; it is the **coordination between the dimensions** — §2's "phase-alignment is the expressive estate."

It is **impossible to express until the breath is unified**, for a structural reason: while the dimensions are authored independently (three dialogs, three engines) they share no common timeline, so there is nothing to phase against. Once they render *one* breath with *one* apex, phase acquires a concrete meaning:

- The breath's **apex / *culmen*** is the single shared landmark.
- **Phase** (§11) slides each dimension's apex relative to it, via a continuous **Segue slider** (and, in the intensity plot, by dragging the curve). All-aligned = the dimensions crest together (maximal culmination). Offsetting the Dynamic apex late against an early Registral apex yields exactly the "registral thesis under a dynamic arsis" §2 calls rhetoric.

So unification is the *precondition* for the segue, not merely a convenience: the segue **is** the relative phase of the dimensions' intensity curves, and that only has meaning because the curves now share the breath's apex.

---

## 13. Registral realization — type = skeleton, breath = traversal

Making the breath drive pitch puts it in contention with the **phrase-type contour** system (ISS-071), which already steers the walker's arch (its Stage 3a maps a phrase's *Behavior* → the walker's `AscentBias`). Both want the same steering wheel. The reconciliation (user-confirmed 2026-06-22):

- **Phrase type owns the *archetype* — the skeleton.** Entry window, target window, categorical direction: *where the line starts and ends.*
- **The breath owns the *traversal*.** How steep the ascent, **where the apex sits**, how the descent settles: *how the line breathes between those endpoints.* The **apex is the crisp dividing line** — endpoints are skeleton (the type's), the *culmen* is traversal (the breath's), and it stays inside whatever window the type allows.

This is not a compromise. A **Cadential** phrase (type pins the target low, on the final) under an **arsis-leaning** breath produces a late apex that crests *then releases* into the cadence — a phrase you'd want, falling out of the split for free. The only case the clamp bites — a breath wanting to climb past a low cadential target — is precisely the one to judge by ear, which is why the mode flag below exists.

### Reversibility is a build constraint — one seam, one flag

The split must be **reversible after a listening pass** (the user may decide the breath should override the type). To keep that a flag-flip and not an excavation, the type/breath combination lives at **exactly one resolution seam**:

```
resolve(typeContribution, breathContribution, mode) → walker steering
                                                       (entry/target windows, AscentBias, apex)
```

- **mode = Layered (default)** — the breath's registral contribution is **clamped to the type's entry/target windows**. Type owns the endpoints; breath shapes the path between them.
- **mode = Merged** — the same contribution **unclamped**; the type degrades to a default seed.

The two modes differ by **one clamp**. The layering must never live anywhere but this resolver — then the reversal is a policy change, not a rewrite. The breath's registral dimension feeds the walker through ISS-071's existing `MelodicSegmentRequest.PhraseContract` rail, so the two systems converge on **one contour authority** rather than running parallel.

### Gating

The registral dimension is the first arsis/thesis stage to change *pitch* — it cannot be byte-identical-by-default the way the velocity-only Stages 3a/3b were. It therefore takes the ISS-071 discipline (default off, session gate, listening-check before the default flips), and the two gates — `PhraseContourSwitch` and the new registral gate — **merge into one contour gate.**

---

## 14. Build sequence

The staged, build + test-gated implementation plan (Stages 3c → 9, each inert / byte-identical by default until a listening check) lives in **ISSUES.md → ISS-070**, under the 2026-06-22 design revision. It is kept there, not here, because it is execution state rather than design.
