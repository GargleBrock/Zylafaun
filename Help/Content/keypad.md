<!-- FOR-CLAUDE: this is too long. It will discourage most people from even using it. The keypad knows which window invoked it, and therefore the help page for that should be just limited to that particular window type. We need to create separate pages associated with each distinct keypad context 
-->

# The Keypad

A floating pad of keys laid out like a numeric keypad, used to set what the next
note written will be. It is dragged by its title bar, which carries one letter
button per palette, **N R A C M**, the teal one being the palette showing.
The same control serves the piano roll and the Rhythm Studio; the two
differ only in which palettes they offer.

At the title bar's left end stand **⊝** and **?**. **⊝** turns off every tooltip
the keypad shows — the keys' own and the help cards of its buttons — and turns them
on again; its own tooltip names what a click will do, **Turn off tooltips** or
**Turn on tooltips**, and stays on so the switch can always be found. The ⊝ is teal
while the tooltips show and white while they are off; the choice is one for every
keypad and is kept from one run to the next. The **Z** key does the same as **⊝** while the
mouse pointer is over the keypad. **?** opens this page.

## Opening it

The **K** key opens the keypad, in any window that has one. In the piano roll it
does what the keypad button in the button lane does; in the Rhythm Studio it opens
the keypad input method's drawer, which is what puts that window's keypad on
screen — so a studio with no meter set still refuses, since no input method may
open without one.

K pressed while the pad is open closes it, exactly as a click on the lit keypad
button does: in the piano roll marker mode ends with it, as it does for the
button; in the Rhythm Studio the keypad drawer closes, and while an unsaved rhythm
stands the same notice appears and nothing closes. In a window that has no
keypad, K does nothing. While the cursor is in a text box K types the letter, as
it always did.

The keypad also opens by clicking the keypad button in the piano roll's button
lane, and by Alt-clicking a note, which opens it on the Markers palette, near where
you clicked.

One keypad is on screen in the whole program. While one is open, clicking or moving
the keyboard into another window that has a keypad brings that window's keypad in
its place, at the place it last had in that window: it slides there from where the
old one stood, slowing to a stop, and the grey band round its keys brightens and
fades back, both over half a second.

## Reaching it from the keyboard

The palette letters and the numpad keys are answered anywhere in a window that has
a keypad, whether or not the pad is on screen and wherever the last click left the
keyboard. Only the **numpad** does this — the number row's digits stay ordinary
typing keys — and, as with **K**, nothing is intercepted while the cursor is in a
text box or while a modifier is held.

In the piano roll two letters open circular menus centred on the mouse pointer,
where it is when you press the letter, every option the same distance from it, the
one in force lit teal. With the keypad shut, the letter opens the keypad first and
then its menu.

- **J** — the six palettes, each circle showing its name: Notes, Rests/Artifacts,
  Articulations, Chords, MIDI record, Pitches. Click one to switch to it; its letter
  (N, R, A, C, M or P) picks it from the keyboard too.
- **L** — the entries of the drop list at the keypad's foot, which decide how a
  length key is applied: Insert, Insert all, Resize, Resize all, Overwrite,
  Decompose. Click one to make it the entry in force; the drop list shows it.

The other letter swaps one menu for the other in the same place: J while the L
menu is open shows the J menu, and L while the J menu is open shows the L menu.
Escape, the same letter again, a click on the menu's see-through ground or a click
anywhere else closes a menu with nothing changed.

Each window answers only for the keys its own palettes carry. The Rhythm Studio has
Notes and Rests and no others, so **A**, **C** and **M** do nothing there, and its keypad
answers the keyboard only while it is on screen.

**Enter** is the exception, and deliberately: everywhere in Windows it presses
whatever is focused, so it reaches the keypad only when the keyboard is already in
the keypad's own window area or the pad is showing, and never while a button, a
menu item or a list row has the focus.

## The palette drop list

A **right click** anywhere in the keypad opens the palette drop list right where
the pointer is, centred horizontally on it. It chooses which palette the keys
show. In the piano roll it offers **Notes**, **Rests/Artifacts**,
**Articulations**, **Chords**, **MIDI** and **Pitches**; on the Motivic Row Studio's rhythm
staff, **Notes** and **Rests/Artifacts**; in the Rhythm Studio, **Notes** and
**Rests** only. The **N**, **R**, **A**, **C**, **M** and **P** keyboard
shortcuts switch among them as well, and so do the letter buttons at the right end
of the title bar, where the letter of the palette showing is teal and the others
are white.

The right click does nothing else: whatever key was under the pointer is not
pressed. Picking an entry switches the palette and closes the list. A click away
from the list closes it and leaves the palette as it was, and a second right
click closes it the same way.

Rests and artifacts are the same standard notation rest shapes in different
colours: an artifact is told from a rest by being drawn in a bright purple.
In the piano roll both are on the one **Rests/Artifacts** palette: the rests on
the same keys as the notes, and the artifacts on the keys the rests leave free —
the sixty-fourth on **5**, the thirty-second on **7**, the sixteenth on **Num Lock**,
the eighth on **/**, the quarter on **\***, the half on **+** and the whole on
**Enter**.
A rest is a silence written on purpose. An artifact is an undefined span of time
that the system is free to fill: when a quarter note is cut to an eighth, the
remaining eighth becomes an artifact, not a rest. It is not something that has
been filled; it tells the system, and anyone who examines it, that this duration
still has to be filled on purpose.
The keys set the input duration, as the note keys do. Placing a rest or an
artifact from the keypad is not built, with three exceptions: **with a chord selected
whole, a rest or artifact key replaces the chord** with a single rest or artifact
of that length, in the chord's place, cut at any bar line it crosses; **with a note
selected, it turns the note's front** into a rest or artifact of that length, the rest
of the note staying a note; and **with a rest or an artifact selected, it turns it**
into a rest or an artifact of that length, as the key names.

**With a rest or an artifact selected, a duration key on the Notes page turns it into
a note** of that length, on the row the rest was drawn on — the pitch of the last note
before it on its channel — so the note appears where the rest stood. For any of these
keys under Overwrite and Decompose: shorter than the rest, what is left of it stays what
it was; the same kind and shorter, the time given up becomes an artifact, as a shortened
note's does. Under the other entries of the list at the pad's foot the whole rest becomes
the new kind and what follows moves by the difference. Longer, what follows makes room by
the list. One undoable step, and the new
note, rest or artifact is selected, so a second key acts on it. A dot key pressed
first makes the value dotted. One exception, under Decompose: a rest key pressed on a
rest, or an artifact key on an artifact, splits it into pieces of that length and does
not change its length. The Chords palette is described below.

**A key that cannot act right now is grayed**, and only the keys that can act are
live. On the Chords palette, with a note selected and no chord in hand, the four
quality keys alone are live; a chord in hand wakes Enter and the position keys
whose figure fits it. A key with nothing on it in the palette showing is grayed
too, and so are the articulation marks, which are not yet built. Resting the
pointer on any key, grayed or not, shows a tooltip saying what it does.

## The MIDI page (piano roll)

The **MIDI** page writes what you play on the MIDI in device (chosen in
Settings → Audio/MIDI) into the open composition, or into the asset being
entered. An asset has one channel, so there is nothing to choose there: the
Channels key says so, and Start records into the asset.

**Channels** (the Enter key) drops a list of the composition's voice channels,
each in its channel color. Picking one chooses it for recording, or takes it back
out if it was already chosen — a chosen entry carries a filled dot, an unchosen
one an open dot. Several may be chosen; a take is written to every one of them.
The chosen channels show as dots after the word **recording** on the bar at the
bottom of the piano roll, and stay there on any page until taken out.

**Start** (the zero key) begins a take, and nothing moves when you press it: the
take waits for your first note. With Click on, the click starts at once — a
plain click on every beat, at the tempo at the cursor — so you can come in on
it. Your first note is written at the cursor, and the cursor and the music
start from there; the click carries on unbroken, your first note counting as
played on the click nearest it. With no channel
chosen, Start does nothing and the status line says so. While a take is waiting
or running the key reads **Stop** and the word *recording* on the roll's bottom
bar is red. **Stop** before any note cancels the take and writes nothing; **Stop**
after playing ends it and writes it. Space and the transport play as usual and
never record.

While you play, each note is drawn in the roll at once, where and as long as you
played it, in the channel's color with a white edge. These are not yet written.

When the take ends, what you played is worked out into note values — beats
divided in 2, 3, 4, 6 or 8, so triplets are found — and written. Notes struck
together become one chord; a note held into the next is cut where the next
begins. A chant holds no chords, so in a chant only the highest of the notes struck
together is written. One undo removes the whole take.

The 7 8 9 row chooses what the take does to music already in the channel; one is
always in force and lit.

- **Add** — each note you play cuts only what it lands on. Everything else stays.
- **Replace** — the whole stretch you played, from the first note to the end of
  the last, is cleared first, silences included.
- **Push** — everything in the channel from your first note onward moves later
  by the length of the take, and the take goes into the room that opens. The
  composition is not lengthened: anything moved past its end is removed, and the
  status line says how many events that was.

**Click on / Click off** (Num Lock) is the metronome click during a take, one on
every beat and a higher one on each bar's first beat. **Music on / Music off**
(the star) is whether the composition sounds during a take; off, you play against
the click alone. Neither affects ordinary playback. **Click softer** (the 4 key)
and **Click louder** (the 6 key) set how loud the click is, in steps from 0,
silent, to 10; the 5 key between them shows the level, and each press sounds the
click once so you hear it. The level is remembered. **End** (the minus key)
leaves the page for Notes.

## The duration keys

The shorter the value, the further down and to the right.

A dot key sets how many dots the duration keys write, and the length follows the
standard proportion: one dot adds half the note's value, a second dot adds half of
what the first dot added. So a dotted quarter lasts a quarter plus an eighth, and a
double-dotted quarter a quarter plus an eighth plus a sixteenth.

In both keypads a dot is spent on ONE value. Press the dot, then the duration, and
that entry is finished — there is no confirming press. A dotted quarter is `.` then
`4`; a double-dotted eighth is `0`/Insert then `8`. The value written after that one
carries no dots unless its own dot key is pressed again.

While a dot waits for its duration it is shown, so a dot pressed before its value is
never silent: the piano roll's duration readout names it, the Rhythm Studio's status
line says which count is waiting. Pressing the same dot key again clears it, which is
how a mis-pressed dot is taken back; pressing the other switches straight to that
count.

## Dots on a note already placed (piano roll)

With a note SELECTED in the piano roll the dot keys act on that note instead, and they
SET its dot count rather than adding to it. A note with no dots takes one, and a note
with two dots takes one, because the key names the count it means. Pressing the same
dot key on a note that already carries that many dots takes them off, so `.` on a
selected dotted quarter leaves a plain quarter; a chord selected whole the same, as a
whole. That dot key is the one shown **lit** (next section), and it takes the dots off
whatever the list at the foot of the pad says, Decompose included.

A chord selected whole also loses its dots when its length is pressed again — a duration key gives it that length with no dots; a chord running past a bar line is tied over it, exactly as a note is. On a selected NOTE the key of its own length opens the **Convert to rest** menu instead (next section); with the pad shut, that key pressed on the keyboard gives the note its length with no dots, as before.

A length set this way follows the list at the foot of the pad (below), and the change is
one undoable step.

## A selected note shown on the Notes page (piano roll)

With the **Notes** palette showing and one note selected, the pad shows that note in its
keys, **lit** in the highlight colour (black symbol on the bright blue-green), the same lit
look as a chord's keys on the Chords palette:

- the **length key** of the note's written value — a dotted quarter lights the quarter key,
  a note of a triplet the key of its plain value;
- the **dot key** (`.`) for one dot, the **double-dot key** (`0`) for two;
- **7** (tie on to the right) when the note is tied to the note after it, **Num Lock**
  (tie in from the left) when it is tied to the note before it.

The lit keys follow the note: select another and they change; take a dot off or untie it
and that key goes out. Nothing is lit with no note selected, with several selected, on the
other palettes, or for a length the pad has no key for.

A click on a **lit dot or tie key** takes that dot or tie off, as above and under the tie
keys below.

A click on the **lit length key** opens, just below that key, a menu of one entry:
**Convert to rest**. Click it and the selected note becomes a rest of the same length in
the same place; nothing moves, and the rest is selected. A note tied to it loses that tie.
A note of a tuplet becomes a rest inside the tuplet. One Ctrl+Z puts the note back, ties
and all. A click anywhere off the menu closes it and changes nothing. (With a dot waiting
under Decompose, the length key does its usual work instead of opening the menu.)

## The list at the foot of the pad

In the piano roll a drop list stands in the narrow lane along the bottom of the pad — the
same list as the Motivic Row Studio's pad, with the same six entries. It does not write
anything; it sets what the keys above do to a selected note and to the music after it.
The choice is saved and is still in force next time; the piano roll's choice is its own,
apart from the Row Studio's. On the Chords palette the lane holds Chord and All notes
instead (below).

- **Insert** — a length key puts a NEW note of that length, at the selected note's pitch,
  just before it; the selected note and everything after it on its channel move later.
  A rest or artifact key puts a rest or artifact there the same way.
- **Insert all** — the same, every channel moving, so the voices stay in line; the time
  opened on the other channels becomes artifacts.
- **Resize** — a length key gives the selected note that length, and what follows on its
  channel moves by the difference: later when the note grows, earlier when it shrinks. A
  rest or artifact key puts a rest or artifact before the note, as under Insert.
- **Resize all** — the same, every channel moving. A shorter note takes the time it gives
  up out of every channel: another voice's note sounding in that time loses that part — a
  note inside it goes, a note sounding across the whole of it is shortened by it and keeps
  its head and its tail — and everything after it moves earlier, so the voices stay in
  line.
- **Overwrite** — nothing moves. A longer note is written over what follows on its own
  channel; a shorter one gives the time it gives up to what follows it (see *A shortened
  note*, below). A rest or artifact
  key turns the selected note's front into a rest or artifact, the rest of it staying a
  note.
- **Decompose** — a length key shorter than the selected note splits it into as many
  notes of that length as fit, of its pitch, and a note of the remainder; nothing moves. A
  length as long as the note or longer does nothing. A dot key waits for the length key,
  so a half can be split into dotted quarters — except the lit one, the count the note
  already carries, which takes its dots off. A rest or artifact key acts as under
  Overwrite.

**With several notes selected** (a box, or Shift+clicks), a length key acts on every one of
them, as one Ctrl+Z step, and they stay selected:

- **Insert** and **Insert all** put a new note before each of them, at its own pitch.
- **Resize** and **Resize all** give each of them the length. Under Resize all the music
  closes up only as far as every selected note, in every voice, still has its length.
- **Overwrite** gives each of them the length; one made longer stops where the next selected
  note begins.
- **Decompose** splits each one longer than that length and leaves the others alone.

A dot key gives each its dots and keeps its own value, or takes the dots off when all of
them already have that many; under Decompose it waits for the length key. Selected chords
take the length too, except under Decompose. Rests and artifacts selected with notes are left
alone, except under Decompose, which splits them.

With only rests and artifacts selected, a length key turns every one of them into a note of
that length, on the row it is drawn on, and the new notes are selected. Under Overwrite and
Decompose nothing moves: what is left of a longer rest stays, and a note longer than its rest
stops where the next selected one begins. Under the other entries what follows moves.

A rest or artifact key also acts on every selected note:

- **Insert**, **Insert all**, **Resize** and **Resize all** put a rest or artifact before
  each of them, and what follows moves.
- **Overwrite** and **Decompose** turn the front of each into a rest or artifact. One longer
  than its note stops where the next selected note begins.

Selected chords each become one rest or artifact. Rests and artifacts selected with notes
are left alone. With only rests and artifacts selected, each becomes what the key names, of
that length; under Decompose a rest key splits rests, and an artifact key artifacts.

With a chord selected whole, Insert acts as Resize and Decompose as Overwrite. With a rest
or an artifact selected, every entry but Overwrite and Decompose lets what follows move.
With "all", a channel solo running narrows "every channel" to the soloed channels, plus the
selected note's own — the rule the delete menu's Close the Gap follows.

Nothing can move before the start of the piece. A push later carries what it moves across
bar lines: a note or chord pushed over a bar line is tied over it, a rest or artifact is
split there. Pushed past the last bar, the piece or motif gains bars at its end, in the
last bar's meter.

**Dragging a note's end to make it LONGER** runs it into whatever comes next, and the list
says what happens to that: under Insert or Resize the music after it on its line slides
later; under Insert all or Resize all every line slides; under Overwrite or Decompose the
longer note covers what it runs into. Holding **Shift** during the drag gives the other
behaviour for that one drag. The Delete key keeps its own menu (rests, artifacts, or close
the gap).

**A shortened note.** When a note or a chord is made shorter by a drag, or by a length key
under Overwrite, the time it gives up goes to what follows it: a REST after it is extended
back over the time, an ARTIFACT after it likewise, and before a NOTE the time becomes a
rest. A note shortened from its START gives the time to what comes before it by the same
rule. Under Insert and Resize a length key closes the time up instead, as above.

**The end of the piece** is settled when it is SAVED, not while you edit: shorten its
last note and the bars stay as they are until the save. Saved, an asset ends with its last
note — the rest of that bar becomes a rest, and the empty bars after it are gone.

A composition is settled the same way when it is saved (File ▸ Save or Save As). The bar
where the last note ends is filled with rest to its bar line on every voice that has notes:
an artifact or empty time after a voice's last note becomes rest, and a rest you wrote there
stays and reaches on to the bar line. The empty bars after that bar are removed, unless
**Settings ▸ Keep the empty bars after the last note when a composition is saved** is
checked. A bar after the music that holds anything other than rests and artifacts — a key
or tempo change, a slur — is kept, with the bars before it, and the status line names it.
Ctrl+Z after the save undoes the tidy.

The dots are on every palette of durations — notes, rests, and in the piano roll
artifacts too —
and they keep any tuplet already set. The Rhythm Studio refuses a value its meter's
grid cannot express exactly and says so on its status line; a double dot needs a grid
twice as fine as a single dot does, each dot halving what the one before it added.
The tuplet key opens the tuplet dialog.

## The Chords palette

Chords are built on a note already in the piano roll. Select that note — it becomes the
chord's root — then press a quality key. Until a note is selected the quality keys are
grayed; until a chord is in hand, so are the position keys; and Enter stays grayed until
both a quality and a position have been chosen. Each key you press stays lit, so the pad
shows what chord is in hand.

A chant is monophonic, so it holds no chords: with a chant open in Asset mode the quality
keys stay grayed, and a copied group that holds a chord is not pasted into it.

The quality keys:

- **+** builds a major triad.
- **−** builds a minor triad.
- **×** builds an augmented triad.
- **÷** builds a diminished triad.

**Chords are built by superposition of thirds.** The first press gives a triad of that
quality on the selected note. Every press after it stacks another third on top: it builds
a triad of the named quality rooted on the **third** of the chord the press before it
built, and that new triad's third takes the place of the previous chord's fifth. So each
press after the first adds one note — triad, seventh, ninth, and on up to twelve notes.

From middle C: `+` gives C E G. Pressing `+` again gives C E G♯ B, because the second
press roots a major triad on E, which is E G♯ B. Pressing `−` instead gives C E G B, and
`÷` gives C E G B♭.

**Each inversion is on its own key, and the key's face is the inversion's figured-bass
figure.** One press puts the chord being built into that position — you press the key
that says **6**, not a positional index. A two-numeral figure is stacked on the key face
the way figured bass writes it, upper numeral over lower.

For a triad:

- **5⁄3** — root position.
- **6** — first inversion.
- **6⁄4** — second inversion.

For a seventh chord:

- **7** — root position.
- **6⁄5** — first inversion.
- **4⁄3** — second inversion.
- **4⁄2** — third inversion.

The seven faces sit on the number keys 1 to 7 in that order — a triad's three positions,
then a seventh chord's four — which is also where the physical numpad's digits land. A
key that does not fit the chord in hand is grayed and does nothing —
pressing 6⁄5 on a triad would be asking for a seventh chord's first inversion, and which
seventh to add is the quality keys' business. Chords of nine notes and larger have no
inversion key. Keys 8, 9 and 0 carry nothing here.

**A chord already in the piano roll shows its state and can be changed.** Select it
whole (click a notehead), or use Edit Chord. The key of its triad's quality and the key of
its position are lit.

- **Another quality key** changes the chord's triad to that quality, written at once: on
  C major, **−** gives C minor. A seventh chord keeps its seventh, so a dominant seventh
  made minor is a minor seventh. A change that would not give one of the standard seventh
  chords is refused, and the status line says so.
- **Another position key** puts the chord in that position. The other notes keep their
  places; the chord stays in about the same register.
- **The lit quality key adds a doubling** — another note whose pitch class the chord
  already holds. Whether it is a new soprano note above the top or a new bass note below
  the bottom is decided by staff fit: the enlarged chord goes whichever way seats it best
  on the staff its pitches fit — the fewest ledger lines, balanced above and below the
  staff, closest to its center. The doubling takes the velocity and spelling of the tone it
  doubles, and the twelve-note limit still holds.

Each change is one Ctrl+Z step. Only the standard triads and seventh chords can be
changed; on any other chord, + adds a doubling and the other keys do nothing. An augmented
triad and a diminished seventh have no other position. While you are still building a
chord (before you click elsewhere), the quality keys stack thirds as described above.
Editing a committed chord tone by tone —
double-click to select one tone, drag it vertically, Delete to remove it — is done in the
lane itself; the piano roll page describes those gestures.

**The chord's name is on the wide key at the bottom left.** On the Chords palette the 0
key and the decimal key are joined into one wide key that names the chord on two lines —
for example "E♭ major triad" over "first inversion (6)". It names the chord being edited
(Edit Chord, below), otherwise the chord being built, otherwise a chord selected whole.
Only the standard triads and seventh chords are named; any other chord leaves the key
blank. The key presses nothing. On every other palette the two keys are as before.

**While a chord is being edited** (Edit Chord on a chord note's right-click menu), the pad
opens on this palette and its keys light to show the chord as it now stands — its triad's
quality key and its position key — changing as the moving note is dragged. A chord that is
not a standard triad or seventh chord lights nothing. The keys change the chord as on a
chord selected whole (above). Enter ends the edit.

**On the Chords palette the bottom lane holds Chord and All notes** in place of
Overwrite, Push and Push All. They choose which notes the Chord at the cursor window
analyzes while a chord is being edited: **Chord**, the chord's own notes (the default);
**All notes**, every note sounding at the chord's start. Either way the other channels'
notes are drawn on the window's staff in gray.

**Enter commits the chord.** It is live only once both a quality and a position have been
chosen (a stack of nine notes or more has no position keys, so for it a quality is
enough). The chord is written into the channel the root sits on, as a stack of noteheads
in that channel's colour, and it holds that channel for its own duration — including
replacing the note that was its root, which the chord now contains. **The chord then
stays selected and the keypad stays connected to it**: the keys you pressed stay lit, a
further quality key stacks another third and a position key moves the chord, and the next
Enter writes the changed chord in place of the one before. The connection ends when you
click blank space or select another note or chord; the next quality key then starts a
fresh chord on whatever note is selected.

Each note is spelled against the key in force: the letters follow the stack of thirds, so
an augmented triad on C reads C E G♯ and never C E A♭, and only the tone actually altered
carries an accidental.

## The articulation keys

In the piano roll the articulation marks have a palette of their own,
**Articulations**, which holds nothing else. The **fermata** alone stays on the
**Notes** palette, on **Enter**. These are glyphs only: an articulation is a note
attribute and there is no path to set one from the keypad yet, so pressing one
does nothing.

| key | mark |
|---|---|
| + | tenuto |
| * | mezzo-staccato |
| / | marcato staccato |
| Clear / NumLock | staccatissimo |
| 7 | staccato |

Every other key of the Articulations palette is empty.

The **Notes** palette also carries two **tie** keys. With a note selected, **Num
Lock** (a note whose tie comes in from the left) ties it to the note just before it,
and **7** (a note whose tie runs on to the right) ties it to the note just after it.
A tie key ties only when that note is the same pitch, on the same channel, and
touches the selected note with nothing between them — ending exactly where the
selected note begins, or beginning exactly where it ends, across a bar line or not.
The two tied notes then sound as one and are drawn as one.

Pressed where the selected note is **already tied** on that side — the key is then shown
lit — the same key **unties** it, and the two notes sound and are drawn separately again. Clicking a tied
note selects its first part, so on two tied notes **7** unties them. A key that can do
neither is grayed. One undo takes back either.

**One note of a chord** ties the same way. Double-click a chord's notehead to select
that one note, then press **7** to tie it to the note of the same pitch just after the
chord, or **Num Lock** to the one just before it. The other note may be a plain note or
one note of the next (or previous) chord. Only that one voice is held over; the chord's
other notes are struck again as before. Pressed where that note is already tied on that
side, the key unties it. With a whole chord selected the tie keys stay grayed, and so
do they for the notes of a chord held over a bar line, which go with their chord.

## The Pitches palette (piano roll)

**P**, or **Pitches** in the palette list, shows the note letters and the accidentals
(ruling D555):

| key | letter |   | key | accidental |
|---|---|---|---|---|
| 8 | A |   | 1 | flat ♭ |
| 9 | B |   | 7 | sharp ♯ |
| 4 | C |   | / | double flat 𝄫 |
| 5 | D |   | * | double sharp 𝄪 |
| 6 | E |   | − | natural ♮ |
| 2 | F |   |   |   |
| 3 | G |   |   |   |

**A letter key** turns every selected note, rest and artifact into a note of that letter.
Each keeps its own length and place. The pitch is the letter as the key signature in force
there gives it — in G major the F key makes F sharp — in the octave nearest the note's own
pitch. A rest or an artifact first takes the pitch of the note before it on its channel
(else the first note after it, else middle C), and the octave nearest that. Chords keep
their pitches. The new notes stay selected, so another letter or an accidental can follow.

**An accidental key** writes every selected note as its own letter, in its own octave,
with that accidental: a flat on D makes D flat, a natural on an F sharp makes F natural,
a double sharp on B makes B double sharp. The spelling is kept as written until the note's
pitch is changed another way. A note tied to it takes the same. Rests, artifacts and
chords are left as they are.

The letter keys are grayed until a note, a rest or an artifact is selected; the
accidental keys until a note is. Each press is one Ctrl+Z step. Num Lock, +, Enter, 0
and the decimal point are empty on this palette.

With one note selected, the key of the letter it is written on is lit in the highlight
colour, its letter in black — the letter the Notation draws it on, so a B with a double
sharp lights B. The key of the note's accidental is lit with it: flat, sharp, double flat
or double sharp whenever the note is written with one, whether the sign stands on the note
or the key signature or an earlier note of the bar supplies it (a B in B flat major lights
B and flat; an F sharp in G major lights F and sharp). The natural key is lit where a
natural sign is needed: when the note is natural against the key signature (B natural in B
flat major), or when it takes back a sharp or flat written earlier in the same bar on the
same letter in the same octave. A plain note on a letter nothing alters lights its letter
only, also after the natural key has been pressed on it. The lit keys follow the note as a
letter key, an accidental key or the arrows change its pitch. A group selected lights no
key.

**A lit accidental key, pressed, takes that accidental off.** With one note selected, press
the flat, sharp or double key that is lit for it: the note becomes the natural of its
letter. In B flat major a B lights B and flat; press the lit flat key and the note is B
natural, the Notation draws a natural sign on it, and the keypad lights B and natural.
Press the lit natural key and the natural is off again: the note takes back the sharp or
flat that the key signature, or an earlier note of its bar, gives its letter. With a group
selected nothing is turned off; the accidental keys write their accidental on every note.

## The row staff's keypad

The engraved row staff (the Motivic Row Studio's rhythm editor; for now its trial window, Inspector ▸ Test Routines ▸ 6) hosts this same pad, and it is the one way to give a row note its length or to place a rest there (ruling D390, 2026-10-21). It carries two palettes, **Notes** and **Rests/Artifacts** — the rests on the note keys and the artifacts, in purple, on the keys the rests leave free, as on the piano roll's pad — and nothing else: no Articulations, Chords or MIDI pages.

- On **Notes** a duration key gives the selected note that written length — the whole note where it is written tied across a bar line, when its first note is the one selected; when the note it is tied over to is clicked and selected on its own, that tied note takes the length itself and the whole note grows or shrinks by the difference, so a note can be extended again from its tied part (D390 sixteenth amendment) — and **everything after the note moves**, later when it grows and earlier when it shrinks; the bar lines are re-derived from the meter. A bar is added at the end when the row runs past it, and a bar emptied at the end goes.
- On **Rests/Artifacts** a rest key places a rest of that length before the selected note, or before the first note when nothing is selected, by the drop list below. A purple **artifact key** places an artifact the same way: time you hand to the system to fill, as its current state indicates.
- **A rest or an artifact is selected by clicking its shape**, alone: selecting it drops any selected notes, and clicking a note drops it. With one selected, a rest key makes it a rest of that length — an artifact so given is filled on purpose and becomes a rest — and an artifact key makes it an artifact of that length, handed back to the system; either way the drop list decides as for a note whether what follows moves: under Insert and Resize it moves on this staff, under Insert all and Resize all on every staff, and under Overwrite and Decompose nothing moves (shorter, an artifact takes the rest of the time; longer, what follows is written over, the rule box asking before a pitch class's only note goes). The **Delete** key takes it away by the same list: under Insert and Resize its time goes and what follows closes up; under Overwrite a rest becomes an artifact and an artifact stays as it is. A key of the **Notes** palette turns it into a note of that length, repeating the pitch of the note before it (of the note after it when none comes before), so the row loses nothing; the new note is selected and the Up and Down arrows move it from there. The dot keys dot it at once (see the dot keys, next).
- The **dot keys**: with a note selected they set its dots, and pressing the same dot key on a note that already carries that many dots takes them off (D390 fourteenth amendment), as on the piano roll's pad. With several notes selected, the dots come off only when every one of them carries that many; otherwise every one takes them. A selected rest or artifact takes the dots the same way, staying a rest or an artifact, its length changed by the drop list below as any length is. With nothing selected — and with a note selected under **Decompose**, where a dot is for the values the note is split into — the dot waits for the next duration key, and its key stays **lit** while it waits; the same dot key again takes it back.
- The **drop list at the pad's foot** says what a value key does to the row's stream (D390 sixth amendment). Its entry is kept for next time. Each entry:
  - **Insert** — a value key puts a NEW note of that length, at the selected note's pitch, directly before it; the selected note and everything after it on this staff move later. A rest key puts a rest there the same way. With several notes selected, one goes in before each.
  - **Insert all** — as Insert, but the notes of every staff after that point move later, not this staff's alone.
  - **Resize** — a value key gives the selected note that length; what follows on this staff moves later when it grows and earlier when it shrinks. A rest key inserts a rest before the note, as under Insert.
  - **Resize all** — as Resize, but every staff moves.
  - **Overwrite** — nothing moves. A shorter value leaves the rest of the note's time as an artifact (a quarter given an eighth becomes an eighth and an eighth artifact; Decompose is the entry that splits a note into notes); a longer value writes over the notes that follow. A rest key takes the selected note's start and the remainder of the note follows it at the same pitch.
  - **Decompose** — nothing moves. A shorter value splits the selected note into as many notes of that length as fit, all of its pitch, with one more note for any time left over: a half decomposed into eighths becomes four eighths. A value as long as the note or longer does nothing. A rest key works as under Overwrite.

  The **Delete** key follows the same list: under Insert and Resize what follows closes up on this staff, under Insert all and Resize all on every staff, and under Overwrite and Decompose an artifact of the note's length stays — time nobody wrote, not a rest (see the paragraph on rests and artifacts above). On this staff an artifact is drawn with the rest shapes in purple, the keypad's artifact colour, so it is told from a rest (drawn black) at sight; the space that fills out the last bar is artifacts too. Under Insert all and Resize all the time opened on the other staves is written as artifacts too. A change that would take a pitch class's only note out of the row — writing over it, deleting it, or moving it with an arrow key — is put to the rule box first (see the Motivic Row Studio page).
- The **articulation keys** stand on Notes as glyphs, grayed, until the accents are built.

**Ctrl+Z** and **Ctrl+Shift+Z** take a row edit back and forward. In the Motivic Row Studio they work on that tab's own history, shared with its spans lane, and leave the piano roll's alone; in the engraved-staff trial window, on the one edit history the piano roll uses.
