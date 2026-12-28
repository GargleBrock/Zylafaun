# The Harmonic Flow Analysis window's cards

The cards on the curves' buttons, on the plot, and on the column of values at its right. That
column's other rows are explained in event-annotations-cards.md, whose words the Event Data
window's Annotations tab shows too. The line under each heading, in a code font, is the name
the card finds its words by; leave it as it is when editing this page.

# The curves' buttons

## Prospect
`Curve/Prospect`

EXPECTATION: how well this harmony fits what a listener steeped in Palestrina's style anticipates at the moment it arrives. High is the harmony the style leads the ear to expect; low is a surprise.

It is how much likelier this root is, given the two roots before it, than a blind guess among the twelve possible roots — judged by Palestrina's own music in the same mode, with roots counted by their height above the final. In bits over chance: 0 is no better than a guess, each added bit doubles the likelihood, and below 0 the harmony is rarer than chance. Most events in the corpus lie between −0.3 and +2.1 bits (middle value 1.2).

## Retrospect
`Curve/Retrospect`

HINDSIGHT: how well the harmony fits once the ear has heard where it leads. A harmony can surprise on arrival and still make perfect sense a moment later; this is that second hearing.

It is the same root's fit given both its surroundings — the two roots before it and the one or two after — in Palestrina's music in the same mode, in bits over chance as for Prospect; higher means it fits its surroundings better. Most events in the corpus lie between −0.3 and +2.5 bits (middle value 1.5).

## Revelation
`Curve/Revelation`

REVELATION: the moment of "so that is where it was going" — a harmony that surprises when it arrives and is then justified by what follows. Harmonic flow is carried not only by the expected but by surprise that turns out to have been prepared.

It is how much hindsight raises the fit: Retrospect minus Prospect, in bits. High: surprising, then made sense of. Near zero: hindsight changes little. Below zero: what follows makes the harmony seem stranger than it did. In Palestrina it peaks one or two events before a cadence; most events lie between −0.7 and +1.1 bits (middle value 0.3), the strongest near 8.7.

## Piece so far
`Curve/PieceSoFar`

THE PIECE'S OWN HABITS: how the music trains the ear as it goes. Each piece sets up its own ways of moving from root to root, and once heard they shape what the listener expects, apart from the style at large.

It is how well this root move fits the moves this piece has made so far, counted as the piece is heard, in bits over chance; higher means the piece has made the move familiar. In Palestrina it rises steadily through a movement (from about 0.4 to 0.9) while Prospect stays level near 1.0 — the piece teaches its own norms. It begins once the piece has made 20 root moves. Most events in the corpus lie between −1.0 and +1.9 bits (middle value 0.8).

## Authority
`Curve/Authority`

CERTAINTY OF THE ROOT: how plainly the sound itself names the root the analysis traces through the piece. A full chord leaves no doubt; a bare third or sixth is open to two readings, and only its context decides.

It runs from 0 to 1. A full triad, or an open fifth or fourth, with or without an added tone, is 1. A bare third or sixth is how often, in Palestrina's music, the reading taken is borne out in the same situation — about 0.8 on average. A third with an added tone is 0. About four events in five in the corpus stand at 1.

## Root strength
`Curve/RootStrength`

HOW STRONGLY A ROOT IS FELT, by Hindemith's account: the force with which the chord's own intervals make one tone sound like its foundation. It is a second, independent reading of the root, kept beside the traced root because which tone is felt as the root, and how strongly, matters to modal harmony.

It runs from 0 to 1 and comes from the chord's strongest interval in Hindemith's ranking (the fifth first, then the fourth, the thirds and sixths, the seconds and sevenths last): a major triad or bare fifth 1.00, a minor triad 0.88, a bare major third 0.60, a minor third 0.50, chords that divide the octave evenly (the augmented triad, the diminished seventh) near 0. It is read from the event's first sounding chord. Its root can differ from the traced root; the value column's Hindemith row says whether they agree. In Palestrina the middle value is 0.88, and it is weakest just before a cadence.

# The plot and the column of values

## Flow plot
`Plot`

Each curve is one measure of the composition, drawn as a step that holds across its root event's span. The curves in bits (Prospect, Retrospect, Revelation, Piece so far) read against the LEFT scale; the 0-to-1 curves (Authority, Root strength) read against the RIGHT scale, which runs from −1 to +1 so that both scales share the zero line across the middle. The scales extend equally above and below zero and stay fixed while curves are soloed: the bits scale ends one bit beyond the largest value, positive or negative, of any bits curve in this piece, so no curve touches the top or bottom of the plot. A click in the left scale column solos all the bits curves; a click in the right scale column solos the two 0-to-1 curves; either releases every other curve, and a second click in the same column releases them all. A scale column highlights under the pointer and stays highlighted while exactly its curves stand soloed. Dragging the window's right edge widens the plot. The numbers along the bottom are bar numbers. A break in a curve means the value does not exist there — a stretch's opening events have no prospect, its closing events no retrospect, and the piece teaches nothing until it has been heard. Where no curve is drawn at all, no chord was read there: one voice sounds alone, or the voices sound one pitch in unison or octaves. Resting the pointer on an event bands its span and fills the value column at the right; the buttons below solo curves.

Holding W and turning the mouse wheel expands or compresses the measure widths, anchored at the pointer; holding Q and turning the wheel scrolls the view horizontally. The whole-composition width is the narrowest the view goes.

## Event values
`Values`

The values of the event under the pointer in the plot at the left — the same 12 rows for every event, in the same order, with "—" standing where a value does not exist. The column is empty until the pointer rests on an event.

## Event values: Bar
`Values/Bar`

The bar and quarter-note beat where the event starts, in the composition's own measure numbering.

## Event values: Events to close
`Values/EventsToClose`

How many events remain before the phrase closes. In this window every close is a pause — a moment where the whole texture falls silent.
