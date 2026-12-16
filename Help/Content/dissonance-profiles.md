# Dissonance profiles

The tunable tables of the harmonic analyzer, saved as named profiles.

## What the tables do

The **turbulence** model — dissonance — scores any combination of notes. It
sums, over every pair of notes in the combination, that interval's weight,
scaled by two things: how far apart the pair is spread in octaves, and where the
pair sits in the register.

The **root finder** locates the chord's root.

## Profiles

The **Default** profile holds the original tested values and is read-only:
saving a change to it is refused, and you are asked for a new name instead.

Each group of the tables has its own drop bar with its own "?" — see
*Interval weights*, *Octave spread*, *Resonance*, and *Root finder* for what the
individual numbers do.
