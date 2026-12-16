# Texture → Placement Semantics — Proposal for Sign-off

**Status:** PROPOSAL — awaiting the user's decision. Written 2026-07-03 during Phase 2 of
`COUNTERPOINT_AGENT_IMPLEMENTATION_PLAN.md`. Nothing here is coded; the plan (Phase 2 item 3)
requires sign-off first.

**The question (ISS-082 Open Point #2, the surviving part).** When a texture unit is selected
exactly, how does that selection map to concrete engine inputs — which voices exist, whether each
free voice sits **above or below** the given voice, and what **ambitus** each voice gets? The
parameter dialog and any realization from a texture need this mapping; today only the demo
composition's hand-built topology (CF below, one free voice above) exists.

## Proposal (minimal, mechanical, no new concepts)

Each of the ten catalog textures declares a fixed, ordered list of **voice slots**:

1. Each slot carries: `VoiceKind` (Given/Free), a **side** relative to the given voice
   (above / below / n.a. for the given itself), and a **role tag** where the drawing implies one
   (drone, organum voice, free voice).
2. The mapping from texture key → slots is a **static table in the catalog area** (engine-side,
   keyed by the same texture-key strings the definitions store) — authored once from the ten
   drawings, exactly as the SVGs depict them. Examples:
   - `cf-drone` → [Given], [Free, below, drone]
   - `cf-upper-free` → [Given], [Free, above] ×n
   - `cf-free-above-below` → [Given], [Free, above] ×n, [Free, below] ×m
   - `free-voices` → [Free] ×n (no given; sides n.a.)
3. **Ambitus** per slot comes from the idiom (`IIdiomRuleset.AmbitusFor(voiceRole, mode)`),
   shifted to sit above or below the given voice's register per the slot's side — the same
   "ambitus centre decides upper/lower" convention the engine already uses. A drone slot gets a
   narrow ambitus centered on the finalis (it holds, it does not walk).
4. The multipliers (×n / ×m) stay **unresolved numbers** until ISS-089 decides who bounds them;
   the table records *which* slots are multiplied, not their values. Two-voice realization uses
   n = m = 1 wherever a multiplied slot exists.

## What this deliberately does NOT decide

- **ISS-089 (who bounds n)** — untouched; the table only marks multiplied slots.
- Drone **behavior** (sustained vs. intermittent realization) — that is species/elaboration
  (Axis 3), not placement; the slot only records that the voice is a drone.
- Organum A vs. B **movement rules** — idiom/species content, not placement.

## Why this shape

It keeps texture (Axis 2 topology) orthogonal to idiom: the table names sides and roles; every
register number still comes from the idiom's `AmbitusFor`. It is exactly the information the ten
drawings already assert, no more.

**If approved:** the table becomes `TexturePlacements` beside the engine's topology types, a
builder maps (texture key, mode, idiom) → `TextureTopology`, and the parameter dialog reads the
same table to show which count controls a texture will eventually expose.
