# Cellular Rhythms

Builds a rhythm out of **rhythm cells**.

A cell is an ordered sequence of event lengths and nothing else: no meter, no bar
count, no accents, no absolute note value. It is shorter than a measure by
construction — an event sequence too small to be a rhythm, meant as a piece from
which rhythms are built. The Trochee is 2+1; the Tresillo is not a cell at all but
a traditional rhythm, because it fills a bar of 2/4 and carries that meter with it.

## The meter comes first

This panel takes a **meter** as an input, and it needs one before it can construct
anything. A cell carries no accents of its own, so every accent in the finished
rhythm comes from two things together: the meter, and where in the measure each
attack has landed. Those accents appear in the display lane at the top of the
window, in the saved rhythm, and on the placed plates themselves: each placed
cell's notes take the accent-level colors of the positions they stand on. Only
the palette draws its notes white — there a cell has no position and so no
accents to speak of. Until a meter is chosen the status line says one is needed.

**Bars** beside the meter is a readout, not a choice. Bars are built as cells are
added: the line grows into a second bar when the cells placed on it run past the
first.

## The palette

The compiled cells, each drawn by its own event lengths as note values — the
six medieval rhythmic modes, the eighteen classical metric feet, the Scotch Snap,
the Gallop and the Reverse Gallop, and the dotted families: Dotted 3+1, Reverse
Dotted 1+3, Double-Dotted 7+1, Reverse Double-Dotted 1+7, Dotted 6+1+1 (at
sixteenth units, a dotted quarter followed by two sixteenths) and Reverse Dotted
1+1+6. A cell's identity is that sequence of lengths; its name is only a label,
which is why several cells share a geometry under different names (the Gallop
and the Dactyl are both 2+1+1, the Reverse Dotted and the Scotch Snap both 1+3).

Click a cell to append it to the cell line. Drag one onto the line to insert it:
a drop lands only at a **seam** — a boundary between two plates, or either end
of the line. Carried near a seam, the seam widens to make room and the pointer
shows the drop marker; released anywhere else, the drag drops nothing.

## The cell line

The cells placed so far, left to right in the order they sound. **The cells on this
line, joined end to end, are the rhythm** — the display lane at the top of the
window shows what they come to, and Play sounds it.

Each plate is one cell and stays one unit. The pointer over a plate is the
finger pointer. **Hold** the mouse button and it becomes the left-right arrow:
the plate can then be dragged along the line. As with palette drags, a drop
lands only at a seam — the seam widens and the drop marker appears when the
drag comes near one — and the plate moves there whole. Because it lands on
different positions of the measure, the rhythm's accents are recomputed and
change — the plate's notes recolor to the accent levels of the positions it now
stands on, and the display lane at the top of the window shows the change. That
is the point of building a rhythm this way.

A placed plate has the palette plate's form — the cell's notes on the line with
its name under them — extended at the left, where a drop list of fraction
pictures stands at the plate's top-left corner, its left and top edges sitting
on the plate's outline rectangle. That fraction says what one of the cell's
length units is worth as a note value: 1/2, 1/4, 1/8 or 1/16. Each plate
carries its own, so a cell measured in eighths may stand beside a cell measured
in sixteenths.

Clicking a plate selects it and its outline lights; clicking it again deselects
it. With a plate selected, the **Delete** key removes that plate only — a cell
placed twice keeps its other plate.

Selecting a plate also lights that cell's notes on the display lane at the top of
the window, each in its own accent color, so it is plain which part of the whole
line the cell is. The lighting is the same one a strike takes while it sounds. It
stays until the plate is deselected, follows the cell when the plate is dragged
to another position, and stands aside while **Play** is running — the sounding
strikes hold the lane's lighting during a run, and the selected cell's returns
when the run ends.

Every edit of the line — adding a cell, moving one, removing one, changing a
plate's fraction, clearing the line, marking it completed — can be walked back
with **Ctrl+Z** and forward again with **Ctrl+Shift+Z**. Both act while the
Cellular Rhythms panel is open; a new edit discards the steps that could have
been redone.

## Entering the rhythm as completed

The **⎆** button declares the line finished. If the last cell does not finish its
bar, it asks which of two ways to close it:

- **Extend the last event** — the last event's length runs on until the bar is
  complete.
- **Follow it with a rest** — the last event keeps its own length and a rest
  completes the bar.

Nothing else completes a bar, and an incomplete bar is never accepted silently.
With the last bar already full there is nothing to ask and the button simply marks
the line completed. Editing the line afterwards — adding, removing or moving a cell
— makes it unfinished again, so ⎆ is pressed once the line is as you want it.

## Saving

**Save Asset** on the bottom line stores what the cell line comes to, under the
name in the box, on the chosen meter with the bar count the line has built. The
accents saved are the ones the meter gave, position by position. Saving under a
name that already exists replaces that asset.
