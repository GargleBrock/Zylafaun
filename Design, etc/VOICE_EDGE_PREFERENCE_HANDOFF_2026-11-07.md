# Voice edges: drawn limits stay hard, reaching them becomes a preference (handoff, 2026-11-07)

Written 2026-11-07 afternoon by a session outside this thread, for the counterpoint thread to
record as a ruling and build. **Status: ORDERED, NOT BUILT, NOT NUMBERED.** The ruling number is
this thread's to assign when it records it (C121 was free in every tree at writing). This file is
uncommitted; commit it with this thread's work.

## His words, verbatim, in order

1. "what is the typical vocal range of a Palestrina mass? Both the typical lowest note and the
   typical highest note. I need a range."
2. "When the counterpoint agent is generating bass or top voices, those extrema should be chosen
   from the probability distribution derived from the corpus. How do we do that? Don't do it.
   Just answer."
3. (After being told the edges are already drawn but nothing makes a voice reach them, and offered
   making them targets:) "no, let's not make them they should be preferences"
4. "to be clear, I want the drawn values to continue to be limits, hard limits, but not hard
   goals."
5. "The data of this thread needs to go to the counterpoint agent for it's Palestrina style. Can
   you do that?"

## What binds

1. **The drawn window edges stay HARD LIMITS, unchanged.** Each voice's lowest and highest
   allowed note keeps coming from the existing per-piece draw: `PartWindowKind.DrawnLowestThenSpan`
   where the chant is composed (`MultiVoiceComposer.DrawTenorCompass` / `DrawnPartWindow`, the
   C62 amendments), the C120 second amendment's centred draw where the chant is given and is the
   tenor, edges on pitches of the mode (C62 eighth amendment). No note may cross them; nothing
   widens them.
2. **Reaching them is a PREFERENCE, not a goal.** A voice that never comes near its drawn edge
   pays a price that grows with the shortfall in semitones: the top voice against its drawn
   highest note, the bass against its drawn lowest note. Falling short is allowed, only priced.
   No phrase is pinned to an edge.
3. **Scope: the Palestrina style**, that is the two presets that carry
   `PalestrinaRefusedDevices`: Classical polyphony and Roman school
   (`Idioms\StyleSettingsPresets.cs`). Other presets unchanged.
4. **The price is fitted to the corpus, not chosen.** Per "Defaults match the corpus" (ruling
   C104): fit the strength with `Tests\Zylafaun.Tests\VoiceExtremaProbe.cs` so the ceilings and
   floors the voices actually sing match the corpus rows it already quotes (PALESTRINA_ANALYSIS.md
   §4, heuristics §3.5).

## Points left open, each with a named default (build with these unless he says otherwise)

- **When the shortfall is judged.** It can only be known late. Default: charged once, at the end
  of the voice's last phrase, per semitone short. Alternative, if the search needs guidance
  sooner: charge it as the last chance to reach the edge passes.
- **Which voices.** His words name the bass and the top voices. Default: the outer voices only
  (outer-top's ceiling, outer-bottom's floor). The inner voices and the outer voices' other edges
  (the top voice's floor, the bass's ceiling) stay unpriced.
- **The solve guard.** As with every new price, measure the solved count on the standard 96 seeds
  before and after; if it falls, report it to him, do not hide it with a weaker price.

## A consequence stated to him

Because no note may pass a drawn edge, the sung highest and lowest notes can only fall at or
inside it. The sung distribution therefore sits a little inside the corpus's unless nearly every
piece reaches its edge; the fitted price decides how close it gets. In the corpus a voice reaches
its own ceiling by definition (the ceiling is its highest note), so full reaching is the corpus
picture.

## The corpus data (all measured; nothing new was run)

Absolute compass by position, 1,319 Mass movements (PALESTRINA_ANALYSIS.md §21, "absolute compass
of each group"): lowest note / median low / median high / highest note.

| position | n | lowest | median low | median high | highest | highest note's p90 |
|---|---|---|---|---|---|---|
| outer-top | 1,318 | E3 | E4 | F5 | A5 | G5 |
| internal above the tenor | 2,350 | B♭2 | G3 | A4 | G5 | D5 |
| tenor | 1,319 | G2 | F3 | G4 | G5 | A4 |
| internal below the tenor | 147 | F2 | C3 | D4 | A4 | E4 |
| outer-bottom | 1,175 | E2 | B♭2 | C4 | C5 | E♭4 |

The typical texture of a movement therefore runs **B♭2 to F5** (the bass's median floor to the top
voice's median ceiling), about two and a half octaves; the corpus's extremes are E2 and A5.
Caveat (Tools\PalestrinaCorpus\README.md): some files carry performing-key transpositions, so
absolute names can be off by a step; intervals and spans are exact.

The distributions the draw already uses, and the ones the fit compares against:

- Each position against the tenor, deciles: PALESTRINA_ANALYSIS.md §21a; heuristics §3.5.1.
- Against the final, by mode: §21d; heuristics §3.5.1 (second table) and §3.5.2 (the movement
  ceiling and floor against the final, by position and mode, report §26).
- Spans: `Tools\PalestrinaCorpus\Results\ambitus.csv` (the `SpanDeciles` table in
  `MultiVoiceComposer.cs`); heuristics §3.5: a voice's compass in one movement is an octave to a
  ninth (median 14 semitones, 12 for the top voice).
- Where the extremes fall in time: heuristics §3.3 (the movement's highest phrase is its first in
  43.7% of movements), §3.3.3 (the bass's lowest phrase is touched early and late).

## What exists today, for orientation

- The draw itself is in production (`MultiVoiceComposer.PartWindows = DrawnLowestThenSpan`).
- The per-phrase peak goals (`Designs\VoiceDesignPlanning.cs`, own-contour rule) are probe-only
  (`JointVoiceSearchEngine.ProbeDesignStrength`, 0 in the app); they place each phrase's peak at
  60–85% of the window by an even hash, a session's construction, not the corpus. They are not
  this order and need not be touched by it.
