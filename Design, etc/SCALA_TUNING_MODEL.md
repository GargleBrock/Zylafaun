# SCALA_TUNING_MODEL.md — reading Scala tuning files and sounding them through FluidSynth

Branch `wip/scala-tuning`, folder `E:\ZylaphonX\Zylafaun-scala`. Written 2026-08-10.

This document covers three things: what the two Scala file formats hold and how this
build reads them; what FluidSynth does with the result, including two limits that were
measured rather than assumed; and the design decisions that are **not** made here
because they are the user's to make.

---

## 1. What was built

| Piece | File | What it does |
|---|---|---|
| Scale file reader | `Services/Tuning/ScalaScale.cs` | Reads a `.scl` file: description, note count, and the pitch lines, each a cents value or a ratio. |
| Keyboard mapping reader | `Services/Tuning/ScalaKeyboardMapping.cs` | Reads a `.kbm` file: which MIDI key sounds which scale degree, and the frequency that anchors the result. |
| The 128-key result | `Services/Tuning/TuningTable.cs` | One absolute pitch per MIDI key, in cents above key 0, plus a flag per key for the keys a mapping silences. |
| The arithmetic | `Services/Tuning/ScalaTuningBuilder.cs` | Scale + mapping → tuning table. |
| The synth seam | `Services/Playback/ITuningController.cs`, `FluidSynthTuningController.cs` | Puts a tuning table on a live synth, and takes it off again. |
| The entry points | `Services/SoundfontPlayer.cs` | `ApplyTuning(table)`, `ClearTuning()`, `ActiveTuning`. |
| Tests | `Tests/Zylafaun.Tests/ScalaFileParsingTests.cs`, `ScalaTuningBuilderTests.cs` | 40 tests over the formats and the arithmetic. |
| Audition harness | `Tools/ScalaTuningAudition/` | Loads a tuning, hands it to FluidSynth, reads it back out, renders each key to audio and measures the pitch that actually came out. |
| The tuning asset | `Models/Resources/Tunings/TuningAsset.cs` | One asset holding both Scala files' text (D135). |
| The library | `Services/TuningAssetRegistry.cs` | The Tunings lane under System Assets, persisted between sessions. |
| The composition's copy | `Models/Composition.cs` (`Tuning`), `Services/Serialization/` | The embedded, frozen tuning and its place in the saved file. |

The Assets panel lists tunings; nothing else is reachable from a window yet. What
remains unbuilt is listed in section 6a.

---

## 2. The scale file (`.scl`)

Comment lines begin with `!`. After the comments come, in order: a **description line**
(which may be empty, but the line must exist), a **note count**, and that many **pitch
lines**.

A pitch line is read by one rule: **a value containing a period is a cents value;
anything else is a ratio.** So `2` is the ratio 2/1, an octave, and `2.0` is two cents.
A ratio may be written `3/2` or as a bare whole number meaning `n/1`. Anything after
the value on a line is ignored.

The scale's `1/1` — 0 cents — is **degree 0 and is not written in the file**. A file
declaring 12 notes therefore describes degrees 1 to 12.

**The last degree is the period, and it is not necessarily an octave.** It is 2/1 in
most files, but the Bohlen-Pierce scale repeats at 3/1 and Carlos's scales repeat at
intervals that are not octaves at all. Nothing in this build assumes 1200 cents.

**What this reader accepts beyond the strict format**, because real files in
circulation contain it: blank lines among the pitch values; a comment marker after
leading whitespace; pitch values that do not ascend; negative cents values. Scala
itself permits descending and exotic scales, so refusing them would refuse valid files.

## 3. The keyboard mapping file (`.kbm`)

A scale file states intervals only. It produces no frequency at all until a mapping
says which key sounds which degree and what one key's actual frequency is. The mapping
file holds seven values, then the pattern:

1. **Pattern size** — how many keys the repeating pattern covers. A value of 0 means
   the linear mapping: degrees onto keys one for one, with no pattern lines in the file.
2. **First key to retune.**
3. **Last key to retune.** Keys outside this range keep standard equal temperament and
   **go on sounding** — an out-of-range key is not the same thing as a silenced key.
4. **Middle key** — the key the first entry of the pattern lands on.
5. **Reference key** — the key whose frequency the next value states.
6. **Reference frequency**, in Hz. The one value that fixes absolute pitch.
7. **Formal octave degree** — which degree counts as the repeating interval, and so
   the pitch distance between one repetition of the pattern and the next. Normally the
   scale's last degree, but a file may name a different one, so the scale's own period
   is not simply assumed.

Then one line per pattern slot: a scale degree, or `x` for a key that sounds nothing.
Trailing unmapped keys may be left out of the file.

**With no mapping file** the linear mapping is used: pattern size from the scale,
degrees onto keys one for one from key 60, key 69 at 440 Hz.

## 4. The arithmetic

For MIDI key `k`:

1. `d = k − middleKey`
2. `p = floor(d ÷ patternSize)`, `i = d − p × patternSize` — which repetition of the
   pattern the key falls in, and its slot inside it. **The division rounds toward
   negative infinity.** C#'s `/` rounds toward zero, which would give every key below
   the middle key the wrong slot; the error appears only below key 60, which is why a
   test pins it directly.
3. `degree = pattern[i]`. A slot marked `x` means the key sounds nothing.
4. `relativeCents = degreeCents(degree) + p × periodCents`.
5. The same walk gives the reference key's relative cents. Since the mapping states
   that key's frequency outright, subtracting the two relative values and adding the
   reference key's absolute position turns relative intervals into absolute pitches.

**Degrees past the end of the scale are not an error.** A mapping may name a degree
beyond the scale's last, and it may name a formal octave degree short of the scale's
last, which makes the degrees between the two overshoot. Both are handled by the same
rule as the pattern itself: divide the degree by the formal octave degree, take the
remainder inside the scale, and add one period for each whole time round.

**A reference key the pattern silences.** The mapping is expected to anchor on a key
its own pattern maps. When it does not, there is no stated position for the key whose
frequency anchors everything. This build reads the slot's own index as the degree,
logs the substitution to the Inspector, and produces the tuning anyway; refusing the
file would throw away a mapping that is otherwise entirely usable. **This is a
judgement call, not a rule from the format** — it is listed in section 6 as open.

---

## 5. What FluidSynth does with it, measured

FluidSynth keeps tunings in slots addressed by a bank and a program number, both 0 to
127 and unrelated to the soundfont's own banks. Loading a tuning and choosing one are
separate calls: `fluid_synth_activate_key_tuning` writes 128 pitches into a slot,
`fluid_synth_activate_tuning` points a MIDI channel at that slot. Both take an "apply"
flag; passing true retunes voices that are already sounding.

`Tools/ScalaTuningAudition` verifies all of this three ways. Results on the tracked
Aeolus Open Diapason soundfont, quarter-comma meantone, keys 60 to 72:

- **Read-back.** All 128 pitches read back out of the synth identical to what was sent.
- **Rendered audio.** Every key moved by the amount the tuning specifies, within
  0.9 cents.
- **Held note.** A note already sounding when the tuning changed moved +9.86 cents
  where the tuning asked for +10.26. Retuning a sounding note works.

### Two measured limits

**(a) FluidSynth realizes a tuning to whole cents, rounding down.** Every measured key
moved by the *floor* of the amount asked for: +10.26 asked, +10.00 delivered; −13.69
asked, −13.99 delivered; +20.53 asked, +19.99 delivered. This is FluidSynth's
cents-to-Hz conversion, which indexes a one-cent table with a truncated integer, and it
applies to all of its pitch handling, not only to tunings. **Consequence: a sounding
pitch may be up to one cent flat of what the scale file states, and the error is always
downward, never upward.** One cent is below the threshold at which the difference is
ordinarily heard, but it is not zero, and a scale whose whole point is a sub-cent
distinction will not be reproduced exactly. Working around it would mean adding a
per-note pitch bend on top of the tuning, which is a different design and is not built.

**(b) A soundfont's own tuning is not affected by any of this, and should not be.** The
tracked Aeolus Open Diapason sounds 10.26 cents sharp of concert pitch before any
tuning is applied. That offset is the instrument's, it survives the Scala tuning
unchanged, and the harness reports it separately rather than counting it as an error.
**Consequence: a Scala tuning places pitches correctly relative to one another and
relative to its own reference key, but the absolute result also carries whatever offset
the chosen soundfont has.** Anyone expecting "key 69 = 440 Hz" to come out at exactly
440 Hz needs a soundfont that is itself at concert pitch.

### One more limit, by construction

**(c) Keys a mapping silences are silenced by the player, not by the synth.**
FluidSynth's tuning array has no way to say "this key sounds nothing" — all 128 slots
must hold a pitch. Such keys therefore carry their ordinary equal-tempered pitch in the
array and are recorded as unmapped in the table; `SoundfontPlayer.NoteOn` declines to
start a note on them. **Consequence: any playback path that reaches FluidSynth without
going through `SoundfontPlayer.NoteOn` will sound those keys.** Nothing does today.

---

## 6. The data model, as he ruled it (D135 and its amendment, 2026-08-10)

Questions Q1 to Q4 of the earlier draft are closed. What stands:

**A tuning asset is ONE thing holding BOTH Scala files.** `TuningAsset`
(`Models/Resources/Tunings/TuningAsset.cs`) carries a name, the scale file's text, the
keyboard mapping file's text where there is one, and the file names both came from.
His words: "they should be stored together for sure. They should be editable, but they
should be stored together." A composition can therefore never hold a scale and a
mapping that were never heard together.

**The stored form is the file TEXT, not a computed table of 128 pitches.** The parts
stay editable, and a table cannot be edited back into a scale. `BuildTuningTable()`
derives the pitches from the text whenever they are wanted. What this gives up is
stated in section 5 and tracked as a limitation: a future change to how the format is
read would change how an already-saved composition sounds.

**There is no separate reference-pitch control.** The frequency that anchors everything
is one of the keyboard mapping file's own values; that file is inside the asset and is
editable, so A = 415 instead of A = 440 is an edit to the asset.

**The library lives under System Assets, in its own Tunings lane.**
`TuningAssetRegistry` (`Services/TuningAssetRegistry.cs`) persists it to
`%LOCALAPPDATA%\Zylafaun\Tunings\GlobalTuningAssets.json`, in the same singleton shape
as `RhythmAssetRegistry`. Standard equal temperament is seeded as an ordinary entry —
a real Scala scale file read by the ordinary path, not a special case — so the lane is
never empty and the fallback tuning can also be chosen deliberately.

**The composition holds ONE tuning, embedded.** `Composition.Tuning` is a
`TuningAsset?`, copied from the library at the moment it was chosen, serialized into
the composition file as `Tuning`. Not per-channel, not a tree override, not a pointer.
Renaming, editing or deleting the library entry afterwards cannot reach a composition
already written. **Null means no tuning was ever chosen** — every composition saved
before 2026-08-10 — and sounds as standard equal temperament, which is what the synth
does with no tuning applied, so nothing about an older composition changes.

**The tuning stays changeable after initialization.** Changing it alters no note; only
what those notes sound like.

## 6b. The library that ships with the program, and why it is written here

Twenty tunings ship in `Resources/Tunings`, seeded into the Tunings lane the first time
each is seen: five equal divisions of the octave (12, 19, 24, 31, 53), Pythagorean and
three meantones (quarter-, third- and sixth-comma), six well temperaments
(Werckmeister III, Kirnberger II and III, Vallotti, Young, Kellner), three just
intonations (Ptolemy's intense diatonic, five-limit twelve-tone, harmonics 8–16),
Bohlen-Pierce, and one baroque-pitch entry that carries a keyboard mapping file putting
A at 415 Hz.

**They are written here rather than taken from an existing collection, and that was
forced by the licences.** He asked that the source be Creative Commons compatible and
expected it would be. It is not:

- The **Scala scale archive** (Huygens-Fokker, 5000+ files) states **no licence at
  all** — it is downloadable, which is not the same as a grant to redistribute. Its
  GitHub mirror states none either.
- The **Surge Synth Team's 182-file collection** states no terms in its own
  `Documentation.txt`. It sits inside a GPLv3 repository, and GPLv3 would in principle
  be compatible since Zylafaun is itself GPLv3 — but the files were "originally
  compiled as a learning device" from sources not named, so that grant may not have
  been the compilers' to give.
- No Creative-Commons-licensed collection of any size was found.

**What is shipped instead has no licence question, because it is not anyone's
expression.** Each file is generated from the definition of the temperament: a chain of
fifths tempered by a stated fraction of the syntonic or Pythagorean comma, or exact
whole-number ratios, or n equal divisions of an interval. Those are arithmetic and
published theory. The descriptions inside the files are written here.

**Each file is checked against its own definition** by
`Tests/Zylafaun.Tests/BuiltInTuningLibraryTests.cs` — quarter-comma meantone must have
pure major thirds, third-comma pure minor thirds, Pythagorean eleven pure fifths and
one wolf carrying the whole comma, each well temperament twelve usable fifths whose
narrowings sum to exactly the Pythagorean comma, Bohlen-Pierce a repeat at 3/1 and not
at 2/1. A mistyped digit fails the build rather than quietly mistuning a composition.

**Seeding rule.** The library records which shipped tunings it has already put in. A
tuning deleted stays deleted and one edited keeps its edit — the shipped file never
comes back over the top. A tuning added in a later version is not in that record yet,
so it does arrive.

**Anything else he wants is his own copy, imported.** The Scala archive and Surge's
collection can both be loaded through the import path, which redistributes nothing.

## 6c. The chant tunings, and what they cannot say

Six more entries, added on his instruction of 2026-08-10.

**Byzantine.** The Ecumenical Patriarchate's Musical Committee of 1881 divided the
octave into **72 moria**, replacing Chrysanthos' earlier 68. Each genus is a tetrachord
of 30 moria taken twice with a 12-morion disjunctive tone between: 30 + 12 + 30 = 72.

| Genus | Tetrachord, in moria | Degrees, in cents |
|---|---|---|
| Diatonic | 12–10–8 | 200, 366.67, 500, 700, 900, 1066.67, 1200 |
| Soft chromatic | 8–14–8 | 133.33, 366.67, 500, 700, 833.33, 1066.67, 1200 |
| Hard chromatic | 6–20–4 | 100, 433.33, 500, 700, 800, 1133.33, 1200 |
| Enharmonic | 12–12–6 | 200, 400, 500, 700, 900, 1100, 1200 |

Ni, Ga, Di and the octave stand in the same place in all four — the fixed degrees. Only
the two inside each tetrachord move. `72-tone equal temperament` also ships, being the
framework the moria are counted in; every degree of every genus is a whole number of its
steps.

**Gregorian.** `Gregorian gamut (Pythagorean)` is the medieval gamut's pitch content —
the seven diatonic degrees plus B flat (*b molle*) beside B natural (*b durum*), the one
alteration the system admits — tuned by pure fifths, which is what the monochord
divisions in the chant theorists give. Eight degrees, all exact ratios: 9/8, 81/64, 4/3,
3/2, 27/16, 16/9, 243/128, 2/1. B flat and B natural are an apotome apart, 2187/2048.

**Keyboard mappings.** Each Byzantine genus and the gamut put their degrees on the white
keys from middle C upward, with the other keys silent — B flat on the black key between
A and B in the gamut's case. Ni, and the gamut's C, are anchored at middle C rather than
at A, so swapping one genus for another moves the notes above the base and not the base
itself.

**Two published alternatives for Gregorian**, added 2026-08-10 so the chant side is not
a single hypothesis presented as fact:

- **`Gregorian gamut (just thirds)`** — the same eight degrees with 5-limit thirds and
  sixths. Walter Odington (*De speculatione musice*, before 1300) wrote that singers
  lean the ditone 81/64 toward 5/4 and the semiditone 32/27 toward 6/5; Marchetto of
  Padua (*Lucidarium*, 1318) wrote about singers' intonation rather than instruments'.
  It parts from the Pythagorean gamut by exactly a syntonic comma on E, A and B, and
  agrees with it everywhere fifths alone decide the note.
- **`Daseian scale (Musica enchiriadis)`**, 9th century — the tetrachord
  tone-semitone-tone repeated **from fifth to fifth**, four degrees to the period, so
  the scale does not repeat at the octave at all. Four keys up is a fifth; eight keys up
  is a ninth. B flat against B natural, F against F sharp, C against C sharp — each pair
  an octave plus an apotome (2187/2048) apart. The broken octave is the treatise's own.

**Marchetto's fifth-tones are not built.** Herlinger's reading of the 9:8 tone in five
equal parts is widely accepted, but the resulting semitones do not close at the octave;
any fixed scale from them would be a resolution invented here rather than Marchetto's.

**What these files cannot say — six simplifications, all reversible:**

1. A fixed tuning table cannot express Byzantine **attractions (έλξεις)**, nor a change
   of genus part-way through a mode. Each genus here is one unchanging scale.
2. All four genera are laid **from the same base key**. Conventionally the two chromatic
   genera are reckoned from Pa, not Ni.
3. The 1881 system is **one theory among several** — Chrysanthos' 68 divisions and
   Karas' system differ.
4. Gregorian chant has **no attested single tuning**. Pythagorean describes the
   theorists' monochord, not anyone's singing; Solesmes prescribes none.
5. Chant has **no fixed pitch standard**; middle C at A=440 is a convenience.
6. The gamut holds **eight pitches**; later musica ficta alterations are not in it.

## 6a. Still open — the two surfaces

**Playback sounds a composition's tuning since 2026-12-15 (D580)**: `SoundfontPlayer.SoundInTuning`,
asked by the piano roll's view model whenever what it shows changes. A melody asset carries a
tuning of its own (`MelodyAsset.Tuning`). What follows is still open.

**S1. The tuning asset's editor.** `TuningAsset.EditorKey` is `"Tuning"` and no factory
is registered for it yet, so the Assets panel's Edit button is correctly disabled for a
tuning. What that editor shows and how it edits two files in one asset is his to
decide.

**S2. Where the choice sits in the Composition Initialization window.** That window's
existing sections are drop bars: Idiom/Style Definition, Composition Attributes Create,
Voice / Surface Channel Creation, Voice / Surface Channel Initialization. Whether the
tuning takes a drop bar of its own or a row inside an existing one is his to decide.

**S3, carried over from the earlier draft and still unanswered because it is not
urgent:** should the one-cent flattening in section 5(a) be corrected with a per-note
pitch bend layered on the tuning? Tracked as ISS-144.

---

## 7. Running the audition

```
dotnet build "Tools\ScalaTuningAudition\ScalaTuningAudition.csproj"
Tools\ScalaTuningAudition\bin\Debug\net10.0-windows7.0\ScalaTuningAudition.exe --silent
```

With no `--scl` it uses a built-in quarter-comma meantone. `--silent` measures without
playing; leave it off to hear the scale in the tuning and then again in equal
temperament for comparison. `--scl PATH` and `--kbm PATH` point it at real files;
`--keys`, `--program`, `--soundfont`, `--tolerance-cents` and `--note-ms` are the rest.

**No Scala files are shipped with the repo.** The harness's built-in scale is enough to
prove the path; real `.scl`/`.kbm` files are the user's to supply, and third-party
tuning archives are not imported here without his say-so.

**On FreePats.** FreePats' General MIDI set is licensed GPLv3-or-later with an
exception, with GPL-compatible component licenses, and it needs no special handling —
it is an ordinary SF2 and any of this works with it the moment it is passed as
`--soundfont` or set as the app's soundfont. It is **not** committed: CLAUDE.md keeps
large audio out of git, and nothing here changes that.
