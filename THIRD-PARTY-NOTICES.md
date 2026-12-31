# Third-party notices

Zylafaun itself is distributed under the GNU General Public License version 3
(`LICENSE.txt`). The files below are other people's work, redistributed inside this
repository under their own terms. Each of those terms requires that the credit below
travels with the files.

**The canonical, user-facing list is inside the program: `About ▸ Acknowledgments` and
`About ▸ Licence`** (his ruling 2026-08-14 — "licences and acknowledgements should all be
in the main app menu About options sub menus"). Those dialogs are what a user of Zylafaun
reads, and they are kept complete first. This file is the repository-side copy, for
someone reading the source rather than running the program; when the two disagree, the
dialogs are right and this file is stale.

**Two licence statements in the dialog were WRONG and were corrected on 2026-08-14**, both
verified against the licence files inside the NuGet packages themselves: NAudio was listed
as Ms-PL and is in fact **MIT** (Copyright 2020 Mark Heath); AvalonDock was listed as MIT
and is in fact **Ms-PL**. They had been transposed.

---

## Aeolus Open Diapason 8.sf2 and Aeolus Open Diapason 4.sf2

`SoundFonts/Aeolus Open Diapason 8.sf2`, `SoundFonts/Aeolus Open Diapason 4.sf2` — the two files
carry the same notice in their INFO blocks (read 2026-11-12); the entry below covers both.

- **Title:** Aeolus Soundfont
- **Author:** Strix Soundfont Team
- **Copyright:** Copyright 2020 Strix
- **Derived from:** the *Aeolus* virtual pipe organ software by Fons Adriaensen and
  Hans Fugal
- **Licence:** GNU General Public License version 3, with the following exception
  stated by the author inside the file:

  > As a special exception, if you create a composition which uses these sounds, and
  > mix these sounds or unaltered portions of these sounds into the composition, these
  > sounds do not by themselves cause the entire composition as a whole to be covered
  > by the GNU General Public License. This exception does not however invalidate any
  > other reasons why the composition might be covered by the GNU General Public
  > License.

The full notice is carried in the file's own INFO block and can be read with any
SoundFont editor. GPLv3 is the licence this project already uses, so redistributing
the file here is consistent with it. The exception matters to *users* of the program:
music they compose with these sounds is not dragged under the GPL by the sounds.

---

## Impulse responses — none shipped

No impulse responses are shipped; the convolution reverb uses its built-in synthetic stone
room, this project's own code. Six recorded rooms were removed on 2026-11-12, before the
repository was made public (his word: "all the impulse response files can be just taken
out. We'll just stick with the simple reverb"): two by Fokke van Saane, distributed only as
"freeware" with no licence to redistribute, and four from OpenAIR (York Minster, St Albans
Lady Chapel, St Andrew's Church, Hamilton Mausoleum), whose contributors choose each room's
licence on the room's own page. Those pages could not be read that day (the site's
security certificate had expired); only the Hamilton Mausoleum's CC BY 4.0 was seen, in a
search engine's copy. A user may still drop rooms of their own into `ImpulseResponses\`.

---

## SCAMP — the rhythm quantizer

`Services/Midi/Quantization/BeatQuantizer.cs`

- **Title:** SCAMP (Suite for Computer-Assisted Music in Python)
- **Author:** Marc Evanstein
- **Copyright:** Copyright © 2020 Marc Evanstein
- **Source:** https://github.com/MarcTheSpark/scamp — `src/scamp/quantization.py`, with
  helper functions from `src/scamp/utilities.py` and default values from
  `src/scamp/settings.py`
- **Licence:** GNU General Public License version 3 or later (stated in each file's header)

The file is a C# **translation** of the Python original, made 2026-10-04 (ruling D327),
not a copy. Its header says what was translated and what was left out. GPL version 3 is
the licence this project already uses, and "or later" places no tie on a future move.

## alphaTab — the staff-notation renderer

`AlphaTab.dll`, `AlphaTab.Windows.dll`, `AlphaSkia.dll`, `AlphaSkia.Native.Windows.dll` and
`runtimes\win-*\native\libalphaskia.dll` beside `Zylafaun.exe` — the NuGet packages `AlphaTab`
and `AlphaTab.Windows` 1.8.3 and, pulled in by them, `AlphaSkia` and `AlphaSkia.Native.Windows`
3.4.135, all restored at build time rather than stored in the repository.
`Views/Controls/AlphaTabEngineHost.cs` and `Services/Notation/CompositionToAlphaTab.cs` are
this project's own code, calling alphaTab's public API from outside.

- **Title:** alphaTab
- **Author:** Daniel Kuschny and contributors
- **Copyright:** Copyright © 2025, Daniel Kuschny and Contributors (from the packages' own
  `.nuspec` metadata)
- **Source:** https://github.com/CoderLine/alphaTab
- **Licence:** Mozilla Public License 2.0 — text in `lib/alphaTab/LICENSE-MPL-2.0.txt`

- **Title:** alphaSkia — alphaTab's drawing backend
- **Author:** Daniel Kuschny
- **Copyright:** Copyright (c) 2023, Daniel Kuschny (its LICENSE file; the `.nuspec` says 2025)
- **Source:** https://github.com/CoderLine/alphaSkia
- **Licence:** BSD 3-Clause — text in `lib/alphaTab/LICENSE-alphaSkia-BSD-3-Clause.txt`, which
  also carries the notices of the libraries compiled into it: Google's Skia (BSD 3-Clause,
  Copyright (c) 2011 Google Inc.) and HarfBuzz (MIT, many holders)

`lib/alphaTab/README-LICENCE.md` ties the packages to those texts; the whole folder is copied
into the built program.

The packages are shipped as obtained. Nothing in them is modified, so the MPL's duty to
share altered files under the same licence never arises, and the MPL lets the rest of the
program stay under its own licence as a "Larger Work"; the BSD and MIT terms ask only that
their notices travel with the binaries, which the shipped texts do. No licence here asks for
a credit on the rendered staves, and alphaTab draws none — checked 2026-10-24, when his
question about missing credits under the staves led to this entry. alphaTab credited in
`About ▸ Acknowledgments` since 2026-07-17; the licence link, alphaSkia, and the shipped
texts were added 2026-10-24.

## nfluidsynth — the .NET binding for FluidSynth

The NuGet package `nfluidsynth` 0.3.1, restored at build time rather than stored in the
repository; it binds the FluidSynth library (LGPL v2.1, its own entry under "Still
outstanding" below and in `lib\FluidSynth\`).

- **Author:** Atsushi Eno
- **Copyright:** Copyright (c) 2014 Atsushi Eno
- **Source:** https://github.com/atsushieno/nfluidsynth
- **Licence:** MIT — text in `lib/nfluidsynth/LICENSE-MIT.txt`, copied beside the binaries

**Corrected 2026-11-12.** The About box had long listed the binding as LGPL v2.1, confusing it
with the library it binds; the package carries no licence file and its nuspec points at the
repository's LICENSE, which was read that day: MIT. The MIT licence asks only that its notice
travel with copies, which the shipped text does.

## CLAP — the plug-in interface

The definitions by which Zylafaun loads CLAP plug-ins, compiled into `lib/ClapHost/ZyClapHost.dll`;
their sources stand in `native/ClapHost/third_party`. No plug-in is part of Zylafaun.

- **Copyright:** Copyright (c) 2021 Alexandre BIQUE
- **Source:** https://github.com/free-audio/clap, release 1.2.10
- **Licence:** MIT — text in `lib/ClapHost/LICENSE-CLAP.txt`, copied beside the binaries

This entry had been missing since August 2026 and was added on 2026-12-30.

---

## NAudio.Vst3 — VST3 plugin hosting

The NuGet package `NAudio.Vst3` 3.3.0, restored at build time rather than stored in the
repository. It loads a VST3 instrument plugin of the user's own for the Plugin playback
output (ruling D611, 2026-12-30). No plugin is shipped with Zylafaun.

- **Author:** Mark Heath and contributors
- **Copyright:** © Mark Heath 2026
- **Source:** https://github.com/naudio/NAudio
- **Licence:** MIT, as the package's own nuspec and README state (read 2026-12-30)

The package is written in C# against the VST 3 interfaces, which Steinberg gives under the
MIT licence since version 3.8 (October 2025). VST is a registered trademark of Steinberg
Media Technologies GmbH; Zylafaun is an independent host and is not affiliated with or
endorsed by Steinberg.

---

# Sources measured, but not redistributed

Nothing in this section is carried in the repository. These are other people's work that
this project has **read and measured**, with the measurements published and the files
themselves deliberately kept out. The credit below is given because the work would not
exist without them; where a licence asks for it, the licence is named.

## The Palestrina corpus

`Tools\PalestrinaCorpus\Corpus\Palestrina_Curated_MIDI\` — 37 MIDI files, gitignored.

- **Source:** learnchoralmusic.co.uk, whose transcriptions of five Palestrina Masses and
  *Sicut cervus / Sitivit anima mea* are the material every measured number in
  `Design, etc\PALESTRINA_CORPUS_HEURISTICS.md` rests on — the cadence, dissonance,
  melodic, rhythmic, textural, positional and diminished-triad findings alike.
- **What this project does with them:** counts things. The measurements are committed;
  the files are not, and must not be. `Tools\PalestrinaCorpus\README.md` states the
  position in full, and `.gitignore` enforces it.
- **Their terms were READ off the site's own FAQ on 2026-10-04**
  (`learnchoralmusic.co.uk/FAQ.html`, "Are there any 'Terms of use' for your Midi Files?").
  The answer, verbatim: "Not really, no - they are there to be freely used by anyone for
  anything ... though I rather hope that if that use is other than personal - if, say, you're
  making CDs or copying the Files to your own (Choir's) website - then you'll give me and my
  Site a good plug, identifying the latter by its Home Page address -
  http://www.learnchoralmusic.co.uk And if you manage to make money out of your use of my
  Files, congratulations (if you make a lot of money then my cut's 20%)!" The site owner signs
  himself John and publishes no surname.
- **What that does and does not settle.** It is an informal statement on a FAQ page, not a
  formal licence, and it can change; it is recorded here as read on that date. It asks for a
  credit naming the site by its home page address, which `About ▸ Acknowledgments` already
  gives. The measure-only, redistribute-nothing position above was adopted as the cautious
  default before the terms were read, and stands until he rules otherwise. No letter has ever
  been sent to this site (his word, 2026-10-04).

## The Humdrum kern Palestrina Masses corpus

Encoded by **John Miller**, converted to Humdrum by **Bret Aarden**. Distributed inside
music21 as `music21/corpus/palestrina`, and long hosted on **kernScores** at CCARH, Stanford
(Craig Stuart Sapp). Nothing from it is in this repository.

- **Its terms are read (recovered 2026-10-20).** Every file states
  `!!!YEM: This file must be accompanied by the licensing agreement` and gives the address
  `music-cog.ohio-state.edu/HumdrumDatabases/Palestrina/license.txt`, which has been dead for
  years. The agreement survives in the Internet Archive, captured March 2005 from a second
  hostname of the same laboratory:
  `csml.som.ohio-state.edu/HumdrumDatabases/classical/Renaissance/Palestrina/license.txt`.
  A copy, with the archived address and capture timestamp, is kept in the Palestrina worktree
  under `Tools\PalestrinaCorpus\GatheredSourceMaterial\ArchivedLicence-2005\` (`license.txt`,
  `PROVENANCE.md`, and Bret Aarden's README of 15 February 2004).
- **What it says:** an agreement between John Miller and "the individual using the data";
  download **for non-commercial purposes only**, with no further written agreement and no
  royalties; written agreements required to load it on a network, to distribute the data or
  any subset "in any derivative format", to include it in or beside a commercial software
  release, or to use third-party-edited materials "for purposes other than individual
  consultation"; redistribution and network loading NOT authorised; copyright notices to be
  preserved in stored files and displayed in applications and printouts; publications using
  the materials to acknowledge John Miller.
- **What this project intends with it:** measure, publish the numbers, redistribute nothing —
  the same position taken with the learnchoralmusic MIDI above. Against the recovered terms
  that is individual, non-commercial, non-redistributing use, with an acknowledgment owed to
  John Miller wherever the numbers are published.
- **History, for the record.** Between 2026-08-19 and 2026-10-20 letters asking where the
  agreement had gone went to Michael Scott Asato Cuthbert of music21 (replied 2026-08-20:
  cannot help, no contact with Miller since about 2008), David Huron (sent 2026-09-05 — he had
  died 2025-06-05), Craig Stuart Sapp of CCARH (2026-10-04, no reply) and Seymour Shlien of
  abcMIDI (2026-10-20, asking how to reach Miller). The search was stood down on his word the
  day the agreement was found and the letter drafts were deleted; a reply from Shlien, if one
  comes, is courtesy only. Tracked as ISS-161.

## Nicolas Sceaux's editions of Lully

Eleven stage works by Jean-Baptiste Lully (1632 to 1687), edited and set with LilyPond by
**Nicolas Sceaux**. The values of Lully's Style were measured in them. No file of the editions
is in this repository or in the program.

| Work | Licence the edition names | Where |
|---|---|---|
| Alceste, Atys, Isis, Psyché, Armide | CC BY-SA 4.0 (a `LICENSE` file in each) | gitlab.com/nsceaux |
| L'Amour malade, Les Plaisirs de l'île enchantée, Le Bourgeois gentilhomme, Le Triomphe de l'Amour | CC BY-SA 4.0 (the line printed at the foot of the score, from `common/common.ily`) | github.com/nsceaux/nenuvar |
| Phaéton | CC BY-SA 4.0 at the foot of the score, CC BY 3.0 in its preface | github.com/nsceaux/nenuvar |
| La Revente des habits | CC BY 3.0 | github.com/nsceaux/nenuvar |

- **Licence texts:** https://creativecommons.org/licenses/by-sa/4.0/ and
  https://creativecommons.org/licenses/by/3.0/
- **What was made from them:** counts and weights (`Services/Generators/Lully/`), and 57
  successions of four measures of chords, taken from three chaconnes and the passacaille of
  Armide. The music is Lully's and long out of copyright.
- **Fitting it to this project's licence:** Creative Commons lists the GNU General Public
  License version 3 as compatible with CC BY-SA 4.0, so what is adapted from these editions may
  be distributed under Zylafaun's own licence, with this credit. Whether counts are an
  adaptation at all is not decided here. This is a reading, not legal advice.
- **Richard Civiol** wrote the three inner parts of most pieces of La Revente des habits
  (CC BY 2.5). They were not measured: only the one air whose five parts stand in the
  manuscript was counted.
- The licences were read in the score files on 2026-12-30.

## Written scholarship

Sources gathered under `Tools\PalestrinaCorpus\GatheredSourceMaterial\` (gitignored) are
read and distilled into the design documents. As of 2026-08-14 the only one held is a
reconstruction of John R. Hanson's 1983 *Enumeration of Dissonance in the Masses of
Palestrina*, and nothing has yet been built from it. Findings taken from written
scholarship are to be attributed where they are used, by ordinary citation, as they are
used.

---

# Still outstanding

The 2026-08-14 sweep found eleven items missing from the credits. Nine are now named in
`About ▸ Acknowledgments`, with the licence and version of each native library read
directly out of the shipped binary's own version resource rather than assumed:

- FluidSynth 2.6.4, "Copyright (C) 2003-2026 Peter Hanappe and others. Licensed under the
  terms of the LGPL v2.1" — read from `libfluidsynth-3.dll` (2.5.1 until 2026-12-27)
- libsndfile 1.2.2, "Copyright (C) 1999-2012, Licensed LGPL" — read from `sndfile.dll`
- SDL 3.2.10, "Copyright (C) 2025 Sam Lantinga", zlib licence — read from `SDL3.dll`
- the Aeolus soundfont and the four OpenAIR impulse responses, moved into the dialog from
  this file so the user sees them
- the SVG Repo clef icons
- learnchoralmusic.co.uk, under a new heading "Corpora Measured, Not Bundled"

**The LGPL texts are now in place (2026-08-14).** `lib\FluidSynth\` holds the LGPL v2.1
text from gnu.org, SDL's zlib licence text from the SDL repository, and
`README-LICENCES.md` tying each binary to its licence with the version and copyright line
read out of that binary's own version resource. That file also records where each
library's source can be obtained and notes that the DLLs are dynamically loaded and
unmodified, which is what satisfies the LGPL's relinking condition. Done ahead of need, so
that sharing the repository with one person — which counts as conveying — is not blocked
on it.

**The licence texts now reach the built program too (2026-10-24).** Until this date the
build copied only the DLLs out of `lib\FluidSynth\`; the LGPL and zlib texts and the README
stayed in the repository while the dialog said they shipped beside the binaries.
`Zylafaun.csproj` now copies the `.txt` and `.md` files of `lib\FluidSynth\`, and of the new
`lib\alphaTab\` folder (the MPL 2.0 text for alphaTab — see its section above), into the
output alongside the binaries.

**The two things that remained were settled on 2026-11-12:**

1. **`nfluidsynth`'s own licence** was read: MIT, not LGPL (see its section above); the
   dialog is corrected and the text ships with the binaries.
2. **The two SVG Repo clef icons** (`Assets/Icons/bass-clef-svgrepo-com.svg`,
   `treble-clef-svgrepo-com.svg`; SVG Repo's terms differ from one icon to the next, and
   its site refused the check that day) are not needed: his word, they are to be replaced
   by Unicode characters (ISS-258). Until that is done they stay private.

Also unresolved, and larger than a notices question — see the git history for the sweep
commit: **`Unicode_Music_Glyphs.png`** may be a Unicode Inc. chart image and its terms are
unchecked, and **CC BY-NC-SA is incompatible with GPLv3**, which matters because the Cantus
Index corpus is compiled into the program by `Generated\Cantus\GeneratedCantusMelodyCorpus.cs`.
That combination is not distributable as a GPLv3 work. The established remedy in this
project is the one already used for the Palestrina MIDI and the large soundfonts: ship the
program without the corpus and let it be fetched. That is his decision, not a session's.

**BOTH LETTERS SENT 2026-08-19. One answered, one awaited.** To Cantus Index, asking for
CC BY-SA 4.0 in place of CC BY-NC-SA — to Debra Lacoste (Project Manager), copying Jennifer
Bain (Project Director, Dalhousie, where the SSHRC/DACT grant sits); Jan Kolacek, the founder
and developer, publishes no address anywhere, so the letter names him in its closing line. **No
reply by 2026-10-04, and on that date he ruled the answer is assumed to be NO (D322).** And about the Palestrina kern corpus, asking where the licensing agreement went — that search
ended 2026-10-20 when the agreement itself was recovered; the letters are listed in the kern
corpus entry above.
**A correction worth keeping, because it nearly became a false premise.** This file, D173, D176
and ISS-161 all recorded both letters as sent on 2026-08-15. They had not been. Both were sent on 2026-08-19, after the addresses were verified. No session has ever had the means to send
mail; a record that a letter went out may be written only on his word that he sent it.

He ruled that work proceeds in the meantime as though both are answered yes (D176). **That
assumption is a working position, not a finding** — nothing here may be published or
distributed on the strength of it, and every entry above that says "unverified" still says so
for a reason.
**For Cantus Index that position was REVERSED on 2026-10-04 (D322):** his words, "we have to
assume they won't and that the answer is no. We are proceeding on that assumption." The
corpus stays CC BY-NC-SA, so under D173 it must come out of the compiled binary before
anything is distributed; it is still compiled in today, tracked as ISS-235. The route out is
the chant generator's rebuild, which relies only on analysis of the corpus, so the repository
will not include the corpus itself (his word, same day). **The kern corpus question closed
on 2026-10-20: the agreement itself was recovered from the Internet Archive** (kern corpus
entry above). D176's working assumption is no longer needed for the kern corpus — the terms
are known — and the letter campaign was stood down on his word that day.
A wrong licence claim is worse than a visible gap. Read the licence before writing it here
or in the dialog — the NAudio and AvalonDock transposition above is exactly what happens
otherwise.

**Removed rather than credited (2026-08-14):** seven MIDI sequences of Dunstable and
Dufay under `Zy MIDI Resources\`, untracked because their own metadata names sequencers
who assert copyright (S. Takahata; "COPYRIGHT (C) 1998 Chiaki Ikenoue") and no permission
is recorded. The program never referenced them. They remain in git history in commit
c17de6b of 2026-05-17; removing them from history is a separate decision, and is required
before publication unless permission is obtained.
