# Interval Dissonance Weights

The primary tuning table of the harmonic analyzer's Turbulence model: how
dissonant each interval class is, from unison through major seventh, on a
scale of 0 (perfectly consonant) to 12. Every sonority the analyzer judges is
scored from these weights, so this table shapes all dissonance analysis.

Below the sliders, one list box sets the consonance threshold: the chosen
interval's weight becomes the boundary value, and dissonance at or below it
counts as consonant.

In the studio, the **Turbulence** readout is the sum of these weights over
every pair of notes in the entered chord (damped by octave spread and tilted
by the register slope). The **Resonance** table (its own drawer) adds the
root-relation component; **Total tension** is the sum of the two.

Values are stored per profile; the **Active** profile is the one all analysis
uses, and the **Default** profile keeps the original tested values and cannot
be deleted.
