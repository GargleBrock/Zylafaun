# Chant Material / Chant Schematic / Chant Suite / Chant Unit / Chant Timeline / Phrase / Word

**Kind:** Zylafaun's own term

The core structural vocabulary of the Diatonic Modal Monophony Studio, from the largest container to the smallest:

- Chant Suite: the root node of the studio's structure — the whole set of chants being built, holding the global settings the units inherit.
- Chant Unit: one chant within the suite (one antiphon-scale piece).
- Phrase: one melodic phrase within a unit.
- Word: one text word within a phrase — the smallest node the timeline edits, the level at which melody is realized and provenance is tracked.
- Chant Timeline: the tree of these nodes as presented for editing — suite, units, phrases, and words in order.
- Chant Schematic: the realized melodic data of a segment — a list of scale degrees relative to the modal final, with optional per-note accent weights and structural flags, plus the mode and the final's pitch. It is the small, serializable record the generators produce and the processors turn into notes.
- Chant Material: generated chant output packaged as detached material — meter, channels, and measures not yet belonging to any composition, importable into one later.

**In Zylafaun:** These are the on-screen and machinery names of the Diatonic Modal Monophony Studio itself: the timeline shows Suite, Unit, Phrase, and Word nodes, each with its own properties dialog; the schematic and the detached material are the data records the generation pipeline passes between its stages.

**See also:** Suite (Chant Suite), Word Provenance (Generated / Repeat / Contrafactum / User), Realization Vector

**Sources:** Zylafaun's own vocabulary
