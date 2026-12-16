# Elaboration (Cell Elaboration)

**Kind:** Musical term

Elaboration, in the general musical sense, is the working-out of simple material into a more ornamented form: decorating a structural skeleton with additional notes while the skeleton's identity remains.

**In Zylafaun:** Cell Elaboration is the program's ornament-insertion control for authored functional cells in the chant generator, set in the Chant Suite Properties dialog (units may override the suite value). The Elaborate value names the target share of cadential cell words carrying an ornament figure — the measure the Cantus corpus reports (default 0.55, the corpus's own share); the authored cells' written figures impose a floor of about 0.48 that the dial cannot go below. Its companions: Extent (the cap on a figure's inserted notes; the size is drawn from the corpus's size distribution), Degree (how far a figure may stray), Lower bias (the corpus's below/above preference), and Quick share (the probability a figure's inserted notes are delivered quick — held at the eighth, their surplus time given to the note they decorate; default 0.39, the corpus's one-syllable figure share). All five values are captured in the chant generation recipe as part of the seed-reproducibility contract, so a regeneration from the same recipe and seed reproduces the same elaboration.

**See also:** Ornament / Ornamentation / Ornate / SemiOrnate, Chant Material / Chant Schematic / Chant Suite / Chant Unit / Chant Timeline / Phrase / Word, Deep structure / Surface

**Sources:** The Harvard Dictionary of Music, 4th ed.
