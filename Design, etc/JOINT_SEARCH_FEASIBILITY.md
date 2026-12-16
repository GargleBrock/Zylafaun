# Joint all-voice search — feasibility analysis (2026-08-30)

Authorized by the user 2026-08-30 as an investigation only ("I don't know if I
want it done. We are just investigating."). Nothing is built; nothing is
decided. This document records the question, the measurement, the numbers, and
what they support.

## The question

The engine composes voices in stages — soprano to the end, then bass, then the
inner voices — freezing each finished voice. A later voice can collide with the
frozen context and die. The proposed alternative was ONE search in which every
voice's every note stays revisable until the whole fabric passes. Is that
rewrite (a) needed, and (b) affordable?

## Method

A temporary probe (never committed; recipe below) ran the standard sweep — 20
seeds × two textures (1 above + 2 below, and 1 above), free fabric, corpus
chants, 7 form points — with two instruments inside the engine:

1. **Survivor counts**: at every pitch decision, how many candidate tones
   survived all enumeration-level gates (window, mode, melodic bans, pins,
   pair-categorical, future-pin), bucketed by how many other voices were
   sounding and judged; plus, at every figure decision, how many rhythm shapes
   were offered.
2. **Zero-event classification**: whenever a decision yielded ZERO candidates,
   the enumeration was re-run (side-effect-free: memo bypassed, pin-failure
   valves gated off) with each single committed voice hidden, then with all of
   them hidden. Classification:
   - **self-kill** — zero even with every committed voice hidden: the voice's
     own line, window, or mode did it; no jointness of any kind could help;
   - **single-blocker** — hiding ONE committed voice opens candidates: moving
     one note of one frozen voice would have relieved the moment;
   - **coalition** — no single hiding opens it, hiding all does: only joint
     revision of several voices helps. This is the only class that argues for
     the full rewrite.

Sampled at 400 classified zero-events per deployment. The probe did not perturb
the search: solve outcomes reproduced the known results exactly (38 of 40;
seeds 7 and 19 failing at VisitCapExhausted).

## The numbers

Totals over 2,537,329 pitch decisions and 934,341 figure decisions:

| Quantity | Value |
|---|---|
| Mean surviving pitch candidates per decision | **3.78** |
| … with no committed voice judged | 6.92 |
| … with three committed voices judged | 3.71 |
| Zero-survivor decisions | 242,932 (9.6%) |
| Mean figure options per given note | **4.69** |

Zero-event classification (7,501 classified):

| Class | Count | Share |
|---|---|---|
| self-kill | 2,297 | **31%** |
| single-blocker | 4,768 | **64%** |
| coalition | 436 | **5.8%** |

Of the single-blocker events, 4,104 opened under exactly one hiding and 664
under either of two. The two failing seeds show the same anatomy (seed 7:
300/400 single-blocker; seed 19: 257/400). In the two-voice texture coalitions
are structurally impossible (one committed voice) and measured zero.

## What the numbers support

1. **The full joint rewrite is not justified by the kill anatomy.** Only 5.8%
   of stuck moments require moving more than one frozen voice. 31% cannot be
   helped by any jointness at all — they are the voice's own gates, ordinary
   backtracking fodder. The dominant case, 64%, needs exactly ONE note of ONE
   frozen voice moved.
2. **The dominant case names a cheaper middle form: a bounded repair
   operator.** When a decision zeroes and one committed voice is the blocker,
   a local revision of that one note — re-judged against its own context —
   relieves the moment without dismantling the phase architecture. This was
   listed as a middle form in the 2026-08-30 discussion; it is now the
   evidence-backed one. It is NOT designed and NOT built; its rules (what may
   never be revised — pinned tones? cadence tones? how many revisions per
   phrase?) are the user's design pass if he wants it at all.
3. **Cost of the full rewrite, bounded from the measurements.** Per-voice
   own-line domains are small (≈7 tones), which favors constraint-propagation
   machinery in principle; but the joint state couples ≈4 voices × hundreds of
   columns of pitch variables PLUS a figure variable of domain ≈4.7 per voice
   per given note — the rhythm itself is search state, which most joint-search
   literature machinery does not carry. The one house experiment in the joint
   direction (the C10-12 windowed negotiation, two voices only) solved 0 of 20
   at every step budget offered — 250k, 1M, 4M — while the staged build solved
   20 of 20 in ≈4,870 steps. A purpose-built joint engine would use different
   machinery than that rung, so this is a warning, not a proof; but every
   measured fact here points the same way.
4. **The staged architecture's real cost is concentrated and addressable.**
   9.6% of decisions zero; two-thirds of those have a single nameable blocker.
   The phased visibility plan (C74 continued: same-voice visibility, seam
   coordination, fuller judgment at prescribed statement tones) attacks the
   same anatomy from the prevention side; the repair operator would attack it
   from the cure side. Either or both reach most of the benefit the rewrite
   promises, at a small fraction of its cost.

## Limitations of the measurement

- Classification covers enumeration-level zeros only. Sonority-level refusals
  at placement time (preparation, resolution, ceiling) are outside it; their
  friction is real and unclassified here.
- Hiding a voice is a proxy for revising it: single-blocker means "removal
  opens candidates", which overstates what a bounded revision can do (the
  revised note must itself remain legal in its own context). The 64% is an
  upper bound on the repair operator's reach, not its yield.
- Sampled (first 400 zeros per deployment), so early-piece zeros are
  overrepresented in long runs.
- One chant supply, seeds 1–20, two textures, free fabric only.
- A compound zero classifies by the whole gate set at once; which single gate
  did the killing is not recorded here (the ISS-209 instruments cover that
  separately).

## Reproduction

Temp xUnit test `JointFeasibilityProbeTemp.cs` + TEMP instrumentation in
`JointVoiceSearchEngine.cs` (survivor counters at Enumerate's tail; a
`_probeMaskSlot`/`_probeMaskAll` hiding check in `SoundingOthers`'s free-voice
loop; memo and pin-valve guards under `_probeInMask`). Both deleted after this
report; recreate from this description. Output env var `ZY_PROBE_OUT`; report
archived beside the session's other probe reports.

## Standing decision points (the user's, none taken)

- Whether the staged architecture stands (the deeper-repair plan's structural
  decision — this analysis is input to it).
- Whether the bounded repair operator gets a design pass.
- The full rewrite itself: on these numbers, not recommended; his call.
