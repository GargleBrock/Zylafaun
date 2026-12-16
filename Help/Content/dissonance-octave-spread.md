# Octave Spread & Register Slope

Refinements to how the Turbulence model reads a note pair.

**Stacked pair reading** — how each pair of pitch classes is turned into an
interval value. Checked (the default), every pair's interval class is read
from the chord stacked in close position over the lowest sounding pitch
class. Spacing a chord out, or doubling a note at the octave, then cannot
change any consonant relation — only which pitch class sounds lowest (the
inversion) can. A dissonant pair is instead measured at its **closest
sounding clash**: the two actual notes of those classes that lie nearest
together set the interval and its spread damping, so a doubling that puts a
semitone where only a ninth sounded raises the value, and any other doubling
leaves it alone. Unchecked, the original reading applies: every pair is
measured at its sounding registers, and spacing and doublings move the
total.

**Dissonant dyad floor and slope** — a two-note chord carries one interval
where a three-note chord carries three, so on the raw sum a dissonant pair
could rate below a consonant triad. With the stacked pair reading on, a
two-note chord whose interval is dissonant instead measures **floor +
slope × its interval value**: the floor is the least tension any dissonant
two-note chord may show (the default, 8.6, is a root-position minor triad's
value — the rule is that no dissonant two-note chord rates below a minor
triad), and the slope scales how far the interval's own value, spread
damping included, lifts it above the floor — so spreading still softens a
dissonant two-note chord inside its lifted range. Consonant two-note chords
and chords of three or more notes are untouched.

**Octave spread** — a dissonant interval's value is damped as its two notes
move farther apart. One slider per octave separation (within one octave, one
octave apart, … six octaves apart) sets the damping factor, 0 to 1, applied
to the interval's weight at that separation. Separations beyond six octaves
keep the six-octave factor. With the stacked pair reading on, the damping
reaches only dissonant pairs (consonant classes read their weight flat);
with it off, the damping applies to every pair, as the original model did.

**Register slope** — the register tilt of the whole model. 1.0 treats all
registers alike (the tested default); larger values reduce turbulence higher
on the keyboard. Values below 1 are not offered — they make the scaling
formula blow up mid-register. With the stacked pair reading on, the slope,
like the spread damping, reaches only dissonant pairs.

These refinements act on the **Turbulence** readout. They do not touch the
**Resonance** component, which reads reduced intervals above the root and so
ignores register and spread.
