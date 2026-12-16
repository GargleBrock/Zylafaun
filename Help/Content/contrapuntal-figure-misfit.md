# When a Figure Does Not Fit

A style asks for certain figures: a suspension at a cadence, a suspension
inside a phrase. Some given melodies leave no room for a figure at a place
where the style wants one. A melody that moves in short notes under a long
note is the common case.

This drawer holds the order in which the agent tries six things at such a
place. Five of them change the figure; the sixth stops and lets you decide.
None of them changes your melody, and none of them changes a rule.

**What the composer does with it.** The agent plans suspensions inside the
phrases ahead of writing the voices. Where a planned suspension does not fit
the notes already standing at its place (a chant, or other voices of the
score), the composer goes down this list in number order and takes the first
thing that makes it fit. "Leave the figure out" ends the list there; so does
the list's end. Each thing changes one point of the figure only.

At a cadence, only two of the six apply: the cadence's place is fixed by the
melody, so its suspension is either left out (the cadence keeps its strength)
or the place is one where the agent should stop and ask you.

**The amanuensis mode is not built yet.** Where the list says to stop and ask
you, the agent marks the place and leaves the figure out. After each run the
Inspector shows what became of every figure that did not fit, and the places
marked for you.

## The six things

**Leave the figure out at that place**
  The figure is not written there. Everything else is composed as usual.

**Move the figure a bar earlier or later**
  The same figure, with the same voices, is tried in the bar before and then
  in the bar after.

**Give the figure to a different pair of voices**
  The other pairs of voices are tried at the same place: another voice holds
  the note, or another voice strikes against it.

**Shorten the striking note to a minim**
  The voice that strikes against the held note sings a minim where it was to
  hold the whole bar, and moves on by step when the held note resolves.

**Put a different figure of the same purpose there**
  A different dissonance is tried in the same voices (a seventh, a fourth, a
  second or ninth), the most usual in Palestrina first.

**Stop at that place and let me decide (amanuensis mode)**
  The agent stops at that place and asks you. The rows numbered above this
  one are tried first, without asking; when none of them works, the agent
  stops and offers you the rows below it, and you can also change the melody
  there yourself. Put this row first to be asked at every such place; uncheck
  it and the agent never stops to ask.

## Setting the order

Every checked row has a number, and the agent tries the rows in number
order. A new agent shows the six rows numbered 1 to 6 in the order above.

- Click a row to highlight it. A click changes no number.
- Press the up arrow button under the list, or the up arrow key, to move the
  highlighted row one place up; the down arrow button or the down arrow key
  moves it one place down. It exchanges numbers with the row it passes.
- The two arrow buttons are dimmed while no checked row is highlighted.

## The checkbox on each row

The checkbox says whether the agent may do that thing at all.

- Checked: the agent may do it. The row has a number.
- Unchecked: the agent never does it. The row loses its number and goes to
  the bottom of the list, with its words gray; the rows under it move up a
  number. Its checkbox still works: checked again, the row takes the next
  number, at the bottom of the checked rows, and you can move it up from
  there.

## The Done button

**Done**, at the right of the two arrow buttons, says you are finished with
the list, as an OK button does. It is always available. The drawer rolls
shut; click the bar to open it again. Nothing is locked.

## Saving

The list is part of the agent. Save Agent, or the disk symbol beside the
agent name box, writes it into the agent being saved. Loading an agent
restores its list. An agent saved before this list existed shows the six rows
checked and numbered in the order above. An agent saved with the earlier
five-row list keeps its order, and the amanuensis row joins it as the last
checked row.
