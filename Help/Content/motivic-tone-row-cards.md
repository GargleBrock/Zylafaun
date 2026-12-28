# The motivic tone row window's cards

The cards on the spans, the motifs and the dropped rows of the motivic tone row window, on its
12 Tone Composition Set buttons, and on the small windows it opens. The line under each
heading, in a code font, is the name the card finds its words by; leave it as it is when
editing this page. A word in braces, such as {set}, stands for what the window shows; the
program puts it in.

# The 12 Tone Composition Set buttons

## A set
`CompositionSet`

The 12 Tone Composition Set {set}. Pressing it clears the spans staff at the right and writes this set's {spans} spans out on it — spans of {set} notes, in that order, laid end to end over the row shown on the staff at the left — and SELECTS it: its border lights. A row must be loaded from the Row list above or this button does nothing.

A set must be selected before New Span defines a span, and the span takes this set's motifs only. The set stays selected until that span is complete; until then pressing another set asks first, because the span is cleared and started over under the new set — unless the span is empty, when it simply takes the new set. Pressing the selected set again puts its spans back on the staff and changes nothing else. Ctrl+Z takes a press back.

The order is part of the set: 3, 3, 6 and 6, 3, 3 are two different sets, and both are on this grid.

These spans are NOT SAVED with the row. They are a reading of the row on screen and nothing more: they are not written to the row, the Edit button carries the row's own saved spans and not these, and picking the row again in the Row list brings its saved spans back.

# A span

## A span with no name tag
`Span/NoNameTag`

A span with no name tag, standing at position {position} in the lane.

## A span with a name tag
`Span/NameTag`

The span tagged "{name tag}", standing at position {position} in the lane.

## Its letter
`Span/Letter`

Its identification letter is {letter}: the position number changes as the span moves, the letter stays with it.

## Its set
`Span/Set`

It was defined under the 12 Tone Composition Set {set} and takes that set's motifs only.

## No set
`Span/NoSet`

It carries no 12 Tone Composition Set (it was saved before a span carried one).

## What it holds
`Span/Holds`

It holds {repetitions} row repetition(s) and now {motifs} motif(s).

## What it holds, with rows
`Span/HoldsRows`

It holds {repetitions} row repetition(s) and now {motifs} motif(s) and {rows} row(s).

## Complete
`Span/Complete`

It is COMPLETE: every motif on the spans staff stands in it as many times as its repetitions, and it takes no more. Deleting one of its motifs or rows reopens it.

## Unfinished
`Span/Unfinished`

It is UNFINISHED, its border red: it is complete when every motif on the spans staff stands in it as many times as its repetitions. A whole row counts once for every motif.

## Its direction, forward
`Span/Forward`

Its direction of play reads → forward.

## Its direction, reversed
`Span/Reversed`

Its direction of play reads ← reversed.

## Transposed
`Span/Transposed`

It is transposed by {semitones} semitone(s) when it plays and is written out.

## What can be done with it
`Span/WhatCanBeDone`

Clicking selects it and opens it, showing the motifs it holds in order; clicking again releases and closes it, hiding them — the click is how its motifs are shown and hidden. Selecting it lights its 12 Tone Composition Set's button and puts its constraints in force: pressing another set asks to clear it and start it over. A span that has just completed puts the set out; selecting it again later lights it again. A motif dragged onto the selected span goes where it is let go among its motifs. While the spans staff shows anything but its composition, its motifs stand gray and it takes no drops; pressing its composition's button puts that composition back. Holding the left button down on it and moving sideways moves it among the spans. Right-clicking opens its box at the pointer: its Tag, its Repetitions, its Transposition in semitones (one signed digit), a Direction of Play toggle, and an Actions list of Copy, Delete and Apply Rhythm. The toggle and the list act at once; the fields are applied when the box closes — click anywhere outside it (Esc discards them).

# A motif in a span

## A motif
`Motif`

A copy of the motif {motif}, frozen as it stood when you dropped it into this span, and drawn in that motif's own colour. It carries {notes} note(s).

The two arrows at the left, {row arrows}, name the row transformation that was in force when you dragged it: the horizontal arrow the reading order, the vertical arrow the intervals. After the line, {direction arrow} names this motif's own direction of flow.

Clicking selects it — its background turns black and its arrows take the motif's colour — and clicking it again releases it. While it is selected, clicking that same motif's direction arrow over the spans staff turns this copy's own notes round with it. Nothing else you do on the staff reaches it.

Holding the left button down on it and moving sideways slides it left or right within its span; it cannot leave the span. Right-clicking it opens a menu that can reverse this motif's direction or delete it. With it selected, the Delete key deletes it at once; Ctrl+Z brings it back. In a COMPLETE span the motifs can be moved, reversed and deleted too, and deleting one makes the span unfinished again.

## A gray motif
`Motif/Gray`

It is GRAY because the spans staff does not show the 12 Tone Composition Set its span was defined under, so it counts toward nothing. A span holds the motifs of one composition only: it takes no drops and cannot complete until the spans staff shows that set again — press its button.

# A dropped row

## A dropped row
`DroppedRow`

The row, dropped here from the row display above, in the form {arrows}.

## Forward
`DroppedRow/Forward`

The right arrow means it reads in its own order.

## Backward
`DroppedRow/Backward`

The left arrow means it reads backward.

## Its own intervals
`DroppedRow/OwnIntervals`

The up arrow means its intervals are its own.

## Inverted
`DroppedRow/Inverted`

The down arrow means its intervals are inverted.

## What it holds
`DroppedRow/Holds`

It carries {notes} note(s), and counts once for every motif of the span's composition.

## What can be done with it
`DroppedRow/WhatCanBeDone`

Clicking selects it — its plate turns black — and clicking it again releases it. Holding the left button down on it and moving sideways slides it within its span. Right-clicking it opens a menu that deletes it; with it selected, the Delete key deletes it at once, and Ctrl+Z brings it back. Deleting it from a complete span makes the span unfinished again.

# The New Span window

## The question mark
`NewSpan`

Defines a new span at the right end of the spans lane: how many row repetitions it holds, and an optional name tag. Press Create to add it.

## Repetitions
`NewSpan/Repetitions`

How many row repetitions the new span holds. A row repetition is one pass in which every pitch class of the row appears once, so with three here the span is complete when every motif on the spans staff stands in it three times. A motif dropped into the span more often than this is refused.

It opens on 1. Nothing changes until Create is pressed.

## Name tag
`NewSpan/NameTag`

An optional name for the new span. It may be left empty: the span's button reads S and its position in the lane either way, and the tag is shown on the button's card and in the rhythm staff's readout. Typing here changes nothing by itself — the Enter key applies nothing; only Create does.

## Create
`NewSpan/Create`

Adds the new span at the right end of the spans lane with the repetitions and name tag above, and closes this box. The new span's button reads S and its position, and it stands selected, ready for motifs to be dragged into it. A name tag another span already carries shows a message here and adds nothing.

# A span's box

## Tag
`SpanBox/Tag`

The span's name tag, shown on its button's card and in the rhythm staff's readout. Type a new tag here, or empty the field for none. It is applied when this box closes — click anywhere outside the box; Esc closes it without applying. A tag another span already carries is refused and the old tag kept; the Inspector says so.

## Repetitions
`SpanBox/Repetitions`

How many row repetitions the span holds, 1 to {highest}. Applied when this box closes by a click outside it; Esc discards it. A number smaller than the times a motif already stands in the span is refused and the old value kept; the Inspector says which. Changing it can complete the span or reopen it.

## Transposition
`SpanBox/Transposition`

The span's transposition in semitones: one digit with an optional sign. +3 plays and writes the span a minor third higher, -2 a tone lower, 0 as it stands. The motifs' own notes are not changed: the transposition is applied when the span plays and when Apply Rhythm writes it out. Applied when this box closes by a click outside it; Esc discards it. Anything else here is refused and the old value kept.

## Direction of Play
`SpanBox/DirectionOfPlay`

The span's direction of play: → its notes in their order, ← from the last to the first. Pressing it turns the span round at once — when it plays, and when Apply Rhythm writes it out; Ctrl+Z in the tab takes it back. The motifs' own arrows are not touched.

## Actions
`SpanBox/Actions`

What to do with the span. Copy puts a copy of it — its parts, repetitions, transposition and direction — right after it in the lane under a new letter. Delete removes it with its parts, asking first when it holds any. Apply Rhythm writes its notes out on the rhythm staff as even quarters, in its direction of play and transposed. The list drops when clicked; picking an entry closes this box, applies the fields above, then acts.

# The window that names a sequence of spans

## The question mark
`SequenceName`

Names the span sequence this dialog was opened for. Type the name and press {button}. The box opens holding the name the sequence carries now.

## Name
`SequenceName/Name`

The name the span sequence will carry. It opens holding the sequence's current name. Typing here changes nothing by itself — the name is applied only when the {button} button below is pressed, and the Enter key applies nothing.

## The button that applies the name
`SequenceName/Apply`

Applies the name typed in the box above to the span sequence this dialog was opened for, and closes this dialog. The box must hold at least one character or this button shows a message and does nothing. Only the sequence's name is set — the spans standing in it are not touched.
