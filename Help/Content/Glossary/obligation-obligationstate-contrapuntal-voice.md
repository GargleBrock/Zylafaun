# Obligation / ObligationState (contrapuntal / voice-leading)

**Kind:** Zylafaun's own term

Zylafaun uses "obligation" for two distinct pieces of machinery, both meaning a constraint one part of the music places on another:

- **Inter-tree obligation** (counterpoint machinery) — a static, idiom-level rule of how one voice constrains another in the voice-constraint graph. A directional obligation expresses the asymmetric case (a free voice solved against a given voice); an undirected obligation expresses the symmetric case (voices mutually constraining each other).
- **ObligationState** (chant machinery) — a scalar record of close/link pressure at the end of a phrase's generated melody: how strongly the music at that point demands closure or continuation. It is populated when chant generation completes and can be threaded into the next phrase's generation to model continuity across phrase boundaries.

**In Zylafaun:** The inter-tree obligation lives in the counterpoint generator's texture topology; the ObligationState is carried on phrase nodes of the chant structural timeline, feeds the contour-shape machinery's obligation bias, and is named in the Phrase Properties and Contour & Shape dialogs and the search-replay help page.

**See also:** Texture / TextureState / Texture (unit), Closure, Voice / Voices / Free Voices

**Sources:** Zylafaun's own vocabulary
