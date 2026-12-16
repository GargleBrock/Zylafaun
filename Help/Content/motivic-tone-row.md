# Motivic Row Studio

The tab that shows a **saved tone row** written out in standard notation, on two staves — the row itself above, and the row read through its **named spans** below. It reads rows from the assets; it changes nothing.

It is opened from **Amanuenses ▸ 12-Tone Motivic Row Studio**, and that is the only way it opens. The tab then stands in the main window beside Sketch and Piano Roll; clicking the menu item again brings it forward rather than opening a second one.

The tab carries an **X** at the right of its own tab, which closes it. It stands after the Sketch, Piano Roll and Notation tabs, which keep the first places in that row. The tab does not come back by itself — closing the program with it open still leaves it closed on the next launch, and the menu item is what opens it again.

Rows are built and saved in the **12 Tone Row Studio** window, opened from **Asset Creation ▸ Musica Semina ▸ Rows**. Its Save button writes each row into **Musica Semina ▸ Rows** in the assets — the loaded composition's own when a composition is open, otherwise the system assets. This tab reads them back from there.

**No surface marks a span at present.** The spans this tab writes out are read from the row as saved; the 12 Tone Row Studio marked them until 2026-08-12, and nothing has taken that over, so a row saved from now on carries only the spans it already had.

## The control lane

- **⊝** — the narrow button at the far left, before the **?**. It turns this tab's pop-up explanation cards off: any card showing goes at once, and no control on this tab raises one until it is clicked again. It is the same switch the ⊝ button in a dialog's title bar is, and its reach is this tab alone — the dialogs, the other tabs and the help window keep their own cards. The choice is remembered, so the tab opens the way it was left.
- **?** — this page.
- **New** — opens the 12 Tone Row Studio with an empty piano roll, ready to build a row from nothing. It acts on no row: the Row list and both displays are left as they stand. When that studio is already open and holding a series, a box asks first, since starting a new row replaces it along with its locks and markers. Nothing is written to the assets by this button; a new row reaches them only when you name it and press Save in that studio, and the Row list picks it up from there.
- **Row** — the drop list naming the row the tab is working on. It holds every saved row, the composition's own and the system assets', ordered by name and then by the number appended to it, so `name_2` stands before `name_10`. It refreshes whenever the tab is shown or a row is saved or deleted, so a row saved a moment ago in the studio appears here without any further action. The list is empty when no row has been saved yet. Picking a name loads that row onto both displays. It drops when clicked. **It shows no row when the tab opens**, and none after **Clear**: the spans lane keeps its spans meanwhile, their motifs gray until the row is picked again and its set pressed.
- **Edit Row** — puts the shown row into the 12 Tone Row Studio's piano roll and marker lane, ready to edit, opening the studio when it is not open. The row's **point markers** travel with it and are edited there; its **named spans travel with it too, but only as cargo** — since 2026-08-12 that studio does no span marking, so it neither draws nor changes them, and a saved edit writes them back exactly as they were. The row's **name goes into the studio's Name box**. When a series is already standing in the studio, a box asks first, since loading replaces it. Nothing is written to the assets by this button: the edited row reaches them only through the studio's own Save.
- **The keypad button** — the grid of small squares, just left of Clear. Shows and hides the row keypad, which opens below it, for giving the rhythm staff's selected notes their lengths and rests (see The rhythm staff); its border is teal while the pad is shown. The **K** key opens the pad too.
- **∅ Clear** — at the right end of the lane. Empties everything in this tab: the Row list goes blank and both staves with it, the arrow switches go back to → ↑, no 12 Tone Composition Set stays selected, every span in the spans lane goes with the parts it holds, and the rhythm staff is emptied. When any span holds parts, a box asks first. Nothing is deleted from the assets, and Ctrl+Z brings it all back, the row included.

## Editing a row and coming back

Edit Row starts an **edit session** in the 12 Tone Row Studio, and the studio's **Save** button behaves accordingly:

- It saves the row **as the roll then stands** — its notes and every marker on it. The Trial Rows list is not used, and nothing need be highlighted in it.
- Under the row's own name — the name Edit Row put in the Name box — it **overwrites that row without asking**. Overwriting is what editing it means.
- Type a **different** name over it and it saves a **new** row instead, leaving the original untouched.
- Either way the studio then **closes**, and this tab comes up showing the row that was just saved.
- No closing warning is raised. Trials generated during the session go with the window; the edited row itself has been saved.

Leaving the studio **any other way** — its corner X, or Escape — stops and asks, with three answers: **save the edits**, **close and discard the edits**, or **keep editing**. It asks only when the roll actually differs from the row that was loaded, so closing an edit you did not touch asks nothing.

## The two displays

They stand **side by side** across the top of the tab, below the control lane: the row at the left, the named spans to its right. The row's black rectangle ends where its last note ends; the spans display begins 8 pixels past that and runs on to the right edge of the window, so it takes all the width the row does not.

The spans display's staff sits **lower** than the row's: it stands at the bottom of its black rectangle, with each span's name along the rectangle's bottom edge, and the spare room in the rectangle above the staff. So the five lines of one staff do not sit level with the five lines of the other.

## Hearing a row, and hearing one span

**Click either staff of the row display** and the row written on it plays as even notes — the upper staff plays the original row, the lower one the transformed row when a transformation is showing. **Click a span** in the spans display and that span's own notes play. Only one thing sounds at a time: clicking again cuts the first short rather than layering a second on top of it.

While a row or span plays, **the note now sounding is drawn in teal** and returns to its normal colour when it has finished. Nothing sounds if the window's synthesizer cannot be reached; this tab reads assets and has no synthesizer of its own.

## The left display — the row and its point markers

The row as it was saved, written as quarter notes in order. The note values are placeholders: a tone row has no rhythm of its own, and the quarter notes are how it is drawn, not something stored about it.

A triangle over a note is a **point marker** standing on that order position. Clicking a triangle turns it teal and shows the marker's name centered below the staff. At most one point marker may stand on a note.

In the lane at the row display's left edge stand **two flip buttons**. The upper one is the row's **reading order**: it shows **→**, plain, while the row reads in its own order, and **←**, highlighted, while it reads in reverse. The lower one is its **intervals**: **↑**, plain, for the row's own intervals, and **↓**, highlighted, for their inversion. Each button shows the state now in force, and clicking it reverses that state along with the arrow it shows — only a reversing state is highlighted, the same rule the spans' direction arrows follow.

A **second staff** below the row always shows a row too. With both buttons at their defaults it carries the **same row as the upper staff, drawn in gray**. While either button is off its default it carries the **transformed row, drawn in white** — **← ↑** the retrograde, **→ ↓** the inversion, **← ↓** the retrograde-inversion. The transformed row is always written in whichever octave gives it the fewest ledger lines above and below; the octave moves as one whole shift, so the intervals are untouched. Clicking the lower staff plays the row it shows — the gray original, or the transformation — and either staff can be dragged into the selected span in the spans lane below.

## The middle lane — the 12 Tone Composition Set buttons

Between the two displays stand **twelve buttons**, one for each **12 Tone Composition Set** a motivic tone row is allowed to take. A 12 Tone Composition Set is an ordered list of part sizes that sum to twelve, every part between 3 and 6. The order is part of the set, so `3, 3, 6` and `6, 3, 3` are two different sets and both have their own button. Twelve is the whole list; there are no others.

The buttons stand three across and four down, banded by how many **different** part sizes a set uses:

| | | |
|---|---|---|
| 3, 3, 3, 3 | 4, 4, 4 | 6, 6 |
| 3, 3, 6 | 3, 6, 3 | 6, 3, 3 |
| 3, 4, 5 | 3, 5, 4 | 4, 3, 5 |
| 4, 5, 3 | 5, 3, 4 | 5, 4, 3 |

The first row is the three sets built from a single part size, the second row the three orderings of 3-3-6, and the last two rows the six orderings of 3-4-5.

**Pressing a button clears the spans staff and writes that set's spans out on it**, color-coded, exactly as a row's own saved spans are drawn. The spans lie end to end from the row's first note, each as wide as its part: `3, 3, 3, 3` gives four spans over positions 1-3, 4-6, 7-9 and 10-12; `6, 6` gives two over 1-6 and 7-12; `3, 5, 4` gives 1-3, 4-8 and 9-12. They cover the row completely and do not overlap. Each is named for the positions it covers.

A press **clears the staff first**, so what stands there is always one set's spans and never two sets' mixed together. A row must be loaded from the Row list, or a press does nothing.

**The selected set.** The tab begins with **no set selected**. A press **selects** the set: its button's border lights in teal. A set must be selected before **New Span** defines a span, and the span takes that set's motifs only. The set **stays selected until that span is complete**. Until then:

- Pressing the **selected** set again puts its spans back on the staff and changes nothing else.
- Pressing **another** set brings a box saying you are about to clear the span and start it over with the new set assigned to it. **Clear and start over** empties the span of every motif and row it holds, keeps its name tag, letter and repetitions, gives it the new set and puts that set on the staff. **Cancel** changes nothing.
- An **empty** span — nothing placed yet, or everything in it deleted — takes another set with no box: the pressed set lights, goes on the staff, and becomes the span's.

When the span is complete, its set's button goes out, though the span stays selected; the same happens when the span is deleted, or **Clear** empties the lane. **A span reopened** after completion takes its set back, with its constraints: selecting it again in the lane (click it to release it, click it again to select it) lights its set's button, and deleting one of its motifs makes it unfinished and lights it too. Pressing another set while it is lit asks to clear it and start it over, as above. A span still unfinished and selected when the tab is closed has its set selected again when the tab next opens; any other span lights its set when it is next selected.

There is no button that clears the spans staff outright: the ⊝ button that did so until 2026-08-17 now carries that symbol's proper function, silencing this tab's pop-up cards. Pressing any 12 Tone Composition Set button still clears the staff before writing its own spans, and picking a row in the **Row** list reloads it with its saved spans.

Everything the spans display does works on them unchanged: click a span to hear it, click its direction arrow to reverse its reading direction, drag it.

**These spans are not saved.** They are a reading of the row on screen and nothing more. They are never written into the row, the **Edit Row** button carries the row's own saved spans into the studio rather than these, and picking the row again in the **Row** list reloads it with its saved spans back in place.

## The right display — the named spans

Each **span marker** of the row is written out in score, one span after another from the left, separated by double barlines, with its name standing under its first note. Each span takes its own colour.

Spans hold no exclusive territory: two spans may overlap in the row, and where they do, each is written out in full, so an order position they share appears in both.

Each span carries **one arrow button**, standing two ledger lines above the staff just right of the double barline that starts the span (the clef, for the first span). The arrow shows that span's reading direction now in force, and clicking it flips both the direction and the arrow itself: **→**, drawn plain white, means the span reads in its normal order, and is how a span starts; **←**, drawn in the span's own colour, means it reads in reverse — only the reversing state is highlighted. The direction is applied after any transformation, so a transformed span reverses the transformed notes.

Over the center of each span, just above the height of the first ledger line over the staff, stands that span's **integer**, with no border around it. A span not yet placed reads **0**. The numbers count the **selected span** in the spans lane: each time that span is placed in it as a motif its number goes down by one, so one placed twice reads **−2**, and deleting a placed motif walks its number back up. With no span selected every number reads 0.

## Dragging a staff

Press on any staff — either staff of the row display, or a single span — and move the pointer, and a small floating copy of those notes follows it, with a crosshair marking the exact pointer position. Pressing and releasing without moving is a plain click, and plays the notes as above.

**Let go over the selected span** in the spans lane below the displays, and what you dragged goes into it (see the next section). Letting go anywhere else ends the gesture and changes nothing; letting go elsewhere in the lane writes a line to the Inspector saying why nothing was placed. **The crosshair turns green** while the pointer stands over the selected span and is red everywhere else, so it tells you whether a release where you are standing will be taken.

## The spans lane

The lane running across the window below the displays holds the **spans**, left to right. A span is a container of **motifs** — copies of the spans drawn on the spans staff — placed in an order of your choosing, and of whole rows dragged from the row display.

### Playing a span

**Play** (the ▶ button left of New Span) plays the span selected in the lane, from its first note. A **double-click** plays every span in the lane, left to right, one straight after another, passing over any span that holds no motifs.

Each span **shows on the rhythm staff while it plays**, and goes when the next one begins. The span written out on the rhythm staff plays the rhythm written there — each note for its own length, a tied note as one, rests and artifacts silent; any other span shows and plays as even quarters. The showing is for the eye only: the rhythm you wrote is not touched and is back on the staff when playing ends, and nothing on the staff can be edited while another span shows.

While it plays the button shows a stop square with a teal border; press it again to stop. With no span selected (or, for a double-click, none holding motifs), a box says so.

### Defining a span

**New Span**, in the strip just above the lane at its left, opens a box asking two things — but only when a 12 Tone Composition Set is selected; with none selected a box says that a composition of 12 must be pressed first, and nothing is defined. Spans still unfinished do not stop it: an **unfinished span's border is red**, and it stays in the lane to be finished later. Only the selected span holds a set: releasing a span (clicking it again) puts its set out, so to define a span under another set, release the selected one, press the set, then New Span. The new span carries the selected set and takes that set's motifs only. The box asks:

- **Repetitions** — how many row repetitions the span holds, 1 to 12. A row repetition is one pass in which every pitch class of the row appears once, so with three the span is complete when every motif on the spans staff stands in it three times.
- **Name tag** — optional. It may be left empty.

**Create** adds the span at the right end of the lane. Its button reads **S** and its position in the lane, then its **identification letter** — **S 1 · A**, **S 2 · B**, and so on — whether or not it has a name tag. The position number changes as the span moves; the letter never does. Letters are given in the order spans are defined: A to Z, then AA to AZ, BA to BZ … ZA to ZZ, then AAA and on. A deleted span's letter is not given out again; **Clear** starts the lettering over at A. The name tag is shown on the button's card and in the rhythm staff's readout. The new span **stands selected**. The Enter key applies nothing in the box; only Create does.

### The span button

- **Selected** — a black plate with the label in light teal. Only one span is selected at a time. Clicking a span selects it and **opens** it: the motifs it holds stand in the lane right after its button, in order, between two teal **braces** — one right after the button, one after the last motif — so the span's beginning and end, and the stretch a drop can go into, are plain. An empty open span shows the two braces side by side. Clicking the selected one again releases it and closes it, hiding its motifs; selecting another closes the one before. **The click is how a span's motifs are shown and hidden** — there is no menu entry for it.
- **Not selected** — a gray plate while the span still takes motifs, a white plate once it is complete; the label black.
- **Move** — hold the left button down on it and move sideways: it moves among the spans, and the position numbers change as it goes, each span's letter staying with it.
- **Right-click** opens the span's **box** at the pointer — a small box with no title bar, five lanes deep. **Tag** is the span's name tag: type a new one, or empty the field for none. **Repetitions** is how many row repetitions it holds, 1 to 12; a number smaller than the times a motif already stands in the span is refused. **Transposition** is in semitones, one digit with an optional sign (+3, -2, 0): the span plays, and is written out on the rhythm staff, that much higher or lower, its motifs' own notes unchanged. **Direction of Play** is an arrow toggle, → forward or ← from the last note to the first; pressing it turns the span round at once. **Actions** is a drop list offering **Copy** — a copy of the span, with its parts, repetitions, transposition and direction, stands right after it under a new letter; a tagged span's copy is tagged with a number after the tag — **Delete** — the span leaves the lane with its parts, asking first when it holds any; the spans after it renumber — and **Apply Rhythm** — the span is written out on the rhythm staff below. The toggle and the list act at once. The three fields are applied when the box closes: click anywhere outside it. Esc closes it with the fields as they were. A refused value is kept as it was and the Inspector says why. Changing Reps can complete the span or reopen it. Each change is one step for Ctrl+Z.

### Placing a motif

Drag a motif from the spans staff, or a row from the row display, onto the **selected** span. The selected span stands open. A thin teal bar marks where the dragged one will go among the motifs it holds. Move along them and the bar follows; **let go** and the motif stands where the bar stood. The span stays open after the drop, so the motif just placed is seen among the others. A drag that opened the span and was let go elsewhere closes it again.

- **A dropped whole row counts once for every motif** of the span's composition, in whichever of its four forms it was dragged: the motifs of a composition divide the row, so a row holds each motif's notes once. In a span of one repetition, one row completes it.
- **The floor.** A motif may stand in a span at most as many times as the span's repetitions. A drop past that does nothing, and the Inspector says why. A row is refused the same way when any motif of the composition already stands its full number of times.
- **Completion.** The span is **complete** when every motif on the spans staff stands in it as many times as its repetitions, rows counted. Its button turns white, its red border goes, and it takes no more drops. The numbers over the spans staff show the counts — they always count the selected span.
- **A complete span's motifs** can be moved, reversed and deleted, as in any span. Moving or reversing one changes no count, so the span stays complete. Deleting a motif or a row reopens the span: it is no longer complete, its button turns gray with a red border, its set's button lights, and it takes that set's motifs again.
- **Gray motifs.** **A span holds the motifs of one composition only** — the 12 Tone Composition Set it was defined under. While the spans staff shows anything else — another set, or a row's own saved spans — every motif in the span is drawn **gray**, a motif the two sets share included, and the span takes no drops and cannot complete; the Inspector names the set to press. Pressing the span's own set gives the motifs their colours back and the span takes motifs again; nothing in the lane is changed or discarded by a change of the spans staff. A span saved before spans carried their set is given one when the tab opens — the set the spans staff shows, when that set holds all its motifs, or else the only set that does; failing both, it takes the first set pressed that holds all its motifs without being cleared.

Nothing leaves the displays above when you drop — the span stays on its staff, and dropping the same one twice puts two copies in the span.

### A placed motif is a frozen copy

The motif's button is in that span's own colour and carries three black arrow glyphs: first the **two arrows** naming the row transformation that was in force when you dragged it (the horizontal arrow its reading order, the vertical arrow its intervals), then a **one-pixel vertical line**, then the **one arrow** naming that motif's own direction of flow: **→** its own order, **←** reversed. A dropped **row** becomes a wider white button carrying the two arrow characters of the form it was dragged in.

The button holds a **copy of the motif as it stood when you dropped it**. Changing the row's transformation, working the arrows over the spans staff, pressing a 12 Tone Composition Set button, or loading a different row all leave it exactly as it was — with one exception. Clicking a motif in an open span **selects** it: its background turns black and its arrows take its own colour. While it is selected, clicking **that same span's** direction arrow over the spans staff turns the copy's notes round with it.

- **Move** — in any span, complete or not, hold the left button down on a motif and move sideways: it slides left or right within its span, and cannot leave it.
- **Right-click** — in any span, complete or not: **Reverse motif direction** turns that copy's notes round directly; **Delete motif** removes it from the span, and its number over the spans staff walks back up, so the next drop of it is its replacement. The span stays in the lane even when its last motif goes.
- **The Delete key** — with a motif selected, the Delete key deletes it at once, as **Delete motif** does; Ctrl+Z brings it back. The key does nothing to the lane while the keyboard is in the rhythm staff, whose own Delete key takes its notes.
- **A dropped row** in an open span is selected by a click like a motif (its plate turns black), moved sideways the same way, and deleted by the Delete key or by **Delete row** on its right-click menu; deleting it reopens a complete span.

### Undo and redo

**Ctrl+Z** takes back the last change made in this tab, and **Ctrl+Shift+Z** puts it again — the spans lane and the rhythm staff alike, in the order the changes were made, wherever in the tab the keyboard stands. A change in the lane is a motif or row placed, moved, reversed or deleted; a span defined, moved, tagged, reversed, given other repetitions, transposed, copied, given a set, cleared and started over, or deleted; a 12 Tone Composition Set pressed; and **Clear**, which comes back whole — the row, its switches and the spans staff included. Taking one back restores the lane, every span's parts and set, the spans staff's spans, and which span and which set stood selected, as they were before it. On the rhythm staff each edit of its notes is a change, and so is **Give it a rhythm**; undoing **Clear** brings back the lane and the rhythm staff together. Selecting a span, a motif or a note is not a change and is not taken back.

- **Picking a row** in the Row list is not taken back, and an undo does not put the old row's spans back on the staff while another row is loaded. Undoing **Clear** is the exception: it brings the cleared row back, with its switches and the spans staff as they stood.
- This history is the tab's own: Ctrl+Z here takes back nothing made in the piano roll, and nothing done here empties the piano roll's history. When the Row Studio comes to work on a composition, its changes will go onto that composition's history instead.
- The history is kept until the program closes; it is not saved. The Inspector log writes one line for each undo or redo, naming the change, and one when there is nothing to undo or redo.

### Saved with the studio

Nothing in the lane is saved with the row. Everything on this tab — the loaded row, the switches, the spans staff and the spans lane — is captured into the **Motivic Row Division**, the studio's output object, written to its own file on every change and restored when the tab next opens. A division saved before the spans lane existed is read once into it: each completed span sequence becomes a complete span, a sequence still being assembled becomes a span still taking motifs, each with that file's one Repetitions count, and each sequence's name becomes its tag.

Not built yet: the transformations a complete span may undergo as a whole — retrograde, inversion and transposition, applied to all its motifs at once — and storing spans in a list of available spans. There will eventually be several spans lanes in parallel, each with a score lane.

## The rhythm staff

Below the spans lane stands a light staff, engraved by the Notation tab's engraver, where a span is given its **rhythm**. Right-click a span's button and choose **Apply Rhythm** in the list at the foot of its box: the notes of its motifs, and of any rows in it, are written out on the staff as even quarter notes in 4/4, in its direction of play and raised by its transposition, and every bar is kept full to its meter. **∅ Clear** in the control lane empties the staff.

- **Select** a note by clicking its head; drag a box on empty staff, or Shift+click, to select several. Every selected note gets a bright yellow ground.
- **The keypad** — the keypad button (a grid of small squares) in the control lane at the top of the tab, beside Clear, or the **K** key; the pad opens below the button — gives the selected notes their lengths and places rests, or artifacts from its purple keys, before them. The drop list at the pad's foot says what a length key does: **Insert** a repeat of the note before it, **Resize** it, **Overwrite** it with nothing moving, or **Decompose** it into shorter notes of its pitch — and whether the other staves move (Insert all, Resize all). The pad is this tab's own, and one keypad is on screen in the whole program: moving into the piano roll brings its pad in place of this one, sliding to its place there, and coming back brings this one the same way.
- **Purple rest shapes** are artifacts: time nobody wrote, still to be filled — the time a note shortened under Overwrite gives up, a note deleted under Overwrite, the time Insert all or Resize all open on another staff, the end of a last bar, and any you place with the keypad's purple artifact keys to hand that time to the system. Black rest shapes are rests you placed. Lengthening a note under Overwrite writes over an artifact as it writes over anything. Click a rest or an artifact to select it: a rest key makes it a rest of that length, a purple artifact key an artifact, a Notes key a note repeating the pitch before it, and Delete takes it away, all by the list at the pad's foot (see the Keypad page).
- **The Up and Down arrow keys** move the selected notes up or down a semitone, a tied note with everything it is tied to, each press one step that Ctrl+Z takes back. With no note selected they scroll the staff. When moving a note would take its pitch class out of the row, the rule box (see Delete, next) asks at the first press; once you override it, further presses on the same note go through until you do anything else on the staff. For a move the box has a third button, **Compensate Changed Notes**: the note moves, and the nearest note holding the pitch class it moves to takes the pitch class it left, in the octave nearest where that note stood, so the row keeps all its pitch classes. Further presses on the same note do the same without asking, exchanging with one note at a time — the note changed for the previous press goes back first — and one press with its exchange is one step for Ctrl+Z.
- **Delete** removes a note only when it stands beside a repeat of its pitch class (rests between do not count), and Overwrite writes a note over whole, and an arrow key moves a note, only on the same condition, however many repetitions the sequence holds. When an edit would break that rule, a small box says why and offers Follow Rule or Override Rule. How strictly the rule is kept is yours to decide, change by change: every change that takes a note out of the row is asked about, unless you checked the box's **Allow such changes in this span until it is closed** when you pressed Override Rule — or Compensate Changed Notes, for a move. The checkbox remembers each kind of change on its own, with the button you pressed for it: writing over a note, deleting it, and moving it with an arrow key. Those permissions belong to the span on the rhythm staff and all end when the span is closed in the spans lane (clicked again, or another span selected), when it is deleted, when a span is given a rhythm, or when the tab is cleared; the span does not remember it.
- **Ctrl+Z** takes an edit back, **Ctrl+Shift+Z** brings it forward.

The written rhythm is not saved yet: it lives in the tab until another span is written out, Clear empties it, or the tab closes. The full account of the staff's edits is on the [engraved staff](engraved-staff-trial.md) page.

## Where markers are made

Markers are added, renamed and removed in the **12 Tone Row Studio's marker lane**, and nowhere else. The Edit Row button takes the row there. This tab shows markers; it does not create them.

## Related

- [Piano Roll](piano-roll.md) — the surface view of notes and rests.
- [Main window](main-window.md) — the tabs and working views.
