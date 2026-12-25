# Harmonic Flow Analysis

Opened from **Tools ▸ Harmonic Flow Analysis**.

This window measures the harmonic flow of the composition it was opened on:
the sequence of traced root events the composition's surface channels sound,
each event scored against corpus-trained expectation tables. The measurement is
the same one the corpus analysis runs over the Palestrina masses — one
implementation, so a number here means "measured against the same Palestrina
expectation the corpus was measured against."

A root is read from the notes that belong to the sonority. A passing tone,
neighbor tone, cambiata, escape tone or anticipation is left out, and so is a
suspended note for as long as it is dissonant: before it (its preparation) and
after it (the note it steps down to) it counts. The Chord at the cursor window
reads a piece in a modal style the same way.

The window determines the **Mode** and **Final** from the composition itself
when it can, fills both picks on opening, and measures at once. Three sources
are tried in order: the composition's declared key, when it names one of the
six modes; the analysis annotations stored on the notes (every corpus excerpt
carries its source's mode and final there); and analysis of the notes — the
final read from the concluding sonority's lowest tone and the mode derived
from it together with the prevailing flat or natural system, the same
derivation the corpus uses. Only when none of the three answers are the picks
left to you — and either pick always stays yours to change. The measurement
runs the moment both are picked, and again on any later pick. **Remeasure**
re-runs the same picks after the composition has been edited — the plot does
not follow edits on its own. Every surface channel holding notes is read as
one voice.

The controls stand in a lane across the top of the window, below the title, in
the main window's look: the Mode and Final picks, **Remeasure**, the speaker
button that turns sounding on hover on and off, and the remark.

A final other than the mode's untransposed one is stated by a remark at the
right of the lane: the standard one-flat transposition (a fourth
above the untransposed final) is named as such, and any other final is named as
non-standard. The untransposed case shows no remark, and a mode with no
conventional final (unclassified, unknown) never shows one.

## The plot

Each curve is one measure, drawn as a step that holds across its root event's
span. The horizontal axis is time, with bar numbers along the bottom. Two value
scales share the plot:

- the curves measured in **bits** — Prospect, Retrospect, Revelation, Piece so
  far — read against the **left** scale;
- the curves running **0 to 1** — Authority, Root strength — read against the
  **right** scale, which runs from −1 to +1 so both scales share one zero line.

Both scales extend equally above and below zero, with zero across the middle,
and neither changes when curves are soloed. The bits scale ends one bit beyond
the largest value, positive or negative, that any bits curve takes in this
piece, so no curve touches the top or bottom of the plot: a largest value of
5.37 bits ends the scale at ±6.37, its numbered divisions running to 6. Its
divisions are one bit apart, or two bits apart when the scale ends beyond 8.

A click in the **left** scale column solos all four bits curves; a click in the
**right** scale column solos Authority and Root strength. Either click releases
every curve of the other scale. A second click in the same column, while exactly
that scale's curves stand soloed, releases every solo and all curves are drawn.
A translucent Root strength stays translucent when the right column solos it.
A scale column highlights while the pointer is in it, and stays highlighted
while exactly its scale's curves stand soloed — whether the column or the
buttons soloed them.

Dragging the window's right edge widens it (or narrows it again, down to the
width it opens at). The value column keeps its place at the right edge, the
rows of picks and buttons keep theirs at the left, and the plot takes the width
between.

A break in a curve means the value does not exist at that event, and the gap is
deliberate: a stretch's opening events have no prospect (nothing preceded them
to predict from), its closing events no retrospect (nothing follows to
reconsider them by), and the piece-so-far curve is silent until the piece has
taught enough of its own pairs.

Where no curve is drawn at all, no chord was read there: only one voice is
sounding, or the voices sounding are on one pitch, in unison or octaves. There
is no event to measure in such a stretch, so none of the curves has a value
there and the value column stays empty.

Resting the pointer on an event bands its span in the plot and fills the value
column at the right with that event's rows.

Holding **W** and turning the mouse wheel expands or compresses the measure
widths, anchored at the pointer; holding **Q** and turning the wheel scrolls
the view horizontally — the same two gestures the piano roll uses. The
whole-composition width is the narrowest the view goes.

The plot and the piano roll are synchronized while the roll shows this
composition. With the transport stopped, resting the pointer on an event moves
the piano roll's cursor to that event; while the lane's **speaker button** is
on, it also sounds the event's opening voicing — the notes sounding at its
start, the same voicing the Hindemith reading is taken from — until the
pointer moves to another event or off the plot. Resting the pointer on a
stretch with no event moves the cursor to the start of the bar under the
pointer; nothing sounds there. The speaker is off each time
the window opens, and its border lights while it is on. While the piece plays,
the direction reverses: the highlight follows the playing position, moving
right until it reaches the view's center, after which the plot moves under it,
the way the piano roll itself scrolls.

## The toggle row

One button per curve, labeled in that curve's own drawing color: the label
lights in the color while the curve is drawn, and is white while it is not.
Clicking a button solos its curve until the button is clicked again: while
any curve is soloed, only the soloed curves are drawn, and any number can be
soloed together. A soloed button's border lights in its curve's color. With
none soloed, every curve is drawn.

The Root strength button has a third state. Its first click solos it like the
others; its second click keeps the solo but draws the curve translucent, so it
does not dominate the others (its label dims with it); its third click returns
it to normal.

## The curves

Each button carries its own help card saying what its dimension is and what it
represents; the same explanations follow. "Most events" means the middle 80% of
the corpus's events. The bits curves read on the left scale, the 0-to-1 curves on
the right.

Prospect, Retrospect and Piece so far are FIT, in bits over chance: how much
likelier the harmony is than a blind guess among the twelve possible roots.
Higher fits the ear's anticipation better; 0 is no better than a guess; below 0
the harmony is rarer than chance; each added bit doubles the likelihood.

- **Prospect** — EXPECTATION: how well this harmony fits what a listener steeped
  in Palestrina's style anticipates as it arrives; high is the expected harmony,
  low a surprise. Its fit given the two roots before it, in Palestrina's music in
  the same mode (roots counted by their height above the final). Most events −0.3
  to +2.1 bits (middle value 1.2). Missing at the first two events of a stretch.
- **Retrospect** — HINDSIGHT: how well the harmony fits once the ear has heard
  where it leads: its fit given the two roots before it and the one or two after.
  Most events −0.3 to +2.5 bits (middle value 1.5). Missing at the last event of
  a stretch, the final chord among them.
- **Revelation** — REVELATION: "so that is where it was going" — a harmony that
  surprises on arrival and is justified by what follows. How much hindsight
  raises the fit, Retrospect minus Prospect, in bits; below zero, what follows
  makes it seem stranger. It peaks one or two events before a cadence; most
  events −0.7 to +1.1 (middle value 0.3), the strongest near 8.7.
- **Piece so far** — THE PIECE'S OWN HABITS: how the music trains the ear as it
  goes. The root move's fit against the moves this piece has made so far. It
  rises steadily through a movement (about 0.4 to 0.9 bits) while Prospect stays
  level near 1.0 — the piece teaches its own norms. It begins once the piece has
  made 20 root moves; most events −1.0 to +1.9 bits (middle value 0.8).
- **Authority** — CERTAINTY OF THE ROOT: how plainly the sound names the root
  the analysis traces. A full triad, or an open fifth or fourth, with or without
  an added tone, is 1; a bare third or sixth, open to two readings, is how often
  Palestrina's music bears the reading out in the same situation (about 0.8 on
  average); a third with an added tone is 0. About four events in five stand at 1.
- **Root strength** — HOW STRONGLY A ROOT IS FELT, by Hindemith's account: the
  force with which the chord's own intervals make one tone sound like its
  foundation — a second, independent reading beside the traced root. From the
  chord's strongest interval in his ranking (fifth first, then fourth, the thirds
  and sixths, the seconds and sevenths last): a major triad or bare fifth 1.00, a
  minor triad 0.88, a bare major third 0.60, a minor third 0.50, chords dividing
  the octave evenly near 0; read from the event's first sounding chord. Its root
  can differ from the traced root (the value column's Hindemith row says). Middle
  value 0.88; weakest just before a cadence.

## The value column

The rows are the same 12 for every event, in the same order, with "—" standing
where a value does not exist: the bar and beat where the event starts, the
sounding root (pitch, quality, position in the bass, kind), its degree above
the final, the authority weight, the Hindemith root reading (whether it agrees
with the sounding root, its rank, its strength), the Dissonance release (the
kind of dissonance released in this event) and the Dissonant capture (a
dissonance here that is released in the next event), the three fit values and
Revelation above (the fits signed, "+1.2 bits" meaning 1.2 bits over chance), and how many events
remain before the phrase closes.

## LIMITATIONS

- A mode and a final are required; the window determines them from the
  composition where it can, and nothing is measured until both stand.
- Every prospect, retrospect and revelation number is fit or surprise relative
  to PALESTRINA-TRAINED per-mode expectation. Another idiom's composition is
  measurable, but its numbers mean exactly that — distance from Palestrina's
  practice, not from its own.
- A mode the tables were never trained on is scored against a uniform
  expectation everywhere; its numbers then say only "unmeasured expectation."
- Phrase closes are sounding pauses alone — every close counted by "Events to
  close" is a moment where the whole texture falls silent. The corpus
  analysis's cadence anchors do not exist here.
- Note onsets quantize to the corpus tick on the way into the measurement, so
  a placement finer than that tick shifts by up to half a tick.
- Each channel must be monophonic — one sounding note at a time. A channel
  sounding two notes at once is refused with a message naming it.
- No formula folds several curves into one number; each curve stands alone.
