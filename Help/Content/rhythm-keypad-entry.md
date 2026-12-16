# Keypad Notation Entry

Writes the rhythm as notation, symbol by symbol, with the floating keypad that
opens beside the window while this panel is open. Pressing **K** anywhere in this
window opens this panel, and the keypad with it; a meter must already be set,
since no input method may open without one. The panel carries its own accent-bar
strip; the notation itself is read on the **display lane at the top of the
window**, which shows the same rhythm the strip holds. The panel had its own
percussion line until 2026-08-28, when it was deleted as superseded by that lane.

## The keypad

The keypad writes onto the line from the caret, overwriting what is there. It uses the
same key arrangement as the piano roll's key pad, so one layout is learned for both —
the shorter the value, the further down and to the right: **1** whole, **2** half,
**4** quarter, **8** eighth, **9** sixteenth, **6** thirty-second, **3** sixty-fourth.
**·** arms one dot for the next value and **0 / Insert** two, and **⌫** (or the Undo
Note button) removes the last symbol. A **right click** anywhere in the keypad opens the palette drop list
at the pointer, switching between writing **Notes** and **Rests**; this studio has
no other palette. The title bar names the palette now showing.

A dot adds half the value it follows, so a dotted quarter is a quarter plus an eighth;
a second dot adds half of what the first added, making a double-dotted quarter a
quarter plus an eighth plus a sixteenth. Because each dot halves what came before, a
double dot needs a grid twice as fine as a single dot does on the same value: where
the meter's grid cannot express the result exactly, the status line says the value is
not representable and nothing is written.

The dots arm for ONE value and clear themselves once it is written, the status line
saying which count is armed while it waits. Pressing an armed dot key again clears it,
and pressing the other switches straight to that count.

Both dot keys are on the **Notes** and **Rests** palettes alike.

The right click presses no key, and a second right click closes the list. The
**?** in the upper-left corner of the keypad's title bar opens the keypad's own
page, which lists every key of the shared layout.

A written note keeps its written length — anything left before the next attack
shows as rests. Notes take their accent level from the meter map at their
position (never below 1); adjust levels afterward in the accent bars. A note's
level is shown on the display lane by the colored **underline** beneath the note
on the Indefinite Percussion Line, which runs that note's own length — the same
nine colors the accent bars use. Values the meter's grid cannot represent (and
tuplets, for now) are refused with a message.

## Editing the written events with the pointer

On this panel the accent-bar strip also takes the pointer, which it does not on the
Accent Bars panel. An **event** here is one written attack: a position whose accent
level is above 0, carrying the note value written on it.

**Selecting.** Press on the strip away from any bar and drag sideways. A box follows
the pointer, and on release every event the box spanned is selected and washed teal.
The box's height counts for nothing — it is drawn over the whole track — so only how
far the drag reached left and right decides what is caught. A single click on an empty
part of the strip drops the selection, and so does **Esc**. Events hidden by the
displayed-level filter are not selected; lower the filter to reach them.

**Deleting.** The **Delete** key removes every selected event. The time each one held
falls silent and reads as rests, and every event that was not selected keeps the
position and the written note value it had. Nothing shifts leftward to close the gap.

**Dragging one event.** Press on an event's own bar instead of an empty position and
the event drags along the strip; a marker follows the pointer showing the position it
will land on. The event is bounded by the events on either side of it: it cannot be
moved onto or past the event before it or the event after it, and it moves neither of
them. It must also stay far enough from each of them to leave a **sixty-fourth note**
sounding on either side — the shortest value the Indefinite Percussion Line can write,
and the shortest the keypad can enter — because an event shorter than that has no
written form and the display lane would draw nothing at all where it stood. The end of
the strip bounds the last event the same way, the last event sounding until it. It
carries its own accent level and its own written note value to the new
position, so a level set by hand with Shift + wheel survives the move. An event hidden
by the level filter still stops the drag, even though it is not on show — what is
stored can never have an event jumped over. **Esc** during a drag abandons it and the
event stays put.

**Dragging a selected group.** Press on an event that is itself selected and the whole
selection drags together under the same rule. Every selected event moves the same
distance, so the spacing within the group never changes, and each carries its own
accent level and written note value. No member may land on or pass an event outside
the group, or come nearer to one than the sixty-fourth note the single event must
leave, and no event outside the group moves — an unselected event standing
*between* two selected ones binds the group just as one beyond its ends does. A marker
shows on each member's landing position, and the readout at the top left of the strip
names the measure, position and offset of the **first** event in the group, wherever
inside the group you took hold of it. After the release the same events are still
selected at their new positions, so the group can be nudged again without being boxed
afresh. A press on an event that is *not* selected drags that one alone and leaves the
selection standing.

Because a written note keeps its written length and shows rests for whatever is left
before the next attack, dragging an event later lengthens what is heard before it and
dragging it earlier shortens it, with no other event touched.

These pointer edits empty the **Undo Note** button: it undoes symbols written with the
keypad, and a moved or deleted event would make the positions it recorded wrong.

## The buttons below the strip

**Undo Note** removes the last symbol written, the same as the keypad's **⌫**.

**Empty Bars**, beside it, sets every position of every bar to level 0 and
leaves a blank strip to write on. It is for writing a rhythm from scratch here
rather than sculpting it out of the meter's own accent fill, and it clears the
whole strip, not one bar.

The readout at the end of that lane says what the last keypad action did. It
starts empty and reports only what has happened.
