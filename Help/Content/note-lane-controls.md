# Piano Roll Controls

The toolbar across the top of the piano roll holds its controls. Each control is shown below, followed by what it does.

**⊝.** The narrow button at the toolbar's far left, in front of the **Help** button. It turns this tab's pop-up explanation cards off: any card showing goes at once, and no control on the piano roll raises one until it is clicked again. It is the same switch the ⊝ button in a dialog's title bar is, and its reach is this tab alone — the dialogs, the other tabs and the help window keep their own cards. The choice is remembered, so the tab opens the way it was left.

![help](images/note-lane/help.png)

**Help.** Opens this help. It offers three topics: the piano roll controls (this page), the piano roll and its note lanes, and the function lanes.

![mode-selector](images/note-lane/mode-selector.png)

**Mode.** A drop list of three entries: **Composition**, **Performance** and **Asset**. Composition and Performance show the loaded composition, and are greyed until one is loaded. **Asset** is not chosen itself: a click on it opens a second list to its right, of the kinds of asset — Melody, Motifs, Rows, Idée Fixe and Leitmotifs; a second click on it closes that list. While no composition is loaded, Asset is the only entry that can be chosen, so a click on the Mode list opens the kinds at once, beside the list. A click on a kind opens a small window, **Name the new …**, with a Name box, a **Cancel** button and, at the far right, **Continue**. Continue is greyed while the box is blank. It checks the name against the saved assets: a name one of them already carries — capital and small letters counted alike — is refused, a message says so, and the window stays open for another name. An accepted name opens a new, empty asset of that kind in the piano roll, under that name; nothing is saved until the **Save** button is clicked, and Save or Clear leaves the asset. If the asset being entered holds notes not yet saved, you are asked first whether to save it, leave it, or keep editing. Leaving it for Composition or Performance — by this list or Ctrl+R — asks the same and offers one more answer, **Keep as work in progress**: the asset is set aside, unsaved, with all its notes, and comes back by **Resume** below. While an asset is open, and while no composition is loaded, the list shows Asset. Loading a composition puts the piano roll in Composition mode. If the asset being entered then holds notes not yet saved, it is set aside as it stands and a message says how to go back to it. While an asset stands set aside, a click on **Asset** does not open the list of kinds: a box, **Begin a new asset?**, comes up at once. **Resume '…'**, the asset's name, returns to the asset; **Discard it** drops its notes and opens the list again with the kinds showing; **Cancel** changes nothing. Ctrl+R also enters Asset mode.

![name-box](images/note-lane/name-box.png)

**Loaded item name.** Shows the name of the loaded composition or asset. In Asset mode the name is editable: type a new name, then use the Save button — a plain click saves under the new name as a separate library entry, Shift+click renames the existing entry in place.

![save](images/note-lane/save.png)

**Save.** Saves the current asset (Asset mode only). Click saves the current name as a new library entry (use this to duplicate or save-as); Shift+click renames the existing entry in place, removing the old name. The button highlights when there are unsaved changes.

![clear](images/note-lane/clear.png)

**Clear.** Clears all views. It does not save and does not delete anything from the library — it only empties the workspace.

![keypad](images/note-lane/keypad.png)

**Key Pad.** Shows or hides the on-screen key pad for note entry. Closing it also
leaves marker mode, if you are in it — see below.

The drop list along the bottom of the key pad chooses which **palette** the keys
show: **Notes**, **Rests/Artifacts**, **Articulations**, **Chords** or
**MIDI**. The palette now
showing is named there in teal. The durations sit on the
same keys in every palette, so the arrangement is learned once — the shorter the
value, the further down and to the right: 1 whole, 2 half, 4 quarter, 8 eighth,
9 sixteenth, 6 thirty-second, 3 sixty-fourth. Rests and artifacts are both drawn as
standard notation rests; an artifact is told from a rest by its colour, a bright
purple. The Chords palette has no keys yet.

The **Rests/Artifacts** palette carries the rests on the numbered keys just listed,
and the artifacts in purple on the keys the rests leave free: the sixty-fourth on 5,
the thirty-second on 7, the sixteenth on Num Lock, the eighth on divide, the quarter
on multiply, the half on plus and the whole on Enter.

The **Articulations** palette carries the **articulation marks** alone, in standard
notation: **tenuto** on plus, **mezzo-staccato** on multiply, **marcato staccato** on
divide, **staccatissimo** on the Clear/NumLock key and **staccato** on 7. The
**fermata** stays on the Notes palette, on Enter. These are glyphs only for now —
pressing one does not yet mark a note.

The Notes palette also carries two **tie** keys. With a note selected, Num Lock ties it
to the note of the same pitch that ends exactly where it begins, and 7 to the one that
begins exactly where it ends. Pressed where the note is already tied on that side, the
key unties it. Each is grayed when it can do neither. One note of a chord, selected by
a double-click on its notehead, ties the same way, to a plain note or to the note of
its pitch in the chord before or after; the chord's other notes are not tied.

The **dot** and the **double dot** are on the Delete and Insert keys — the numpad's
decimal and zero keys — in every palette that has durations.

## Marker mode, and how to leave it

Time signatures, key signatures and clefs are set in the signatures window: double-click a
measure number to open it.

The other markers of one voice (tuplet, slur, hairpin, 8va, pedal) are placed in a mode:

- **Alt+click a note** enters marker mode for that note's voice. Every
  other voice's notes dim to about a fifth of their normal brightness so the
  chosen voice stands alone, that channel's Channel Properties dialog opens, and
  the key pad opens on its MARKERS palette. A note you have **selected** stays at
  full brightness whatever voice it is in, so its white highlight still reads as
  white.

In Asset mode, where the signatures window does not open, the MARKERS palette also holds
**Key** and **Clef**.

In marker mode the status bar says so — `Marker mode - channel 3: …` — and goes
back to `Ready` when you leave. **If one voice is lit and the rest are dim, you
are in marker mode.** That dimming is the mode, not anything about the
music: the lit voice is simply the one you Alt+clicked, and it carries no meaning
of its own. It is not the cantus firmus.

The marker lane shows the markers you place and the markers the piece derives that
name a position — time signature, key, section, and the rest. Each marker is a
narrow triangle in the top half of the lane, its point down on the marker's place:
bright green for a clef, key signature, time signature or other mark of the score,
sky blue for a section start or a change of style. Yellow belongs to the edit span alone.
It does **not** show
harmonic tension. The analyzer measures the tension of every sounding combination
and records one reading per onset, which would fill the lane with a triangle at
every onset, none of which displays its number. Those readings are still taken and
still read by the analyzer windows; they simply get no triangle here.

**Three ways out, any of which works:**

- **Escape.** Always available, whether or not the key pad is open.
- **Closing the key pad.**
- **Picking any other function on the key pad.**

Entering the mode by accident costs nothing. It changes only what is drawn and
what the key pad offers; no marker exists until you arm a kind on the key pad and
then click the lane.

The dimming is worked out from the mode each time the lane is drawn, rather than
being switched on and off separately, so it cannot be left behind by a route out
of the mode that nobody thought of. If voices are dim, the mode is on.

![snap](images/note-lane/snap.png)

**Snap.** Enables or disables snapping. When on, edits align to the metric grid at the level chosen by the snap-to control beside it.

![snap-to](images/note-lane/snap-to.png)

**Snap-to value.** Chooses the metric resolution that snapping aligns to — whole, half, quarter, eighth, or sixteenth. Click to pick from the note-value menu.

![pitch-focus](images/note-lane/pitch-focus.png)

**Pitch focus.** Focuses the view to the pitch range of the current notes, fitting them into view vertically.

![channel-set](images/note-lane/channel-set.png)

**Viewing (channel set).** A drop list of the loaded composition's channel view sets, by name. The set picked here decides which channels the piano roll displays — one voice, a group, or all of them. It changes only what is shown, never a note or a channel.

![channel-view-sets](images/note-lane/channel-view-sets.png)

**Channel view sets.** Opens the editor for channel view sets, where you create and manage the named groupings shown in the Viewing list.

![time-signature](images/note-lane/time-signature.png)

**Time signature.** Shows the time signature of the measure under the piano roll cursor.

![bar-lines](images/note-lane/bar-lines.png)

**Bar Lines.** Shows or hides the measure (bar) lines in the piano roll. It is an on/off button, and it says so by the color of its label: **teal when the lines are on, white when they are off**. Nothing else about the button changes. Bar lines start shown, so the label is teal when the piano roll opens.

![beat-lines](images/note-lane/beat-lines.png)

**Beat Lines.** Shows or hides the beat lines in the piano roll. Same teal-when-on label as **Bar Lines**, but beat lines start hidden, so its label is white when the piano roll opens.

![beat-line-level](images/note-lane/beat-line-level.png)

**Beat-line level.** Chooses how finely the beat lines subdivide the bar — from whole notes down to sixteenths, including dotted values. Click to pick from the menu.

![link-to-tree](images/note-lane/link-to-tree.png)

**Link to Navigator tree.** When on, selecting a note highlights its source word in the Navigator (deep structure) tree, so you can see which structural unit produced that note.

![hover-note-info](images/note-lane/hover-note-info.png)

**Hover note info.** When on, hovering a note shows its name, accidental, and octave. When
more than one note occupies the same spot — as two channels can — one entry per note is
shown, stacked in the notes' front-to-back drawing order with the frontmost note's entry
on top; each entry's background is its own note's channel color.

Holding Shift while such a stack is showing freezes it in place, and the pointer can then
be moved onto the entries and one of them clicked: the clicked note becomes the frontmost
note of the stack, on the roll and in the label alike. This changes drawing order only —
no note's data changes — and redrawing the lane restores the default order.

![cursor-chord](images/note-lane/cursor-chord.png)

**Chord at the cursor.** When on, a small gray window opens showing the notes the cursor
line is crossing, drawn on a grand staff. Every note sounding at the cursor's position, in
every voice, counts; percussion channels are left out, having no pitch to analyze. The
black noteheads are the sounding notes exactly as they stand in the composition — every
note at its own octave, nothing folded or left out; where the music reaches past the
staves, the staff grows ledger-line room and the window grows with it. One exception to
the black: the LOWEST notehead of the ROOT's pitch class is filled with its channel
color inside a black border — the same marking the root carries in the root-position
column described below — so the root can be read directly off the sounding notes. Only
that lowest note is marked; a root doubled in a higher octave stays black like the
rest. Any two or more
different pitches are analyzed: the name above the staff is the interval's name for two
pitch classes (Octave included) and the chord's name for three or more, followed by its
inversion (root position, first inversion, second inversion and so on, by which chord
degree is the lowest sounding note), and the line under
the staff gives the analyzer's total tension and the strength of the root it selected, for
every interval and chord (the octave alone shows tension without a root strength — its
root is the lower tone by rule, so no root contest is run). The noteheads in the
second column are the interval or chord in root position: for a chord, the analyzer's
root-position arrangement of the same notes; for an interval, its two sounding pitch
classes with the root below; for the octave, its root with the octave above. Each of
these noteheads is filled with the color of the channel holding that tone — the piano
roll's own channel colors, so every tone of the set maps back to the voice sounding
it — inside a black border at the head's edge. The staff's lines and ledger lines are
black. The column is
drawn whole on the staff its lowest note falls on: a stack that begins on the bass staff
finishes there on ledger lines, middle C's included, rather than crossing to the treble
staff. Drag the cursor and the window follows it. The window is moved by dragging it from
any point on it, and closed by double-clicking it, which also turns this button off.

Where a chord could have two roots, the order of its notes decides. Notes that sound,
from the lowest up, in the order of a stack of thirds (B, D, F, A) are named as that
chord on its lowest note: Half Diminished Seventh on B. The same notes in any other order
(D, F, A, B) are named on the root of their strongest interval: Minor Thirteenth on D.

Where the staves sounding at the cursor stand in a style of the Diatonic Modal idiom
(Palestrina, Lassus, Gesualdo), the chord is read in context; in a style of another idiom
the notes are read alone. Where the piece names no style, a key marker with a church mode
(Dorian, Aeolian and the others) decides: under it the chord is read in context. A passing tone, neighbor tone, cambiata, escape tone or anticipation is drawn
gray and takes no part in the root or the name; its kind is written under the staff, as
in "D5 passing tone". A suspended note is treated the same way until it resolves. Where a
note is gray, two readings stand side by side under the staff: "In context", without the
gray note, and "Notes alone", with it, each with its chord name and its root. Where a
channel sounds two notes at once the notes are read alone, and the line under the staff
says so. With no style named, under any other key marker, or none, the notes are read alone.

The button keeps its state between runs: it opens the way it was last left, so closing
the application with the window open brings the window back at the next launch. Only
your own actions set the remembered state — turning the button on or off, or
double-clicking the window closed; the close the application itself performs at exit is
not recorded. The window also opens where you last dragged it, in this run and the next.
Where Edit Chord places it beside a chord is not remembered. A remembered place that is
no longer on your screens (a monitor since disconnected) is passed over, and the window
opens near the piano roll's top-right corner.

The key the analysis uses: when every staff stands in the same key at the cursor's
position, the chord is analyzed and spelled in that key, and the key's
signature is drawn on the staff. When the staves have no key, or differ, the analysis is a key-free
best guess — the notes are spelled with flats on the black keys, except a note whose
stored spelling says sharp, which spells sharp here just as it does on the staff lane;
no signature is drawn, and the chord's name and root position are read from the interval
content alone. To set
a key: double-click a measure number, click a staff, choose the key's letter, accidental and
mode, press the **This staff** switch under them to **All staves**, and press **OK**. The tonic is chosen by its note name, each black key offered both ways (C♯ and
D♭, F♯ and G♭), and C♭ as well; the marker keeps the name, so F♯ major is drawn with six
sharps and G♭ major with six flats. A key marker saved before the names were kept reads
its black-key tonic as a flat. Key markers are saved with the composition.

**Notation window.** The button with the treble clef, to the right of the chord button,
opens the Notation view in a window of its own, apart from the tabs, centred over the main
window at seven tenths of its width and height. It shows what the piano roll shows, just as
the Notation tab does (View ▸ Notation), so the score and the roll can be seen at once. The
window moves by its title bar and is resized from its bottom-right corner.

The Notation is open in one place at a time: if the Notation tab is open beside the piano
roll, the button closes it and opens the window instead; View ▸ Notation closes the window
and opens the tab. The button is lit while the window is open. Turning it off closes the
window; closing the window with its red X turns the button off. Nothing in the composition
is changed by it, and the window does not come back by itself at the next launch.

The window's title bar carries a dock button left of its red X. It turns the window into a
floating docking window, holding the same score, that you can drag onto the main window to
dock at an edge, among the side panels, or as a tab, or leave floating; the clef button
goes dark. A return button left of that docking window's X, or a Ctrl+drag of its title bar
or tab, turns it back into the Notation window. See [Notation](notation.md).
