# The switches of the counterpoint work, and where each one is

Made 2026-12-22 12:43 by the test program (SwitchListProbe). Two kinds:

- PART 1, on screen: the 60 yes/no values of the Style Library window (its Parameters tab), style Palestrina. Each is found under its category, then under the bar of its section.
- PART 2, in the code only: the measurement switches. They are not on screen; a session sets them in a test run to compare a rule on and off.

## PART 1. On screen: Style Library window, Parameters tab

### Category: Melodic profile

Section bar: **Crotchets and minims**

1. **Crotchet pair at bar start between minims refused**: shipped yes.
   Yes: a bar that begins with two crotchets goes on with a minim only where a crotchet or a shorter note leads into it.

### Category: Cadence profile

Section bar: **Suspension cadences**

2. **Chant lengthened for the suspension**: shipped yes.
   Yes: at a close inside the piece where the sung chant lands on the mode's final, the chant's note before its last is held a semibreve, so that the voice above can sing the cadence's suspension against it; every later note of the chant moves later by the time added and the piece is that much longer.
3. **Chant note before also lengthened for the suspension**: shipped no.
   Yes: at a close inside the piece where the pitches allow the cadence's suspension but the chant's note before its last does not begin a bar, the chant's note before that one is lengthened as well, by the one to three crotchets that bring the next note to the start of a bar; then the note before the last is held a semibreve and t ...
4. **Suspension at the Phrygian close**: shipped no.
   Yes: the cadence's suspension is staged where the sung chant comes down a semitone onto its last note of the phrase (F to E), as it is where the chant comes down a tone.
5. **Suspension cadences on other degrees**: shipped no, YOU CHANGED IT TO yes.
   Yes: the cadence's suspension is staged at a close inside the piece where the sung chant's phrase ends on a degree other than the mode's final (the fifth, the fourth, the third, the sixth), wherever its pitches and note lengths allow it; such a close is then a full close and is not evaded.
6. **Suspension cadences between two written voices**: shipped no.
   Yes: at a close inside the piece where no suspension is staged against the sung chant as the voice that steps down, two written voices make the suspension cadence, and the chant holds another tone of it through its note before the last, a semibreve from the start of a bar.
7. **Chant two notes before lengthened for the suspension**: shipped no.
   Yes: at a close inside the piece where the pitches allow the cadence's suspension, and lengthening the chant's one note before the held note does not bring the held note to the start of a bar with a minim or a semibreve before it, the chant's two notes before the held note are lengthened: each to a minim or a semibreve, by the l ...

Section bar: **Full cadences inside a piece**

8. **Rising voice closes in its own range**: shipped no, YOU CHANGED IT TO yes.
   Yes: where that note lies outside its range, the voice arrives on the highest note of the same name its range holds, and the cadence keeps its rising voice and its suspension.
9. **Lowest voice holds under the suspension**: TAKEN OUT OF THE WINDOW 2026-12-29 at your word (ruling C180 eighth amendment); it is the program's rule in every style now, as it was with your yes.
   The rule: the lowest voice sings that note through the whole measure, and the held note is struck against it (a fourth or a seventh) before it steps down and rises to the arrival.

### Category: Sonority profile

Section bar: **The piece's last sonority**

10. **Last sonority other tones refused**: shipped yes.
   Yes: at the piece's end each voice closes on the final, its fifth or its major third; the minor third and every other tone are refused.
11. **Last sonority unplanned major third refused**: shipped yes.
   Yes: at the piece's end a voice the cadence plan did not give the major third over the final may not close on it, so the plan's draw alone decides how often the last sonority holds it.

Section bar: **Diminished triads**

12. **Diminished triads admitted**: shipped yes.
   Yes: a complete diminished triad whose third is the lowest note (D below F and B) may be written, and a tritone between two notes that both stand above the lowest note is not judged a dissonance.
13. **Tritone left together onto a fourth**: shipped yes.
   Yes: the two notes of a tritone may leave it at the same moment in the same direction where they arrive a fourth apart (the lower F up a tone to G while the upper B goes up a semitone to C).
14. **Diminished triads off the strong minim**: shipped yes.
   Yes: no diminished triad begins on a strong minim, the first of the bar's two minims (the bar is a semibreve).
15. **Diminished triads a minim at most**: shipped yes.
   Yes: no diminished triad stands longer than a minim.
16. **Diminished fifth silent under its root refused**: shipped yes.
   Yes: the voice that has the fifth of a diminished triad (the F of B, D and F) may not fall silent while the root (the B) sounds on.

Section bar: **Parallel fifths and octaves**

17. **Parallel fifths and octaves only as the last choice**: shipped yes.
   Acts on two voices that strike new notes at the same moment, both moving the same way, and that stand a perfect fifth apart before and after, or an octave or a unison apart before and after: parallel fifths, parallel octaves, parallel unisons.
18. **Parallel fifths and octaves refused under note by note**: shipped yes.
   Read only while "Parallel fifths and octaves only as the last choice" is yes, and only under the writing technique Note by note.
19. **Root position triads by step as heard refused**: shipped yes.
   Yes: a complete triad in root position does not move to another a crotchet later with every sounding pitch one step away in the same direction (F, A, C to E, G, B), whichever voices carry the pitches.
20. **Every voice moving at once on beat two or four refused**: shipped yes.
   Yes: the voices do not all leave their notes for new pitches at once on the second or the fourth crotchet of a bar; one voice at least holds, repeats its note or rests.

Section bar: **Degrees with two forms**

21. **Other form straight after refused**: shipped yes.
   Yes: where the mode has a degree in two forms, such as B natural and B flat, one voice may not sing the one form straight after another voice has sung the other, in any octave.

Section bar: **The opening**

22. **Opening chord on its root**: shipped yes.
   Yes: the first chord has a third or a fifth above its lowest note, and no fourth and no sixth.

Section bar: **Suspensions and their resolution**

23. **Held dissonance against one note name refused**: shipped yes.
   Yes: while a note held over the beginning of a bar is dissonant with a note struck there, the other voices sound at least two note names besides the held note's own.
24. **Held dissonance straight back refused**: shipped yes.
   Yes: where a note held over the beginning of a bar is dissonant there and falls a step onto a note of a crotchet or less, the voice does not go straight back to the pitch it held.
25. **Held dissonance doubled refused**: shipped yes.
   Yes: while a note held over the beginning of a bar is dissonant there with the lowest voice, no other voice sounds its note name, in any octave.
26. **Restruck dissonance resolution sounding refused**: shipped yes.
   Yes: no other voice sounds the note it falls to, in any octave, on that beat.
27. **Restruck dissonance under a minim refused**: shipped yes.
   Yes: a restruck dissonance (a note that is struck on the first or the third beat of a bar, repeats the voice's note before it and is dissonant with the lowest voice or with a note struck there) lasts a minim or longer before it falls a step.
28. **Every voice on one note name refused**: shipped yes.
   Yes: from the third bar on, no bar begins with every voice on one note name, in any octaves.

Section bar: **Returning notes**

29. **Return to a pitch another voice holds refused**: shipped yes.
   Yes: a voice that steps down onto a crotchet on the second or the fourth beat of a bar does not go back to the pitch it left while another voice holds that very pitch, in the same octave.
30. **Four pitches step by step not struck in parallel refused**: shipped yes.
   Yes: four pitches that lie step by step, each a second from the next (G, A, B, C in one octave), sound together only where exactly two voices strike, both come from the note before in the same direction and both leave in the same direction.
31. **Four note names step by step struck by three voices refused**: shipped yes.
   Yes: where four note names that lie step by step sound together, three of the pitches a second apart and the fourth in another octave (D, E, F with the C a seventh above the D), no more than two voices strike; a third holds its note or rests.

### Category: Texture profile

Section bar: **Chordal blocks**

32. **Chordal blocks planned**: shipped no.
   Yes: before the search, chordal blocks are planned inside the phrases, in the room the cadence, imitation, seam and suspension plans leave, never on a phrase's first or last given note.
33. **Chordal blocks placed by the sounding melody**: shipped no.
   An experiment, off as shipped (ruling C169, 2026-12-04).

Section bar: **Against the notes of the melody**

34. **Written voices hold through chant notes**: shipped no.
   An experiment, off as shipped (2026-11-28).
35. **Chant sounds under note by note**: shipped no.
   An experiment, off as shipped (ruling C159, 2026-11-29).
36. **Outer voices found together under note by note**: shipped no.
   An experiment, off as shipped (ruling C160, 2026-11-30).

### Category: Writing technique: By length pitch together

Section bar: **Other values**

37. **All modes / Shortest melody note read as crotchet**: shipped yes.
   Yes: before the plan is cut, every note of the given melody is lengthened by the smallest whole-number factor that makes its shortest note at least a crotchet (a melody in quavers is read at twice its length); a melody whose shortest note is already a crotchet or longer is read as written.
38. **All modes / Repeated melody notes joined**: shipped yes.
   Yes: each run of repeated notes in the given melody with no rest between is read as one longer note before the plan and the subjects are cut from it, so a subject (a section's first notes) does not count a repeated note twice, and a closing note counts its whole length.
39. **All modes / Strict cadence test**: shipped yes.
   Yes: only on a melody note that is the mode's final, fifth or third, reached by step from the note before it.
40. **All modes / Voices rest until their entry**: shipped no.
   Yes: the voice rests through the whole delay until it enters.
41. **All modes / Entry rests of whole bars**: shipped yes.
   Yes: the short rest a voice takes just before its imitative entry is a whole number of bars (a rest drawn as one or three minims takes one more), so that it begins on a bar's start and the voice's last note before it is held the whole bar.
42. **All modes / Opening voices silent until they enter**: shipped yes.
   Yes: in the piece's first section a voice whose entry is delayed is silent until it enters, so the piece opens with the leading voice and the others come in one after another.
43. **All modes / Close opens at bar middle**: shipped yes.
   Yes: at every close but the piece's last, a voice that keeps its part in the close arrives on its closing note at the bar's start, but its closing bar is planned as two minims, so it may leave the closing note at the bar's middle.
44. **All modes / Suspension figures planned**: shipped no.
   Yes: suspension figures are planned before the notes are written (the bar, the held voice and the striking voice drawn in advance), as in the other writing technique.
45. **All modes / Steps only counts consonant steps over held lowest**: shipped yes.
   Yes: in the steps-only test, on the bar's start, a step that would land on a dissonance above the lowest sounding note, while that note is held from before, does not count as a surviving step; where only such steps are left, the leaps and the same note stay on offer.
46. **All modes / Inflected return refused**: shipped yes.
   Yes: a voice may not step away and step back to a note a semitone from where it started (B natural, C, B flat; B flat, A, B natural): that third note is refused.
47. **All modes / Passing crotchet skips chord test**: shipped yes.
   Yes: a passing crotchet (on the bar's second or fourth crotchet, reached by step, dissonant with a held note and with no note struck against it at the same moment) is not put to the whole-chord test, which would read it as an unprepared dissonant chord; the rules between two voices and the rule that the dissonance be left by ste ...
48. **All modes / Upper neighbour refused**: shipped yes.
   Yes: a dissonant upper neighbour of a minim or shorter (a step up into a dissonance and a step back down to the starting note) has no licence, in the voice being written; and a voice written later may not hold a note that makes an earlier voice's step up and back such a dissonance.
49. **All modes / Upper neighbour under held note refused**: shipped yes.
   Yes: a voice written later may not hold a note that turns an earlier voice's step up and back (the middle note a minim or shorter) into a dissonant upper neighbour; it takes another pitch.
50. **All modes / Lower neighbour under held note over fourth only**: shipped yes.
   Yes: a voice written later may not hold a note that makes an earlier voice's lower neighbour (a step down and back up, the middle note a minim or shorter) dissonant where that neighbour stands on the bar's fourth crotchet; on the bar's other crotchets a lower neighbour under a held note stays licensed.
51. **All modes / Dissonance before rest refused**: shipped yes.
   Yes: a note of a crotchet or shorter that is dissonant with a sounding voice (a second, tritone or seventh, or a fourth above the lowest note) and is followed by a rest in its own voice is refused, since it can never be left by step; and a bar rhythm that begins with a rest is not written straight after a note of a crotchet or s ...
52. **All modes / Closing on a held tone refused**: shipped yes.
   Yes: two voices may not step at the same moment, one up and one down, onto the note a third voice is holding (C and E both stepping to D while another voice holds a D, in any octave).
53. **All modes / Last note before a rest held the whole bar**: shipped yes.
   Yes: the bar before a voice's rest of whole bars is one note held to the bar's end, so the voice ends on a semibreve begun on the bar's start; a close's tone that the plan let go at the bar's middle is held to the bar's end instead.
54. **All modes / Cadence degree drawn by mode**: shipped no, YOU CHANGED IT TO yes.
   Yes: the sections end where they did, and each cadence inside the piece stands on a note drawn among those whose chord holds the melody's note there: that note, the note a third below it, or the note a fifth below it.
55. **All modes / Opening is first note only**: shipped yes.
   Yes: only a voice's first note in the section's first bar (or a note after a rest in that bar) counts as the opening; the notes it moves on to in that bar are judged as ordinary notes.
56. **All modes / Previous note judged at its end**: shipped yes.
   Yes: where the partner moved to a new note while that previous note sounded, and still holds it, the previous note is judged against that new note, what sounded when it ended.
57. **All modes / Inflection clash refused**: shipped yes.
   Yes: a pitch is refused if, at any moment it sounds, another voice sounds a note a semitone away in pitch class (in any octave) where one of the two lies outside the mode's notes, or where the two are the mode's two forms of one letter.
58. **All modes / Low pair refused**: shipped yes.
   Yes: the two lowest notes sounding (the candidate one of them) may not stand a tritone apart in any octave, nor a second (one or two semitones) apart, unless one of the two is a passing or neighbour note reached by step against the other held.
59. **All modes / Held side sees coming suspension**: shipped yes.
   Yes: in bars written note by note, a note of the top or an inner voice carried over the bar line to the next bar's middle is examined from the held side: where a voice already written strikes at that bar line so that it becomes a suspension, the held-suspension preference is given and the resolution is checked against the striki ...
60. **All modes / Suspender counts held upper voice only**: shipped yes.
   Yes: in the suspender-only test, a pitch that is dissonant above the lowest sounding note, while that note is held, is not counted as making a suspension, so only pitches that make a held upper voice the suspension count.

## PART 2. In the code only: measurement switches (not on screen)

Each is normally off. Listed by file; the words are the code's own note on the switch.

### Services/Composing/ByLengthPitchTogetherWriting.cs

- `ProbeScoutingOff`: Test program only: true = the passage is not scouted and the melody is read as before 2026-12-03 (its shortest note a crotchet, the whole melody lengthened). Set once for a run; false in the app.
- `ProbeSoundingChantPassingRuleOff`: Test program only (C159's measurement): true = the chant-passing rule is not put in force where the chant sounds. Set once for a run; false in the app.
- `ProbeMeasuresAfterTheMelodyLeftEmpty`: MEASUREMENT SWITCH, normally false: the measures of a span after the melody's last note are left empty, as before ruling C194.
- `ProbeSubjectsNotInTheMelodysRhythm`: MEASUREMENT SWITCH, normally false: over a span of a score an entry states its subject in a rhythm drawn from the table of half and whole notes, as before ruling C194's second part, not in the melody's own note lengths.
- `ProbeOpeningBeforeTheMelodyAsBefore`: MEASUREMENT SWITCH, normally false: the bars before a given melody are written as before ruling C195 (two entries in the melody's own rhythm, a voice singing freely from the first bar), not as an opening.

### Services/Composing/ChantLedPlanBuilder.cs

- `ProbeSubjectKeepsMelodyLength`: Test switch, per thread; false in the app.
- `ProbeFrameStepsOnFinal`: Test switch, per thread; false in the app (the test program's SILENT_FRAME_FRAME_PITCH=final): in BuildFree the frame's notes after the subject all stand on the mode's final.
- `ProbeSectionMayRunToTheMelodysEnd`: Test switch, per thread; false in the app (the test program's SILENT_FRAME_SECTION_TO_END=on): the cuts as before ruling C154's second amendment (2026-12-12), where a section in which no note of 4 to 12 bars on passed the cadence test ran to the melody's last ...

### Services/Composing/MultiVoiceComposer.cs

- `ProbeNoSuspensionFigures`: Test switch (C139 trace, 2026-11-17): true = no suspension figures are planned inside the phrases (C105), so a change in the cadence plans cannot move them.
- `ProbeFiguresUntested`: Test switch (C105 first amendment): true = the suspension figures are not tested against the standing notes, as before the amendment.
- `ProbeMisfitListIgnored`: Test switch (C140 sixth amendment): true = the agent's list "When a Figure Does Not Fit" is not read; a misfit takes the next voice pair, then the next place, as before the amendment.
- `ProbeFiguresMelodyUntested`: Test switch (C105 third amendment): true = the suspension figures are not tested against the given melody where it sounds, as before the amendment.
- `ProbeCadenceMelodyTested`: Test switch (C139 trace, 2026-11-18): true = the staged cadence suspensions are tested against the given melody too where it sounds.
- `ProbeSuspensionsUntested`: Test switch (C139 second amendment): true = the staged suspensions are not tested against the standing notes, as before the amendment.
- `ProbeNoSecondWritingOfTheClose`: Test switch (ruling C143): true = a piece that cannot be finished in its last phrase is NOT written once more with the last sonority's refusal lifted.
- `ProbeConsonantCloses`: Probe (2026-11-03, the C109 slowdown): a close whose closing tones would sound a dissonance against a subject tone pinned at its arrival takes another degree from the corpus's cadence-degree mix, among those that sound well there. False in production.
- `ProbeCloseSingThroughKernelToo`: Test switch, null in production: stands in place of the style's <c>CadenceProfile.LeadingNoteTritoneShare</c> (C156 eighth amendment). Probe: the cantizans and basizans are freed by the same draw (a ceiling test).
- `ProbeCloseOpensKernel`: Probe: a voice keeping its part in a close may leave its closing tone at the bar middle.
- `ProbeCantusLineIsTenor`: Probe: true = the Cantus line is the tenor whatever its place, the voices above and below it placed by their stacks (the assignment before the C62 seventh amendment, kept for measuring). False in production.
- `ProbePartRangesAsBefore`: Test switch (ruling C183): true = the voices' ranges are drawn as before the ruling, the tenor's lowest note against the final in the mode's one octave and no range held inside Palestrina's lowest and highest note. Per thread.
- `ProbeCantusFirmusOctaveOff`: The final as a pitch for the part windows: the mode's final in the octave that puts the tenor's median lowest note nearest the corpus's, F3 (the session's choice, C62 third amendment (a)). Dorian on D gives D3. Probe (C119): true = the given cantus firmus stay ...
- `ProbeGivenChantPartWindowsOff`: Probe (C119 second part): true = with the chant given, the free voices keep the windows stacked on the chant, for the before side.
- `ProbeGivenChantTenorFromFinal`: Probe (C119 second part): true = the other parts are drawn against a tenor compass drawn from the final even where the given chant is the tenor (53 of 96 solved, 2026-11-06), not against the chant's own compass.

### Services/Generators/Counterpoint/Cadences/CadenceFormulas.cs

- `ProbeRisingVoiceStays`: Test switch (not per thread): the voice that rises stays the one the cadence's plan names, whatever shares the options hold.
- `ProbeFourVoicesOnly`: Test switch (not per thread): no formula for three voices; a cadence at which a voice rests is left as it was.
- `ProbeNoEntryAgreement`: Test switch (not per thread): a cadence at which a point's entry fixes a voice's notes is left as it was (no formula drawn to agree with them).
- `ProbeLowestVoiceAsPlanned`: Test switch (not per thread): the lowest voice's part is left as the cadence's plan has it (a formula is drawn only where its lowest line is that plan's).
- `ProbeFormulaByThePlaceTaken`: Test switch (not per thread): the formula is drawn by the place the rising voice takes, not by the place drawn for it.

### Services/Generators/Counterpoint/Cadences/CadencePlanning.cs

- `ProbeTopVoiceCloseDraw`: 2026-11-05 (his order on the top voice's contour): the top voice's close at a cadence drawn from Palestrina's four-part top voices (cadence_close_by_voice.csv, 5,869 arrivals, the close against the reference tone): the final an octave above 34.1% and the top v ...
- `ProbeLastBassWaysOff`: Test switch (ruling C146): true = no ways drawn, the lowest voice comes to the last sonority from the fifth as before the ruling.
- `ProbeLastBassOctaveAsBefore`: Test switch (ruling C146): true = the lowest voice closes the piece an octave under the chant's final even where that lies under its range, as before the ruling (the ways are still drawn).
- `ProbeCadenceTonesOutsideTheRange`: Test switch (ruling C183): true = with the frame silent the lowest voice's closing tone is the octave under the plan's line even where that lies outside the voice's range, as before the ruling. Per thread.
- `ProbeNoPlagalThirdApproach`: Test switch (ruling C183): true = with the frame silent the lowest voice's closing tone is the octave under the plan's line even where that lies outside the voice's range, as before the ruling. Per thread. Test switch (ruling C146): true = at the piece's last ...
- `ProbeNoLastCloseFallbacks`: Test switch (C146 first amendment): true = the fallbacks of the piece's last close are off — no fallback approach tones for the third's voice (the search gives up the voice's whole plan when its approach is refused, as before), and the composer does not write ...
- `ProbeLastThirdApproachAsBefore`: Test switch (C146 first amendment): true = the third's approach planned as before the amendment — from the fourth in the plagal close only, left to the search after the other ways.
- `ProbeLastCloseLowestVoiceFirst`: Test switch (ruling C150): true = the piece's last close is written by LowestVoiceFirst whatever the style's table names for the mode (the before side of a measurement).
- `ProbeLastThirdNotBinding`: Test switch (ruling C150): true = under MajorThirdFirst the plan of the voice taking the major third is not binding (the search gives its tones up at the usual count of refusals).
- `ProbeNoFullOnFinal`: Test switch (C139 measurement): true = the grades as they stood before C139, Full at the piece's end only.

### Services/Generators/Counterpoint/Cadences/FullStopPlanning.cs

- `ProbeTonesNotBinding`: Test switch, per thread; false in the app: the other voices' tones are given up at the ordinary count of refusals (as the first trial had them), not held as binding.

### Services/Generators/Counterpoint/CounterpointAssetAdapter.cs

- `ProbeRaisedNotesJoinTheMode`: Ruling C167 (test switch): true = a raised note the given melody sings is joined to the mode's collection for every voice, as before the ruling, so the ruling's effect is measured from one build. False in production.

### Services/Generators/Counterpoint/Form/FormPlanner.cs

- `ProbeOneStretchPerPoint`: Probe (2026-11-03, the C109 slowdown): every point stays one stretch — its voices stating, entry gaps and length as drawn, but no cadence inside it. False in production.

### Services/Generators/Counterpoint/Idioms/GrammarParser.cs

- `ProbeWeakMinimRulesOff`: Probe (C153 first amendment's measurement): true = no style names the rules of the weak minim, so a piece is composed as before them, for a before-and-after count. False in production.
- `ProbeUpperNeighbourRefused`: Probe (2026-11-15, his "deltas ... held within 10%"; test program only): true = a dissonant note of a minim or less, stepped UP into and stepped back down from (the upper neighbour), has no licence. Palestrina's dissonant crotchets are upper neighbours 0.5% of ...
- `ProbeUpperNeighbourExitRefused`: Probe: see ExitLicence. Per thread; false in production.
- `ProbeLowerNeighbourExitRefused`: Probe: see ExitLicence. Per thread; false in production. Probe: the same for the lower neighbour — a later voice may not hold a note that makes an earlier voice's step down and back dissonant.
- `ProbeLowerNeighbourExitFourthOnly`: Probe: see ExitLicence. Per thread; false in production. Probe: the same for the lower neighbour — a later voice may not hold a note that makes an earlier voice's step down and back dissonant. Probe: the lower-neighbour bar applies only where the crotchet stan ...

### Services/Generators/Counterpoint/Imitation/ImitationPlanning.cs

- `ProbePlannedUnisonRefused`: Probe (C120 first amendment's diagnosis): true = where the side rule is lifted, a subject tone is still not planned in unison with the sounding chant. Per thread; false in production.
- `ProbeChantIsAnEntry`: Probe (2026-11-14, the chant-led plan; test program only): true = the given line is read as SOUNDING the subject at each point's start (the frame there holds the sounding melody's own notes), so no free voice states it with the melody; the others answer, or on ...
- `ProbeSuspendedCantizansMayElide`: Test switch (C139 trace, 2026-11-17): true = a cantizans planned with a suspension is still a candidate to begin the next point inside the close.

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.cs

- `ProbeDisableFigureStatementPricing`: A probe hook (the parallel-imperfect chain probe, 2026-10-26): true turns the C32 Phase B pitch statement discount off, so a measurement can test what the discount does to the lines without changing any production behavior. Every production caller leaves it fa ...
- `ProbeJointRetries`: A probe hook (2026-11-07, the all-together diagnosis): with no outer voices to revise (shape 2), a failed phase is final after one try; the staged order gets the rebuild ladder's fresh tries. true = the all-together phase retries too, each try under a new jitt ...
- `ProbeFormulaLookAheadOff`: Test switch (ruling C188; not per thread): for a cadence that holds a formula the voices are generated as for any other cadence: the note before a fixed or required tone is not judged by whether that tone can follow it, and the voices generated first read the ...
- `ProbeAgentAtResolutionOff`: Probe (C113's measurement): true composes without the resolution gate, the three prices and the planned figures' striker motion — the before side. Per thread; false in production.
- `ProbeStrikeExitOff`: Probe (C114's measurement): true leaves the written striker's exit unjudged at the hold's placement — the before side. Per thread; false in production.
- `ProbeInnerCantusUnisonRefused`: Probe (2026-11-07): an inner voice above a sounding cantus firmus refuses the cantus's pitch at its attack. Measurement only.
- `ProbeInnerCantusUnisonOnlyIfForced`: Probe: with the refusal on, keep the unison where it is the decision's only surviving pitch.
- `ProbeFuturePinLicence`: Probe (2026-11-05, from the departure diagnosis): the future-pin gate PRICES instead of refusing a clash the pair gate would licence as a passing or neighbour dissonance when the pinned voice is written — the candidate entered by step, a minim or shorter, off ...
- `ProbeGivenVoiceUnderAHoldOwesNoExit`: Test program only (C160's measurement, 2026-11-30): true = a given voice's notes that pass under a written voice's held note ask no resolution of the held voice (see PairContext). Set once for a run; false in the app.
- `ProbeCompletableTableNotesOnly`: Test program only (C160's measurement of what stops the search): true = in the bars the table covers a voice is offered ONLY the notes the table itself allows there (consonant at their strike and for as long as they sound), the best of them; so the written voi ...
- `ProbeFormulaExitLookAheadOff`: Test tap (per thread; null in production): see where it is read. Test switch (not per thread): the note before a formula's tone is not judged by whether the exit rule licenses its move onto that tone (as before ruling C188 tenth amendment).
- `ProbeRestsNearRestsAllowed`: Test switch (ruling C184), per thread; false in the app: the search may begin a bar with a rest wherever the bar's rhythms offer one.
- `ProbeHeardResolutionOff`: MEASUREMENT SWITCH, normally false: turns the C127 refusal off so a probe can count what it changes.
- `ProbeResolutionToneOff`: MEASUREMENT SWITCH, normally false: turns the C128 refusal off so a probe can count what it changes.
- `ProbeMajorMinorClashOff`: MEASUREMENT SWITCH, normally false: turns the C129 refusal off so a probe can count what it changes.
- `ProbeHeldFourthAboveOff`: Test switch (not per thread): that fourth is judged as before ruling C188 tenth amendment.
- `ProbeChantPassingRule`: Probe (2026-11-14, his "yes" to the chant-passing rule; test program only): true judges every note of the user's standing material struck under a held candidate by the corpus's figures — a dissonant one must be a crotchet or shorter, off the bar's start and mi ...
- `ProbeChantMiddleStepFiguresRefused`: Probe (2026-11-30, later evening; test program only): true = the chant's step figures on the bar's middle are refused under a held note again, as before ruling C162's first amendment, so the amendment's effect can be measured from one build. Set once for a run ...
- `ProbePrevReferenceOff`: Probe (the C114 cost measurement, SOLO_PROBE_PREVREF=off): true = PairContext hands the grammar the partner's previous NOTE as the previous reference, as before C114 — the misread side. Per thread; false in production.
- `ProbeNextReferenceOff`: Probe (C115's cost measurement, SOLO_PROBE_NEXTREF=off): true = PairContext hands the suspension lookahead the partner's next NOTE as the next reference, as before C115. Per thread; false in production.
- `ProbePassingCrotchetPassesChordTest`: Probe (2026-11-15; test program only): true = a passing crotchet is not put to the whole-chord test at its placement. Per thread; false in production.
- `ProbeOpeningIsFirstNoteOnly`: Probe (2026-11-15; test program only): true = only a voice's FIRST note in a phrase's first given note is the phrase's opening for the pair rule; a note that follows another note of the voice inside that given note is not. (Every column of the first given note ...
- `ProbePrevReferenceAtNoteEnd`: Probe (2026-11-15; test program only): true = only a voice's FIRST note in a phrase's first given note is the phrase's opening for the pair rule; a note that follows another note of the voice inside that given note is not. (Every column of the first given note ...
- `ProbeStepsOnlyConsonantOverHeld`: Probe (2026-11-15; test program only): the price on the upper neighbour's return — see where it is read. Per thread; 0 in production. Probe: the same price for the lower neighbour's return. Per thread. Probe (2026-11-15; test program only): prices by kind of m ...
- `ProbeNoteModeHeldSideSuspends`: Probe (2026-11-22, melody as source): the share of places with a surviving pitch that would be held over a line as a suspension against a voice already written, where only such pitches are offered — the suspender-only test of ProbeSuspenderOnlyShare from the h ...
- `ProbeInflectedReturnRefused`: Probe (2026-11-22, melody as source): the suspender-only share of ProbeSuspenderOnlyShare for a note of exactly a minim; null = the same share as longer notes. (Palestrina's minims on the bar's start are dissonant with a held note 14.4% of the time, his longer ...
- `ProbeSuspenderUpperOnly`: Probe (2026-11-22, melody as source): the suspender-only share of ProbeSuspenderOnlyShare for a note of exactly a minim; null = the same share as longer notes. (Palestrina's minims on the bar's start are dissonant with a held note 14.4% of the time, his longer ...
- `ProbeDissonanceBeforeRestRefused`: Probe (2026-11-22, melody as source): the suspender-only share of ProbeSuspenderOnlyShare for a note of exactly a minim; null = the same share as longer notes. (Palestrina's minims on the bar's start are dissonant with a held note 14.4% of the time, his longer ...
- `ProbeClosingOnHeldToneRefused`: Ruling C174 (2026-12-06, his audit of "Aeolian seed 1", bar 21: "a tone cluster of C, D, E. The C and E resolve stepwise to the D ... I think that's not right"): true = two voices do not step at one moment, one up and one down, onto the pitch name a third voic ...
- `ProbeLastNoteBeforeRestWhole`: Ruling C175 (2026-12-06, his audit of "Ionian seed 1", bars 50 and 51: "The voices seem cut off rather than having finished"): true = the bar before a rest of whole bars is one note held to its end. Palestrina: before a rest of a minim or longer a voice's last ...
- `ProbeLastNoteBeforeRestPreferredOnly`: Ruling C175, the second writing of a piece the search could not finish with the bar before each rest fixed as one note (set by the composer round that writing only): true = in a free bar the one held note is only preferred, at LastNoteBeforeRestNotWholePrice. ...
- `ProbeInflectionClashRefused`: Ruling C131 (test switch): true = a tone sounding against its other form in another voice is refused. Per thread; false in production.
- `ProbeLowPairRefused`: Ruling C132 (test switch): true = the two lowest notes sounding may not stand a second (one or two semitones) or a tritone (in any octave) apart. Per thread; false in production.
- `ProbeAugmentedFifthAllowed`: Ruling C141 (test switch): true = the augmented fifth between voices is not refused, as before the ruling. False in production.
- `ProbeAugmentedSecondAllowed`: Ruling C141 first amendment (test switch): true = the augmented second between voices is not refused, as before the amendment. False in production.
- `ProbeDiminishedRootUnbound`: Test switch (measurement only, not in the app): true = the root of a diminished triad is not bound, as the fifth amendment stood alone.
- `ProbeChantPassingMinimAllowed`: Probes (2026-11-15; test program only): see ChantStrikeUnlicensed. Per thread; false in production.
- `ProbeChantPassingMiddleCrotchetAllowed`: Probes (2026-11-15; test program only): see ChantStrikeUnlicensed. Per thread; false in production.
- `ProbeFormulaChordRulesOff`: Test switch (not per thread): the two rules are not put in force by a piece's cadence formulas.
- `ProbeFuturePinAsBefore`: Test switch (C74 second amendment, 2026-11-20): true = the future-pin gate reads its interval as it did before the correction, the candidate minus the planned tone by pitch class, so that a candidate BELOW the planned tone has its fourths and fifths swapped. F ...
- `ProbeFuturePinFourthRefused`: Test switch (C74 third amendment, 2026-11-20): true = a fourth between the candidate and a planned tone standing at its given note's first attack is REFUSED, as it was before that amendment. For the before side of a measurement only.
- `ProbeFuturePinFourthByVoice`: Probe (2026-11-20, after the third amendment cost his stored agents a few seeds; test program only): a fourth is priced only between two voices neither of which is the lowest of all; where the fourth's LOWER tone belongs to the lowest voice (a fourth over the ...

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.Designs.cs

- `ProbeUniformPeakDraw`: Probe: draw the peak's place uniformly around the center (the first build) instead of from the corpus's decile row.
- `ProbeLatePeakPrice`: Probe (2026-10-27, the baseline correction): after the peak window, a candidate above the phrase's running maximum — a later, higher peak — pays by the distance. Off = the first build's prices.

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.HeldDissonances.cs

- `ProbeHeldDissonanceJudgesPlannedNotes`: Whether a note a plan fixes is judged as well. Not per thread; the test program's "heldplanned=".
- `ProbeRestruckDissonanceOnTheFirstMinimOnly`: Whether a dissonance struck again is judged on the semibreve's first minim only, as before the third amendment. Not per thread; the test program's "againbeat3=0".

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.OctavesThroughACrossing.cs

- `ProbeOctavesThroughACrossingAllowed`: MEASUREMENT SWITCH, normally false: octaves heard through a crossing of voices may stand, as before ruling C198.

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.OpeningAndForms.cs

- `ProbeOpeningOfPlannedNotesToo`: The opening's rules are asked of a planned note too (measurement only).
- `ProbeOpeningJudgesTheGivenPassingNote`: MEASUREMENT SWITCH, normally false: the opening rule judges a held note against the given melody's passing note too, as before C190's first amendment.

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.OpeningNoteLengths.cs

- `ProbeOpeningNotesOfAnyLength`: For comparison only: true = the notes of the opening take any length the table offers, as before the amendment.

### Services/Generators/Counterpoint/JointVoiceSearch/JointVoiceSearchEngine.ReturnsAndCrotchetPairs.cs

- `ProbePlannedNoteHeldUnderAGivenReturnAllowed`: MEASUREMENT SWITCH, normally false: a note a plan fixes may hold the pitch a given voice steps down from and back to, as before C192's second amendment.
- `ProbeGivenVoicesReturnNotJudged`: MEASUREMENT SWITCH, normally false: the return a GIVEN voice makes is not judged, as before the first amendment, so a probe can make the same piece both ways.

### Services/Generators/Counterpoint/JointVoiceSearch/LineRefusalRules.cs

- `ProbeRaisedToneToASemitoneCloseAllowed`: Test program only (ruling C170's measurement): true = a raised leading tone is allowed also to a tone the mode closes on by the semitone from above (D sharp to E), in the search and in the cadence plans, as before 2026-12-04. Set once for a run; false in the a ...
- `ProbeSharpenedToneLeapsAllowed`: Test program only (ruling C185's measurement): true = a voice may leap to and from a sharpened tone by any interval the melodic ban lets through, as before 2026-12-13. Set once for a run; false in the app.
- `ProbeTwoLeapsOneWayAllowed`: Test program only (ruling C187's measurement): true = a voice may make any two leaps in a row the same way, as before 2026-12-13. Set once for a run; false in the app.

### Services/Generators/Counterpoint/Texture/SeamPlanning.cs

- `ProbeEvadeFullCloses`: Test switch (C139 measurement): true = a close planned Full may still be drawn for an evasion, as before C139.
