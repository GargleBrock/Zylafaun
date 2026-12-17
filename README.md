# Zylafaun

Zylafaun is a Windows program that aids the composer. Its aim is to give the human
composer **complete aesthetic control, at whatever level of detail they wish to work**:
the form of a whole piece, the plan of a passage, the shape of one line, or a single note.

Where the composer wants help, the program offers it. Assistants that know an idiom's
practice (its modes, clausulae, voice-leading and rhythm) can propose material: a chant
phrase, a passage of polyphony, a rhythm. The composer accepts it, steers it, edits it or
throws it away. Nothing proposed is final and nothing is imposed; every aesthetic decision
stays with the composer. A composer who wants to write every note by hand can do that too.

The idioms the assistants know so far are **Gregorian chant** and **Renaissance
polyphony in the style of Palestrina**, with an experimental studio for **Byzantine
chant**. The design is idiom-neutral, so other idioms (tonal, serial, non-Western, even
idioms not built on pitch) can be added without rebuilding the foundation.

> **Status: early and unfinished.** This is a one-person project, released
> before it is complete so that others can see it and perhaps use parts of it. Many
> windows work; some are experiments; a good deal is still being designed. Expect rough
> edges, shifting interfaces and documents written as working notes.

---

## Why it exists

**For the composer.** Music software tends to offer either the surface (entering notes
one by one) or a machine that composes for you. Zylafaun is meant to remove that choice.
A composer can sketch a form and let the assistants fill it in, then reach down to any
passage, voice or note and change it, and every change made by hand is kept. Or the
composer can move the other way, from notes written by hand up to the structure they
imply. The work goes at the composer's level of detail, not the program's.

**Simulating a style.** For the assistants to propose anything useful, they need a
working model of an idiom's practice. For Renaissance polyphony that model is a
simulation of Palestrina's style: an abstracted imitation, close
to the actual music, that captures the style with heuristics and weighted preference
rules. It does not reproduce Palestrina. Every preference rule is on a slider: when the
Palestrina style is used, each slider's default is set for Palestrina, and every one of
them can be set by the composer. Those defaults are checked against measurements of
Palestrina's Masses, mode by mode (how often a suspension resolves by step, where a
phrase reaches its highest note, how voices enter in imitation, and many other
figures), and adjusted where the generated music strays. We expect the Palestrina
model to give the complete scaffold, and much of the code, for the styles of Byrd and
Lassus: the same machinery with their own defaults, and new rules where their practice
departs from his. Each idiom is modelled this way, chant first and then polyphony, so
further idioms can be added the same way.

**Music you can see into.** Generation here is symbolic, a "glass box". Each result
carries its derivation: what was asked for, which rules applied, what was judged and
chosen. A curious musician can descend from an abstract plan to the sounding notes, or
climb back up from the notes to what they were for. The author's hope is that this draws
sharp young people into serious engagement with music. It is the tool he would have
wanted when he was studying composition.

The project is, and will stay, entirely open source (GPL 3).

---

## Core ideas

These run through the whole program. The reasoning behind them is set out in
[docs/DESIGN_PHILOSOPHY.md](docs/DESIGN_PHILOSOPHY.md).

- **The composer has the last word.** Every note can be entered, changed or removed by
  hand. The assistants propose; the composer decides. A hand edit is kept as an
  *override*, and nothing regenerates over it until the composer clears it.
- **Work at any level of detail.** The form of the piece in the Sketch, its deep
  structure in the Navigator, its voices and notes in the piano roll and in notation. The
  composer can work at one level or move freely between them, and a change at one level
  carries through to the others.
- **Assistants work within the composer's limits.** The generators and agents are
  configured and steered by the composer, who can supply melodies, motifs and rhythmic
  constraints for them to work within. A composition is assembled from *assets*
  (melodies, rhythms, rows, motifs, passages), written by the composer or generated on
  request.
- **Reproducible proposals, open-ended composition.** A generator's recipe plus its
  seed always reproduces its result exactly, so a proposal can be recalled, and varied one
  input at a time to see what each choice does. The composition built from those results
  is assembled by a **blackboard inference engine** (in the tradition of Hearsay-II and
  production systems), and that assembly is deliberately not deterministic. What a
  composition keeps is its record of what was commissioned, judged and chosen.
- **Idiom instead of key.** Pitch is described by an *idiom*: a pitch-class set, its
  origin, and an organizational system for how pitch behaves over time. An idiom need not
  be built on pitch at all; its basis can be any class of sounds it organizes.
- **Exact musical time.** Time is counted in *chronons*, exact integer positions in the
  metre, never seconds or MIDI ticks. A *span* names a passage of the piece, the region
  where a rule, generator or hand edit applies.
- **Deep structure made visible.** Beneath the audible surface lies the scaffolding of
  music theory: phrases, functions, clausulae, motivic relations. The program builds this
  as one composition tree and lets you see it, walk it and regenerate parts of it.
- **The screen is the verification instrument.** Every drawing is meant to be a faithful
  readout of the model underneath, so that what you see can be trusted as a check on what
  the program has done.

---

## What is in it today

### Composing and editing

- **Piano Roll**: the main editing surface. Notes as bars on a grid, with **function
  lanes** below it for continuous values over time (tempo, dynamics and others), and a
  floating **keypad** for entering notes, rests, articulations and chords.
- **Notation**: renders what the piano roll shows in standard staff notation (through
  alphaTab).
- **Sketch**: lays out the form of a piece as a timeline of sections and divisions, with
  its time signatures, mode or key, and opening tempo.
- **Navigator**: a three-dimensional view of the composition tree, the deep structure
  beneath the notes. Click a node to go to the passage it governs.
- **Blackboard** and **Inspector**: show the inference engine at work and keep a readable
  log of what it did.
- **Palettes**: sets of buttons you design, for other windows to host.

### Assistants: generators and studios (the Asset Creation menu)

Each of these proposes material within the limits the composer sets. What they produce
can be edited by hand like anything else in the piece.

- **Counterpoint agents**: generate modal polyphony in a simulation of Palestrina's
  style, in the church modes. Textures include cantus firmus with free voices, cantus
  firmus over a drone, organum, and free voices alone. Style values live in a **Style
  Library** and are fitted to measurements of Palestrina's music.
- **Gregorian chant**: the Diatonic Modal Monophony Studio generates chant in the eight
  modes, phrase by phrase and word by word on Latin texts, with tunable contour, cadences
  and form. Several rhythmic readings are available, among them Mocquereau's Solesmes
  method and Cardine's semiology. It can also build suites of chants with a shared breath,
  dynamics and pauses.
- **Byzantine chant** (experimental): a studio for chant built from the modes and
  melodic formulas of the Byzantine tradition, with its own tuning.
- **Rhythms**: a Rhythm Studio for entering rhythms by hand, a generator that builds
  rhythms from interacting impulse clocks, rhythm cells, rhythm templates, and a library
  of traditional named rhythms.
- **Musica Semina** ("seeds of music"): motifs, twelve-tone rows, *idées fixes* and
  leitmotifs, with a **12-Tone Motivic Row Studio** for building and naming rows.
- **Meters** and **Melodies**: assets of their own, used by the generators above.

### Analysis

- **Harmonic analyzer**: reads each sonority on its own terms. It finds the root by
  Hindemith's method and weighs the dissonance with a model (called Turbulence) whose
  interval weights and profiles you can tune. Hindemith's method suits the modal idioms
  the program works in so far. Analyzers that read harmony in its tonal context will be
  added when the program reaches the tonal idioms.
- **Harmonic Flow Analysis**: plots measures of harmonic motion under the piano roll, so
  they can be read against the music.
- **Palestrina corpus research** ([Tools/PalestrinaCorpus](Tools/PalestrinaCorpus)):
  scripts and results from statistical measurement of Palestrina's Masses. The figures
  feed the counterpoint agent's defaults. Two documents in `Design, etc` turn them into
  heuristics.
- **The felt motion of music** (research, in progress): design studies in `Design, etc`
  on how a listener familiar with a given style experiences a piece as motion through
  time (tension, momentum, repose), with a view to measuring it and using it in
  generation.

### Sound and MIDI

- Playback through **FluidSynth** with SoundFont instruments (two Aeolus organ stops are
  included), or through a hosted **CLAP** plugin instrument (Surge XT is supported today).
- MIDI file import, which lets you choose how the file's tracks become voices and, where
  the file's key signatures disagree, which key each voice is in; plus MIDI input and
  output settings.
- A simple built-in reverb.

### Help

The windows have their own help pages, and a searchable **Glossary** explains the
musical terms and foreign words used across the program. The pages are in
[Help/Content](Help/Content).

---

## What is not included

- **The Cantus Index chant melodies.** The program was developed with the Cantus Index
  melody corpus, which is licensed CC BY-NC-SA 4.0 and is therefore not distributed
  here. Empty stand-ins take its place, so the program compiles and runs. The features
  that read the corpus fall back on their generators. The chant word store, which is
  derived from it, is included.
- **The Palestrina corpus files.** Palestrina's music is in the public domain, but the
  MIDI and kern encodings measured here are other people's work. They are not
  redistributed. Fetch scripts and an explanation of their terms are in
  [Tools/PalestrinaCorpus/README.md](Tools/PalestrinaCorpus/README.md). Only the
  measurements are kept in this repository.
- Anything outside Windows. Zylafaun is a WPF program and runs on Windows only.

---

## Building and running

You need **Windows 10 or 11** and the **.NET 10 SDK**.

```powershell
git clone https://github.com/GargleBrock/Zylafaun.git
cd Zylafaun
dotnet build Zylafaun.csproj
dotnet run --project Zylafaun.csproj
```

The native libraries the program needs (FluidSynth and the plugin host) are included
ready-built under `lib`, and the build copies them beside the program. To play through a
plugin instrument, install the CLAP build of
[Surge XT](https://surge-synthesizer.github.io/) in its standard place. Otherwise
playback uses the included SoundFonts.

The automated tests, about 7,000 of them, are in `Tests/Zylafaun.Tests`:

```powershell
dotnet test Tests/Zylafaun.Tests
```

---

## Finding your way around the repository

The repository holds the program and also the full working record of its design.

| Where | What |
|---|---|
| [docs/DESIGN_PHILOSOPHY.md](docs/DESIGN_PHILOSOPHY.md) | Why the program is built the way it is |
| [docs/MusiciansGuide](docs/MusiciansGuide), [docs/Developers](docs/Developers) | Introductions to the idiom model, for musicians and for programmers |
| [Help/Content](Help/Content) | The program's help pages and glossary |
| [RULINGS.md](RULINGS.md) | Every design decision, numbered (D, C and A rulings), with the author's own words and the reasoning |
| [ISSUES.md](ISSUES.md), [ISSUES_RESOLVED.md](ISSUES_RESOLVED.md), [LOOSE_ENDS.md](LOOSE_ENDS.md) | Working notes: open problems, solved ones, and items to come back to |
| `Design, etc` | Over a hundred design studies, plans and measurement reports |
| [Tools](Tools) | Corpus measurement, diagnostics and build helpers |
| [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) | The third-party components and data, and their licences |

### How the project is worked

Zylafaun has one author, who designs it. Most of the code is written in conversation
with AI coding assistants (Claude Code sessions). That is why the repository holds
instruction files for them (`CLAUDE.md` and `MANDATORY_READING_FOR_LLM.md`), and why the
working notes often speak of "sessions", "tabs" and "threads".

**Who makes which judgments**

- **The author decides the design**: what each window does, how it looks and what it is
  called, which idioms come next, and what is musically right. Each decision is recorded
  as a dated ruling that quotes the author's words and the reading the assistant took
  from them.
- **The assistants write the program**: code, tests, help pages and measurements. They
  make implementation choices within the rulings and never contradict one; a change to a
  ruling is proposed as a dated amendment.
- **Open design points do not wait**: when an order leaves a design point open, the
  assistant builds it at once and names its choice in the ruling, and the author can
  overrule it. An uncertain design is built behind a switch that is off by default.
- **The corpus settles fitted values**: for the Palestrina style, every slider's default
  is set by measuring Palestrina's Masses, mode by mode, without asking the author. A new
  structure or form remains the author's call.
- **Listening is the final judgment**: a finished feature stays on a list, with listening
  steps, until the author has heard or tried it and confirmed it.

**Where the judgments are kept**

- **`RULINGS.md`**: the rulings, dated, in plain statements; more than 1,800 entries,
  amendments included.
- **`ISSUES.md`**: open problems. A closed problem moves to `ISSUES_RESOLVED.md`; nothing
  is deleted.
- **`LOOSE_ENDS.md`**: controls on screen not yet connected to anything, features awaiting
  the author's audition (with the steps), and other known gaps.
- **`CLAUDE.md` and `MANDATORY_READING_FOR_LLM.md`**: standing rules for the assistants:
  how to work with the author, the program's fixed design rules, and coding conventions.
- **Threads**: each subject (piano roll, counterpoint, chant, Sketch and about twenty
  more) is worked on its own branch, in its own folder and session. A status file in that
  folder holds the thread's state and any question open to the author.
- **`master`**: takes only merges. At a full merge, made when every thread is at rest,
  the threads are combined into `master` and backed up to a private repository.
- **The assistants' memory**: working notes kept on the author's machine, outside the
  repository, and read by every session there.
- **This public repository** is a copy of `master`, made by a script that leaves out the
  chant and Palestrina corpus files and some private material.

---

## Licence

Zylafaun is free software under the **GNU General Public License, version 3**; see
[LICENSE.txt](LICENSE.txt). Third-party components keep their own licences, listed in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
