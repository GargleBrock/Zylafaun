# Dynamics

The suite's velocity envelope: how loud each note sounds, as MIDI velocity
(0–127), and the strengths of the machinery that shapes it. Everything here is
loudness only — no pitch and no note length changes.

- **Velocity Constraints** — Min, Mid, and Max bound the computed envelope.
  Mid is the value every note receives when no shaping acts; Min and Max are
  the floor and ceiling. The three are kept strictly ordered (Min < Mid < Max).
  When the shaping would take a unit's notes past Min or Max, the unit's whole
  range is compressed to fit, keeping its shape.
- **Arsis Thesis Strength** — how strongly each phrase's loudness arch acts:
  louder toward the middle of the phrase, softer toward its end. 0 = no arch;
  100 = the full Min-to-Max swing. (The slowing and quickening of the notes —
  Thesis Ritardando, Arsis Extent and Arsis Urgency — are in the Arsis / Thesis drawer; its
  Rhythmic Weight also adds to the depth of this arch, more for a longer phrase.)
- **Arsis Thesis Strength Variability by Phrase** — ticked, each phrase's arch
  is as deep as the phrase is high: the phrase reaching the unit's highest note
  arches fully, the lowest phrase a quarter as much. Unticked, every phrase
  arches fully. Nothing is random.
- **Semiological Strength** — scales the note-by-note loudness the reading of
  each word's neume figures adds on top of the arch. With this and Arsis Thesis
  both 0, the output is flat at Mid.
- **Pitch Contour %** — what the loudness follows: 0 = the phrase arch alone;
  100 = each note's pitch alone (the unit's highest note loudest); between, a
  mix in that proportion.
- **Max % Δ between consecutive notes** — limits how far the neume figures'
  note-by-note loudness may change from one note to the next. The number is in
  MIDI velocity steps (0–127), not a percent; 0 = no limit. The phrase arch is
  not limited by it.
- **Defaults** restores the factory values (Min 55, Mid 80, Max 105, Arsis
  Thesis 60, Semiological 43, Variability ticked, Pitch Contour 23, Max Δ 12);
  **@100** is the flat preset (all shaping off; stored as 100 / 101 / 102,
  since the three must differ, so every note sounds at 101).

The status line reads **Engaged** when the current values produce a shaped
envelope, or **Off** when they describe the flat @100 shape. The values apply
to the suite when the dialog's OK is pressed; when they changed, the velocity
recompute runs before the dialog closes (the gear spinner beside OK shows it
working). Values chosen here are the suite defaults; a chant unit can override
individual fields from its own properties dialog. The dynamics act the same
whichever word maker (Profile or Walker) made the notes.
