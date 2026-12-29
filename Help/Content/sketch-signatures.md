# Style, Time, Key and Tempo

Sets the style, the time signature, the key and the initial tempo of the composition and
of any part of it — a division, a section, a subsection — in the sketch. The
sketch holds no length in bars: a section's length is the bars it holds in the
score.

**To give a section a style of its own.** The composition must have two or more
styles, defined in the Composition Initialization window when it was made.

1. Right-click the section on the timeline and pick **Style, Time, Key and Tempo**.
2. On the top line, **Style**, tick **Set here**.
3. Pick the style from the list beside it.

**To give one voice a style of its own.** The voices sound together, each in its
own style.

1. Do steps 1 and 2 above. On the whole composition there is no box to tick.
2. In the rows under the Style line, find the voice's name.
3. Pick its style from the list beside the name.

**To change style inside a section.** Do it in the score, as with a time or key
signature: double-click the measure's number at the top of the piano roll, click a
staff in the window that opens, and set **Style** there.

**Where they stand.** The style, time signature, key and initial tempo stand in the
**Voice / Surface Channel Creation** drawer under the timeline, to the right of
its clef buttons and channel list; they have no drawer of their own. A click on
a block on the timeline aims the drawer at it, and the bar's title names it in
gold. The block stays selected while you work in the drawer.
Right-click the composition block, or any block at any level, and pick **Style,
Time, Key and Tempo** to aim the drawer there and roll it open. On a subsection the
channel controls are dead, but the style, time, key and tempo stay live.

**How they work.** A style, time signature, key or initial tempo
set at a level covers that level and everything inside it, down to any level
inside that sets its own. A level that sets none follows the level enclosing
it. So a division may stand in 3/4 while one of its sections is in 4/4: the 4/4
covers just that section and the subsections inside it, and the division's
other sections stay in 3/4. The four are separate: a section may set its own
key and still follow its division's style, time signature and tempo.

**The composition.** What is set for the composition is followed by every level
that sets none of its own. Until something is set for it, the composition
stands in 4/4 and C major, at its own tempo, and in its style. With several
styles, that is the one whose idiom has the greatest weight.

**The first section's key.** A key set for the first section is the key of the whole
composition: every section that sets none of its own takes it. A key set for a later
section covers that section to its end. The section after it stands in the
composition's key again, unless it has a key of its own.

**To set a key where a mode already stands.** A style, or a Mode attribute placed in
the sketch, may already give the music a mode. A key that names another mode is then
asked about before it is set.

1. Set the key as always.
2. In the box **Mode and Key Signature**, press **Set the key signature to** the key you
   picked. The style's mode still stands wherever no key signature is set.
3. Or press **Keep**, and everything stays as it was.

**The score and the Sketch.** The style, time signature, key and tempo stand in the
score. What you set here is written there, from the section's first bar; what you
change there is shown here.

**The controls.** Four lines: style, time signature, key, initial tempo.

- **Set here** — ticked, the level sets its own, chosen beside it. Cleared, the
  level follows the level enclosing it: the value followed shows greyed, and
  the words beside it say where it comes from ("follows Exposition", "follows
  the composition"). Ticking starts from the value being followed; where no key
  signature is set, the key starts from the mode the style gives. The
  composition's lines have no box.
- **Style** — the composition's styles, by name. A composition with one style has it
  everywhere: its name stands here, and there is nothing to set. Two idioms may
  hold the same style; the name typed for each stands after it in parentheses.
- **The voices under the Style line** — each voice of the level with its own style,
  while the composition has more than one. Picking another style on the Style line
  changes the voices that stood in the old one; a voice given its own keeps it.
- **Time signature** — the meter library's meters, as the piano roll's new-asset
  window lists them.
- **Key** — three joined lists: the final's letter, its accidental, and the
  mode: Major or Minor, or one of the modes by its full name — Dorian and
  Hypodorian, Phrygian and Hypophrygian, Lydian and Hypolydian, Mixolydian and
  Hypomixolydian, Ionian and Hypoionian, Aeolian and Hypoaeolian, Locrian and
  Hypolocrian. D with Dorian is D Dorian; G with Dorian is a Dorian on G.
- **Initial tempo** — the tempo the level starts at, in crotchets per minute,
  40 to 208, typed in the box.

A typed number takes effect when its box loses the keyboard — click anywhere
else; the Enter key does nothing. Each choice takes effect at once; Ctrl+Z in
the sketch takes it back. The Delete
key pressed here does nothing: it neither takes out a staff nor deletes a block.

**On the blocks.** Every block shows its time signature, its key and its tempo,
as they stand at the block's first bar in the score. While the composition has more
than one style, the style's name stands before them; two names joined by **+** are
the styles of different voices.

- **Gold** — it begins at the block's first bar. The first bar of the piece is
  always gold.
- **White** — it carries over from the bar before.
- **No key** — the voices are not all in the same key at the block's first bar.

**Into the score.** What is set here goes into the score at once, from the
level's first bar: a style on each voice's staff, a key on every pitched staff, a tempo
on the tempo lane.

- A key cleared here is taken out of the score at the level's first bar; the key
  it now follows stands there.
- Where the bars hold music, a new time signature asks first: **Erase**, **Push**,
  **Re-bar**, or **Re-bar and follow the new accents**. Cancel leaves the score and
  the sketch as they were.
- A change of style, time signature or tempo written further inside a section is kept.

**From the score.** A style, a time signature, a key or a tempo changed in the score at
a block's first bar shows on the block. Ctrl+Z in the sketch does not take back a
style, a time signature or a tempo changed in the score; undo in the piano roll does.
