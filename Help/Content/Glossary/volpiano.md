# Volpiano

**Kind:** Musical term (chant-notation encoding)

Volpiano is a letter-based encoding for chant melodies, realized as a computer font in which each letter renders as a note on a staff. The pitches are written with the letters a through p (a=A, b=B, c=C and so on, with h beginning the next octave), 8 and 9 for the low G and A below them, uppercase letters for liquescent variants, and the pair ij for B-flat against plain j for B-natural. Single, double, and triple hyphens separate notes, syllables, and phrases. It is the melody encoding of the Cantus Database, and is named after the town of Volpiano in Italy. It records pitch and grouping only — no durations.

**In Zylafaun:** The corpus subsystem is built on it: the melody parser reads Cantus Index Volpiano strings into pitch sequences, the corpus phrase segmenter and incipit analyzer work over that encoding, and the centonization machinery stores cento fragments with it. The Rhythm Tuning dialog and its help page name Volpiano as the source encoding, which is why every rhythmic value is generated rather than read from the corpus.

**See also:** Corpus (Fitting / Query / Genre), Cantus, Centonization / Cento / CentoReference, GABC

**Sources:** The Cantus Database's Volpiano documentation

