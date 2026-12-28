# The Rhythm Studio's cards

The cards on the steps of the Rhythm Generator, and on the cells of the Cellular Rhythms panel.
The other cards of the window are written in the window itself. The line under each heading, in
a code font, is the name the card finds its words by; leave it as it is when editing this page.
A word in braces, such as {cell}, stands for what the window shows; the program puts it in.

# The steps

## Rotate
`Step/rotate`

Acts on the rhythm arriving from the step above. Moves every event left by the offset, the ones pushed off the front rejoining at the back; a negative offset moves them right. Durations and accents travel together.

## Displace
`Step/displace`

Moves the whole arriving rhythm this many grid positions LATER against the meter, silence opening before its first attack — the events themselves are unchanged. A negative offset moves it back toward the grid start, and fails if it would pass it. Rotate, above, is different: it reorders the events and opens no silence.

## Retrograde
`Step/retrograde`

Reverses the event order of the rhythm arriving from the step above. With the box checked each accent reverses with its event; unchecked, the durations reverse but each position keeps the accent it had.

## Mirror
`Step/mirror`

Appends the arriving rhythm's own retrograde to its end, so the result reads the same forward and backward — a rhythmic palindrome (a non-retrogradable rhythm). With the box checked the final event is stated again as the reflection begins; unchecked, the final event is the shared middle and sounds once. Accents mirror with their events.

## Permute by order
`Step/permute`

Reorders the events of the arriving rhythm by the order box: a comma-separated list naming, for each new position, which old event (counted from 0) lands there. The list must name every event exactly once, or the run fails.

## Permute by seed
`Step/randomPermute`

Reorders the arriving rhythm's events by the recipe's stored seed. The same seed always gives the same order, so a saved recipe regenerates exactly.

## Split an event
`Step/split`

Replaces one event of the arriving rhythm — the one at 'event', counted from 0 — with the parts listed, which must each be at least 1 and sum exactly to that event's length, or the run fails. The first part keeps the event's accent; the added attacks are unaccented.

## Syncopate
`Step/syncopate`

Ties across the listed grid positions (comma-separated, counted from 0): at each one, the event starting exactly there is merged into the event before it, so the earlier attack is held through that beat and the on-beat attack disappears into its length. A listed position where nothing starts, or where the starting event is the first, is left alone; if no listed position ties anything, the run fails. Name the meter's strong positions to syncopate the beats.

## Merge events
`Step/merge`

Replaces a run of adjacent events — 'count' of them, starting at 'from' (counted from 0) — with one event as long as all of them together. The run must lie inside the rhythm, or this fails. The first event's accent survives; the later attacks disappear into its length.

## Scale all
`Step/scale`

Multiplies every duration of the arriving rhythm by numerator over denominator — augmentation above 1, diminution below it. Every result must come out a whole count of grid steps, or the run fails; nothing is rounded.

## Scale selected
`Step/scaleSelected`

Scales only selected events of the arriving rhythm: those at the listed indices (counted from 0), every event whose duration equals the 'equals' box, or both. At least one selector must be filled, and every scaled duration must come out whole, or the run fails.

## Repeat
`Step/repeat`

Concatenates this many copies of the arriving rhythm, end to end.

## Repeat to length
`Step/repeatToDuration`

Appends whole copies of the arriving rhythm until its total reaches at least this many grid steps. Add a Truncate step after it to cut the excess.

## Phase copies
`Step/phase`

Concatenates this many statements of the arriving rhythm, each one shifted 'shift by' more grid positions than the last around its own cycle — a phase rhythm written out. Silence a shift opens before a copy's first attack is held through by the previous copy's final event. With a shift of 0 this is Repeat.

## Truncate
`Step/truncate`

Cuts the arriving rhythm to at most 'events' events and at most 'steps' total grid steps; at least one must be filled. When an event would CROSS the step limit the policy box decides: blank or Fail fails the run, Shorten final event trims that event to land exactly on the limit, Allow overshoot keeps it whole.

## Keep a run
`Step/subsequence`

Keeps the run of 'count' events starting at 'from' (counted from 0) and drops the rest of the arriving rhythm. The run must lie inside the rhythm, or this fails.

## Keep listed events
`Step/selectEvents`

Keeps only the events of the arriving rhythm at the listed indices, counted from 0, in rising order — this selects, it does not reorder (Permute by order reorders). An index out of range or out of order fails the run.

## Append the seed
`Step/concatenate`

Appends the clocks' seed resultant — the untransformed interference pattern — to the end of the arriving rhythm. The source box names which clock set; this drawer has only set 0.

## Set accents
`Step/setAccents`

Writes the whole accent layer of the arriving rhythm from the list: one value per event, 0 meaning unaccented, in order — exactly as many values as the rhythm has events, or the run fails. Durations are untouched.

## Accent every Nth
`Step/accentEvery`

Gives every Nth attack of the arriving rhythm the accent 'level', counting attacks (not grid steps) and starting from attack 'from'. Other attacks keep the accents they had; add Clear accents first for a clean layer.

## Regroup accents
`Step/regroup`

Gives the accent 'level' to every event whose attack FALLS ON a multiple of 'group' grid positions (offset by 'from'), counting positions where Accent every Nth counts attacks. This is the hemiola: six units regrouped 3+3 against a meter's 2+2+2, or 2+2+2 against 3+3, with the meter itself untouched. Other events keep the accents they had; add Clear accents first for a clean layer.

## Rotate accents
`Step/rotateAccents`

Moves the accent layer of the arriving rhythm by the offset while the durations stay put — the same timing under a shifted stress pattern.

## Clear accents
`Step/clearAccents`

Sets every accent of the arriving rhythm to 0, leaving the durations untouched.

# The cells

## A cell in the palette
`PaletteCell`

The {cell} cell: event lengths {lengths}. Clicking it appends a copy to the cell line in the panel below the palette; dragging it onto that line inserts the copy at a boundary between two plates or at either end — the boundary widens to make room when the drag comes near it, and a release anywhere else drops nothing. The palette entry itself never changes, and nothing on the cell line reaches back into it.

## A cell on the cell line
`PlacedCell`

The {cell} cell placed on the cell line: event lengths {lengths}, drawn in the accent colors the meter gives the positions it stands on. The fraction drop list at its top-left corner, sitting on the plate's outline, says what one of this cell's length units is worth as a note value; it belongs to this plate only.

Hold the mouse button on the plate and the pointer becomes the left-right arrow: the plate can then be dragged along the line to another position. Carry it to a boundary between two plates (or to either end of the line) — the boundary widens to accept it and the pointer shows the drop marker; releasing anywhere else drops nothing. Where it lands, its accents are recomputed and recolored, and the display lane at the top of the window shows the change. Click the plate to select it — its outline lights, and on the display lane at the top of the window the notes this cell put there light in their own accent colors, so it is plain which part of the line the cell is. The Delete key then removes this plate only; a cell placed twice keeps its other plate. Clicking a selected plate deselects it and takes that lighting away. While Play is running the sounding strikes hold the lane's lighting, and the selected cell's returns when the run ends.
