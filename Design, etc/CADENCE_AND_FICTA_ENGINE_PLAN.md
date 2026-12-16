# The Cadence and Musica-Ficta Obligation Engine — implementation plan

Status: PLAN (2026-08-03, ruling C19). Nothing here is built. The corpus names
this engine as one unit — Phase-1 engine 7, "Cadence and musica-ficta
obligation engine" (`HISTORICAL_POLYPHONY_RULES_SOURCE_AUDITED_V1.md` §IV) —
so the ficta obligations are planned INSIDE it, not as a separate engine.

## 1. Why — the measured failure

The engine chooses each voice's closing tone independently, by summed prices
at that voice's own last attack. The cadence roles depend on each other, so
the prices corner the close. Measured on seed 12345 (2026-08-03, measures
26–30 and the piece-wide counts):

- a parallel-octave close between the chant and the soprano (E4→D4 under
  E5→D5) was the CHEAPEST legal close — every alternative was double-charged;
- the final sonority was three bare Ds (the fifth was reachable only by a
  leap the C18.2 refusal forbids upper voices);
- the bass closed by falling fourth because its penultimate tone was never
  planned to be the fifth;
- the tripled suspension shapes at penultimates produced rest-holes, not
  suspensions — the 9–8 the held tone needed has no license row, and no tie
  is ever emitted;
- only 1 of 24 closes carried an ascending-semitone arrival; free-voice C♯
  fell to zero — the priced companion pays instead of steering, because the
  reward lands one attack after the choice it should influence.

## 2. Corpus grounding

- II.14.D.1: a cadence is a DIRECTED TWO-VOICE CORE expanding or contracting
  to a perfect consonance [T/R]. D.2: supporting voices are added without
  obscuring it. D.3: ficta creates the directed semitone [T/R].
- II.14.D.4: cadence STRENGTH is graded (final interval, participating
  voices, rhythmic arrival, rests after, modal degree, register, overlap).
  D.5: the strongest cadences are reserved for major formal divisions.
  D.6: partial, evaded, and overlapping cadences are ordinary devices.
- II.13.F.3: ficta is applied "through local contrapuntal obligations —
  avoiding mi contra fa, perfecting cadences, correcting
  diminished/augmented relations" [T/R].
- II.13.C.2/3 (Ockeghem layer): cadences in a subset of voices; evaded,
  weakened, overlapped cadences. §11.C.4 [G]: cadence plan, texture plan,
  and soggetto plan are interacting but independent layers.

## 3. The model

### CadencePlan (data, one per engine phrase)

    CadencePlan(
        Phrase,                  // index into the request's phrase list
        Grade,                   // Full | Weakened | Evaded
        Degree,                  // the closing tone = the chant phrase's final
        PerVoice: [              // one entry per FREE slot
            (Slot,
             Role,               // Cantizans | Basizans | Altizans | StepClose
             ClosingPitch,       // exact pitch, not a class
             PenultimatePitch?,  // the approach obligation (null = free)
             Device) ],          // None | Susp76 | Susp43 | Susp98 | Susp23
        FinalSonority)           // the complete target: final + fifth + octave
                                 // (bare permitted only when unreachable)

The plan is pure data produced by a deterministic planner; the engine
consumes it. A caller passing no plans gets today's behavior unchanged.

### The planner (CadencePlanner, a service — D78: callable with no window)

Inputs: the phrase list with each phrase's final/penultimate/antepenultimate
chant tones; the free slots with registers and windows; the mode; the style's
prices; the seed (tie-breaks only). Steps:

1. **Grade each phrase** from form position: the piece final = Full with a
   suspension; provenance section boundaries = Full; interior phrases =
   Weakened, a style-set fraction Evaded. ([DESIGNER] draft: interior
   evasion 1 in 4 for Baseline R; 0 until auditioned.)
2. **Read the two-voice core.** The chant is the tenorizans when its phrase
   closes by descending step (2̂→1̂ — the normal chant close). The core
   partner (cantizans) is the free voice that can reach the OCTAVE above the
   phrase final by stepwise semitone ascent; its penultimate is the
   subsemitonium — THE FICTA OBLIGATION, computed per local degree: C♯
   before D, G♯ before A, F♯ before G, nothing before F or C (the semitone
   is diatonic). **Phrygian case:** a phrase closing on E is approached by
   the DESCENDING semitone F→E in the chant itself; the roles flip — the
   ascending core voice takes D→E whole tone and NO ficta exists. The
   planner knows this case explicitly.
3. **Assign the bass** (bottom register): basizans — penultimate = the fifth
   above/fourth below the final, close = the final (the C18.2 licensed
   arrival). When the fifth is out of window or conflicts, fall back to the
   stepwise close (tenorizans-under), never to an unplanned leap.
4. **Assign the remaining voice(s)**: altizans — closing tone completes the
   FinalSonority (normally the fifth); the plan LICENSES its arrival leap
   (≤ a fifth, onto a planned tone) — a planned fill overrides the C18.2
   upper-voice leap refusal, because the plan takes responsibility for it.
   Common-tone closes (repetition from the same tone) are the other normal
   altizans form and stop being charged when planned.
5. **Choose the device** per grade: Full = a suspension on the cantizans
   when its preparation is reachable (7–6 or 4–3 by position; 9–8 when the
   held tone lies a ninth over the bass — NEW license row; 2–3 for the bass
   when it is the syncopated voice). Weakened = plain stepwise clausula.
   Evaded = the core resolves but the bass steps AWAY from the final
   (deceptive motion) or a voice rests at the arrival (corpus II.14.D.6).
6. **Emit obligations.** Closing attacks become pinned candidates;
   penultimates become one-tone (or small-set) constraints; a planned
   suspension sets the voice's penultimate shape to the TIED form.

### Engine integration (JointVoiceSearchEngine)

- `JointVoiceSearchRequest.CadencePlans` (optional list).
- At a planned phrase's last/penultimate columns the candidate enumeration
  is REPLACED by the planned tones (window- and obligation-checked).
- **Fallback per phrase:** if a pin is unrealizable (window, obligation,
  categorical gate), the engine abandons THAT phrase's plan, logs one
  Inspector line ("cadence plan abandoned at phrase N: reason"), and
  re-enumerates freely — a plan must never dead-end a piece.
- The C14/C18 cadence rules stay as the JUDGE of unplanned phrases and the
  fallback path; under a plan they are satisfied by construction.
- Retired by this engine: the blanket cadential-ficta license
  (IsCadentialFicta) — the planned subsemitonium obligation replaces it;
  out-of-plan ficta stays refused. The cadence-semitone-arrival price stays
  for unplanned/fallback phrases only.

### The suspension tie (the one structural change)

A real suspension crosses the barline: preparation struck at the
penultimate measure's second half, HELD over the bar as a dissonance
against the new chant tone, resolved down by step. Today a slot never
crosses a given-note boundary. Stage 2 adds a cross-boundary slot form the
shape chooser emits only on a planner's order: one slot from the
penultimate's mid-measure THROUGH the final measure's first beat(s), then
the resolution slot. The treatment judge already knows the suspension
grammar; the 9–8 row is added to the license table with the others.

## 4. Stages

- **Stage 1 — the planned stepwise clausula.** Planner, plans in the
  request, pins + fallback, role assignment, per-degree ficta obligations,
  the altizans fill license, the complete final sonority, the 9–8 license
  row (judge-side). No ties yet: Full grades realize as stepwise clausulas.
  This alone removes every defect measured in m26–30.
- **Stage 2 — the syncope.** The cross-boundary suspension slot; Full
  grades gain real suspensions; the Landini under-third ornament as a
  style option (corpus 8.E: an option in the 6–8 family, never required).
- **Stage 3 — evasion and overlap.** Evaded grades; subset-voice cadences
  (a voice continues through a close — needs the texture planner's
  cooperation, corpus engine 10).

## 5. Tests

Planner determinism (same inputs+seed = same plans); role assignment pinned
on D-, A-, F-, G-final phrases and the Phrygian E case; ficta obligation =
local degree (G♯ before A, never C♯); pin realization end-to-end; fallback
on an unrealizable pin; the m26–30 regression (planned close has no
parallel perfects, a complete final sonority, a 5→1 or stepwise bass);
byte-identity with no plans passed.

## 6. Open [DESIGNER] decisions (numbered for his ruling)

1. Interior grades: all Weakened, or a fraction Evaded (draft 1-in-4)?
2. The altizans fill-leap license bound (draft: up to a fifth, planned
   tones only) — this deliberately amends C18.2 under a plan.
3. Stage order: is Stage 1 without ties acceptable to audition first, or
   must the syncope land with it?
4. Piece-final: Full with suspension always (draft yes)?
