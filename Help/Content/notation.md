# Notation

Renders whatever the piano roll is currently showing — a composed piece or an asset
expressed as MIDI — as standard staff notation, in a tab of the main window beside
Sketch and Piano Roll.

- Over the score stands its title: **Composition:** or **Asset:**, and the name in the piano
  roll's Name box.
- One staff per voice; chords, ties, dots, and tuplets are drawn as written.
- **Metric material only.** Free-rhythm (a-metric) content stays on the piano roll,
  because staff notation cannot represent it faithfully.
- **Silent.** The app's own transport produces all sound; this tab never plays audio
  of its own.

Open it from the **View** menu (**View ▸ Notation**). It opens as a tab in the main
window, immediately right of the Piano Roll tab; like the Motivic Row Studio tab it
carries an **X** at the right of its tab to close it, and it does not reappear on the
next launch. Choosing View ▸ Notation again brings the open tab forward.

In the tab row the Notation always stands immediately right of the Piano Roll, with
nothing between them, wherever it is dropped or dragged in that row. Docked anywhere
else — at an edge, among the side panels, or in a second tab row — it stays where it is
put.

The piano roll's treble-clef button opens the same Notation in a window of its own
instead, with no tab (see [Piano Roll Controls](note-lane-controls.md)). That window's
title bar carries a **dock button** left of its red **X**, drawn as a window outline. It
hands the Notation to the docking system: the window closes, and the same Notation, with
the same score and scroll position, stands in its place as a floating docking window,
which carries a tab. Drag that window over the main window and drop it on one of the
docking targets that appear, to dock it at an edge, among the side panels, or as a tab
beside the Piano Roll; or leave it floating. Its **X** closes it, and it does not reappear
on the next launch. The treble-clef button is dark while the Notation is docking;
pressing it closes the docking Notation and opens a new window of its own.

That window is resized by dragging any edge or corner of the gray frame round it, the
top edge of its title bar (not over its buttons), or the grip of three short lines at its
bottom-right corner. The pointer shows a two-headed arrow over each edge. When the drag
pauses or ends, the score is laid out again in lines as wide as the window; the notes
keep their size, which the **Size** slider sets. The bar at the start of the first line
of the score in view stays at the same height in the view; when the cursor line is in
view, the bar holding the cursor does instead.

Two ways turn the docking Notation back into its own window, with the same score at the
same scroll place:

- **The return button**, immediately left of the docking window's **X** (drawn as a window
  outline with its title bar filled). Floating, the window opens where the docking window
  stood, at its size; docked, it opens centred over the main window.
- **Ctrl+drag**: hold **Ctrl**, press on the Notation's title bar or its tab, and drag. The
  Notation becomes its own window at once, under the pointer, and follows the drag. This
  works on the Notation tab opened from View ▸ Notation too. Docked as a tab in the tab row,
  or in the tabbed window at the right of the tab row, where there is no title bar,
  Ctrl+drag of its tab is the way back.

Either way the treble-clef button lights again.

Once open, the tab follows the piano roll. When another composition is loaded, the roll
is cleared, or asset mode is entered or left, the tab re-binds to what the roll shows
now. With an empty roll the notation area is blank and the readout at the right end of
the control lane says "nothing loaded to notate".

## The cursor line, and the static page during playback

A thin magenta vertical line stands at the piano roll's cursor, with a small magenta
triangle on its top end, pointing down, like the one on the piano roll's cursor. While
nothing plays the line moves whenever the cursor is moved — dragged, stepped, or jumped
with the transport buttons — and it is there as soon as the Notation opens. When the staves
it crosses are not all in view, the score scrolls to bring them to the middle; staves already
in view do not move.

Drag the triangle to move the cursor from here. The line follows the pointer through the
bar under it, and onto another line of the score when the pointer goes there; the score
does not scroll while the triangle is held. Dragging it does what dragging the piano
roll's cursor does: the piano roll's cursor moves with it, the notes it crosses sound
(when one channel is shown, as in the piano roll), and the status line names them. The K
key closes the keypad from here, as in the piano roll; with the keypad shut, K opens it
near the triangle. J, L, the palette letters and the
numpad keys reach the piano roll's keypad from here too. During
playback the line follows the playback until the triangle is taken; the playback then goes
on from where the triangle is let go. A click on a note also brings the cursor to that note.
Moving the cursor never changes which notes are selected, here or in the piano roll: the
selection and the cursor are independent (ruling D565).

While the piano roll plays the content this tab is showing, and **Page turn** is chosen
in the **Advance** list of the bottom lane (as the program first starts), the tab displays
a static page of the score: as many whole systems as fit the tab. The line moves across it,
following the same playback clock as the piano roll's playhead — left to right along the
top system, then dropping to the next system, while the page itself stands still. The
first page keeps the title above its first system. When the cursor finishes the page's last bar, the display
jumps to the next page, as at a page turn in a printed score.

When the next page begins with a new time signature, or a new key signature on any staff,
the page shows it before the turn as well, as a printed score does: after the page's last
bar line each staff carries the new key signature and the new time signature, with no
closing bar line. If they would not fit on the page's last line, that line gives up its
last bar to the next page, so the change falls inside the next page instead.

The readout at the right end of the control lane names what the page holds ("bars
14–24 of 24"), and the number at each system's start is that bar's true number in the
piece. When playback stops, the page stays as it is with the line where it stopped; the
whole scrollable score returns with the next change made while stopped, when the cursor
is moved off the page, or when the tab is reopened. The cursor does not appear while the tab shows different
content than what is playing (for example, an asset while a composition plays).

## The zip: moving on one line at a time

The **Advance** list in the bottom lane chooses how the score moves on while it plays:
**Page turn**, described above, or **Zip** (ruling D564). The choice is kept for the next
time the program starts. To read the score with the zip:

1. In the **Advance** list in the bottom lane, choose **Zip**.
2. Start playback in the piano roll.
3. The tab shows whole lines of the score, with the line the cursor is in at the top, and
   the title above it when that is the first line of the score. The lines stand still while the cursor reads them from top to bottom.
4. When the cursor goes on from the bottom line to the next, every line slides up by one
   line, in under a third of a second: the top line leaves, the line just read stands
   above, and the next line comes in at the bottom. The cursor then reads in the bottom
   line, and each line after it is one more slide.

While the piece plays, the part of a line that does not fit below the last whole line is
covered with the ground colour, so only whole lines are seen. A small gap is kept above
the top line, so the cursor's triangle shows on that line.

When playback goes back (a restart, or the cursor dragged back), the line it reads is shown
at the top at once, and the lines stand still again until the cursor reaches the bottom
line. A jump forward of more than one line is shown at once too, with the line read at the
bottom. The readout at the right end of the lane names the bars in view ("bars 6–20 of
50"); the bar numbers are those of the whole score. When playback stops, the score stays
where it stood, the cover goes, and the score scrolls as usual.

## The span lane: marking a span in the score

Above every line of the score stands a white lane with a dark gray edge (ruling D566). It is
the Notation's copy of the piano roll's cursor lane: the cursor's triangle stands in its
lower half, and the edit span is marked and shown in it, and the bar lines are drawn across
it. The bar numbers stand just above the lane (D566 second amendment), in a measure lane of
their own, outlined in the same dark gray, which shares its bottom edge with the white lane
(D566 fourth amendment). The measure lane is a shade darker than the page, and the bar lines
run on up through it; each number stands just right of its bar line, and the number of a
line's first bar just inside the lane's left end (D566 fifth amendment). They are drawn in
the notation's own ink: black on the white ground, and on the black ground in the gray the
Gray slider sets for the notes (D566 third amendment). How
often a number appears is set in the Settings window (see below). The lane stands a small
gap above the highest thing drawn over the line's top staff: a high note and its ledger
lines, or, on a line with nothing higher, the clef. The
span is the piano roll's one edit span, so a span marked here shows in the piano roll and
the other way about, and every change to it is one step of the one undo history. To mark a
span:

1. Hold Ctrl and click in the lane where the span begins. A gold line and a small gold
   triangle, pointing down, mark that end.
2. Hold Ctrl and click in the lane where the span ends, on the same line or another. The
   time between the two ends turns bright yellow, in every line it crosses.
3. To move an end, press on its gold line (the pointer becomes a double arrow) and drag
   left or right, or onto another line. One end can be moved before the other is marked.
4. Right-click in the lane for the piano roll's span menu: **Clear span**, **Channels**
   (the span on every channel, or on the channels ticked; a span on some channels names them
   in its yellow band) and **Apply agent**.

Each end lands where it would in the piano roll: on the nearest line of the piano roll's
**Snap To** value when Snap is on, otherwise on the nearest sixteenth. A Ctrl+click on a
span already marked begins a new one. The span's ends are drawn on the bar line when they
fall at a bar's start, and at a line's right edge when they fall at its end. A plain click
in the lane, away from the span's ends, moves the cursor there, as a click on the piano
roll's cursor lane does. Ctrl+Z takes back each change to the span, and Ctrl+Shift+Z puts
it back. While a page is shown during playback, the lanes show the part of the span that
falls on that page.

To choose how often bar numbers appear (ruling D568):

1. Open **Settings** from the main window's menu.
2. In the **Notation** part, pick from the **Bar numbers** list: **Every bar**, **Every 2nd
   bar**, **Every 4th bar**, **Every 5th bar**, **Every 10th bar** (each of these numbers
   bar 1 and then every bar whose number is a multiple of 2, 4, 5 or 10), or **First bar of
   each line**.
3. To have the piano roll's bar-number lane follow the same choice, tick **Also in the piano
   roll**. Left unticked, the piano roll numbers every bar. Under "First bar of each line"
   the piano roll, which has no lines, still numbers every bar; zoomed out to its map it
   keeps bar 1 and every 10th bar either way.
4. Press **OK**. The open Notation and piano roll show the new numbering at once.

A **double-click** on a bar's number above the lane opens the bar signatures window for
that bar. A single click there changes nothing.

## The part of the score a tree node covers

1. **Click a node in the Navigator's tree.** The part of the score it covers is tinted,
   behind the notes. A voice's phrase, or a note, is tinted on that voice's staff; a
   section, on every staff.
2. **Ctrl+click more nodes** to tint the part each of them covers.
3. **Click empty space in the Navigator**, or press Escape there, to take the tint away.

To have no tint, untick **Highlight clicked tree node** in the Notation part of the
Settings window.

## The score follows your edits

The tab draws the score again whenever the shown content changes, wherever the change is
made: placing, moving, lengthening, deleting or tying notes in the piano roll, a pitch or an
accidental changed by the arrow keys, the keypad or the Event Properties window, a note
written with another spelling of the same pitch, adding or removing measures, an undo, and a
channel's name, instrument, staff type or clef. A single change is drawn as soon as it is
made. While a mouse button is held (a drag in the piano roll), or while changes follow one
another closely, the tab waits until they stop for a fifth of a second and draws once.
Selecting notes, and changing velocity or aftertouch, do not draw the score again.

## Selecting notes

Clicking a notehead selects that note for the whole program: it becomes the selected
note in the piano roll (highlighted there), and the Navigator follows it, exactly as if
it had been clicked in the roll. A click on any notehead of a chord selects the whole
chord, as in the piano roll. A click on a rest selects the rest. The selected note is
engraved in a bright red (ruling D559 first amendment) — its head, its accidental, its
stem and its flag; a beam shared with other notes stays black, and a chord's single
stem takes the red of the note selected in it. A selected rest is drawn in the same
red. The colour is the same on the white ground and on the black ground. The cursor
line is magenta. Selecting a note in the piano roll, or clicking its sphere in
the Navigator, engraves it here the same way and scrolls it into view with every staff of
its line. A line taller than the window shows as much as fits, the note included; lower the
**Size** to see it whole. Clicking makes no sound.

Several notes can be selected together, as in the piano roll (ruling D561):

- **Shift+click** a notehead or a rest to add it to the selection. A note of a tuplet
  brings its whole tuplet, as in the piano roll.
- **Drag a box**: press anywhere that is not on a notehead and drag. Every note whose
  head the box touches, every chord one of whose heads it touches, and every rest whose
  sign it touches are selected in place of what was selected. **Shift+drag** adds them
  to the selection instead. When the button is released, the box's menu opens (see
  "The box's menu" below).
- **Several boxes**: hold **Ctrl** and drag the first box; keep Ctrl held, and every
  further box you drag adds what it touches (a Ctrl+click on a note adds that note).
  The selection ends when you let go of Ctrl, and then the box's menu opens.
- **To clear the selection**, click on empty space (not on a notehead or a rest),
  right-click on empty space, or press **Esc**.

The selection is one with the piano roll's. A group selected in the roll shows here,
every note of it in red, and a group selected here is selected in the roll, where
everything the roll does with a selection can be done with it.

### The box's menu

When a box selection ends with something selected (ruling D569), a menu opens with its
top left corner at the pointer:

- **Copy** and **Move**:
  1. Pick **Copy** or **Move**. The pointer becomes a cross; a cyan band marks the staff
     under it and a cyan line the time, and the words beside the pointer say what to do.
  2. Click where the selection goes: on the staff its top voice is to land on, at the time
     its first note is to start. The time goes to the nearest step of the piano roll's
     Snap To value (a sixteenth when Snap is off).
  3. The selection is written there, every voice the same number of staves from the top
     one as before, every note at its own pitch, over whatever stood there. **Copy**
     leaves the selection where it was; **Move** leaves empty time behind, as a move in
     the piano roll does.
  4. Press **Esc** or right-click to give up before clicking. **Ctrl+Z** undoes a Copy or
     Move in one step.

  Nothing is written, and the status line says why, where a voice would land outside the
  score or the selection would run past the last bar.
- **Transform ▸ Retrograde** turns the selection round in time as one passage: the last
  note comes first and the first last, each note keeping its pitch and length, every
  voice in the selection turned round together so the voices keep their alignment,
  mirrored. A note that now crosses a bar line is cut there and tied. **Ctrl+Z** undoes
  it in one step. A selection that holds a note of a tuplet is not turned round (the
  status line says so).

Press **Esc** or click elsewhere to close the menu without choosing; the selection stays.
A Ctrl+click off the notes that does not drag still writes a note there, as before.

With notes selected, the **arrow keys** act on them here exactly as in the piano roll
(ruling D539 second amendment): **Up** and **Down** move them a semitone (with no key
signature, up writes a sharp and down a flat), **Shift+Up** and **Shift+Down** move the
selection to the voice above or below, and **Left** and **Right** step it to the event
before or after. The note sounds as in the roll. With nothing selected the arrows are
left to the score.

## Editing as in the piano roll

These do here what they do in the piano roll, by the piano roll's own operations
(ruling D562):

- **Delete** opens the piano roll's delete menu for the selection: **Fill with Rests**,
  **Fill with Artifacts** or **Close the Gap**. Click away from the menu to delete
  nothing.
- **Right-click a notehead**, or a rest's sign, for the piano roll's menu for it: Copy,
  Delete and Channel Properties; on a chord or a rest also Properties (the Event Data
  window); on a chord also Edit Chord, Delete Tone and Reduce to Root, acting on the
  notehead you right-clicked.
- **Double-click a note** to open its Event Data window.
  On a note of a selected group the menu acts on the group. Copy of a group lifts it
  into the piano roll's copy box, in the piano roll. Edit Chord puts the piano roll in
  its Edit Chord mode; the note is moved there.
- **Moving notes to another voice.** Press on a note and drag it onto another staff:
  that staff is marked with a dashed band, and on release the note goes to that staff's
  voice, at the same time and the same pitch, writing over what stood there. A selected
  group goes with it, every staff of it moved by the same number of staves; if any would
  go past the first or last staff, nothing moves. Chords can be moved this way too.
  Afterwards nothing is selected, as in the piano roll.
- **Copying notes to another voice.** Hold **Ctrl** as you press on the note, then drag
  it onto another staff: the notes stay where they were and a copy goes to that staff's
  voice. To copy to another place in time, use Copy in the right-click menu and drop the
  copy box in the piano roll.
- **Ctrl+click** anywhere but on a notehead to write a note there: on the nearest
  staff, on the line or space you clicked (with the sharp or flat the key gives that
  letter), at the time you clicked, to the nearest step of the piano roll's Snap grid (a
  sixteenth when Snap is off). It takes the length armed on the keypad, and is selected.
  The pointer over the score is a crosshair; while Ctrl is held, its vertical line is teal
  and its horizontal line is red wherever a click writes a note. Over the white lane, the
  measure lane, and anywhere beyond the reach of the score (left or right of a line, far
  below a line's lowest staff, round the page), the pointer is the arrow, and a Ctrl+click
  there writes no note. Coming back from another
  program, bring the pointer to rest over the score: the Notation has the keyboard again
  without a click, and what you type from then on goes to it. Move the pointer back over
  the window you came from, and that window has the keyboard again.
- **Removing a tuplet.** Select every note of a tuplet and nothing else, then click
  above or below the staff over its notes, where its bracket and number stand. You are
  asked first; Remove takes the tuplet away and one rest of its length stands in its
  place.
- **One note of a chord.** Double-click one notehead of a chord: that note alone is
  selected (red here, white in the piano roll), and dragging it moves it up or down a
  line or space at a time, in the key, while the chord's other notes stay. It never
  moves in time. Press on it again later to drag it again. Dropped on a pitch another
  note of the chord already has, it goes back where it was. Delete removes that one
  note from the chord.
- **Joining a rest to the note after it.** Shift+click a rest and the note right after
  it on the same staff, so both are selected, then click the note: the two become one
  note at the note's pitch, starting where the rest began, its length the two added
  together (tied across a bar line).
- **Space** plays and stops, while the pointer is over the score, whichever of the
  program's windows has the keyboard.
- **Bar numbers.** A **double-click** on a bar's number above the span lane opens the bar
  signatures window for that bar. Above a bar's top staff, between the staff and the lane
  or above the lane, a **double-click** opens the same window and a **right-click** opens
  the Add bars window.

## Changing a note's pitch

Press on a notehead and drag up or down. The note moves one staff position — one line
or space — for every half staff space the pointer travels, and lands on that position's
own pitch in the key or mode in force: the sharps or flats of the key-signature marker
on the voice or on the piece, or the mode of a chant melody. A note's own accidental is
not carried along: an F♯ dragged up one position becomes G. Release to leave the note
there; drag back to where you pressed and release to leave it unchanged. The score
redraws at every step. A drag is one entry in the undo history shared with the piano
roll, so undoing in the roll puts the note back. **Ctrl+Z** undoes and **Ctrl+Shift+Z**
redoes in the Notation as well, on that same history: after a click on the score, or
once the Notation window has been brought to the front, they act exactly as in the
piano roll. A note tied across a bar line moves
with its continuation. A whole chord is not moved up or down here; one note of it is,
after a double-click on it, and a chord dragged onto another staff goes to that voice
(see Editing as in the piano roll).

**Moving a group.** With several notes selected, press on one of them and drag up or
down: every note of the group moves the same number of staff positions, each on its own
staff, in its own key or mode. Chords and rests in the group stay where they are. A
step that would take any note past the top or bottom of the MIDI range is not taken.
The whole move is one entry in the undo history. A press on a note of the group let go
without dragging selects that note alone.

Notes are spelled on the letter their key or mode writes them on: a B♭ stands on the
B line with a flat. A note given its accidental by hand with the keypad's Pitches page
keeps it: a B given a double sharp stands on the B line with a double sharp, not as C♯.

## Key signatures

The key signature comes from the piece's own key-signature markers, the ones placed from
the piano roll's marker dialog on the piece or on a single voice, and the ones a MIDI file
brings when it is opened, which stand in each voice's own channel. Its sharps or flats stand at the start of every line and wherever the key changes,
before a note inside a measure too,
and the notes it covers carry no accidental; a note outside the key carries its own, with
a natural where the key alters that letter. A minor key shows the same signature as its
relative major. A mode is drawn as a letter (below), except Locrian and Phrygian
dominant, which are drawn as the signature of their scale. The **Atonal** marker draws no key signature, and
neither does a piece with no marker: every altered note then carries its accidental.

To read a key signature's name, hold the left mouse button down on it. The name, such as
"E♭ Major" or "D Hypodorian (plagal)", stands above that staff until you let the button go.

## Modes

A key-signature marker whose mode is Dorian, Phrygian, Lydian, Mixolydian, Aeolian or
Ionian, set **Authentic** or **Plagal** in the marker's Mode letter box, is drawn as a
letter instead of sharps and flats: the initial of the mode's name (D, P, L, M, A, I) in
the Aboensis font. Beside it, in plain type at its lower right, the small letter is A for
authentic or P for plagal. The whole mark stands inside the staff, between the top line
and the bottom line. The letter stands
where a key signature stands, after the clef sign and before the time signature. The
staff keeps its own clef, drawn as it is, and its notes are placed for that clef. No
sharps or flats stand beside the letter; an altered note carries its own accidental.

To see a mode's sharps or flats, hold the left mouse button down on its letter: they
stand in the letter's place until you let the button go. A mode on its own final has
none, and the place is then empty.

Every staff that stands in one of these modes shows the letter, whatever other voices sound
with it.

**In a modal piece all staves share one mode.** Each staff of a tonal piece may have
its own key signature, but where any staff stands in one of these modes every pitched
staff stands in the same one (the same letter, A or P alike). So a mode set on one staff
— in the measure numbers' signatures window or with a key marker's Edit — is set on
every staff at that point; a tonal key set where the staves stand in a mode is set on
every staff too, taking the piece out of the mode there. A staff in the middle of a note
or a rest at that point takes it at its next note or rest, after a box has asked whether
to insert the change. Likewise, deleting a mode's key marker
deletes it from every staff at that point; and a key marker placed where the staves
stand in a mode starts in that mode.

The Counterpoint agent sets its mode on every staff: at bar 1 of a piece it generates.
Applied to a span of a score, it sets the mode at bar 1 when the score has no key
signature before the span, and at the start of the span when it has one.

## Clefs

Each staff is drawn in its channel's clef: the clef set at a measure in the piano roll's
signatures window (double-click the measure-number lane, then click the staff), else the
clef the program chooses. A clef set inside a measure takes effect at the next measure.
The soprano C clef is drawn as treble and the baritone F clef as bass, with the notes
placed for the clef drawn, since the notation offers neither.

Where no clef is set at a measure, the program chooses the clef measure by measure from
the clefs the part's instrument is written in today. A clef named for the channel when
the piece was set up is the part's own clef in that choice: a cello named in the bass
clef still changes to the tenor clef for a high passage. The named clef stays for the
whole piece where the part does not change clef by common practice: a sung part, a part
whose name the program does not know, an instrument written in one clef only, or a clef
the instrument is not written in. A piece read from a MIDI file names no clefs. The
program knows the instrument from the channel's name, in English, Italian, German or French:
Fagotto, Viola, Violoncello, Corno and so on. A bassoon, cello or tenor trombone part is
written in the bass clef and changes to the tenor clef for a passage that lies high; a
bassoon or cello part changes to the treble clef only near the top of its range. A viola
part is written in the alto clef and changes to the treble clef for a high passage. A
horn part is written in the treble clef, and in the bass clef for a low passage. A
double bass, contrabassoon, guitar or piccolo part is drawn in the bass or treble clef
with a small 8 below or above it, so its notes stand where its own printed part shows
them (every part is shown at the pitch it sounds).

A sung part begins in the clef its range needs: of the treble clef, the treble clef with
an 8 below and the bass clef, the one on which its highest and lowest notes stand on the
fewest ledger lines. Where two clefs are equal in that, the part takes the clef its name
gives: treble for soprano and alto, treble with an 8 below for tenor, bass for bass and
baritone. So a part named Soprano that sings from E3 to F4 begins in the treble clef with
an 8 below, and a part named Bass that sings from C2 to D3 in the bass clef. After that
the part changes clef only for a phrase (the notes between two rests) in which two or
more notes stand on more than three ledger lines; a single such note is left on its
ledger lines. The phrase's bars take the clef its highest and lowest notes need, and the
part then returns to the clef it began in. The clef it begins in stands for at least its
first two bars with notes. A part whose name the program does not know is chosen the same
way, from the treble clef (as written, or with an 8 below, an 8 above or a 15 above) and
the bass clef; where two clefs are equal, the treble clef comes first, then the bass clef.

With the box "Alto voices in the alto clef" ticked, in the Notation part of the Settings
window, a part named Alto, Contralto, Altus or Countertenor begins in the alto clef,
whatever its range. The box is unticked until you tick it.

An instrument's clef changes where the change saves ledger lines over a passage, not for a few
notes. Once a part changes clef, it stays in each clef for at least two bars, for a
high passage and a low one alike: a single bar that lies high or low is written on
ledger lines in the clef around it. The two bars are counted from the first bar with
notes, and bars of rest after it count, so a clef can still change during a rest. A
change is placed at a bar line: where the part comes in after a rest when it can, and
not inside a tied note. The soprano, mezzo-soprano and baritone clefs of older
scores are not used.

## Appearance

The tab takes the main window's size. To fit more measures across each system, widen
the window, or drag the tab out of the tab strip to float it and widen that. The bottom
lane's **Size** slider scales the engraving; the swatch button flips between a white
ground with black notation and a black ground with light notation; on the black ground
the **Gray** slider sets how light the notation is drawn, and on the white ground it
sets how light the ground is; it starts at 78% (ruling D568) and keeps where you leave it
between sessions. The lane's **?** opens this page, and the **⊝** beside it
turns the tab's help cards off and on, as the **Z** key does while the mouse pointer is
over the Notation.

When the Notation is narrow, the bottom lane puts its controls on two or more rows
instead of one: the **⊝** and **?** with the **Size** slider, then the **Gray** slider
with the swatch, then the **Advance** list, then the readout. No control is cut off; a readout too long for its row
ends with "…".
