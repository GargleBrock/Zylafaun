# The Idiom Dimension — Four-Slot Model

**Status:** DESIGN — agreed in conversation (user + Fable 5, 2026-07-06). Governs the Idiom
dimension of the Counterpoint agent (the second dropdown bar in the Counterpoint Agent Studio)
and the growth path for `IIdiomRuleset` / `IDissonanceJudge`.
**Companions:** `IDIOM_FORM_SURFACE_MODEL.md` (the compositional ordering this slots under),
`COUNTERPOINT_AGENT_IMPLEMENTATION_PLAN.md` (phases; this feeds Phase 5's rule-widening),
ISSUES.md **ISS-100** (the build queue for this model).

---

## 1. The failed clean split, and why we keep the failure

The hoped-for definition — an idiom as **a set of operands and a set of operators** — does not
survive the trip from chant to tonality. The user's observation (2026-07-06): the operand set
only ever expands, while the rule-sets follow no particularly linear path until fairly late in
the history of music. The historical record agrees:

- The **operand set barely moves for six centuries.** The diatonic core from chant through
  Palestrina is nearly identical. What history actually varies is *valuation* and *treatment*:
  thirds are promoted to consonance around 1300; the fourth is demoted against the bass;
  suspension grammar appears, then becomes the engine of tonality.
- Operand "expansion" happens at the **boundary**, by policy, not by set-growth: leading tones
  admitted at cadences first (ficta), then everywhere. Modeling it as a bigger pitch-class set
  loses the mechanism.

**Conclusion (locked):** do NOT force idioms into an (operand, operator) lattice or a linear
inheritance chain. An idiom is an independent configuration of FOUR slots; historical lineage
appears as *data resemblance between configurations*, never as a type hierarchy. The registry
pattern already in the code commits to exactly this — keep it.

## 2. The four slots (all already seamed in the code)

| # | Slot | What it is | Where it lives today |
|---|------|------------|----------------------|
| 1 | **Operands** | pitch-class set + origin + system kind; mode context (finalis…) | `Models/Pitch/Idiom` triple; `Syntax` enum (already names the stations ChantModalityTempered → Organum → ModalCounterpoint → BaroqueTonality → Tonality → …); `ModeContext` |
| 2 | **Sonority valuation** | what counts as consonant/dissonant, and how much | `IDissonanceJudge` (+ `DissonanceJudges` registry). One entry today: `SpeciesTableDissonanceJudge` — instantaneous interval-class table |
| 3 | **Treatment / preference operators** | when a dissonance may occur, how it must resolve; melodic/motion/cadence preferences with hardness | `IIdiomRuleset.Score` + `ModalRuleKeys` catalogue + 0–100 `RuleWeights`; `Cadences(mode)`; `AmbitusFor` |
| 4 | **Registry configuration** | the named, swappable bundle of 1–3 | `IdiomRulesets` / `DissonanceJudges`; the style-agent definition names its picks |

The idiom identity between organum and Bach lives almost entirely in slots 2 and 3.

## 3. What is missing (build queue, in leverage order)

1. **A temporal dissonance-treatment grammar** — the highest-leverage gap. The current judge
   classifies one vertical interval with no memory; real treatment is temporal and metric:
   suspension (prepare–strike–resolve), passing/neighbor confined to weak positions, cambiata.
   `CandidateContext` already carries position, so the seam is ready — this is a *stateful
   sibling* to the species table in the same registry (working id: `treatment-grammar`),
   populated from Fux/Jeppesen (see §4). Nothing above it in the stack changes.
2. **Operand structure, not just membership** — a small per-idiom "degree hierarchy" object
   over the PCS: finalis/reciting-tone (chant), hexachord + mutation (modal), scale-degree
   function (tonality). `ModeContext` partially covers this today.
3. **Ficta/accidental boundary policy** — the historical expansion mechanism as an explicit
   policy object (where non-set tones are admissible: cadences only → freely), instead of
   silently enlarging the PCS.
4. **Verticality above the interval** — by tonality, sonority means chord, not
   interval-against-CF. The judge seam absorbs this later; nothing to do yet.

## 4. Sources — the treatises ARE the compressed corpus

Raw corpora and statistics are essentially unavailable to this project. For this repertoire
that is survivable, because the rule content is codified in public-domain treatises, which is
exactly the form the rule tables want:

- **Musica enchiriadis** (c. 900) — organum.
- **Tinctoris**, *Liber de arte contrapuncti* (1477); **Zarlino**, *Le istitutioni harmoniche*
  (1558) — the modal era.
- **Fux**, *Gradus ad Parnassum* (1725) — species; already the basis of the current judge and
  ruleset.
- **Jeppesen**, *The Style of Palestrina and the Dissonance* — effectively the Palestrina
  corpus statistics pre-computed by hand and stated as rules. The primary source for the
  treatment-grammar judge.
- **Rameau**, *Traité de l'harmonie* (1722) — tonality.

If machine-readable data ever becomes reachable: the music21 Python package ships the Bach
chorales and Palestrina masses inside the package itself, and KernScores (Humdrum) is a free
download. Nothing in §3 depends on this.

## 5. Treatment-grammar parameterization (settled with user, 2026-07-06)

Two parameter kinds, both expressed in the EXISTING 0–100 weights bag (zero schema change; the
parameter dialog grows the rows automatically from the catalogue; per-texture-unit overrides
work unchanged):

- **Device licenses** — cost of USE: **0 = freely licensed**, mid = discouraged, 100 =
  effectively banned. (Same engine semantics as every weight — 0 exerts no penalty — but note
  it reads inverted next to constraint sliders; the dialog should label the group clearly.)
- **Constraints** — ordinary violation penalties once a device is used.

New catalogue group **DissonanceTreatment**, v1 rows (defaults = Fux/Jeppesen modal):

| Kind | Rule id | Default stance |
|------|---------|----------------|
| license | `passing-tone` | free on weak positions |
| license | `neighbor-tone` | lower free; upper rarer |
| license | `suspension-7-6` | free (user 2026-07-06: subtypes are individual sliders — no parent row) |
| license | `suspension-4-3` | free |
| license | `suspension-2-3` | free (against the lowest voice) |
| license | `cambiata` | licensed, shape fixed |
| license | `anticipation` | narrow license (portamento figure) |
| constraint | `unlicensed-dissonance` | effectively hard — the master rule; REPLACES blunt `consonant-downbeat` (a suspension is a LEGAL strong-beat dissonance) |
| constraint | `suspension-preparation` | preparation ≥ strike duration (Jeppesen) |
| constraint | `resolution-down-by-step` | hard in modal; later idioms loosen |
| constraint | `resolution-immediacy` | penalty for delay; Palestrina licenses the consonant interpolation |
| constraint | `dissonance-duration` | quarter-value passes; half-value only as suspension |
| taste | `dissonance-density` | ceiling on dissonant onsets per phrase |
| taste | `suspension-chains` | tolerance for 7–6 chains |

Historical presets are then nothing but different bags over the same grammar — organum bans
nearly every device, Palestrina takes the Jeppesen defaults, early tonality loosens resolution
and density. One engine; idiom identity as data.

## 6. Non-goals

- No idiom type hierarchy, no inheritance between idioms (see §1).
- No statistical fitting; slot contents come from the treatises until a corpus is available.
- The sealed-generator boundary, chronons-only timing, and rules-live-in-the-idiom decisions
  are relied on, not re-opened.
