# Root Finder

Parameters of the analyzer's chord-root detection.

- **Root method** — which of the analyzer's two root finders answers for the
  selected root (ruling D101, 2026-08-04). **Hindemith**, the default: the
  root of the sonority's strongest interval by the root-assertion ranking
  below. **StackedThirds**: the root of the best rectified stack of thirds.
  **FewestForeignTones**: whichever of the two readings carries fewer tones
  foreign to its stack — the arbitration the analyzer used before the ruling.
  The choice decides the selected root, the root-position display, and the
  Resonance part of the total tension, and it saves with the evaluator.
- **Analytic bias** — steers ambiguous-tritone placement and root resolution.
  Only Triadic is fully implemented; the others fall back to near-Triadic
  behavior.
- **Force enharmonic thirds** — respell stacked thirds enharmonically during
  root finding (the original app forced this on).
- **Root-assertion ranking** — one value per interval class, Hindemith-style:
  a LOWER value asserts a root more strongly, so the ranking orders which
  interval in a sonority names the root.

The ranking's results appear in the **Root (Hindemith)** and **Note rankings**
readouts; the **Root (by thirds)** readout comes instead from the stacked-thirds
arrangement and does not use this table. The root the analysis finally selects
also anchors the **Resonance** table's measurements. The root readout row of the
method the analysis actually used shows in the teal highlight color — both rows
show it when the two methods agree on the same root, and neither does for an
octave, which has no root contest.
