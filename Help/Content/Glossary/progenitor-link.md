# Progenitor Link

**Kind:** Zylafaun's own term

A progenitor link is an immutable record stamped onto each sounding surface note (and onto its entry in the generated schematic) identifying where in the deep-structure tree the note came from. Its fields: the identifier of the schematic that produced the note, the identifier of the originating word node, the index of the note's slot within the schematic, the melodic segment kind, the phrase component that contained the source word, and — for a repercussed note sounded more than once — which sounding this event is. A trailing rest inherits the link of the note it breathes after, with its slot index set to a value marking it as a rest.

**In Zylafaun:** Machinery inside the chant generation pipeline. The link lets any tool answer "what kind of word produced this note?" without walking the structural tree, and lets a surface event be traced back to its exact note slot. It appears on no screen surface by name.

**See also:** Chant Material / Chant Schematic / Chant Suite / Chant Unit / Chant Timeline / Phrase / Word, Deep structure / Surface, Word Provenance (Generated / Repeat / Contrafactum / User)

**Sources:** Zylafaun's own vocabulary
