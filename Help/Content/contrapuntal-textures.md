# Auditing Textures

This dialog configures a **contrapuntal-style agent** — the modular unit the blackboard
calls, configures, and applies to render a passage. A *texture* is a voice configuration:
where the cantus firmus sits and what accompanies it. It is independent of idiom and
style — the same texture can host a modal chant melody or something else entirely.

Most of the time the agent applies a **single texture** to the texture section it is
handed. The timeline exists for the less common case where the caller wants a built-in
**pattern of changing textures** across a longer texture section — you lay that sequence
out here. So far only the first texture on the timeline is used.

The dialog has two parts: a **palette** of texture units on top, and the **timeline**
below it.

## The palette

The palette holds the available textures, each drawn as a small picture of its voice
bands (hover one to see its name):

- Cantus firmus with a drone, or with an intermittent drone
- Organum A and Organum B, plain or interleaved with a drone
- Cantus firmus with free voices above, below, or both
- Free voices alone

There are two ways to put a texture on the timeline:

- **Click** a palette button — the texture is added at the right-hand end.
- **Drag** a palette button onto the timeline — a small gap opens at the nearest
  boundary between units to show where it will land; release to insert it there.

The same texture may appear at several places in the sequence.

## The timeline

The timeline is the **texture section the caller hands this agent**, not the whole
piece — and often that texture section is just a single texture. The units on it always
fill it completely — there are no gaps, so every edit redistributes the texture section
among the units. A unit's width is its share of that texture section. Inside a unit, its
texture drawing repeats as many times as fits naturally; where one unit ends and the
next begins, the two border lines form a visibly doubled seam.

Just above each unit's upper-left corner, its **length** is shown with its dimension.
While configuring, that is the unit's default share in percent (it follows your edits
live); a lone unit is simply marked as the single texture. When the agent is called,
the caller's values take over: the caller supplies a **duration** and may supply a
**list of seconds** — no list with a single texture means the duration is that
texture's length; a list is read top to bottom as the length of each texture unit; and an
interleaved sequence with no list divides the duration by these default percentages.

### Reshaping the sequence

- **Drag a unit** left or right: the unit and everything on the side it moves toward
  are compressed, while the units on the other side expand to take up the room.
- **Hold Shift and drag a unit**: the unit keeps its own size and slides; only its
  neighbors trade space.
- **Drag a unit's edge**: that edge moves while the opposite edge stays put, so the
  unit grows or shrinks in one direction; the units beyond the moving edge make room.
- Every unit is protected by a minimum size — a drag simply stops when something would
  be squeezed out of existence.

### Selecting and manipulating one unit

- **Click** a unit to select it. Its border stays highlighted while selected.
- With a unit selected, roll the **scroll wheel** over the timeline to resize it
  symmetrically about its own center — both edges move outward or inward and the
  neighbors on each side absorb half the change.
- Press **Delete** to remove the selected unit; its neighbors take over its span.

### Border colors

- **Gray** — at rest.
- **Highlight (teal)** — the unit is being dragged, or is selected.
- **Yellow** — the unit's own dialog is open (opened by double-click).

## The unit detail panel

**Double-click** a unit to roll its detail settings open inline, under the timeline.
Every change applies to the unit live as it is made — there is no save or cancel, only
the chevron at the panel's left edge, which rolls the panel closed. Which rows appear
depends on the texture: free-voice counts for variable-voice textures (how many free
voices sound above the cantus firmus and how many below — the audit composes exactly
that many voices, each held strictly on its chosen side of the cantus, except at Soggetto
source "Cantus firmus" in a florid texture, where each voice sings in its own part's range
and crosses the cantus about as often as Palestrina's voices cross a tenor), the
species-per-voice rows, and the drone rows (extent, pitch, structural rests,
DroneIntro, and for the intermittent drone: segment termination, solo length,
re-intro, end-with-drone) for the drone textures.
Each row is described in the control list below.

The **species rows** — one per free voice — pick the classical species that voice
writes under the **Fux (pedagogical)** realization manner of the Configure Style
Refinement drawer: one note per given note, two, four, the syncopated tie, or the
fifth species' mixture under Fux's rules. Each row starts on the species nearest the
chosen style's own surface, and a row you never touch keeps following the style when
the style changes. Under the Style approximation manner each row reads **N/A** —
not applicable — because the style's researched rhythm fabric decides the rhythm
there and the pick is not in effect; the stored pick is kept, and returns the
moment the manner returns to Fux. A drone has no species row — it is placed, not
composed.

While the palette is rolled up, only the timeline shows; hovering an unoccupied spot
of the frame shows how to reopen it, and double-clicking one reopens the palette.
The Clear lane under everything removes every texture from the timeline.
