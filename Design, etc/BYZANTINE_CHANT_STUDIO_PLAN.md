# Byzantine Chant Studio: plan

Written 2026-12-14 for his order: "Develop a plan to create a Byzantine chant studio comparable in capability to the Diatonic Modal Chant Studio. To the extent that the user interface can have meaningful analogs to the Gregorian Chant Studio interface, implement the Byzantine Chant Studio that way."

Reference: `Design, etc\Byzantia\Zylaphon_ByzantineChant_master` (the research package of 14 December 2026).

Nothing is built yet. This is the plan only.

## 1. What the reference package gives us

- **A formula library.** It holds 7,010 formulas from St Anthony's Monastery collection *Byzantine Music Formulae* (2010). The file is `ByzantineDigitization_Phase3\ExperimentalFormulaLibrary.jsonl`. Byzantine chant is built from such stock formulas (*theseis*), as the Gregorian studio builds from words and cells. Each formula carries:
  - its notes, as steps above or below the mode's final;
  - its durations, in beats (*chronoi*);
  - its syllables, and which of them are accented (a pattern such as `0100`);
  - the pitch it starts from and the pitch it ends on. Two formulas join only where the first one's last pitch is the second one's starting pitch.
  - its tuning in *moria*, where the octave has 72 moria. This is given for 6,291 of the formulas.
  - the heading of the book section it came from. The heading says what the formula does, for example "Medial Cadences on Di", "Final Cadences", "Medial Formulae Pa - Ke" or "Accented on Second to Last Syllable".
- **All eight modes** of the Byzantine system, and four kinds of chant:
  - heirmologic: short, mostly one note to a syllable;
  - sticheraric: somewhat more ornate;
  - papadic: slow and melismatic;
  - verses.
- **One worked grammar, for the First Mode sticheraric chant only.** It plans the cadence pitches phrase by phrase and closes on the final through a set pair of formulas. It reproduces seven of the book's eight workshop phrases exactly.
- **What is missing:**
  - No complete chants, so the package gives no measured frequencies. Counting formulas in the book is not the same as counting what chanters sing, and the package says so many times.
  - No interpretation of the signs that change the scale part-way through a chant (*phthorai*). Seven trial cases are kept apart from the library.
  - No contextual pitch bending of single notes (*elxis*, attraction).
  - No scored orthography (the rules for writing the neumes).
- **Private material.** The right to redistribute the book's formulas, or data derived from them, is not established. The package asks that it be kept private.

## 2. What Zylafaun already has for it

- **The studio window already reserves the place.** At the top left of the Diatonic Modal Monophony Studio sit two small switches, "Gregorian" (lit) and "Byzantine" (grey). They come from his ruling of 16 July 2026: the studio will hold two virtually identical tradition editors, and the drone (*ison*) belongs to the Byzantine one. The window's own comments say where the Byzantine panel goes.
- **The renaming is already ruled.** His parked decision of 14 July 2026 says: if the chromatic Byzantine modes are ever wanted, the studio becomes the "Modal Monophony Studio", with the traditions inside it, and this is not to be argued again. The library includes the chromatic and enharmonic modes, so this plan takes that path.
- **Four Byzantine tunings already ship:** diatonic, soft chromatic, hard chromatic and enharmonic, on the 1881 Patriarchate committee's 72-moria octave. Each puts its degrees on the white keys.
  - Simplification: all four are laid from Ni (C).
  - The library reckons the chromatic and enharmonic scales from other degrees: soft chromatic from Di, hard chromatic from Pa, enharmonic from Ga. The plan builds the tunings the library's way (section 5, stage 3).
- **Byzantine chant is not yet represented elsewhere.** The key-signature marker does not yet know a Byzantine *martyria* (the modal sign). A fixed tuning table cannot bend a single note by context (*elxis*); this is recorded in the issues file.

## 3. The one real difference from the Gregorian studio

The Gregorian studio makes its melody note by note. The Walker steps, the Profile draws shapes, and both are fitted to measured Gregorian statistics.

A Byzantine chant is *assembled*: each phrase is a chain of recorded formulas that join exactly and fit the phrase's accent pattern, ending on a planned cadence pitch. So:

- the controls that shape a note-walk (Walker knobs, degree weights, direction bias, registral bias) have no true counterpart;
- the controls that choose *which formulas may be used*, and *where the cadences fall*, take their place.

Everything else (the structure, saving, seeds, locks, regeneration, the composition tree) carries over.

## 4. The interface: Gregorian control and its Byzantine counterpart

Placement follows the existing window, top to bottom. "Same" means the existing control is reused unchanged.

### The window

| Gregorian | Byzantine |
|---|---|
| Tradition switches, top left, Byzantine grey | Byzantine becomes selectable. It shows a Byzantine panel in the same place as the Gregorian panel. |
| Window title "Diatonic Modal Monophony Studio" | "Modal Monophony Studio" (his July ruling) |

### Resource storage row, at the top of the panel

| Gregorian | Byzantine |
|---|---|
| Configuration name, seed box with its randomize button | Same |
| Reset/Clear, Local/System/Both choice | Same |
| Save Asset, Export Melody As Asset | Same. The asset is marked as made by the Byzantine generator. |

### "Mode & Mode Framework" bar

The lane at the top of this bar:

| Gregorian | Byzantine |
|---|---|
| Mode drop-down (modes 1 to 8) | Mode drop-down with the eight Byzantine modes: First, Second, Third, Fourth, Plagal First, Plagal Second, Grave, Plagal Fourth |
| (none) | New drop-down **Chant kind**: Heirmologic, Sticheraric, Papadic or Verses. It lists only the kinds the library holds for that mode. |
| (none) | New drop-down **Final**, the mode's form. It names the final and the scale, for example "Vou, diatonic (Legetos)" or "Di, soft chromatic". About half the library's formulas come in two versions on different finals, so a final must be chosen, as the package requires. The conventional final is chosen at start. |
| Rhythm drop-down (Pseudo-metric, Free Metric, Solesmes, Semiological) | No counterpart. The formulas carry their own beats. In its place, a **Beat length** box in milliseconds, as the Gregorian recipe holds its crotchet length. |
| Time signature | None. The chant is unbarred, as the Gregorian free rhythm is. |
| Tool menu: Reset Defaults, Customize Octoechos, Select Customized Mode, Create New Mode | Reset Defaults and Show Octoechos. Customized Byzantine modes come later. |

The pane under the lane, one tab per Gregorian tab:

| Gregorian tab | Byzantine tab |
|---|---|
| Basic Properties | **Basic Properties.** The final with its martyria name, the scale with its steps in moria, and the range the mode's formulas span. Read from the library; read-only at first. |
| Degree Preference | No counterpart: nothing is walked. The participating tones of the mode are shown on Basic Properties instead. |
| Direction Bias | No counterpart. |
| Final Approach Set | **Final Cadences.** The library's final cadences and ending formulas for this mode and kind, each with a box to allow or exclude it. |
| Mediation Cadence Set | **Medial Cadences.** The library's medial cadences, grouped by the pitch they cadence on, each with a box to allow or exclude it. |
| Openings | **Openings.** The formulas the book marks as opening formulas, with the same allow-or-exclude boxes. Only a few are marked, so this tab starts small. |
| Cells | **Formulas.** The whole library for this mode and kind, in sets by book section (the counterpart of cell sets by target). It shows each formula's notes, beats, accent pattern and book page, and a button to hear it. |
| Walker | **Assembler.** The settings of the formula search: <ul><li>most formulas in one phrase (3 at start, as in the package);</li><li>accent matching, strict or as the book's workshop allows (an accented syllable may take an unaccented place, never the reverse);</li><li>how soon the same formula may come again;</li><li>Reset All to Defaults.</li></ul> |
| Profile | No counterpart at first. |
| Experimental | **Experimental.** Switches for the speculative parts, each off at start: <ul><li>the seven trial scale changes;</li><li>the shipped tunings' "all from Ni" layout;</li><li>allow formulas that the package flags as needing review.</li></ul> |

### "Form" bar: the structure

| Gregorian | Byzantine |
|---|---|
| Structural timeline, with levels suite > unit > phrase > word | **Same control and levels**, read the Byzantine way: <ul><li>a unit is one chant (a heirmos, a sticheron);</li><li>a phrase ends on a planned cadence pitch;</li><li>a word is one formula of the phrase.</li></ul> A Gregorian word and a Byzantine formula are both note groups that carry syllables and an accent, so locking and regenerating work the same way. |
| Generate All, 3-D Navigator button | Same |
| Right-click: Load Default Phrases | Loads the cadence plan for the mode and kind. For First Mode sticheraric this is the book's workshop plan: Pa, Ga, Ga, Pa, Ga, Pa, Pa, ending on Pa. Other modes get a plan built from the cadence pitches their book sections name. |
| Right-click: Auto Complete, Delete, Add Repeat, Properties | Same |
| Right-click: Add/Remove Mora Voci, Contrafactum | No counterpart at first. |
| Suite properties: the Arsis/Thesis and Arsis Shape sliders | No counterpart. |
| Suite properties: Rest Lengths, Dynamics | Same (the rests between phrases, and the dynamics). |
| Unit properties: Mode, Duration, Lock | Same, with the Byzantine mode. |
| Unit properties: Ornamentation, Morphology, walk dials, Realization Vector, Cento Ref | No counterpart. |
| Phrase properties: Phrase Type, Mode, Duration | **Cadence** (medial, semi-final or final) and **Cadence pitch** (only the pitches the library cadences on in this mode). Also an **Accent pattern** box, for example `0100101`: one figure a syllable, 1 for an accented syllable. |
| Word editor: pitch list, Lock, Regenerate | **Formula editor**: the formula's notes, its book page and section, Lock, and Regenerate (another formula with the same join and accents). |

### "Extrema Map" bar

The highest and lowest note of each phrase, read-only, as now. This comes in a later stage.

### New bar: "Ison"

The drone. This is the one Byzantine control with no Gregorian counterpart; his July ruling put it here. Choices:

- **Off.**
- **Hold the final** (on at start).
- **Follow the cadences**: the drone moves to each phrase's cadence pitch. This is a hypothesis from the research and is labelled as such in its tip card.

The drone sounds in a second channel. By his earlier ruling, a drone under a chant leaves the chant a solo.

### Text and syllables

The Gregorian studio has no text entry: its syllables and accents come from its statistics. The Byzantine counterpart:

- At start, each phrase's accent pattern is drawn from the patterns the library's formulas actually carry.
- It can be typed into the phrase's Accent pattern box.

Entering real words that are split and accented by the program is a later step, and his call.

## 5. Stages of the build

Each stage ends with something he can check. The first sound comes at the end of stage 2, as listening files in ZyComps, before any window work.

**Stage 0: the thread.**

- New folder `E:\ZylaphonX\Branches\Zylafaun-byzantine` on a new branch `wip/byzantine-chant-studio`, with a card BYZANTINE, set up by the usual seven steps.
- The research package stays out of git, for its private status. This is done by an entry in the ignore list for `Design, etc/Byzantia/`. Today the folder is not yet in git in the main folder.
- The program reads the library from that folder. It is never copied into `Resources`, and it never reaches the public copy.

**Stage 1: the library reader.**

- Read the 7,010 formulas.
- Leave out the three formulas the package quarantines and the formulas inside phthora sections.
- Turn each book heading into a function: opening, medial cadence on a given pitch, formula from one pitch to another, final cadence, accent position, bridge, or the old slow sticheraric formulas.
- Build the catalogue of modes, kinds and finals.
- Tests check the package's own counts.

**Stage 2: the phrase assembler**, the generator itself. This widens the package's First Mode grammar to all eight modes, using the book's headings. Given a phrase's accent pattern, its starting pitch and its cadence pitch, it searches for chains of formulas that:

- join exactly;
- fit the accents;
- end on the cadence pitch, through a cadence formula of the right kind;
- close the chant through the book's final formulas.

The same seed always gives the same chant.

- **Test:** in "first path found" order it must reproduce the package's seven workshop phrases and its closing test note for note.
- **Then:** one listening chant per mode in ZyComps, with a guide.

**Stage 3: sound in moria.**

- Each mode's tuning is built from the library's own scale (diatonic from Ni, soft chromatic from Di, hard chromatic from Pa, enharmonic from Ga), on the white keys.
- The chant's notes are written on the white keys, Ni = C, Pa = D, and so on.
- The tuning is put on the composition, so the piano roll plays the chant in moria.

**Stage 4: the window.**

- Enable the Byzantine switch.
- Build the Byzantine panel and its bars, in the order of section 4.
- Rename the window.

First step of this stage: measure how tightly the structural timeline is bound to the Gregorian generator. If it cannot carry Byzantine phrases cleanly, a trimmed copy with the levels chant > phrase > formula takes its place, and he is told.

**Stage 5: the ison.** The bar and the second channel.

**Stage 6: help and checks.**

- A short tip card on every control.
- The step-by-step help page for the Byzantine panel.
- The checks for him, given in groups in the chat.

## 6. Left for later (not in this plan)

- **Scale changes inside a chant** (phthorai). The package has only seven conditional trials.
- **Attraction (elxis).** A fixed tuning table cannot hold it.
- **Byzantine neume notation** on the staff, and the martyria as a key-signature kind.
- **Measured statistics.** Today choices among fitting formulas are drawn evenly, because the book's counts are not frequencies. Measured statistics need a corpus of complete chants. The nearest is the 384 heirmoi of Polykarpidis and others (2022); getting it is a separate step.
- **Typed text**, split into syllables with its accents found.
- **Customized Byzantine modes.**

## 7. Choices this plan takes, his to overturn

1. **Where it lives.** OVERTURNED 2026-12-15 (ruling D580): the Byzantine studio is a window of its own, opened from the main menu, and the switches are gone. As first written: the Byzantine studio is the Byzantine side of the existing window, behind the grey switch, with the window renamed "Modal Monophony Studio". This follows his rulings of 14 and 16 July 2026.
2. **Formulas are the "words" of the structure,** so locking and regenerating work as in the Gregorian studio.
3. **A phrase with more syllables than any formula chain covers.**
   - On at start: a switch "Recite leading syllables" sings the extra opening syllables on the pitch the phrase starts from. The book's workshop does this ("supply compatible filler"), though the package did not automate it.
   - Off: such a phrase is redrawn with another accent pattern.
4. **The tunings are built the library's way** (section 5, stage 3), not from the shipped "all from Ni" files. The shipped files stay as they are.
5. **The ison is on at start, holding the final.**
6. **The library is read from the research folder and kept out of git** until its rights are clear.

## 8. Review of 2026-12-14, and what it changed

The plan was reviewed against the library's contents and the program before building, at his order ("review the plan, and if you approve build the first three steps"). The plan stands. Six points changed:

1. **Where the library is read from.** Not the research folder: files outside git do not exist in a thread folder. The library stands in `E:\ZylaphonX\Corpora\Byzantine`, outside every tree, beside the Cantus folder, found through the environment variable `ZYLAFAUN_BYZANTINE_LIBRARY`. Unlike the Cantus corpus, the RUNNING program must read it, because the formulas are the generator. Where the folder is absent, the Byzantine side is not available.
2. **Formulas first, accents second.** At start a phrase asks for no syllables: its formulas are chosen first and its accent pattern is whatever they carry. This always succeeds. The package's own trial, which fixed the accent pattern first, failed on one phrase in eight. A phrase with a typed accent pattern is searched the package's way.
3. **A formula's cadence pitch is read from its own last note,** not from its heading. The book's headings are not uniform: many name only the accent's place. The heading gives only the formula's part: opening, medial, semi-final, final.
4. **The "Final" choice changes no sound.** Measured: a document the library holds counted from two finals sounds the same pitches in both; only the pitch called the final differs. The form whose final formulas end on its step 0 is taken at start.
5. **The tuning had to come with the first listening files.** On the white keys without its tuning, a chromatic or enharmonic mode sounds as a diatonic one. So the four scales were built now (plan stage 3), each from its own base as the library has it.
6. **The program does not yet sound a composition's tuning.** A composition stores its tuning (his ruling of 10 August 2026) but nothing applies it when the composition is played, and the choice of a tuning in the Composition Initialization window is unbuilt. Until that is built, a Byzantine chant in the piano roll plays in ordinary equal temperament. The listening files are therefore sound files rendered with the tuning. This is the Scala tuning thread's work, or his to assign.

## 9. Built so far (2026-12-14)

- Stage 0, the thread.
- Stage 1, the library reader: 7,010 formulas, 48 forms.
- Stage 2, the phrase assembler:
  - It reproduces the package's seven workshop phrases and its closing test note for note.
  - Every one of the 48 forms builds eight-phrase chants for forty seeds, every join exact.
- From stage 3, the four scales as tunings on the white keys. All 6,291 theoretical tunings of the library are recomputed exactly.
- The listening tool `Tools\ByzantineChantAudition`, and its first set: `E:\ZylaphonX\ZyComps\Byzantine chants 2026-12-14`, one sticheraric chant a mode, each as a sound file and a composition, with `Guide.txt`.

### Built 2026-12-15 (ruling D580)

- The program sounds a stored tuning, in compositions and in melody assets. Point 6 of section 8 is answered.
- Stage 4, the window: the Byzantine Chant Studio, with the storage row, the bar "Mode & Formulas" and the bar "Form". The structural timeline was measured and is bound to the Gregorian generator, so the phrases are a list.
- Of section 4, not built: the Extrema Map, dynamics, the semi-final cadence as a choice, the Experimental tab, the octoechos view. Stages 5 (the ison) and the rest of 6 are not built.
- The plan for pitch modulation is `PITCH_MODULATION_PLAN.md`.
- The chant has its tree in the Navigator: the chant, its phrases, their formulas (ruling D582).

## 10. Limitations

1. **No formula has been checked by a chanter.** Every formula is machine-decoded from the book's Word files, and the library marks each one as needing human musical validation. Wrong notes inside a formula are possible.
2. **The library is incomplete.** About a fifth of the book's rows failed decoding and are absent. Some forms are thin: the Grave sticheraric document read from Ga has 11 formulas.
3. **Choices among fitting formulas are drawn evenly.** No count exists of how often chanters use each formula.
4. **Outside First Mode sticheraric, the order of cadences is free.** Only that document has a cadence plan from the book.
5. **Some pitches have few continuations.** After a cadence on High Zo in the Second Mode sticheraric document, one medial formula alone can follow, so it recurs.
6. **Not used:**
   - formulas with a scale-changing sign, since the sign is not interpreted;
   - the old slow sticheraric formulas;
   - the Theotokion endings;
   - the bridges.
7. **The scales are fixed and theoretical.**
   - There is no attraction of single notes and no change of scale inside a chant.
   - The repetition of each scale at the octave is the package's assumption.
   - For three documents the library names no scale, and the diatonic scale is assumed: Fourth sticheraric, Grave papadic, Plagal Fourth papadic.
8. **The pitch level of each scale is this program's choice:** each scale's base degree stands where the diatonic scale has that degree.
9. **A chant is written in 4/4 bars in the composition file** only because the file helper needs bars. The chant is unbarred.
10. **No ison and no text** yet.
