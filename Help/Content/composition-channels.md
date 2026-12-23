# Voice / Surface Channel Creation

Defines the composition's channels and places them in the score. This drawer
lives in the **sketch window**, under the timeline; the Composition
Initialization dialog no longer defines channels at all.

A channel defined here is a **resource**: one definition — name, clef, pitch
range, transposition, MIDI settings, display color — held once in the
composition's channel resource pool. It is one staff in the score however many
sections have it. A composition with no channels at all is a normal working
state early in its creation.

**Which levels have which staves.** Staves are set on the composition, on a
division, on a division's section, or on a section at the top level. A staff
set on a level stands in that level and in every level inside it that does not
set staves of its own: by default a division has the same staves throughout,
and the composition's staves stand in every division and section. A section may
change its own: once it does, its staves are its own list and no longer follow
the level holding it. A subsection never sets staves; it always has the staves
of the section holding it.

**Aiming the drawer.** The drawer's bar always stands under the timeline. A
click on a block on the timeline aims the drawer at it, and the bar's title
names it ("(the whole composition)" for the composition's one rectangle).
Right-clicking the composition block, a division or a section and picking
**Add/Edit Channels**, or any block and picking **Style, Time, Key and Tempo**, aims
it there too and rolls the drawer open.

**The drawer's layout.** Every control stands 10 pixels in from the drawer's
left edge. On the left: the row of clef buttons, the channel list under it,
the entry's two buttons under the list when they are shown, and the channel's
entry under them. To the right of the clef buttons and the list: the **style, time
signature, key and initial tempo** of the same level (their own page,
[Style, Time, Key and Tempo](sketch-signatures.md), tells how they work). The black
lane with **OK** and **Cancel** is not part of this drawer: it runs across the
very bottom of the Sketch window, and its OK and Cancel act on the whole
sketch ([The sketch palette](sketch-palette.md) tells how).

At the top of the drawer is the row of clef buttons. Each button of the row
defines one channel — a voice channel with the pictured clef (treble, treble
8va, treble 8vb, C-clef, bass, bass 8va, bass 8vb, percussion), or a surface
function channel (frequency, bandwidth, lyrics/text) — and adds it where the
**Every section / This section only** button says. A new channel starts in the
color most distinct from the colors the composition's channels already carry,
and on the next MIDI number: the lowest, 1 to 48, that no staff of the piece
uses, passing over 10, 26 and 42, which General MIDI plays as drums on the
three MIDI out ports. A percussion staff starts on the lowest of those three
that no staff uses.
The row fills its line and carries on onto the next.

Below the row is the list of the staves the selected level has, as rows: color
square, clef symbol, and name. When the level sets none of its own, the list
shows those of the level it follows, and the bar's title says so ("Section 2:
the staves of the whole composition"). On a subsection the list shows its
section's staves and the channel controls are dead; the style, time, key and tempo
beside them stay live, since a subsection may set its own.

**A clef button takes the composition's mode.** In a modal piece all staves
share one mode. A voice added by a clef button starts, from bar 1 and in the
clef pressed, in the mode the other voices stand in there. The first voice
starts in the mode given at bar 1: the key signature set in this drawer for the
first section, or for the composition; else a Mode attribute placed on them;
else the idiom's Mode attribute. Where the other voices stand in no mode, or
none is given, a clef button adds a voice without one. A percussion voice takes
no mode.

**A mode is a key, not a clef.** A voice's mode is set as its key: in the
key list at the right of this drawer, for the level the drawer is aimed at
(written to the score by Create Score), or with a key signature in the Piano
Roll. A
mode's mark — its letter in a fifteenth-century book hand, with A (authentic)
or P (plagal) beneath — stands where a key signature stands, after the
staff's own clef, which stays as it is. In the channel list a voice whose
staff starts in a mode shows the mark after its clef sign.

**Every section / This section only.** Its label names the choice for the level
selected, and it returns to its starting state at every click on a block.

  **Every section** (top edge lit, the starting state): the staff is added to,
  or taken out of, every section. On a section, that is every section of its
  division, or every section of the composition when the composition has no
  divisions ("The whole composition" for a section standing beside divisions).
  On a division ("Exposition and all its sections"), the division and all its
  sections. On the composition ("Every section", or "Every division and
  section"), the whole composition. Sections that have staves of their own get
  the change too.

  **This section only** (bottom edge lit): the change is made on the selected
  level alone. A section that had its staves from its division or from the
  composition takes a copy of them first, so it keeps them all but the one taken
  out; from then on its staves are its own. On a division or on the
  composition ("…, not sections with their own staves"), the sections that have
  staves of their own are left as they are.

On a composition that holds no divisions or sections, and on a subsection, the button stands greyed and does nothing: the composition, or the section holding the subsection, is then the only place a staff can go.

The arrow buttons reorder the selected staff in the list shown. The list's
right edge stands under the right edge of the ↓ button.

**The Delete key takes a staff out** while the keyboard is in this drawer —
after a click on a channel in the list, say: it takes out the channel
highlighted in the list, where the Every section / This section only button
says, and the next one is highlighted. The definition stays in the pool, and a
staff already in the score is not taken down. With no channel highlighted it
does nothing. While the keyboard is in this drawer, Delete never removes the
block selected on the timeline. Ctrl+Z puts the staff back. (There is no −
button: the Delete key is the one way.)

Below the list stands the channel's **initialization** — name, clef type,
range, transposition, MIDI channel and instrument, display color. Every
control there is disabled until a clef is chosen: pressing a creation button
opens the new channel's entry there, and double-clicking a channel in the list
opens that channel's entry. A change made there reaches the channel at once.
The edit reaches the channel's one definition in the pool, so every section
having that staff sees the change.

**The entry's two buttons** stand under the list, their right edge under the
list's right edge:

  For a staff just made with a clef button they read **Set Values** and
  **Cancel**, and they are there from the start.

  For a staff opened by a double-click on its row they read **Keep Edits** and
  **Cancel**, and they appear as soon as any value in its entry differs from
  what the staff held when the entry opened. Once they have appeared they stay
  until the entry closes, even if a value is set back.

Set Values or Keep Edits keeps the values and closes the entry. It first
checks that the staff has a name and that the lowest pitch is not above the
highest. The **Cancel** beside it puts back everything the staff held when its
entry opened and closes the entry; a staff just made stays, with the values it
was made with (the Delete key takes it out). Neither touches the time, key and
tempo, which take effect as they are chosen. This Cancel acts on the one
voice's entry only; the Cancel at the very bottom of the Sketch window acts on
the whole sketch.

**Choose Color...** opens the color window: a palette of the composition's
channels whose colors have been chosen there, each square showing its
channel's number, and a color disk with a brightness band round it. The color
picked there becomes the channel's display color when the window's OK is
clicked. Its own help page tells the rest.

**Old files.** A composition saved before 2026-08-14 stored its channels as
score content with no pool. Loading one skips those channels — and the notes
they carried — and new channels are made here. The rest of the composition
(structure, attributes, idioms, sketch) loads intact. In a sketch saved before
2026-11-14, a section holding staves keeps them as its own.
