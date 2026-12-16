# Gathered source material on Palestrina's practice

Created 2026-08-14 at the user's request. **He drops files in here by hand, from Windows
Explorer**, and tells a session when they have arrived. Nothing in this folder is written by a
session, and no session moves, renames or deletes what he puts here.

## What it is for

He is gathering information about Palestrina because the project's knowledge of the style is
too thin, and the gap he has identified is the **harmonic vocabulary**. This folder holds the
raw material as it arrives — documents, extracted archives, whatever form it comes in. It is
the input side; the output side is the distillation a session writes into
`Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` and its companions, which is what actually
reaches the counterpoint engine.

Note what is already measured, so reading does not repeat it: §6 of the heuristics document
covers sonority and triads, §13 conditions seven tables on position within the inter-cadence
span, and §14 covers the diminished triad in full. The corpus can answer questions of the form
"how often, where, in what context." It cannot answer "why, and what did the theory of the time
call it" — that is what written sources are for, and that is the gap this folder fills.

## The contents are NOT in git, deliberately

`.gitignore` excludes everything here except this README. Two reasons:

1. It is other people's work, arriving with its rights unexamined. The project's standing
   position on third-party material is the same one that keeps the MIDI corpus out of the
   repository: measure it, read it, write our own findings from it, do not redistribute it.
2. Sessions run `git add -A` routinely. Without the ignore rule, the first session to commit
   after a drop would push his research materials to GitHub before anyone had decided that was
   allowed.

The rule can be lifted for any specific file once its licence is known and permits it. Until
then, **this folder is the only copy** — it is not backed up by git, exactly like the audio
assets and the MIDI corpus.

## Where the other Palestrina material lives

- The MIDI corpus (37 files, not in git): `..\Corpus\Palestrina_Curated_MIDI\`
- The analyzers: `..\PalestrinaAnalysis\` and `..\TensionAnalysis\`
- The measured results and the PDF report: `..\Results\`
- The documents of record: `..\..\..\Design, etc\PALESTRINA_*.md`
