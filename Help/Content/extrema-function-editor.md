# Extrema Map

This map sits in its own drop bar directly below the Form drawer. It is
read-only: a display of the generated chant. After a generation pass it is
synchronized from the generated units, showing the **extrema outline** of the
chant — the points where the line turns — its high turning points (**maxima**,
white nodes) joined by a dashed line, from the final at the start of the piece
to the final at its end (the two grey end nodes). Nothing on the map can be
dragged, added or deleted; it changes only when the chant is generated again.

The header names the mode the outline is drawn against; the mode determines the
pitch range of the drawing surface. The final's lane and the ambitus boundary
lanes are shaded. A piano keyboard at the left of the lanes shows which lane is
which note, one key per lane.

**Bars, units and phrases.** The map's width is the piece's time, from its
first note to the end of its last, placed exactly as the score places it. A
scale under the lanes has a short tick at every bar line and, at every fifth
bar, a longer tick with the measure number (5, 10, 15 …), the same numbers as
the score's. A black vertical line crosses the lanes where each chant unit
begins (the first at the left edge), and a lighter grey line where each
phrase's last note ends.

**Reading a node.** Move the pointer across the map: when it comes within six
pixels (left or right) of a node, a vertical line is drawn through the node
from the top lane to the bottom lane, and the header's centre shows the node's
note name, highlighted. Anywhere else the header's centre is blank. The two
grey end nodes are not read: they stand on the final at the start and the end
of the piece and are not turning
points of the melody.

The **Smoothing** slider on the header filters the display down to the most
important extrema: at 0 every extremum shows; as the value rises, points that
stand out less than that many semitones from the surrounding contour are
hidden, leaving only the strongest turning points. It changes the display
only, never the melody.
