# Diatonic Modality — Style Settings Research

**Status:** research deliverable, 2026-07-25, commissioned by the user ("develop settings
for as many of our schools and composers as we have for diatonic modality"). NOTHING in
this document is wired. Every numeric value is a **draft baseline for the user's
correction** — the same standing the FloridProfile draft has. Value provenance flags:

- **[TREATISE]** — the value restates a rule a period treatise states categorically.
- **[DESIGNER]** — a hand-set default informed by the sources' stated contrasts but not
  numerically derivable from them (the ISS-093 honesty convention).

**Companions:** `DIATONIC_MODALITY_STYLE_TIMELINE.md` (the 20 labels and their
provenance), `PostChant_to_PreFranco-Flemish_Theory.md` (the theory survey this document
draws on), `IDIOM_DIMENSION_FOUR_SLOT_MODEL.md` (where a style setting lives: slots 2+3,
bundled by slot 4), `FLORID_ORGANUM_CALLER_DESIGN.md` (caller parameters are style
valuation too), ISS-093 (the Palestrina/Byrd/Lassus triangle — **the user's own research,
pending; this document does not preempt it**), ISS-094 (the pre-Palestrina station chain,
parked; this document supplies its preset content for when it is unparked), ISS-100
(four-slot build queue).

---

## 1. What a "style setting" can be written against TODAY

A style setting is data in slots 2 and 3 of the four-slot model. The full surface that
exists right now:

1. **Dissonance judge id** (slot 2) — one of three: `species-table` (fourth dissonant;
   Renaissance classification), `treatment-grammar` (same classification, licenses/
   constraints grammar), `treatment-grammar-medieval` (fourth a perfect consonance;
   thirds/sixths imperfect).
2. **Rule-weight bag** (slot 3) — 0–100 values over `ModalRuleCatalogue`. **Wired today:
   12 general rules + 11 DissonanceTreatment rows.** The other 22 catalogue rows are
   visible but inert — a style bag that sets them does nothing until they are wired.
   Licenses read inverted (0 = freely licensed, 100 = banned).
3. **Species** — `FloridStylePolicy`: the label itself selects `Florid` (today: Aquitanian
   polyphony, Notre Dame polyphony) or `OneToOne` (everything else).
4. **Florid caller parameters** — the FloridProfile content (per-position density, jitter,
   cap, tolerance, climax range). Currently one global draft; the design doc anticipates
   per-style profiles.
5. **Texture applicability** — `StyleTextureApplicability` (which textures light the
   label). Already authored for all 20 labels; a filter, not a valuation.
6. **Free-voice counts** — per texture unit, up to 4 free voices + the CF (5 total).
7. **Persisted identity** — `StyleLabel` / `StyleYear` / `BaseIdiomName` on the agent.

Everything a style needs that is NOT expressible in this surface goes to §4 (new
controls/parameters).

---

## 2. The two reference baselines

Historical presets are bags over one grammar (four-slot model §5). Rather than 19
unrelated bags, every profile below is stated as **deltas from one of two baselines**.

### Baseline M — "medieval florid" (judge `treatment-grammar-medieval`)

For the sustained-tenor and pre-1300 styles. The suspension grammar is anachronistic
before the 14th century, so the suspension rows are priced out; stepwise ornamental
dissonance is cheap; the perfect-consonance frame is hard.

| Row | Value | Basis |
|---|---|---|
| passing-tone (license) | 10 | [TREATISE] ornamental stepwise dissonance is the florid vocabulary |
| neighbor-tone (license) | 15 | [DESIGNER] |
| suspension-7-6 / 4-3 / 2-3 (licenses) | 85 | [TREATISE] suspension syntax is not yet a device; 4-3 additionally cannot fire under the medieval table |
| cambiata (license) | 70 | [DESIGNER] the codified figure is later |
| anticipation (license) | 40 | [DESIGNER] |
| unlicensed-dissonance | 65 | [DESIGNER] freer surface than Palestrina |
| suspension-preparation | 40 | [DESIGNER] moot while suspensions are priced out |
| resolution-down-by-step | 45 | [DESIGNER] resolution direction not yet doctrinal |
| resolution-immediacy | 50 | [DESIGNER] |
| no-parallel-fifths | 30 | [TREATISE] parallel perfects are the older aesthetic, not an error |
| no-parallel-octaves | 50 | [DESIGNER] |
| prefer-contrary-motion | 30 | [DESIGNER] |
| begin-perfect / end-perfect | 95 | [TREATISE] |
| stepwise-cadence-approach | 70 | [DESIGNER] |
| consonant-downbeat | superseded by the treatment grammar | — |
| mode-membership | 90 | [TREATISE] |
| max-leap / no-melodic-tritone / spacing-limit | keep engine defaults | [DESIGNER] |

### Baseline R — "Renaissance strict" (judge `treatment-grammar`)

The Jeppesen reading of Palestrina — the four-slot doc names Jeppesen "the primary source
for the treatment-grammar judge." This is also the Palestrina corner of the ISS-093
triangle, so when the user's triangle research lands, **Baseline R and the P corner must
be the same data**.

| Row | Value | Basis |
|---|---|---|
| passing-tone (license) | 10 | [TREATISE] weak-position stepwise passing |
| neighbor-tone (license) | 20 | [TREATISE] lower neighbor freer than upper; one row today, so a mean |
| suspension-7-6 (license) | 10 | [TREATISE] |
| suspension-4-3 (license) | 10 | [TREATISE] |
| suspension-2-3 (license) | 15 | [TREATISE] |
| cambiata (license) | 25 | [TREATISE] licensed, bounded figure |
| anticipation (license) | 40 | [TREATISE] short, weak, descending, mostly cadential |
| unlicensed-dissonance | 95 | [TREATISE] the master claim of the style |
| suspension-preparation | 90 | [TREATISE] preparation ≥ strike duration |
| resolution-down-by-step | 90 | [TREATISE] |
| resolution-immediacy | 85 | [TREATISE] |
| no-parallel-fifths / no-parallel-octaves | 100 | [TREATISE] |
| prefer-contrary-motion | 60 | [DESIGNER] |
| begin-perfect | 80 | [TREATISE] |
| end-perfect | 95 | [TREATISE] |
| stepwise-cadence-approach | 85 | [TREATISE] |
| mode-membership | 90 | [TREATISE] |
| Unwired rows a Palestrina bag wants once wired: stepwise-preference 70, leap-recovery 90, single-climax 70, no-outlined-dissonance 80, avoid-harmonic-tritone 70, mi-contra-fa 70, dissonance-density 70, suspension-chains 40 | | [DESIGNER], leap-recovery 90 = ISS-093 P-corner 0.90 |

---

## 3. Per-style settings profiles (all 20 labels)

Each profile: judge / species / textures (as already authored in
`StyleTextureApplicability`) / default free voices / bag deltas / what it needs that does
not exist (→ §4 references N1–N13) / sources.

### 3.1 Plainchant (750–900)

Monophony. The agent always adds voices, so this label correctly grays for every texture
and **has no counterpoint settings profile**. Its generative content is the chant
generator itself. No work.

### 3.1a Drone (contended) (750–900) — built 2026-12-28, ruling C211

- **What it is:** the chant over the mode's final, and nothing else. No voice is searched
  for, so the style has no judge at work and no bag; the chant is not changed.
- **Textures:** cf-drone and cf-intermittent-drone (its own); they suit Early organum too.
- **Free voices:** 0 above / 1 below (the drone).
- **Value:** `DroneProfile/Sounding`: Held (shipped), Breathing, Reiterated [DESIGNER].
- **Status of the practice:** described in the *Scolica enchiriadis* (Taruskin's reading);
  its use before organum is contended, and the label says so.
- **Not built:** a drone that moves between degrees of the mode.

### 3.2 Early organum (890–1080)

- **Judge:** needs the **Enchiriadis consonance table** (→ N1): sanctioned simultaneities
  are unison, fourth, fifth, octave ONLY; thirds are not imperfect consonances here —
  they are unclassified/dissonant [TREATISE, *Musica enchiriadis*]. Until N1 exists,
  `treatment-grammar-medieval` is the least-wrong stand-in (its thirds are too legal).
- **Species:** OneToOne (correct — note-against-note is the practice).
- **Textures:** the drone textures + organum-a/b (already authored; the oblique
  enchiriadis practice is the drone textures' historical model).
- **Free voices:** 0 above / 1 below (the vox organalis below the chant) [TREATISE].
- **Bag (from M):** suspensions 95; passing-tone 50 (ornamental dissonance minimal in the
  written sources); unlicensed-dissonance 90; no-parallel-fifths 0 — but note a 0 penalty
  only PERMITS parallels; strict parallel organum **mandates** them, which no penalty bag
  can express. True parallel organum is the **transform** ISS-094 already names (→ N10).
- **Cadence:** the occursus — oblique convergence to the unison [TREATISE, Guido] (→ N3).
- **Verdict:** approximable now (oblique/drone side); exact only with N10 + N1.

### 3.3 Aquitanian polyphony (1080–1160) — already live

- **Judge:** `treatment-grammar-medieval` (built, selected automatically). **Species:**
  Florid (built). **Free voices:** 1/0.
- **Bag:** Baseline M as-is.
- **FloridProfile (→ N7):** unmeasured, freely-flowing duplum; draft per-style values:
  opening 2, interior 2–4, penultimate 2, final 1 (= the current global draft — this IS
  the style the draft was written from).
- **Needs:** nothing to be itself at the current approximation level. ISS-094 deliberately
  builds no dedicated generator here (unmeasured rhythm = a codified guess); the florid
  caller is our honest reading of that limit.

### 3.4 Notre Dame polyphony (1160–1250) — live, undifferentiated from Aquitanian

- **Judge/species:** as Aquitanian (built).
- **What distinguishes it (all future):** the six **rhythmic modes** in discant/copula
  sections (→ N8a, the declared Stage 2 of the florid design); organum purum vs discant
  as intra-style sections; 3–4 voice organum triplum/quadruplum (free voices 2–3 above,
  possible today as counts, but the upper-voice pair needs voice-exchange and aligned
  phrase structure the composer does not do — → N9's simplest ancestor).
- **Bag deltas (from M):** no-parallel-fifths 20 (upper-voice pairs move in parallel
  perfects freely) [TREATISE, the repertory]; prefer-contrary-motion 25.
- **FloridProfile:** denser than Aquitanian in organum purum — interior 3–5 [DESIGNER].
- **Verdict:** honest today as "sustained-tenor florid"; becomes NOTRE DAME with N8a.

### 3.5 Ars antiqua (1250–1320)

- **Judge:** needs the **Franconian consonance table** (→ N1): perfect = unison, octave;
  intermediate = fourth, fifth; imperfect = both thirds; **sixths are discords** (M6 an
  imperfect discord, m6 a perfect discord) [TREATISE, Franco c. 1280]. No current judge
  has sixths dissonant.
- **Species/rhythm:** the motet is a mensural, texted, layered genre — Franconian
  mensuration (→ N8b) gates any real generator. Approximation now: OneToOne over
  cf-upper-free, 2 above / 0 below.
- **Bag (from M):** suspensions 90; unlicensed-dissonance 70 (Petronian surfaces are
  busy); no-parallel-fifths 40.
- **Cadence:** double-leading-tone cadence enters late in the span (→ N3).
- **Verdict:** parked behind N1 + N8b except as a crude 1:1 preset.

### 3.6 Ars nova (1315–1377)

- **Judge:** medieval table, but the fourth against the LOWEST voice is now treated as
  needing resolution [TREATISE trend] — the table wants the "fourth dissonant against
  the bass, consonant above" refinement (→ N1, the contextual-fourth rule).
- **Rhythm:** tempus/prolatio mensuration + **isorhythm (talea/color)** — generator-class
  (→ N8b, N8c). ISS-094: the isorhythmic tenor fits the tree as abstract root-adjacent
  structure (talea/color as a numeric-ratio rhythm assignment near the root — exactly the
  rhythm-override model).
- **Bag (from M):** suspensions 60 (syncopated dissonance is entering the language);
  resolution-down-by-step 70; unlicensed-dissonance 75; prefer-contrary-motion 45.
- **Cadence:** double-leading-tone standard; directed cadential ficta (→ N3, N4).
- **Free voices:** 2 above / 0 below (triplum + motetus over the tenor; the contratenor
  shares the tenor's register — inexpressible today, → N6 register windows).
- **Verdict:** preset-able as a loose 1:1 bag now; itself only with N8b/N8c.

### 3.7 Ars subtilior (1377–1420) — deliberate SKIP

ISS-094 ruling stands: no generator; a dead-end refinement. At most an extreme proportion
preset once N8b exists. The label stays on the wheel as context. No settings work.

### 3.8 Trecento polyphony (1330–1420)

- **Judge:** `treatment-grammar-medieval`.
- **Species:** the madrigal/caccia cantus is florid over a slower tenor — **candidate for
  joining `FloridStylePolicy`** (question Q3 for the user). If joined: its own
  FloridProfile, more even density than the organum styles [DESIGNER].
- **Bag (from M):** limit-parallel-imperfects 5 (parallel-imperfect chains are idiomatic —
  the row must be wired to matter); suspensions 70; unlicensed-dissonance 70.
- **Cadence:** the **under-third (Landini) cadence** — 7th degree steps down to the 6th
  before the final — an escape-tone figure the treatment grammar has no license row for
  (→ N3, the `escape-tone-cadential` license) [TREATISE-era repertory, name modern].
- **Free voices:** 1 above / 0 below (2-voice core; 3-voice with 1/1).

### 3.9 Contenance angloise (1400–1453)

- **Judge:** needs the **panconsonant English table** (→ N1): thirds and sixths full
  consonances; fourth demoted toward dissonant-in-context; the working set becomes
  {unison, 3, 5, 6, 8} [TREATISE claim quoted in the theory survey — "the single largest
  quantitative shift in the consonance/dissonance boundary"].
- **Bag (from R, notably):** unlicensed-dissonance 98; every license ≥ 40 except
  passing-tone 30 — the Dunstaple sound is dissonance SCARCITY [DESIGNER];
  no-parallel-fifths 90; limit-parallel-imperfects 0 (6-3 chains idiomatic — wire it).
- **Texture:** English discant / faburden — chains of 6-3 sonorities around the chant.
  A penalty bag cannot produce a chain; this is the **fauxbourdon-family transform**
  (→ N10).
- **Free voices:** 1 above / 1 below (chant in the middle voice, faburden) [TREATISE].

### 3.10 Burgundian (Du Fay) (1420–1470)

- **Judge:** `treatment-grammar` (the Renaissance classification is now right: fourth
  against the bass dissonant).
- **Bag (from R):** suspensions 15–20 (the 4-3 cadential suspension is now the cadence's
  motor) [TREATISE]; unlicensed-dissonance 85; cambiata 40; anticipation 30.
- **Cadence:** octave-leap cadence and Landini figure beside the suspension clausula
  (→ N3); **cadential ficta** (subsemitonium) standard (→ N4).
- **Texture:** written fauxbourdon = the N10 transform (chant on top, sixths below,
  sung fourth between); free composition = cf-lower-free / free-voices, 1 above / 1 below
  (cantus–tenor–contratenor).
- **Verdict:** bag preset-able NOW (minus cadence forms); fauxbourdon needs N10.

### 3.11 Franco-Flemish polyphony (umbrella, 1450–1560)

The umbrella lane over the three generation spans. **Proposal (question Q2):** the
umbrella label carries NO bag of its own; selecting it resolves to the generation span
under the reticle year (Ockeghem / Josquin / Gombert–Willaert). A composer-family label
should not average three distinct practices.

### 3.12 Ockeghem (1450–1485)

- **Judge:** `treatment-grammar`. **Bag (from R):** suspension rows 20;
  resolution-immediacy 70; unlicensed-dissonance 85; stepwise-preference 60 (wire);
  single-climax 30 (wire — the long line is deliberately non-arched); anti-stasis 30.
- **Character needing new machinery:** cadence EVASION as a positive practice — interior
  cadences elided/overlapped (→ N3's cadence-rate/evasion parameter, which is also
  ISS-093 knob 1 — one parameter, both eras); bass register extension (→ N6);
  systematic imitation LOW but present (→ N9, degree ≈ 0.2).
- **Free voices:** 2 above / 1 below of the tenor CF (4-voice standard) [TREATISE-era].

### 3.13 Josquin (1480–1521)

- **Judge:** `treatment-grammar`. **Bag (from R):** near-R; unlicensed-dissonance 90;
  suspension rows 12; anticipation 30.
- **Character:** **pervasive imitation** — points of imitation as the structural default,
  paired-voice writing, clear text-aligned cadences. This is the capability gate: the
  composer writes voices against fixed voices; no imitation planner exists (→ N9 —
  the largest single absence this whole document meets).
- **Cadence rate:** high and syntactic (→ N3).
- **Free voices:** 2 above / 1 below (4 voices).
- **Verdict:** the bag is preset-able; the STYLE is unreachable until N9.

### 3.14 Gombert–Willaert (1520–1560)

- **Judge:** `treatment-grammar`. **Bag (from R):** suspension rows 10;
  suspension-chains 20 (wire); dissonance-density 60 (wire); unlicensed-dissonance 92.
- **Character:** continuous non-cadencing imitation — cadence-evasion near maximum
  (→ N3/N9); 5–6 voices, few simultaneous rests (→ N6's rest-density parameter);
  ISS-094 names this station "the pre-Palestrina preset" — its bag SHOULD be Baseline R
  with evasion turned up and density fuller, which is exactly what the deltas say.
- **Free voices:** 3 above / 1 below (5 voices — at today's cap).

### 3.15 Classical polyphony (1550–1600) — the ISS-093 triangle

This label IS the triangle (StationRef "Triangle"). **The user is supplying the triangle
research himself** (ISS-093; 12 continuous knobs with P/B/L corner defaults already
recorded there). Settings work here = wiring the triangle, not authoring a bag in this
document. Baseline default while untuned: the P corner = Baseline R. **This document
deliberately adds nothing to ISS-093's content.**

### 3.16 Roman school (1550–1620)

The Palestrina corner as a named preset: **Baseline R verbatim**, plus the ISS-093 P
corner values for the knobs that exist only in the triangle vocabulary (cadence evasion
0.75, false relation 0.00, leap-recovery 0.90, exposed-dissonance 0.05 …). One data
source, two access points (triangle corner / timeline label) — do not fork the values.

### 3.17 English Tudor polyphony (1540–1623)

The Byrd corner as a named preset. **Bag (from R):** mi-contra-fa 20 (wire — cross-
relation tolerance is the audible signature); unlicensed-dissonance 90; suspension rows
12. **Needs:** the **false-relation / English-cadence license** (→ N13; = ISS-093 knob 2,
B corner 0.55) — simultaneous or adjacent raised-and-natural seventh degree at the
cadence; no current row can license a specific cross-relation. Free voices 3/1 (5–6
voices typical). Harmonic directedness (knob 3, B = 0.70) has no machinery — triangle-era
question, stays in ISS-093.

### 3.18 Venetian school (1550–1610)

- **Non-polychoral motets:** the Gombert–Willaert bag (Willaert is that generation).
- **The signature — cori spezzati / polychoral antiphony:** structurally out of reach:
  two+ four-voice choirs exceed the 5-voice cap and the single-CF Option-B shape (→ N11,
  generator-class). The homophonic-declamation alternation dial (→ N12; = ISS-093 knob 7)
  is the nearest reachable parameter.
- **Verdict:** label resolves to 3.14's bag today; polychoral is a declared gap, not a
  preset.

### 3.19 Stile antico (1600–1750)

The codified register: **Fux 1725 species discipline**.

- **Judge:** `species-table` — the one style whose historically honest judge IS the
  species table (Fux's pedagogy, already our default judge).
- **Bag:** Baseline R with every constraint saturated: unlicensed-dissonance 100,
  suspension-preparation 100, resolution rows 95–100, parallels 100, begin/end-perfect
  100; licenses unchanged from R (the species vocabulary is exactly R's device list).
- **Free voices:** any 2–4 voice species setting.
- **Verdict:** fully preset-able TODAY with zero new machinery — the cheapest complete
  style on the wheel.

---

## 4. New controls, parameters, and capabilities the research requires

Ordered register. Names are functional proposals — **each new term needs the user's
approval before it appears in UI or code** (naming convention).

- **N1 — Consonance table as data.** Slot 2 today is three hard-coded classifications.
  The research needs five: Enchiriadis {1,4,5,8}, Franconian (sixths discordant, graded),
  Medieval (built), English panconsonant ({1,3,5,6,8}, fourth demoted), Renaissance
  (built) — plus the contextual-fourth rule (dissonant against the lowest voice only).
  Proposal: the treatment-grammar judge takes an interval-classification table as a
  constructor parameter; tables are named data, listed beside the judges.
- **N2 — Style-seeded preset mechanism.** Agreed in principle 2026-07-07, unbuilt:
  selecting a style seeds the refinement drawer with the style's baseline bag; the agent
  stores only deviations (override layer). This document's §3 bags are exactly the seed
  data. Also solves the recorded slider-scale problem (default-1 looks like 0).
- **N3 — Cadence vocabulary section.** A style's cadence practice = (a) a set of licensed
  cadence FORMS: occursus, double-leading-tone, under-third/Landini escape tone,
  octave-leap, suspension clausula, evaded; (b) a cadence-rate/evasion parameter
  (identical to ISS-093 knob 1 — one parameter serving both eras). The drawer's planned
  "cadence vocabulary + rate" section, now with concrete content.
- **N4 — Ficta policy object.** ISS-100 queue item 3, unchanged: none / cadential
  subsemitonium / una-nota-supra-la / English false-relation tolerance as policy data,
  not PCS enlargement. The style profiles above give it its first real consumers.
- **N6 — Voice-count and register profile.** Free-voice counts exist; REGISTER does not:
  Ockeghem's bass extension, the Ars nova contratenor sharing the tenor's register, and
  rest-density (few simultaneous rests, Gombert) all need per-style register windows /
  rest-density parameters on the placement topology.
- **N7 — Per-style FloridProfile.** The florid design's own §5 hook: a style's profile
  covers its evaluator weights AND its caller parameters (density curve, tolerance,
  climax range). Aquitanian vs Notre Dame vs (possibly) Trecento differ here.
- **N8 — Rhythm capabilities (generator-class).** (a) Rhythmic modes for Notre Dame
  discant (florid design Stage 2); (b) mensural apparatus — tempus/prolatio as a
  channel-level rhythmic type, built ONCE (ISS-094's decomposition), gating Ars antiqua
  and Ars nova; (c) isorhythm (talea/color) as a root-adjacent rhythm assignment. Also
  unblocks the three visible-unwired treatment rows (duration/density/chains).
- **N9 — Imitation planner.** The single largest absence: points of imitation, entry
  interval/time-lag sets, paired voices, degree-of-imitation dial. Gates Josquin and
  Gombert–Willaert outright, colors Ockeghem, and is a declared ISS-093 axis. Belongs
  with the C9 multi-voice engine thread (fixed voices → soprano → bass → inner voices),
  since imitative entries are precisely voices composed against prior voices.
- **N10 — Deterministic transforms as textures.** Parallel-organum transform (Early
  organum) and fauxbourdon-family transform (contenance angloise, Burgundian): chains a
  penalty bag cannot express; ISS-094 already classes both "cheap, near-deterministic,
  freedom dials saturate to zero."
- **N11 — Polychoral structure.** Venetian cori spezzati: multiple choirs, antiphonal
  exchange — exceeds the 5-voice cap and the single-CF shape. Recorded as a gap;
  no design proposed here.
- **N12 — Texture-alternation dial.** Imitative↔homophonic alternation rate + regularity
  (ISS-093 knobs 7–8) — Venetian/Lassus-side; listed so the timeline styles and the
  triangle share one parameter, not two.
- **N13 — False-relation license row.** A DissonanceTreatment license for the specific
  cross-relation figure (English cadence). Distinct from mi-contra-fa (which penalizes;
  this LICENSES a named figure).
- **Wiring debt (no new design):** the profiles above repeatedly reach for catalogue rows
  that exist but are unwired — stepwise-preference, leap-recovery, single-climax,
  no-outlined-dissonance, limit-parallel-imperfects, avoid-harmonic-tritone,
  mi-contra-fa, voice-crossing, dissonance-density, suspension-chains. Wiring these is
  cheaper than any N-item and multiplies what presets can differentiate.

---

## 5. Implementation order (cost-ranked tiers)

- **Tier 0 — bags only, zero new machinery:** Stile antico (complete), Roman school
  (= Baseline R), Gombert–Willaert, Ockeghem (approximate), Josquin (bag only),
  Burgundian (minus cadence forms), Trecento (minus Landini license), per-style
  FloridProfile numbers for Aquitanian/Notre Dame. Requires only N2 (the preset seeding
  mechanism) to be USEFUL — without N2 there is nowhere to put a baseline bag.
- **Tier 1 — small engine additions:** the wiring debt (existing rows), N1 consonance
  tables, N3 cadence forms + rate, N4 ficta policy, N13 false-relation license. Unlocks:
  Early organum (approx.), Ars antiqua (approx.), Ars nova (approx.), contenance
  angloise (approx.), English Tudor, real Burgundian/Trecento cadences.
- **Tier 2 — transforms:** N10 (parallel organum, fauxbourdon). Completes Early organum,
  contenance angloise, Burgundian.
- **Tier 3 — capabilities:** N7 per-style florid profiles, N9 imitation (with the C9
  engine work), N6 register/rest-density. Completes Notre Dame differentiation begins,
  Ockeghem/Josquin/Gombert become themselves.
- **Tier 4 — generator-class:** N8 mensural/isorhythm (Ars antiqua, Ars nova), N11
  polychoral (Venetian). N8a rhythmic modes (Notre Dame discant).
- **Standing outside the tiers:** Classical polyphony / the triangle waits for the
  user's ISS-093 research; Ars subtilior stays skipped; Plainchant needs nothing.

---

## 6. Questions for the user

1. **Preset seeding (N2):** confirm the agreed model — selecting a style loads its
   baseline bag into the refinement drawer, and the agent saves only deviations. Should
   the seeded values be visually marked (so you can see where you deviated)?
2. **Franco-Flemish umbrella label:** may it resolve to the generation under the reticle
   year instead of carrying its own bag (§3.11)?
3. **Trecento and florid:** should Trecento join `FloridStylePolicy` (florid cantus over
   slower tenor), with its own profile, or stay 1:1?
4. **Naming approvals:** proposed new terms before any UI/code: "consonance table,"
   "cadence vocabulary," "ficta policy," "imitation plan," "false-relation license."
   Correct or replace freely.
5. **Roman school = P corner:** confirm one shared data source for Baseline R, the
   Palestrina triangle corner, and the Roman school preset (§3.16), so the three never
   drift apart.
6. **Value review:** every [DESIGNER] number in §2–§3 is yours to correct — the tables
   are written to be edited in place in this file.
