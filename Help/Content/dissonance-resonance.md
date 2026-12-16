# Resonance

The Resonance table (ruling D24): how far each interval class stands from the
chord root's **overtone series**, read as the reduced interval a tone forms
**above the selected root**.

- **0** — the tone lies among the root's low partials: the octave (partials 2,
  4, 8), the perfect fifth (partial 3), the major third (partial 5). Perfect
  resonance.
- **Larger values** — the tone is foreign to the root's series. The minor third
  above the root carries a value where the major third carries none: this is
  what lets a minor triad rate above a major one, which the pairwise Turbulence
  sum cannot do (both triads contain the same three intervals, only distributed
  differently).

The values of the chord's non-root pitch classes are summed to give the
**Resonance** readout, and **Total tension = Turbulence + Resonance**.
Turbulence measures roughness between the sounding tones and ignores the root;
Resonance measures agreement with the root and ignores register. Setting every
slider to 0 removes the component entirely and restores the pure pairwise
model.

The shipped values are a first draft read off the partial structure (the
perfect fourth carries a value because the root is an overtone of the fourth's
upper tone, not the reverse; the tritone and minor second sit highest). Tune
them freely — they are stored per analyzer like every other table.
