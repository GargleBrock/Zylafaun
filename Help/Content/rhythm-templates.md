# Rhythm Templates

A **rhythm template** is not a rhythm. It is a bounded set of permitted
rhythms — a meter, several **streams of onsets** each with its own patterns,
and the style's rules — and **Generate** draws one concrete member of that
set: a **realization**.

The distinction matters because a named style is not one onset sequence. A
waltz is not `X . . / . x x`; that pattern is merely one point inside the
waltz's space. The template holds the space; the generator finds points in it.

**What a template produces is events with accents, and nothing else.** It says
nothing about what would play them. The streams it is built from are a device
of the search: they are unnamed, they are not drawn apart, and they are not
saved apart. What comes out is one list of event positions with one accent
level, 1 to 8, on each.

**Meter, Bars and Cycle on this panel are readouts, not choices.** The template
owns its meter and its bar count, and a realization is written in the template's
meter whatever the rest of the window has been set to; the cycle shown is the
template's own declared cycle. Nothing on this panel takes a meter from you.

Twelve templates ship: one accompaniment scheme in four meter families, each in
three denominations. **Duple** (2/4, 2/2, 2/8) — an event on beat 1, another on
beat 2. **Waltz** (3/4, 3/2, 3/8) — an event on beat 1, and events preferring
beats 2 and 3, which may be omitted. **Quadruple** (4/4, 4/2, 4/8) — beat 1, or
beats 1 and 3, with events on beats 2 and 4. **Compound Duple** (6/8, 6/4,
6/16) — the first dotted-beat head or both, with events on the second head or
filling the divisions after each head. In every family the syncopation range is
low, the two streams are scored to strike apart, and the downbeat is left to the
first of them. A denomination changes the note values only: within one family
every form draws the same patterns. Further templates are added to the compiled
library as they are defined.

## How Generate works

Candidate search: many candidate patterns are generated for each of the
template's streams (named cells, explicit patterns, and the impulse-clock
interference engine are all legal sources); candidates breaking the template's
**hard rules** are discarded outright; the rest are **scored** against the
style's preferences and the settings below; the streams' choices are combined,
the combinations scored again for how the streams relate; and one of the best is
taken. The union of the chosen streams is the rhythm.

Each press of Generate draws a **fresh take** (a fresh stored seed). Moving a
setting re-draws the **same** take under it, so its effect can be watched in
place. The seed of the standing realization is shown on the status line, and the
full account of what was chosen and why is written to the Inspector log at each
Generate.

## The sliders

Each is generic, and each template maps it into its own permitted range — the
same position means different absolute values in different styles.

- **Density** — how many attacks, from the style's sparsest to its densest
  normal realization. The right end is not "every position": it is the densest
  realization still appropriate to the style.
- **Syncopation** — how far off the beat heads the attacks sit, within the
  style's normal range. Two styles at the same position need not match.
- **Cell fidelity** — at the right end the template's patterns are quoted
  exactly; moving left admits rotations of them, increasingly cheaply. The
  path from quotation to stylistically related derivation.
- **Style strength** — at the right end the style's preferences carry full
  weight; at the left the template contributes little beyond its meter and
  hard rules.
- **Choice freedom** — at the left end Generate always takes the
  highest-scoring candidate (and the seed changes nothing); moving right
  admits weighted chance among the best few, so takes vary more.

## The accent rule

The **Accent** list beside the sliders decides which rule gives the events their
accents. It moves the accents and nothing else: the events stay where they are,
because changing it re-realizes the take already standing.

- **Metric** — each event takes the level the template's own meter gives its
  position, strongest on the downbeat and falling away by that meter's accent
  map. A template's meter is its own, so a Waltz 3/4 accents in 3/4 whatever
  meter the window is set to.
- **Coincidence depth** — each event sounds in proportion to how many of the
  template's onset streams struck there, so the weight falls where the streams
  agree rather than where the measure begins. Where the streams never agree,
  every event comes out alike.

These are two entries of the same accent vocabulary the Rhythm Generator panel
offers, and they mean there what they mean here.

## The lane

The realization draws one row: the events, each carrying its accent, **in the
template's meter** — a Waltz 3/4 draws in 3/4 whatever meter the studio has
chosen. Each event lasts until the next, the last to the end of the cycle.

## Hearing and keeping a realization

While this panel is open, **Play** sounds that row, and **Save Asset** stores it
— in the template's meter on its own grid — to the Rhythms assets, together with
its **template recipe**: the template's name, the settings, and the stored seed,
everything a re-realization needs.

## What this stage does not yet hold

The template system is built in stages. Not yet present: variation across
cycles, phrase-level behavior, repetition memory, gate-duration policies,
template inheritance and blending, style-match scoring of existing rhythms,
and template definitions loaded from files rather than compiled in. Every
numeric weight inside the scoring is a first draft.
