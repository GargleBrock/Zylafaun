# Cantus corpus builder

Rebuilds the chant datasets the generator draws on, from the embedded Cantus
corpus. Every button carries its own description on hover.

The corpus is licensed under Creative Commons
Attribution-NonCommercial-ShareAlike 4.0 (CC BY-NC-SA 4.0); that notice stays on
the dialog because the licence requires it.

## Mode inference

When derived datasets are rebuilt, the mode (1–8) can be inferred for melodies
whose stored mode value is unknown, rather than leaving them unclassified. The
confidence threshold sets how sure the inference must be before a mode is
assigned.

## Derived functional datasets

**Rebuild derived datasets** builds them again from the embedded corpus.
**Reparse generated corpus** reads the generated corpus again through the
current parsers, which is what to run after a parser changes.
