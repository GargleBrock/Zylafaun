# Function Lanes

A function lane is a horizontal strip below the piano roll that draws one continuous value over time as a green line. It shares the roll's time axis, so a point on the line sits directly under the music it governs. Where a note lane holds notes, a function lane holds a single named curve.

Every lane has a footer bar with an **Open/Close** toggle, the lane's title, and a live **value readout** in the middle. The whole curve is shaped directly on the lane — there is no separate editor to open.

## Kinds of function

- **Tempo** — the speed of the music, read out in **BPM**.
- **Pitch Range** — a moving pitch bound, edited in actual MIDI notes.
- **Percentage** — any other curve, read as **0 to 100%**.
- **Mod wheel** — one voice's mod wheel, read out as **0 to 127**; see *A voice's mod wheel lane*.
- **Velocity / Aftertouch** — a distinct lane with its own behaviour; see the part at the end of this page.

Top of the plot is the maximum, bottom is the minimum. The line is always kept within those bounds.

## Anchors and segments

The line is shaped by **anchors** — the yellow control points — joined by **segments**, the stretches of line between two anchors. Everything you do to the curve is done to an anchor or a segment.

- **Add an anchor.** Hold **Ctrl** and click near the line. The pointer turns to a crosshair and a point drops onto the curve exactly where you click, so the shape does not change — you are only adding a handle to grab. Ctrl-click is the only way to add a point, and holding Ctrl never grabs an existing one.
- **Move an anchor.** Click it and drag. Interior anchors move in both time and value, staying between their neighbours. The **first and last** anchors are the ends of the curve: they move up and down only, never in time.
- **Delete an anchor.** Point at it (or select it) and press **Delete**. The first and last anchors cannot be deleted.
- **Send an anchor to a division line.** **Shift+click** an anchor and it moves sideways, keeping its height, onto the nearest **unit division line**: the bar lines under the piano roll, or in the Sketch the gray lines where the sections meet. It goes only as far as its neighbours, so it never passes one, and the first and last anchors keep their time.

## Jumps

Bring one anchor onto a division line **from the left** and another onto the same line **from the right**, each with a Shift+click, and the two anchors stand at one time: the line **jumps** there, straight up or down, from the height of the first to the height of the second. Up to the line the curve has the first height; at the line and after it, the second.

- Each side of a jump moves **up and down only** when dragged, so the jump keeps its place. To take the jump away, delete one of its two anchors, or Ctrl+Z.
- A curved stretch beside a jump is shaped by its own side alone; the height across the jump does not bend it.
- No third anchor can join a jump, and Ctrl+click never adds an anchor at a time an anchor already holds.

## Dragging a whole segment

To raise or lower a stretch of the line without touching its endpoints in time, click **on the line away from any anchor** and drag up or down. Both ends of that segment move together by the same amount; their times stay put and the neighbouring curve re-solves to meet them.

While you are near the line, a small lime dot rides along the curve under the pointer to show exactly where a segment grab or a Ctrl-click will land. When you grab a segment, its two anchors light up in teal.

## Selecting several anchors at once

A group of anchors can be selected and then moved, deleted or re-shaped together. Selected anchors are drawn in teal.

- **Drag a box.** Press on the lane's empty space, away from any anchor and from the line, and drag: a dashed box follows the pointer, and on release every anchor inside it is selected. A plain box replaces the selection, so a bare click on empty space clears it. Hold **Shift** while dragging the box to add its anchors to those already selected.
- **Ctrl+Shift+click an anchor** to add it to the selection, or to take it out again if it is already selected. It starts no drag. (This was a plain Shift+click until Shift+click went to the division lines.)
- **Move the group.** Press on any selected anchor and drag: every selected anchor moves by the same amount, up and down and in time. No anchor passes a neighbour that is not selected, none leaves the top or bottom of the lane, and the first and last anchors of the line keep their time and move up and down only, as they do alone.
- **Delete the group.** With several anchors selected, press **Delete**: all of them are removed, except the first and last anchors of the line, which cannot be deleted.
- **Re-shape the group's spans.** Right-click any selected anchor: the menu offers **Linear** or **Curve** for every span from the lowest selected anchor to the highest, applied at once.

A plain click on an anchor that is not in the group selects that one alone, as before.

## Moving every anchor together

**Shift+click on an open function lane, anywhere but on an anchor** (press and release in one place), to open a small vertical slider at the pointer, marked ↕ at its top (the level slider). Moving it raises or lowers **every anchor of the lane by the same amount**, measured from where they stood when it opened, so the line moves up or down whole and **its shape never changes**. The top of the slider is the place where the highest anchor reaches the top of the lane, and the bottom of the slider the place where the lowest anchor reaches the bottom; the line goes no further. Sliding back to where the slider opened restores the starting values exactly. It changes the anchors' set values. Click anywhere outside the slider to close it. Its whole stay on screen is one undo step.

Shift+click **on** an anchor still sends that anchor to the nearest division line, and a Shift+**drag** from empty space still draws the box that adds anchors to the group. The Velocity / Aftertouch lane has the same kind of slider for each voice, on Shift+click of a voice's circle button or of its dark area (see below).

**Every one of these sliders keeps a mark where it opened.** It is a small white triangle beside the rail, opposite the magenta pointer, on the line lanes' sliders and on the velocity lane's voice sliders alike. While you drag, the slider settles on the mark whenever the pointer comes within 3.3 units of it, so you can always come back exactly to where you started. The mouse wheel passes the mark freely.

## The range scale: squeezing or spreading a whole lane

**Alt+click anywhere on an open function lane** (tempo, pitch range, any lane that holds a drawn line) to open a small vertical slider at the pointer, marked Δ at its top. It sets the lane's **range scale**, one number from −1 at the bottom to +1 at the top, which moves every value on the lane at once without changing any anchor.

Three values are told apart:

- An anchor's **set value** is the value it was calculated at or that you dragged it to. The range scale never changes it.
- The **average** is the plain average of all the anchors' set values.
- The **shown value** is where the anchor and the line are drawn, and what is played.

The slider moves every anchor toward the average or away from it **in proportion to its distance from the average**, so an anchor that was higher than another always stays higher, and the line keeps its shape, only taller or flatter:

- **Middle (0)** — every value is shown at its set value. This is where a lane starts.
- **Bottom (−1)** — every value is shown at the average: the line lies flat at the average height.
- **Between the bottom and the middle** — each anchor stands at that fraction of its distance from the average. Halfway down, every anchor is half as far from the average as it was.
- **Top (+1)** — the anchors are spread away from the average until the first of them reaches the top or the bottom of the lane.
- **Between the middle and the top** — part of the way to that spread.

The slider's border shows where it stands: green in the middle, turning to red toward the bottom and to violet toward the top. Close to the middle the slider rests on 0. Click anywhere outside the slider to close it; the lane keeps the setting, and it is saved with the composition.

While the range scale is away from 0 you can still drag anchors and spans: the drag is read back into set values, so the point follows the pointer on the drawn line. At −1, where every anchor is drawn at the average, a drag moves an anchor sideways only. A lane whose anchors all have one set value has nothing to spread, so above the middle it is shown unchanged.

## Undo

Every change made on a function lane is one step of the piano roll's undo: a drag of an anchor, a span or a group, an added anchor, a deleted anchor or group, a change of a span's kind, each stay of the range-scale slider on screen, and each notch of the Ctrl + wheel tempo nudge. **Ctrl+Z** takes the last change back and **Ctrl+Shift+Z** brings it forward, in one history with the note edits, in the order they were made. An undo drops the lane's selection.

## Straight or curved segments

Each segment can be a straight line or a smooth curve. **Right-click an anchor** to open a menu with a **Left Segment** and a **Right Segment** group, each offering **Linear** or **Curve**. The current choice is checked and shown in bold. "Curve" is a smooth cubic; "Linear" is a straight join. With several anchors selected, right-clicking one of them offers the choice for every span between the selected anchors instead (see *Selecting several anchors at once*).

## Tempo

A tempo lane reads out the speed under the pointer as, for example, **120 BPM**, and during playback shows the live speed with a play triangle, **▶ 120 BPM**. The lane's height is a fixed absolute scale: the **bottom edge is 40 BPM** and the **top edge is 208 BPM**, regardless of the piece's set tempo. A new tempo lane starts as a flat line at the height of the piece's set tempo on that scale; the line's height is always the actual playing speed.

When a tempo line is flat (one constant speed), **Ctrl + mouse wheel** nudges the whole line up or down by about two BPM per notch — a quick way to set a steady tempo without dragging. Otherwise a tempo lane is edited with anchors and segments like any other.

## A voice's mod wheel lane

A voice can have a lane of its own whose line is sent to an outside synthesizer as the voice's mod wheel, controller 1, 0 at the bottom of the lane and 127 at the top. With an instrument whose tone follows the mod wheel, the line sets the tone.

1. Right-click one of the voice's notes and click **Channel Properties**.
2. Check **Mod wheel lane** and click **OK**.
3. Shape the line in the lane named **Mod wheel –** and the voice's name, under the piano roll. It starts flat at 64 across the whole piece.

- It is sent when **MIDI Out** is on and written in an exported MIDI file. The soundfonts are not affected.
- While the lane is there, the voice's notes do not move the mod wheel, whatever its **Aftertouch message** is.
- A voice without a lane has the mod wheel position set for its MIDI number, if one is set (see [MIDI](midi-settings.md)).
- When bars are added at the end, the line is carried on to the new end at the height it ended on.
- It is saved with the composition. Unchecking **Mod wheel lane** removes the lane and its line, after asking.

## Snap

New anchors added with Ctrl-click snap to the piano roll's current snap setting: **Whole**, **1/2**, **1/4**, **1/8**, or **1/16** of the bar (no snap when the roll's snap is off). Dragging an existing anchor is not time-quantised — it only keeps a small gap from its neighbours — and segment drags never change time at all. A Shift+click on an anchor does not follow the snap setting: it goes to the nearest division line (see *Anchors and segments*).

## Zooming

- **E + mouse wheel** scales the lane vertically, so you can magnify a shallow curve to edit it, then shrink it back.

## The Velocity / Aftertouch lane

This related lane shapes loudness rather than a free curve. It is a view of the notes themselves: velocity belongs to the note, so every handle here reads and writes one note, and there is no separate stored curve behind it.

- **Diamonds** sit at each note's onset and set that note's **velocity** (loudness), each drawn in the colour its voice's notes wear in the roll above. Drag one up and down — only the note it stands on changes. They are locked to their notes in time and cannot be deleted. A small square marks where a voice's sound stops, at the level its shape ended on.
- **Cyan circles** shape the **aftertouch** across one held note, inside that note's own sounding span. **Ctrl+click** inside a note's span to add one; drag it within that span; remove it with **Delete** while it is selected. The shape runs the length of its own note and no further — once the note stops there is nothing left to shape.
- **Right-click any handle** for the same **Left Segment / Right Segment** choice of **Linear** or **Curve**.
- The readout shows **vel** and one MIDI value per voice on show, each in that voice's colour.
- **Undo.** Each change here is one step of the piano roll's undo: a diamond's drag, an aftertouch circle's drag, an added or deleted circle, a change of a segment's kind. **Ctrl+Z** puts the note's values back and **Ctrl+Shift+Z** brings the change forward again. Each stay on screen of the Shift sliders, however many are open, or of the Alt range-scale slider described below is one step too.

### Selecting several points at once

1. Press on the lane's dark area, away from any diamond or circle, and drag a box round the points you want. When you let go, the points inside it are selected; each has a red outline.
2. Drag any selected point up or down. All of them move by the same amount. They stop together when the highest reaches 127 or the lowest reaches 0, and none moves in time.
3. Click the dark area to end the selection.

- Only points that are drawn can be selected. With **S** those are the diamonds; with **A**, the diamonds and the cyan circles. While voices are soloed, only the soloed voices' points are drawn.
- **Shift+drag** a box to add its points to the selection.
- **Ctrl+Shift+click** a point to add it, or to take it out if it is already selected.
- With **A**, **Delete** removes the selected cyan circles. Diamonds cannot be deleted.
- Moving a group is one step of undo, and so is deleting one.

### How an aftertouch shape sounds on the soundfonts

A note that carries a shape is struck at the composition's **velocity ceiling**, and its shape pulls the level down from there. That is what lets a note grow **louder** than the level its own velocity would give it: the room to rise is the gap between that velocity and the ceiling. The ceiling is therefore the loudest a shape can reach — drawing above it sounds the same as drawing at it.

A note with no cyan circles on it is struck at its own velocity and is left alone entirely, at any ceiling setting.

Two notes sounding at once each keep their own shape.

The ceiling belongs to the composition and is saved and loaded with it. **Audio / SoundFont** in the main menu sets the ceiling that a **newly created** composition starts from; changing it there never reaches a composition that already exists. The reading beside that control is the room the ceiling buys, which was measured rather than calculated: a ceiling of 100 gives 4.1 dB of rise, 80 gives 8.0 dB, and 64 gives 11.9 dB. A lower ceiling buys more room to swell, and spends more of the velocity range to get it.

### How an aftertouch shape is sent to an outside synthesizer

This is what goes out when **MIDI Out** is on, and what an exported MIDI file holds.

Every note is struck at its own velocity; the ceiling has no part here. The shape is sent as the levels you drew, 0 to 127, in the message set for the voice's MIDI number under **Settings → Audio/MIDI** (see [MIDI](midi-settings.md)), or in another chosen for the voice itself under **Aftertouch message** in its **Channel Properties** window (right-click one of its notes):

- **Key pressure**, unless another is set. Each held key has its own level. What the levels change in the sound is up to the synthesizer, and some instruments ignore key pressure.
- **Mod wheel**, for an instrument whose dynamics follow the mod wheel. A voice then has one level at a time: the level of the note struck last, or of the highest note of a chord. A note with no shape sends its velocity as its level. **Highest mod wheel value** sets how far up the wheel goes: at 64, the level 127 is sent as 64 and the level 80 as 40. When playback stops, the wheel stays where the last note left it. Where the wheel changes the instrument's tone as well as its loudness, **Expression** in the same window sets the loudness alone. A voice with a mod wheel lane sends the lane's line instead (see *A voice's mod wheel lane*).
- **Expression**, controller 11, which moves the loudness alone. A note's velocity sets the loudness it starts at, and its shape the loudness after. As with the mod wheel, a voice has one level at a time, that of the note struck last, and a note with no shape stays at its velocity. The **Expression** slider in the same window is the value sent for the level 127: at 100, the level 127 is sent as 100 and the level 64 as 50. The notes do not move the mod wheel; a mod wheel lane does (see *A voice's mod wheel lane*).

### Choosing which voices are shown, and soloing a voice

The bottom bar of the lane carries a button that reads **S** (solo) or **A** (aftertouch) and, to its right, one **circle button per voice**, each in that voice's colour. Click the letter to change it.

- **S** — every voice's diamonds are drawn, and a click on a circle **solos** that voice (see *Solo* below). While voices are soloed, only theirs are drawn.
- **A** — the voices whose circles are lit are drawn, with their aftertouch, and only here can aftertouch be shaped.

To shape the aftertouch of one voice or several:

1. With the button on **S**, click the circle of each voice you want.
2. Click **S**. It becomes **A**, the same voices stay soloed, and their aftertouch is drawn.
3. Shape it with the cyan circles.
4. Click **A** to go back to **S**. The voices are still soloed; click their circles to hear every voice again.

To shape aftertouch while every voice sounds, change to **A** with no voice soloed, then click the circles of the voices you want drawn. None is drawn at first.

- **The voices picked in A with no voice soloed are also the piano roll's destination channels.** A drag of selected events in the roll above writes them to the voices picked here instead of leaving them on the voices they came from — moved by a plain drag, copied by a Ctrl-held drag. In **S**, and in **A** while voices are soloed, a drag stays on its own voices. The whole gesture is set out under *Copying and moving between channels* in [The Piano Roll](piano-roll.md).
- **Shift+click a circle whose voice is shown** to open that voice's vertical velocity slider, centred above the circle buttons and marked ↕ at its top. It looks like the range-scale slider: a dark plate, a black rail lit teal below the magenta pointer. Moving it — by pressing anywhere on the rail and dragging, or with the mouse wheel while the pointer is over it — raises or lowers **every note of that voice by the same amount**, measured from where they stood when it opened, so the voice's shape never changes: the pointer stops when the loudest note reaches 127 or the softest reaches 0. The rail runs from velocity 0 at the bottom to 127 at the top. Each slider wears a 2-pixel border in its voice's colour.
- **Shift+click on the lane's dark area**, away from any diamond, does the same for the voice whose diamond is nearest the pointer; **Alt+click anywhere on the dark area** opens that voice's range-scale slider (below). A Shift+press on a diamond still drags it.
- **Shift+click further circles to add their sliders.** The open sliders stand side by side in channel order, each separated from its neighbour by a 2-pixel black line, in one row that keeps itself centred above the shift-clicked circles — adding a voice whose circle lies between two already-open ones eases the standing sliders apart and its slider pops into the gap. Shift+click a circle whose slider is already up to take that slider back down.
- **With several sliders open, dragging one moves them all.** Every note of the open voices moves by the same amount, and all of them stop as soon as any one note reaches 0 or 127. To move one voice alone, open its slider alone.
- **With several sliders open, the mouse wheel works them all at once**, from anywhere over the lane or the sliders: it scales all their voices' velocities **by one common proportion**, and **stops them all as soon as any one note reaches 0 or 127**, so no note is held at the edge while the others go on. Every wheel move is measured from the values as they stood at the first wheel move of the sequence, so wheeling away and wheeling back to where you began restores the exact starting values; the sequence starts afresh after a slider is dragged, added, or taken down. With a single slider up, the wheel moves that slider from anywhere over the lane.
- The sliders stay open after **Shift** is released, as the range-scale slider does. **Click anywhere else** in the main window to close them all; the new values are kept. (A Shift+click on this lane does not close them: it adds a voice's slider or takes one down.)
- **Alt+click a circle whose voice is shown** to open that voice's **velocity range scale** slider at the pointer, marked Δ at its top: −1 at the bottom, 0 in the middle, +1 at the top, its border green in the middle, turning red toward the bottom and violet toward the top. Each note of the voice keeps its **set velocity** — the velocity it was calculated at or that you gave it — and the slider changes only the velocity that is played. It moves every note toward the **average** of the voice's set velocities, or away from it, in proportion to its distance from the average, so a note that was louder than another always stays louder. At the **bottom** every note of the voice plays at the average. In the **middle** each plays at its set velocity. Between them each stands at that fraction of its distance from the average. At the **top** the notes are spread away from the average until the first of them reaches 0 or 127. Click outside the slider to close it; the setting is saved with the composition, or with the asset. A velocity you change afterwards (by a diamond, the Shift slider or a dialog) is taken as that note's new set velocity the next time this slider is opened. It works on a composition's voices and on an asset's voice alike. Its whole stay on screen is one undo step.

### Solo

While the button reads **S**, a plain click on a voice's circle solos that voice. The soloed voice is the only one that **sounds** when you play, and in the **piano roll above** its notes stay at full strength while every other voice's notes are drawn **semi-transparent**, so the soloed voice is the prominent one there. While a solo runs, a selection box dragged in the piano roll selects events of the soloed voices only.

- **The velocity lane draws the soloed voices only**, in **S** and in **A**. The other voices' diamonds and aftertouch are hidden, not changed, and come back when the solo ends.
- **Nothing is removed and nothing is edited.** A faint voice's notes are still drawn in the roll and can still be clicked, dragged and edited.
- The circle buttons say who is sounding: a soloed voice's circle is a full-size disc in its own colour, and a silenced voice's circle turns **black inside a thin ring of its colour**. Black therefore means silenced by a solo; grey, in **A**, means not drawn, though it sounds.
- **A solo can be any number of voices.** With one voice soloed, clicking another voice's circle adds it, so the two sound together and both stand at full strength in the roll. Clicking a soloed voice's circle takes it back out.
- **Taking the last soloed voice out ends the solo**: every voice returns to full strength and every voice sounds again.
- **A solo stays when the button is changed from S to A or back.** In **A**, while voices are soloed, a click on a circle adds its voice to the solo or takes it out, as in **S**.

For the notes these functions govern, see [The Piano Roll and its Note Lanes](piano-roll.md).
