# The line-shape plan: a design document for co-design

**Status: DESIGN OPEN — nothing built, nothing decided.** Written 2026-08-10
under ruling C39.4, after his order to think through how "musical internal
lines" can be formalized and his agreement with the direction reached that
morning: laxity as per-role demotion of gates to prices; a line-shape plan
object per voice per phrase; position-conditioned pricing as the context
carrier; laxity values measured from the corpus, not stipulated. This
document holds the OPEN design questions with alternatives and tradeoffs —
per the standing rule, the data-model shape is decided WITH him, not
brought to him finished. ISS-138 (line shape) is the quality debt this
serves.

## 1. The measured ground

**The numbers below were re-quoted 2026-08-16** from the enlarged
1,319-movement corpus and the ISS-162 repair. They stood on the
37-movement corpus and on a line battery that keyed voices by NAME, which
merged same-named voice pairs and cost 7,836 internal phrases. Every
figure moved; none of the design conclusions did.

- §3.1 interval grammar per voice; §3.3 contour/extrema (single early peak,
  median position **0.286 of elapsed time** — or **0.278 by note ordinal**, a
  different measure and the one a note-index PeakWindow wants — minima at the
  edges, phrase-final approach by step 65.3% across all voices).
- §3.4 (re-measured 2026-08-16 on the full corpus): the battery by voice
  position. The headline is a NEGATIVE result — internal lines keep the
  arch nearly intact (53.8% single-touch peak vs the top voice's 57.6%,
  and the peak median in time is 0.286 for BOTH); their freedom concentrates in the
  FINAL APPROACH (leaps onto the final: top 10.4%, internal 21.2%, bottom
  52.6%) and in crossing at phrase ends, not in abandoning the arch.
- §9.2 subject head shapes (re-measured 2026-08-16): heads wind (67.5% ≥ 2
  direction changes), span exactly a fourth or a fifth (66.9%), open
  long-first (53.3%).

Consequence already visible: the laxity table will be SMALL in contour
terms. The doctrine "internal lines are much freer" is measured as a few
points of arch discipline plus a different cadential approach — the model
should encode that, not a general license. **The enlarged corpus made this
conclusion stronger, not weaker**: the contour gap narrowed from six points
to four, the peak position is now identical between the two, and the
cadential gap stayed wide.

## 2. Question 1 — the role set

A voice's role decides its row in the laxity table and how strongly plans
bind it.

- **(a) Four roles**: CantusFirmus, Outer, Internal, ScaffoldLine.
- **(b) Five roles**: split Outer into OuterTop and OuterBottom. The §3.1
  and §3.4 numbers say the bottom voice is a different animal (18.4% of its
  motion in fourths and fifths against the top's 5.2%, and 52.6% final
  leaps against 10.4%): one Outer row would average two unlike things.
- **(c) Assignment**: derived automatically from the slot's position in the
  texture (lowest sounding = OuterBottom, highest = OuterTop), or declared
  per slot by the caller. Derivation is free and always right for today's
  textures; declaration allows a future texture to pin a role against
  position (a migrating cantus, ruling C37.3's threshold, will eventually
  need exactly that).

Lean: five roles, derived automatically, with an optional per-slot override
field from the start (empty everywhere today).

## 3. Question 2 — the laxity table's shape

- **(a) A tier enum per (rule, role)**: Gate / Priced(weight) / Free,
  stored as a data record beside SeamPlannerOptions (the C20.6 playground
  philosophy: values are data with practice defaults). Auditable — one can
  read off exactly which rule is demoted for whom — and each demotion is a
  visible, riled decision.
- **(b) A numeric multiplier per (rule, role)** scaling each rule's price,
  with gates as infinity. Continuous and tunable, but unreadable: a table
  of bare numbers hides which rules are demoted at all.

Lean: (a), with the Priced tier carrying its weight. The absolute floor
(never demoted for any role): melodic tritones and sevenths — corpus count
zero.

## 4. Question 3 — the LineShapePlan object

The plan object drawn per (slot, phrase) before the solve, parallel in
structure to CadencePlanEntry. Field alternatives, minimal to fuller:

- **Minimal**: PeakWindow (a given-note index range where the line's
  maximum should fall), PeakTone (a pitch or a degree), AmbitusSpan
  (semitones), FinalApproach (Step / Repeat / Leap — drawn per role from
  the §3.4 mix).
- **Fuller**: the minimal fields plus planned minima placement (edges),
  a contour class for the body, and a tessitura center distinct from the
  window's center.
- **Binding strength**: one scalar per role in a profile record (simple;
  one dial per role), or a per-plan field (lets single phrases bind
  differently — more machinery, no measured need yet).
- **How drawn**: seeded, from the corpus distributions (§3.3/§3.4),
  conditioned on role. Under free fabric, drawn from the FormPlan's
  coordinates (position within the point, C34 item-4 measures).

Lean: start minimal with the profile-level binding scalar; grow fields only
when an audition names the missing one.

## 5. Question 4 — position-conditioned pricing

The engine prices a candidate today mostly from local context. The plan
gives every decision two global coordinates: fraction of the phrase
elapsed, and signed distance to the planned peak window. Two depths:

- **(a) Plan-relative pricing only**: the shape plan's conformance price is
  the sole global term. Cheapest; everything else unchanged.
- **(b) Conditioned distributions**: interval preferences themselves keyed
  on the coordinates (the item-4 decile tables). Stronger, dearer to
  measure and to tune; can follow (a) later without rework.

Lean: (a) first, measured; (b) when the item-4 tables exist.

## 6. Question 5 — the scaffold's internal line

The free-fabric scaffold's filler (interim: the finalis, C39.2) becomes the
first client: role ScaffoldLine, no pair rules at all, only the line
functional — the purest line-composer the model admits. The open structural
decision (his): does the scaffold's interior line acquire READERS — the pin
source when Phase 3's threading runs with no chant, the seam consonance
reference between points? If yes, its musicality matters and the plan
binds; if it stays unread, the interim constant already suffices and this
client waits.

## 7. LIMITATIONS

1. Whether arch-conformance pricing yields musical lines or stiff ones is
   unknowable until audition — the plan may over-bind; the binding scalar
   exists to be turned down, but its right values are unmeasurable in
   advance.
2. The multi-scale weights (plan conformance against local grammar) are
   designer values awaiting his tuning.
3. Compute cost: pricing is per-candidate arithmetic (cheap in principle),
   but the effect on solve rates is unmeasured; the standing gates
   (solve rate, wall time) apply to every phase of this work.
4. Nothing here touches declamation, text, or rhythm-profile quality —
   melodic shape only.

## 8. What is needed from him

1. The role set: four or five, and whether assignment is derived,
   declared, or derived-with-override (§2).
2. The laxity table's shape: tier enum or multiplier (§3).
3. The LineShapePlan's starting fields: minimal or fuller, and where the
   binding strength lives (§4).
4. Position pricing depth: plan-relative first, or straight to conditioned
   distributions (§5).
5. The scaffold-line reader decision (§6).

## 9. Constraints recorded 2026-08-20 (rulings C61 and C62)

His 2026-08-20 stream reopened this front as a LINES-FIRST question: the
top line written first with a shape objective, the other voices fitted to
it. The same day he had the SYNTHETIC TOP LINE measured (the highest
sounding pitch at every instant): it is a RELAY — one voice holds it a
median two and a half semibreves, hands off about once every five
semibreves, two thirds of hand-offs are crossings with both voices
sounding, arrivals above are imitation entries a third of the time, and
whether an entry is heard arriving above depends on which voice enters.
The measurement commission, its provisional numbers and the scripts:
`PALESTRINA_SYNTHETIC_TOP_LINE_MEASUREMENT_SPEC.md` (both trees; the
palestrina thread records it, his "Yes" of 2026-08-20). So "the highest
line first" can only mean a TENURE PLAN (who holds the top, when, how each
hand-off happens), with each tenure's own shape inside it. **The plan for
that — data model alternatives, engine integration, five gated phases, the
five questions of this document answered by its §6 assumptions until he
rules — is `TOP_LINE_TENURE_PLAN.md` (2026-08-20).** Whatever construction he rules (top slot as a shaped line
first / composite top line first / pricing only), two constraints bind it:

1. **C61 -- do not preclude the agent mode.** The audit is the debugging
   and tweaking surface; the target is an agent composing over patches of
   the project's piano roll (which maps directly to the score) with the
   user interacting at a dead end (ISS-178). The failure point stays
   identifiable, the constraining material at it stays addressable, the
   search stays callable with no window.
2. **C62 -- fixity follows authorship.** A user-supplied line is absolute
   (modified only with note-by-note permission); a system-written line,
   even one marked preferred, is revisable -- a failed fit means try
   another melody. OPEN, his: how the next melody is chosen -- blind
   redraw, rewrite at the failure point from the failure information, or
   ranked shaped candidates tried in preference order.
