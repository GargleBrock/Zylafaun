# Time, Key and Tempo

Sets the time signature, the key and the initial tempo of the composition and
of any part of it — a division, a section, a subsection — in the sketch. The
sketch holds no length in bars: a section's length is the bars it holds in the
score.

**Where they stand.** The time signature, key and initial tempo stand in the
**Voice / Surface Channel Creation** drawer under the timeline, to the right of
its clef buttons and channel list; they have no drawer of their own. A click on
a block on the timeline aims the drawer at it, and the bar's title names it.
Right-click the composition block, or any block at any level, and pick **Time,
Key and Tempo** to aim the drawer there and roll it open. On a subsection the
channel controls are dead, but the time, key and tempo stay live.

**How the time, key and tempo work.** A time signature, key or initial tempo
set at a level covers that level and everything inside it, down to any level
inside that sets its own. A level that sets none follows the level enclosing
it. So a division may stand in 3/4 while one of its sections is in 4/4: the 4/4
covers just that section and the subsections inside it, and the division's
other sections stay in 3/4. The three are separate: a section may set its own
key and still follow its division's time signature and tempo.

**The composition.** What is set for the composition is followed by every level
that sets none of its own. Until something is set for it, the composition
stands in 4/4 and C major, at its own tempo.

**The controls.** Three lines: time signature, key, initial tempo.

- **Set here** — ticked, the level sets its own, chosen beside it. Cleared, the
  level follows the level enclosing it: the value followed shows greyed, and
  the words beside it say where it comes from ("follows Exposition", "follows
  the composition"). Ticking starts from the value being followed. The
  composition's lines have no box.
- **Time signature** — the meter library's meters, as the piano roll's new-asset
  window lists them.
- **Key** — three joined lists: the final's letter, its accidental, and the
  mode: Major or Minor, or one of the modes by its full name — Dorian and
  Hypodorian, Phrygian and Hypophrygian, Lydian and Hypolydian, Mixolydian and
  Hypomixolydian, Ionian and Hypoionian, Aeolian and Hypoaeolian, Locrian and
  Hypolocrian. D with Dorian is D Dorian; G with Dorian is a Dorian on G.
- **Initial tempo** — the tempo the level starts at, in crotchets per minute,
  20 to 400, typed in the box.

A typed number takes effect when its box loses the keyboard — click anywhere
else; the Enter key does nothing. Each choice takes effect at once; Ctrl+Z in
the sketch takes it back. The OK and Cancel buttons in the black lane at the
drawer's foot belong to the channel's entry and do not touch these. The Delete
key pressed here does nothing: it neither takes out a staff nor deletes a block.

**On the blocks.** A block that sets its own shows it in a small gold line
("3/4 · G major · ♩ = 96"), leaving out what it follows. A block that sets none
shows nothing.

**Into the score.** Every section that holds no sections of its own holds bars
of the score (see the Sketch's palette page, "Sections and their bars"). Create
Score writes the composition's own time signature, key and initial tempo over
the whole score, and a division's or a section's own over its own bars, from its
first bar: a key goes on every pitched staff at that bar, a tempo onto the tempo
curve from that bar. Sections next to each other that follow the same settings
are written together.
