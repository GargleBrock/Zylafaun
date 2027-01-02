# The Style Library's values

What each value of a style in the Style Library means. The same words appear on
the cards of the [Style Library](style-library.md) window when the pointer rests
on a value's name or its box.

A value is written here once, though it may stand in several styles and, in the
writing technique and the closes, once for each mode. The headings are the names
the window shows. The line under each heading, in a code font, is the value's
name in the program's code; the cards find their words by it, so leave it as it
is when editing this page. A value in a table (one number for each voice, each
note length or each mode) is explained under the table's heading.

## The window's bars and boxes
`StyleLibraryWindow`

What the bars of the list say, and when a value you change takes effect.

### A category's bar
`StyleLibraryWindow/CategoryBar`

The bar says how many values the category holds, how many of them you changed, and how many you typed and have not applied.

Hold Shift while you click to keep the other open categories open.

### A section's bar
`StyleLibraryWindow/SectionBar`

The values of this category that belong together. The bar says how many there are, how many of them you changed, and how many you typed and have not applied.

### Restore These Defaults
`StyleLibraryWindow/RestoreTheseDefaults`

Acts on the values under this bar only: every one you changed takes again the value shipped with the program. It asks first.

Your changes under the other bars stay. To restore the whole style, press **Restore Defaults** at the top right of this tab.

### The bar "Slow and quick sections"
`StyleLibraryWindow/SlowAndQuickSections`

How much of a piece is slow, how much goes in crotchets and how much has quavers, and how these follow one another.

### The bar "Chromatic writing"
`StyleLibraryWindow/ChromaticWriting`

How often triads are altered, which ones, how long they last, and in what music.

### The bar "Leaps into dissonance"
`StyleLibraryWindow/LeapsIntoDissonance`

How often a voice leaps into a dissonance, or enters on one after a rest, and of which kinds.

### The bar "Entered figures"
`StyleLibraryWindow/EnteredFigures`

The figures you have written: one list for all styles. Each style has its own weights for them.

### A value's box
`StyleLibraryWindow/ValueBox`

A value you type or pick takes effect when you press Apply, at the bottom right of this tab.

A teal border marks a value in force that is not the shipped value.

## The style's own values
`StyleOwnValues`

The values that belong to the style as a whole and to no profile: how a dissonance is judged, which intervals count as consonant, how many voices are written around the given melody, and which dissonance devices are refused outright. They are read when a piece is set up and by the judgement of each pair of voices.

### Dissonance method id
`DissonanceMethodId`

How a dissonance between two voices is judged. "simple-lookup": the interval alone decides, looked up in the interval table. "grammar-parser": the table says whether the interval is dissonant; the dissonance is then parsed as a device (suspension, passing or neighbour note, cambiata, anticipation, escape note) from its approach, its departure and its place in the bar, and charged that device's price; a dissonance no device fits is unlicensed. "experimental": a placeholder that at present acts as "simple-lookup". The four-voice writing judges its pairs by the grammar parser whatever is chosen here.

### Interval table id
`IntervalTableId`

Which intervals sounding together, reduced to within the octave, are perfect consonances, imperfect consonances or dissonances. "renaissance": unison, octave and fifth perfect; thirds and sixths imperfect; seconds, fourth, tritone and sevenths dissonant. "medieval" (the sustained-tenor writing of Aquitaine and Notre Dame): the same with the fourth perfect. "franconian" (Franco of Cologne): unison, octave, fourth and fifth perfect; thirds imperfect; sixths dissonant with the seconds, tritone and sevenths. "enchiriadis" (early organum): unison, octave, fourth and fifth perfect; all else dissonant. The four-voice writing uses "renaissance" for pairs with the lowest voice and "medieval" for upper pairs, whatever is chosen here.

### Free voices above
`FreeVoicesAbove`

The number of voices written above the given melody (the cantus firmus or chant), used for a texture that leaves the number of voices open when no number was set for it. A whole number; at most four written voices in all. Larger writes more voices above the given melody. Shipped for Palestrina: two above and one below, four voices with the given melody. Set by hand.

### Free voices below
`FreeVoicesBelow`

The number of voices written below the given melody (the cantus firmus or chant), used for a texture that leaves the number of voices open when no number was set for it. A whole number; at most four written voices in all. Larger writes more voices below the given melody. Shipped for Palestrina: one below and two above, four voices with the given melody. Set by hand.

### Refused devices
`RefusedDevices`

A list of the dissonance devices that the style never uses. A device is a recognised way of sounding a dissonance: a passing note, a suspension, a cambiata. Each device has a cost, set in the group Rule weight settings, and the search may pay it. A device named here cannot be had at any cost: a note that would be dissonant, and that only this device could explain, is not written.

**How to use it**
  Type the devices' rule names in the box, separated by commas. For example: anticipation, cambiata
  Then press Apply at the bottom right of the tab. Until Apply is pressed nothing changes, and the box has an amber border.
  To refuse one more device, add its name after a comma. To allow a device again, delete its name.
  To refuse nothing, empty the box and press Apply.
  A name that is not a rule's name is not applied: a box says "No rule is named" with the name, and the border turns red.

**The names that have an effect**
  passing-tone: a dissonant note between two steps in one direction
  neighbor-tone: a step away from a note and back to it
  suspension-7-6, suspension-4-3, suspension-2-3, suspension-9-8: a held note made dissonant by another voice and resolved down by step
  cambiata: a step down into a dissonance, then a leap of a third down
  anticipation: the next beat's note sung early
  escape-tone: a dissonance entered by step and left by step in the opposite direction
  Any other rule's name is accepted and changes nothing.

**What changes in the music**
  Pieces composed in this style after Apply hold none of the refused devices. Pieces already composed are not changed.
  Refusing a common device (the passing tone, the 7-6 suspension) leaves the voices fewer notes to choose from, and more pieces fail to be written in the time allowed.
  A device's weight in Rule weight settings has no effect while the device is named here.

**Shipped for Palestrina**
  anticipation, cambiata. Measured: his shares of them (0.4% and 1.4% of crotchet dissonances against held notes) lie below what the dearest price can reach; priced only, the writing gave 13.6% and 8.5%, refused 1.3% and 0.9%.
  Restore Defaults, at the top right of the tab, brings the shipped list back.

## Rule weight settings
`RuleWeightSettings`

The weight of each rule of the style's counterpoint: the vertical, melodic, motion, cadence and modal rules, and the treatment of dissonance. While composing, the search multiplies each rule's charge on a candidate note by its weight here, judging the note against every voice sounding with it and against its own line; the three rules of the weak minim read their weight as a share of places instead.

Five rules charge a broken note at the full rate: unlicensed dissonance, suspension preparation, the two rules of resolution, and suspension chain tolerance (except a falling fill). Where the note stands in a pair of voices that holds the lowest voice, or is struck against a held note, the four-voice search refuses such a note outright, whatever the weight; there the weight prices only what that refusal lets through.

### No parallel fifths
`RuleWeightSettings/no-parallel-fifths`

Two voices a fifth apart that both move in the same direction to another fifth: parallel fifths, the twelfth and other compound fifths included. Judged between the voice of each new note and every voice sounding with it.

Where the style's "Parallel fifths and octaves only as the last choice" (group Sonority profile) is yes, as Palestrina's is, a note that makes parallel fifths with a voice striking at the same moment stands behind every other note whatever this weight is. The weight still prices the case where one of the two voices moved earlier, while the other held.

### No parallel octaves/unisons
`RuleWeightSettings/no-parallel-octaves`

Two voices an octave or a unison apart that both move in the same direction to another octave or unison: parallel octaves and unisons, compound octaves included. Judged between the voice of each new note and every voice sounding with it.

Where the style's "Parallel fifths and octaves only as the last choice" (group Sonority profile) is yes, as Palestrina's is, a note that makes parallel octaves or unisons with a voice striking at the same moment stands behind every other note whatever this weight is. The weight still prices the case where one of the two voices moved earlier, while the other held.

### Avoid the harmonic tritone
`RuleWeightSettings/avoid-harmonic-tritone`

A tritone sounding between two voices: the augmented fourth or the diminished fifth, in any octave. It is charged on top of whatever the treatment of dissonance charges for the same interval, so a style can set the tritone apart from other dissonances. Judged between each new note and every voice sounding with it.

### Prefer stepwise motion
`RuleWeightSettings/stepwise-preference`

A leap in a voice's own line, charged the same small amount whatever its size. In florid writing a third is not counted, being the line's ordinary motion, so the charge begins at the fourth; in note-against-note writing every interval wider than a whole tone is charged. It stands beside the rule on leap size, whose charge grows with the leap.

### Recover a leap by step in the other direction
`RuleWeightSettings/leap-recovery`

After a leap of a fourth or more, the voice's next note should turn back by step, or repeat the note. Going on in the leap's direction, or leaping again either way, is charged. The charge depends on the length of the note the leap lands on: largest for a crotchet or shorter, smallest for a semibreve or longer. Palestrina recovers three in four crotchet leaps by the opposite step, but only one in five breve leaps.

### Limit successive leaps
`RuleWeightSettings/successive-leap-limit`

Two leaps in a row in the same direction in one voice, thirds included. The charge depends on the note values, read from the shorter of the two notes of the second leap: largest among quavers, then crotchets, then minims, smallest among semibreves and longer notes, following how often Palestrina writes such leaps at each value. Judged only in florid writing, where note lengths are known.

### Melodic interval conditioned on note value
`RuleWeightSettings/interval-by-value`

Which leaps a voice may take depends on its note values, read from the shorter of the two notes. Among quavers a leap is charged so heavily that it is written only when nothing else can be, except a rising fourth, fifth or octave into a minim or longer note. At crotchet values a leap of a fifth or more is charged: a sixth or seventh most, a fall from a longer note onto the crotchet least. Leaps among minims and longer notes are not judged here.

### No outlined dissonance
`RuleWeightSettings/no-outlined-dissonance`

A dissonant interval, such as a tritone, outlined by one voice across several notes, though each interval on the way is good.

### Single melodic climax
`RuleWeightSettings/single-climax`

One high point in each voice's line: the highest note is reached once, not touched again and again. Measured in Palestrina: the highest note is unique 58% of the time, comes early (at a median of 0.28 of the way through the line) and is left by step 77% of the time.

### Avoid melodic stasis
`RuleWeightSettings/anti-stasis`

A line that keeps returning to one pitch, so the melody stands still: too many repetitions of one note across a voice's line. It is not the rule on immediate repetition of a note, which judges only the note just before.

### Prefer contrary motion
`RuleWeightSettings/prefer-contrary-motion`

Similar motion: two voices moving in the same direction, parallel motion included. Each such move between the voice of a new note and a voice sounding with it is charged a small amount; contrary and oblique motion are not charged.

### Limit consecutive parallel imperfects
`RuleWeightSettings/limit-parallel-imperfects`

Two voices moving in the same direction from a third to a third, or from a sixth to a sixth, major and minor alike, compounds included. Each such link in a chain is charged once, so a long chain of parallel thirds or sixths is charged more than a short one.

### Hidden perfects (similar motion into a perfect)
`RuleWeightSettings/hidden-perfects`

Two voices moving in the same direction onto a fifth, an octave or a unison that they did not already hold: hidden (direct) fifths and octaves. Not charged when the upper of the two voices moves by step, the classic allowance. Judged for every pair of voices alike, inner pairs as well as the outer voices.

### Begin on a perfect consonance
`RuleWeightSettings/begin-perfect`

At the start of each phrase, each voice's note stands a perfect consonance from every voice sounding with it: a unison, fifth or octave, compounds included. Between two voices above the lowest voice a fourth also counts as perfect.

### End on a perfect consonance
`RuleWeightSettings/end-perfect`

At the close of each phrase, each voice's closing note stands a perfect consonance from every voice sounding with it: a unison, fifth or octave, compounds included. Between two voices above the lowest voice a fourth also counts as perfect. A voice that sings on through the close is not judged there.

### Approach the penultimate by step (clausula)
`RuleWeightSettings/stepwise-cadence-approach`

The clausula: at a phrase close each voice reaches its closing note by step. A leap into the closing note is charged, and so is a repeated note; the bottom voice's fall of a fifth or rise of a fourth onto it is not charged. A leap into the note before the closing note is charged at half; a step or a repeated note (the tie of a suspension) there is free. A close the cadence plan built is not judged here.

### Close the phrase on the final (or its fifth)
`RuleWeightSettings/close-on-final`

At each phrase close, the last note each voice strikes during the given voice's closing note is that note's pitch in any octave, or the fifth above it; the bottom voice's is that pitch itself. Any other closing note is charged once. A voice that sings on through the close is not judged.

### Cadence carries a rising-semitone arrival in some voice
`RuleWeightSettings/cadence-semitone-arrival`

At each phrase close, at least one voice reaches the closing pitch (the given voice's closing note, in any octave) by a rising semitone, the step of the leading note. A close in which no voice does so is charged once, when its last voice is written. A close the cadence plan built is not judged, since a Phrygian close has no such step.

### Mode membership
`RuleWeightSettings/mode-membership`

A note whose pitch class lies outside the mode. At the given voice's next-to-last note of a phrase, the raised leading note a semitone below the phrase's closing pitch is allowed in any voice but the bottom voice, when the mode allows ficta. Judged once for each note.

### Cross-relation (re-inflected tone against its other form)
`RuleWeightSettings/cross-relation`

One form of a tone the mode admits in two forms (B-flat and B natural; C and the cadential C-sharp) sounding against its other form in another voice, or entering just after another voice's note in the other form. Charged once for each voice it meets. A chromatic step within one voice is not this rule: it is refused outright.

### Mi-contra-fa mitigation
`RuleWeightSettings/mi-contra-fa`

The tritone across two voices in succession (mi against fa, as B against F): a voice's new note a tritone from the other voice's previous note, or the other voice's present note a tritone from this voice's previous note. The tritone sounding at once between two voices is the harmonic tritone rule.

### Passing tone (license: cost of use)
`RuleWeightSettings/passing-tone`

A dissonance crossed in passing on a weak beat: the voice moves by step in one direction — consonance, dissonance, consonance — without stopping. The dissonant note fills the space of a third between two consonances.

### Neighbor tone (license: cost of use)
`RuleWeightSettings/neighbor-tone`

A weak-beat dissonance that steps away from a consonance and returns to the same note: the voice leaves by step (up or down) and steps straight back.

### Suspension 7-6 (license: cost of use)
`RuleWeightSettings/suspension-7-6`

The upper voice HOLDS its note while the lower voice moves, so a seventh sounds on the strong beat; the held voice then resolves down by step to a sixth. Three phases: prepared as a consonance, struck as a dissonance on the strong beat, resolved down by step.

### Suspension 4-3 (license: cost of use)
`RuleWeightSettings/suspension-4-3`

A held upper-voice note sounds a fourth against the lower voice on the strong beat and resolves down by step to a third. Same three phases: preparation, strong-beat dissonance, stepwise resolution.

### Suspension 2-3, bass (license: cost of use)
`RuleWeightSettings/suspension-2-3`

The suspension in the LOWER voice: it holds over while the upper voice moves, sounding a second on the strong beat, then resolves down by step so the interval opens to a third.

### Suspension 9-8 (license: cost of use)
`RuleWeightSettings/suspension-9-8`

A held upper-voice note sounds a ninth (or second) against the lower voice on the strong beat and resolves down by step to the octave — the cadential syncope. Same three phases: preparation, strong-beat dissonance, stepwise resolution.

What the program checks: the major ninth (or major second) only; a held note a minor ninth above the lower voice is not taken as this suspension.

### Cambiata (license: cost of use)
`RuleWeightSettings/cambiata`

The nota cambiata: the voice steps down to a weak-beat dissonance, then LEAPS down a third instead of resolving at once, and steps back up. The stepwise resolution note arrives, but one note late — the figure's contour licenses the delay.

What the program checks: the step down into the dissonance and the leap of a third down out of it; the step back up after the leap is not checked. A style that lists the cambiata under Refused devices (Palestrina's does) refuses the figure outright, and there this weight has no effect.

### Anticipation (license: cost of use)
`RuleWeightSettings/anticipation`

A weak-beat note that sounds the NEXT strong beat's pitch early: dissonant when struck against the other voice's current note, becoming consonant when the other voice arrives at the new beat.

What the program checks: the anticipating note must be reached by a step down and be a crotchet or shorter. A style that lists the anticipation under Refused devices (Palestrina's does) refuses the figure outright, and there this weight has no effect.

### Escape figure (license: cost of use)
`RuleWeightSettings/escape-tone`

A dissonance entered by step and left by step in the OPPOSITE direction, without returning to the note it came from. Distinct from the passing tone (which continues in its entry direction) and the neighbor (which returns to its origin).

### Unlicensed dissonance (master rule)
`RuleWeightSettings/unlicensed-dissonance`

Any vertical dissonance NOT accounted for by one of the licensed devices (passing tone, neighbor tone, the suspensions, cambiata, anticipation, escape figure). This is the master penalty: raising it forbids free dissonance, and the weights of the devices then decide which figures may still create dissonance at all.

### Suspension preparation must be consonant
`RuleWeightSettings/suspension-preparation`

The note that becomes a suspension must first sound as a consonance — the preparation — on the beat before it is held over into the dissonance.

### Resolve dissonance down by step
`RuleWeightSettings/resolution-down-by-step`

A dissonance must move DOWN BY STEP to a consonance — the classical resolution direction. Leaping away from a dissonance, or rising out of one, is charged here.

What the program checks: a held suspension left upward or by a leap, and a consonant fourth not left by a step down. Other dissonances left by a leap are charged as unlicensed dissonance, and a passing note that rises is a licensed passing tone.

### Resolve without delay
`RuleWeightSettings/resolution-immediacy`

The resolution must come on the very next note: the dissonance may not be prolonged, repeated, or ornamented before it resolves.

What the program checks: a suspension still held at the next note. An ornamented resolution is charged under "Resolve dissonance down by step".

### Dissonance duration limit
`RuleWeightSettings/dissonance-duration`

How LONG a dissonance may sound before resolving, in note values. Meaningful once voices carry different durations against each other (florid rhythm).

### Struck dissonance on the weak minim
`RuleWeightSettings/weak-beat-struck-dissonance`

A dissonance struck exactly halfway through the given note — on the WEAK minim. The measured Palestrina corpus almost never strikes dissonance there (7% of struck dissonance): dissonance is struck off the minim grid in passing figures, or held into a strong minim as a suspension. Raising this prices the weak-minim strike toward absence; it is a price, never an outright refusal.

### Consonant fourth (share withheld)
`RuleWeightSettings/consonant-fourth`

A note longer than a minim, struck on the weak minim (halfway through the semibreve) a fourth above the lowest voice, which is holding its note and holds it on past the next strong minim. The fourth is reached by step, sounds on across that strong minim, where it is a 4-3 suspension, and then steps down. Palestrina writes about 1.3 in every 1,000 notes.

The number is the share of weak minims, in percent, where this figure is NOT offered to the search: at 0 it may be written at every weak minim, at 100 at none. It is not a cost.

### Passing crotchet, weak minim (share withheld)
`RuleWeightSettings/passing-crotchet-on-weak-minim`

A crotchet struck on the weak minim (halfway through the semibreve), dissonant with a note another voice is holding, reached by a step DOWN and left by a step DOWN. With this rule in force no other dissonant crotchet may stand on the weak minim: one that goes up, or turns back, is refused. Palestrina's dissonant crotchets there are this figure 621 times in 623.

The number is the share of weak minims, in percent, where this figure is NOT offered to the search: at 0 it may be written at every weak minim, at 100 at none. It is not a cost.

### Ascending passing minim (share refused)
`RuleWeightSettings/ascending-passing-minim`

A minim struck on the weak minim (halfway through the semibreve), dissonant with a held note, reached by a step UP and left by a step UP. Palestrina writes it about a quarter as often as the same figure going down.

The number is the share of weak minims, in percent, where this figure is REFUSED: at 0 it is allowed at every weak minim, at 100 at none. The figure going down is not touched. It is not a cost.

### Dissonance density ceiling (per phrase)
`RuleWeightSettings/dissonance-density`

How much of a phrase may be dissonant overall — a ceiling on how often the licensed devices are used within one phrase, regardless of each being correct.

### Suspension chain tolerance
`RuleWeightSettings/suspension-chains`

Chains of suspensions, where each resolution becomes the preparation of the next (7-6, 7-6, 7-6 descending): how freely such sequences may run.

What the program checks, which is not that: two dissonant notes in a row in one voice against the same other voice, in florid writing only. A falling stepwise fill is charged at half the rate, any other such pair in full. A chain of true suspensions is not charged by this rule.

## Florid profile
`FloridProfile`

Values for florid organum: a melismatic voice over a chant held in long notes in the tenor. They set how many notes go over each tenor note, where the phrase's climax falls, and how much rule cost a figure may carry. Read by the florid organum writer in the styles Aquitanian polyphony and Notre Dame polyphony.

### Opening density
`FloridProfile/OpeningDensity`

The number of notes the florid voice sings over the phrase's first tenor note, varied by one either way at random and never above the peak density. Set by hand: 2 in Aquitanian polyphony, 3 in Notre Dame polyphony. Larger: a busier opening.

### Peak density
`FloridProfile/PeakDensity`

The most notes over one tenor note. The count is highest over the climax and falls toward two with distance from it, varied by one either way at random; no tenor note gets more than this. Set by hand: 4 in Aquitanian polyphony, 5 in Notre Dame polyphony. Larger: denser melismas, densest near the climax.

### Cadential density
`FloridProfile/CadentialDensity`

The number of notes over the next-to-last tenor note, where the figure is the cadential turn that ends a step from the phrase's final tone; varied by one either way at random, never above the peak density. Set by hand: 2. Over the last tenor note the voice always holds one tone.

### Tolerance per note
`FloridProfile/TolerancePerNote`

The rule cost a florid figure may carry per note. Over each tenor note figures are tried in turn (a stepwise run, chained thirds and circling neighbour notes in random order, the cadential turn first before the close, the held tone last); the first whose rule cost, its notes plus the next structural tone, is at most this times its notes plus one is taken. If none passes, the first figure that could be built is taken. Set by hand: 0.5. Larger: more ornate figures accepted against the rules.

### Climax earliest
`FloridProfile/ClimaxEarliest`

The earliest place of the phrase's climax, as a fraction of the phrase counted in tenor notes (0 = the first, 1 = the last). The climax, the tenor note over which the florid voice's structural line is aimed highest, is placed at random between this and the latest place, never on the first or last tenor note. Set by hand: 0.55.

### Climax latest
`FloridProfile/ClimaxLatest`

The latest place of the phrase's climax, as a fraction of the phrase counted in tenor notes (0 = the first, 1 = the last); the climax falls at random between the earliest place and this. Set by hand: 0.75. Larger, with the earliest: the climax comes later in the phrase.

## Drone profile
`DroneProfile`

How the drone is sung in the style Drone (contended). Where it sounds is set in the texture: throughout, or stopping and beginning again.

### Sounding
`DroneProfile/Sounding`

How the drone is sung while it sounds.

"Held": one long note.

"Breathing": a long note for each breath of the chant, silent while the chant breathes. A breath is a rest of a crotchet or longer.

"Reiterated": a note with every note of the chant.

## Organum profile
`OrganumProfile`

How the added voices of early organum follow the chant. A rule gives each note, so the same chant always has the same organum. The style's other values are read only when the agent's realization manner is Fux.

### Interval
`OrganumProfile/Interval`

The interval at which the added voice is sung below the chant.

"Fifth": a perfect fifth below every note, strictly parallel from beginning to end. With more voices, the chant and the added voice are doubled at the octave, and voices next to each other are always a fifth or a fourth apart. As shipped.

"Fourth": a perfect fourth. Where there is none, as under E and B, or where it would go below C or G, the added voice stays on C or G. The voices meet in unison at every breath of the chant.

### Perfect intervals only
`OrganumProfile/PerfectIntervalsOnly`

Yes: only the unison, the fourth, the fifth and the octave are sung. No: where the added voice stays on C or G, the chant's E and B sound a third above it, and a short passing note a second, as in Musica enchiriadis. Read only when Interval is Fourth: at the fifth no other interval arises. Shipped yes.

### Where an interval is rejected
`OrganumProfile/WhereAnIntervalIsRejected`

What the added voice sings in place of an interval that is not sung. Read only when Interval is Fourth.

"Unison": the chant's own note.

"FourthOrFifth": the perfect fourth below, A under D and E under A; under E and B, where the fourth is a tritone, the perfect fifth. The treatise does not go below C or G there.

### Alternation
`OrganumProfile/Alternation`

Where in the chant the added voices sing. Elsewhere the chant is sung alone.

"Throughout": from the first note to the last. As shipped.

"EveryOtherPhrase": in every other phrase. The first and the last phrase are always the chant alone.

"VersesOnly": in the soloists' verses, but for the last word of each, which is sung alone with the rest of the chant. This is the division of about 1100, in the treatise Ad organum faciendum; the examples of Musica enchiriadis are too short to show how a whole chant was sung. A melody you drew has no verses.

## Melodic profile
`MelodicProfile`

Values for the shape of each voice's line: the bottom voice's leap and ornament prices, the direction of octave leaps, the step after a held-over note, crotchet runs, thirds, the phrase's highest note, and the edges of the outer voices' ranges. They are read by the melodic rule prices and in the search; the three measured phrase-peak figures are not read yet.

### Bass fourth leap cost
`MelodicProfile/BassFourthLeapCost`

The price of a leap of a fourth in the bottom voice. It is multiplied by the weight of the style's leap rule (Maximum leap size) and added to the cost of the candidate note; the other voices pay 0.2 for the same leap. Palestrina's bass leaps a fourth or a fifth in 22% of its motion, against 6 to 9% in the upper voices. Set by hand from that measured rate. Larger: fewer fourths in the bass.

### Bass fifth leap cost
`MelodicProfile/BassFifthLeapCost`

The price of a leap of a fifth in the bottom voice, multiplied by the weight of the style's leap rule (Maximum leap size) and added to the cost of the candidate note; the other voices pay 0.25. Set by hand from the measured rate (Palestrina's bass leaps a fifth in 11.0% of its motion). Larger: fewer fifths in the bass.

### Bass octave leap cost
`MelodicProfile/BassOctaveLeapCost`

The price of an octave leap, rising or falling, in the bottom voice, multiplied by the weight of the style's leap rule (Maximum leap size) and added to the cost of the candidate note; the other voices pay 0.4 for a rising octave. Palestrina's bass leaps an octave in 1.74% of its motion, the upper voices in 0.34%. Set by hand from those rates. Larger: fewer octave leaps in the bass.

### Octave descent cost
`MelodicProfile/OctaveDescentCost`

The price of a falling octave leap in every voice but the bottom one, in place of the 0.4 a rising octave pays; it is multiplied by the weight of the style's leap rule (Maximum leap size) and added to the cost of the candidate note. Palestrina's rising octaves outnumber his falling ones 3.4 to 1. Set by hand from that ratio. Larger: fewer falling octaves in the top and inner voices.

### Bass ornament cost scale
`MelodicProfile/BassOrnamentCostScale`

A factor on the licence prices of ornamental dissonance in the bottom voice: passing notes, neighbour notes, cambiatas and escape notes. Palestrina's bottom voice has 2.4 ornamental dissonances per 100 notes against about 7.4 in the upper voices; the shipped 3 is that measured ratio. Larger: fewer ornamental dissonances in the bottom voice; 1 prices them as in the other voices.

### Peak unique share
`MelodicProfile/PeakUniqueShare`

The share of Palestrina's phrases in which the line touches its highest note only once: 0.58, measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Peak median position
`MelodicProfile/PeakMedianPosition`

Where a phrase's highest note falls in Palestrina, as a fraction of the phrase from 0 (its start) to 1 (its end). The median is 0.28: early, so the line rises quickly and descends slowly. Measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Peak left by step share
`MelodicProfile/PeakLeftByStepShare`

The share of Palestrina's phrases whose highest note is left by step: 0.77, measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Held step down preference top
`MelodicProfile/HeldStepDownPreferenceTop`

In the top voice: the amount taken off the cost of a note that steps down a semitone or a tone from a held-over note (a note struck off the semibreve beat and held across the next one, as a suspension is). Palestrina's top voice steps down there 82.0% of the time. Fitted by measurement: at 100 the gain has levelled off, and no value reaches his rate. Larger: the step down is chosen more often.

### Held step down preference inner
`MelodicProfile/HeldStepDownPreferenceInner`

In the inner voices: the amount taken off the cost of a note that steps down a semitone or a tone from a held-over note (struck off the semibreve beat and held across the next one). Palestrina's inner voices step down there 76.2% of the time. Fitted by measurement: at 100 the gain has levelled off, and no value reaches his rate. Larger: the step down is chosen more often.

### Held step down preference bottom
`MelodicProfile/HeldStepDownPreferenceBottom`

In the bottom voice: the amount taken off the cost of a note that steps down a semitone or a tone from a held-over note (struck off the semibreve beat and held across the next one). Palestrina's bottom voice steps down there 65.2% of the time. Fitted by measurement: at 100 the gain has levelled off, and no value reaches his rate. Larger: the step down is chosen more often.

### Crotchet run preference
`MelodicProfile/CrotchetRunPreference`

The amount taken off the cost of a crotchet that continues a crotchet run: the voice's previous note is a crotchet reached by step, and this one steps on in the same direction. Palestrina continues so 73.7% of the time. Fitted: at 300 our runs rise from 43% to 54%, but fewer pieces can be finished, so it ships at 0 (off). Larger: more stepwise crotchet runs, so more crotchet dissonances are passing notes.

### Peak departure step preference
`MelodicProfile/PeakDepartureStepPreference`

The amount taken off the cost of a note that steps down a semitone or a tone from the voice's highest note so far in the phrase, when the voice's previous note is that highest note. Applies to every voice. Palestrina's top voice leaves its phrase peak by step in 71.7% of phrases, ours in 40.4%; measured at 100 and 300 it moved ours only to 44 and 47%, so it ships at 0 (off).

### Peak retouch price
`MelodicProfile/PeakRetouchPrice`

The price added to a note that sounds again the highest pitch the voice has sung so far in the phrase, times the number of times the voice has already sung it there. Applies to every voice. Fitted by measurement to Palestrina's top voice, which touches its phrase peak once in 57.6% of phrases and three times or more in 17.3%: at 30 ours are 60.4% and 16.0%. Larger: fewer returns to the phrase's peak.

### Third skip price
`MelodicProfile/ThirdSkipPrice`

The price added to a note a third (minor or major) from the voice's previous note, in every voice. Inside phrases Palestrina's voices move by a third in about 10 to 11% of their intervals, ours in about twice that. Being fitted; ships at 0 (off). Larger: fewer thirds.

### Top voice ceiling strength
`MelodicProfile/TopVoiceCeilingStrength`

How firmly the top voice keeps to the high points planned for it. Before the cadences and the soggetti are laid, each phrase of the top voice is given its highest note: in one phrase or more the highest note of the voice's range; in the others a note some steps lower. Read by the writing technique By length pitch together, where the melody given does not sound. Larger: fewer departures from the plan. 0: no high points are planned. Where a piece cannot be continued, the high points still to come are chosen again: the same pitches, each in the phrase before or after its own. 100 as shipped, in all three styles.

### Top voice ceiling once share
`MelodicProfile/TopVoiceCeilingOnceShare`

The share of pieces in which one phrase alone reaches the top voice's highest note. In the others two or more are to reach it: see "Highest note in more phrases shares". Read only when "Top voice ceiling strength" is above 0. As shipped: Palestrina 0.2, which gives 30% of the pieces (his four-voice movements 31%); Lassus 0.42 and Gesualdo 0.23, as counted in their pieces.

### Highest note in more phrases shares
`MelodicProfile/HighestNoteInMorePhrasesShares`

In the pieces where more than one phrase reaches the top voice's highest note, how many do: a weight for two phrases, for three, and so on to eight. Only the proportions matter. Read only when "Top voice ceiling strength" is above 0. As shipped: in Palestrina's style always two; for Lassus and Gesualdo as counted in 48 and 107 of their pieces.

### Highest note early and late
`MelodicProfile/HighestNoteEarlyAndLate`

Yes: where two phrases or more reach the top voice's highest note, one of them stands in the first third of the piece and one in the last. No: they stand anywhere in the piece. Read only when "Top voice ceiling strength" is above 0. As shipped: yes for Palestrina, no for Lassus and Gesualdo.

### Highest note left by leap price
`MelodicProfile/HighestNoteLeftByLeapPrice`

The price, for each semitone past a whole tone, of falling from the top voice's highest note. Larger: the voice leaves that note by step more often. Read only when "Top voice ceiling strength" is above 0. As shipped: 25 for Palestrina and Lassus, 0 for Gesualdo, who leaves it by leap at 22% of its strikes (Palestrina 5%, Lassus 12%).

### Highest note left by leap priced share
`MelodicProfile/HighestNoteLeftByLeapPricedShare`

The share of the phrases in which "Highest note left by leap price" is in force. 1: in every phrase. Lower: the top voice leaves its highest note by leap more often. As shipped: 1 for Palestrina and Gesualdo, 0.4 for Lassus.

### Highest note without a step down price
`MelodicProfile/HighestNoteWithoutAStepDownPrice`

The price of the top voice's highest note where the other voices leave it no step down afterwards. Larger: the voice takes that note there more seldom, and so leaves it by leap more seldom. As shipped: 0 in every style.

### Phrase begins on its high point share
`MelodicProfile/PhraseBeginsOnItsHighPointShare`

The share of the top voice's phrases that are to begin on their highest note, where the voice comes in after a rest. Read only when "Top voice ceiling strength" is above 0. As shipped: 0 for Palestrina, whose phrases do so at about his rate unasked; 0.21 for Lassus and 0.33 for Gesualdo, as counted in their pieces.

### Peak position shares
`MelodicProfile/PeakPositionShares`

Where in a phrase the top voice's highest note is planned: a weight for each tenth of the phrase, the first tenth first. Only the proportions matter. Read only when "Top voice ceiling strength" is above 0. Measured in 9,121 of Palestrina's phrases, 527 of Lassus's and 1,358 of Gesualdo's: the first tenth most often in all three, in Gesualdo's most of all.

### Highest phrase first shares
`MelodicProfile/HighestPhraseFirstShares`

Where two phrases or more reach the top of the top voice's range, the place of the early one, in the first third of the piece: a weight for each tenth of the phrases, the beginning of the piece first. Only the proportions matter. Read only when "Highest note early and late" is yes and "Top voice ceiling strength" is above 0. Measured in 1,244 of Palestrina's movements: the first phrase in 40.5% of them.

### Highest phrase last shares
`MelodicProfile/HighestPhraseLastShares`

Where two phrases or more reach the top of the top voice's range, the place of the late one, in the last third of the piece: a weight for each tenth of the phrases, the beginning of the piece first. Only the proportions matter. Read only when "Highest note early and late" is yes and "Top voice ceiling strength" is above 0. Measured in the same movements: the last phrase in 51.4% of them.

### Other phrases steps below the highest shares
`MelodicProfile/OtherPhrasesStepsBelowTheHighestShares`

How far below the top voice's highest note the other phrases stop: a weight for each number of steps of the scale, one step first. Only the proportions matter. Read only when "Top voice ceiling strength" is above 0. Measured in 2,401 phrases of Palestrina's four-voice movements: one step in 45%, two in 26%, three in 20%. Lassus's and Gesualdo's as counted in their own pieces.

### Bass floor retouch price
`MelodicProfile/BassFloorRetouchPrice`

The price added to a bottom-voice note at or below the lowest note of the range set for the voice, times the number of its earlier notes there in the piece so far, so each return to the floor is dearer than the one before. Being fitted; ships at 0 (off). Larger: the bottom voice touches its lowest note less often.

### Top ceiling retouch price
`MelodicProfile/TopCeilingRetouchPrice`

The same price for the top voice: added to a top-voice note at or above the highest note of the range set for the voice, times the number of its other notes there: those sung already, and those a soggetto or a cadence will still bring. In a phrase planned to reach that note, only that phrase's own notes are counted. Read by the writing technique By length pitch together. Larger: the top voice returns to its highest note less often. As shipped: 300 for Palestrina, 200 for Lassus and 100 for Gesualdo.

### Crotchet pair at bar start between minims refused
`MelodicProfile/CrotchetPairAtBarStartBetweenMinimsRefused`

Yes: a bar that begins with two crotchets goes on with a minim only where a crotchet or a shorter note leads into it. After a minim, a longer note or a rest, the two crotchets are followed by another crotchet or by a note longer than a minim. Read by the writing technique By length pitch together. A bar whose rhythm a plan fixes is not judged. No: the two crotchets may stand alone between minims. In Palestrina's four-voice movements they do in 35 of 1,271 bars of two crotchets and a minim. Shipped yes.

## Rhythm profile
`RhythmProfile`

Rhythm values a style holds beside its figure weights: how much less the bottom voice syncopates, and how much notes lengthen at the end of a movement. The first is read where each voice's rhythm is drawn; the second is a measured figure only. With the writing technique By length pitch together, the note lengths of the bars it writes come from that technique's own table, so the values read where the rhythm is drawn are not used there.

### Bass syncope scale
`RhythmProfile/BassSyncopeScale`

A factor on the bottom voice's draw weight for the syncopated figure: a note struck halfway through a given note and held over into the next (its form with a sung preparation draws at the same weight). It applies to the lowest voice written below the given line. Palestrina's bass has 4.4 minim syncopes per 100 notes against about 7.1 in the upper voices; 0.6 is set from that ratio. Smaller: fewer syncopes in the bottom voice.

### Closing slowdown ratio
`RhythmProfile/ClosingSlowdownRatio`

How much notes lengthen at the end of a movement: Palestrina's mean note length in a movement's last tenth over his mean before it, 1.13 (measured), with no gradual slowing leading into it. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

## Cadence profile
`CadenceProfile`

Palestrina's figures for his cadences: the bottom voice at a suspension cadence, evasion, cadence degrees and spacing, and, mode by mode, how the piece's last close is written (the bottom voice's way to the final, the major third of the last sonority and the voice that takes it). The cadence planner and the form planner read the last-close values; the form planner reads the seven cadence-degree shares and the planner of the joins between phrases reads the evasion rate. The figures for the bottom voice at a suspension cadence, the ornamented resolution and the spacing are kept here and are not read yet.

### Ornamented resolution share
`CadenceProfile/OrnamentedResolutionShare`

The share of cadential suspensions whose resolution is ornamented with the lower-neighbour pair of quavers, against a plain step down (84%). A share from 0 to 1 of such cadences; a larger number would mean more ornamented resolutions. Measured in Palestrina's music: 12%. The program does not read it while composing, so changing it changes nothing in the music written.

### Quavers at the resolution share
`CadenceProfile/QuaversAtTheResolutionShare`

The share of the suspension cadences at which the voice leaves the dissonance after a quarter note, touches the resolution and the note below it in eighth notes, and then strikes the resolution in its own place. Written into the finished piece, and only where the other voices stand still under it and agree with the resolution. 0, as shipped for Palestrina: never. 0.55 as shipped for Lassus. Lassus's four-voice Masses and motets have it at 21 of 91 suspension cadences, Palestrina's four-voice Masses at 6 of 220; the program's Lassus pieces at about a third.

### Bassizans share
`CadenceProfile/BassizansShare`

Where a free bottom voice moves into a suspension cadence, the share in which it takes the bass close: it falls a fifth, or rises a fourth, onto the final. A share from 0 to 1 of such cadences; a larger number would mean more of these closes. Measured in Palestrina's music: 63% (an older, smaller sample). The program does not read it while composing, so changing it changes nothing in the music written.

### Bass steps up share
`CadenceProfile/BassStepsUpShare`

Where a free bottom voice moves into a suspension cadence, the share in which it rises a step from the fifth degree to the sixth instead of falling to the final, so that the arrival tone becomes the third of a sonority on the sixth degree (the deceptive close). A share from 0 to 1 of such cadences. Measured in Palestrina's music: 16% (an older, smaller sample). The program does not read it while composing, so changing it changes nothing in the music written.

### Bass from rest share
`CadenceProfile/BassFromRestShare`

Where a free bottom voice takes part in a suspension cadence, the share in which it enters from a rest at the cadence. A share from 0 to 1 of such cadences; a larger number would mean more such entries. Measured in Palestrina's music: 11% (an older, smaller sample). The program does not read it while composing, so changing it changes nothing in the music written.

### Evasion rate
`CadenceProfile/EvasionRate`

The share of prepared cadences that do not complete (evaded cadences). A share from 0 to 1. The planner of the joins between phrases draws, at each join but the one before the last phrase, whether the cadence there is evaded, at this share; the kind of evasion is then drawn among four measured kinds. Measured in Palestrina's music: 63% (16,727 evaded against 9,806 completed; the old sample gave 58%). Larger: more evaded cadences.

### Evaded by the rising voice weight
`CadenceProfile/EvadedByTheRisingVoiceWeight`

How often an evaded cadence is evaded in this way: the voice that should rise by step to the closing tone goes to another note. A weight beside the three other ways; only the proportions matter. 5,125, counted in Palestrina's 1,319 movements. 0: never in this way.

### Evaded by the lower voice resting weight
`CadenceProfile/EvadedByTheLowerVoiceRestingWeight`

How often an evaded cadence is evaded in this way: the voice that should step down to the closing tone rests. A weight beside the three other ways; only the proportions matter. 3,867, counted in Palestrina's 1,319 movements. 0: never in this way.

### Evaded by the lower voice stepping up weight
`CadenceProfile/EvadedByTheLowerVoiceSteppingUpWeight`

How often an evaded cadence is evaded in this way: the voice that should step down to the closing tone steps up. A weight beside the three other ways; only the proportions matter. 2,442, counted in Palestrina's 1,319 movements. 0: never in this way.

### Evaded by striking again weight
`CadenceProfile/EvadedByStrikingAgainWeight`

How often an evaded cadence is evaded in this way: the closing tone is struck again at once, as the first note of the next entry. A weight beside the three other ways; only the proportions matter. 1,168, counted in Palestrina's 1,319 movements. 0: never in this way.

### Degree final share
`CadenceProfile/DegreeFinalShare`

The share of cadences that close on the mode's final. This and the next six values (the fifth, fourth, second, third, sixth and seventh above the final) are relative weights: the form planner draws each point's close among the seven degrees in their proportion. Read when all the piece's lines are composed (the chant is not sung as a cantus firmus); with a sung chant the closes fall where the chant's phrases end. Measured in Palestrina's music: 42.4% of 9,806 cadences. Larger: more closes on the final.

### Degree fifth share
`CadenceProfile/DegreeFifthShare`

The share of cadences that close on the fifth above the final, drawn with the other six degree shares as described under Degree final share. Measured in Palestrina's music: 23.2%. Larger: more closes on the fifth.

### Degree fourth share
`CadenceProfile/DegreeFourthShare`

The share of cadences that close on the fourth above the final, drawn with the other six degree shares. Measured in Palestrina's music: 15.8%. Larger: more closes on the fourth.

### Degree second share
`CadenceProfile/DegreeSecondShare`

The share of cadences that close on the second above the final, drawn with the other six degree shares. Measured in Palestrina's music: 4.8%. Larger: more closes on the second.

### Degree third share
`CadenceProfile/DegreeThirdShare`

The share of cadences that close on the third above the final, minor and major thirds counted together, drawn with the other six degree shares. Measured in Palestrina's music: 6.0%. Larger: more closes on the third.

### Degree sixth share
`CadenceProfile/DegreeSixthShare`

The share of cadences that close on the sixth above the final, minor and major sixths counted together, drawn with the other six degree shares. Measured in Palestrina's music: 4.0%. Larger: more closes on the sixth.

### Degree seventh share
`CadenceProfile/DegreeSeventhShare`

The share of cadences that close on the seventh above the final, minor and major sevenths counted together, drawn with the other six degree shares. Measured in Palestrina's music: 3.9%. Larger: more closes on the seventh.

### Spacing quarters median
`CadenceProfile/SpacingQuartersMedian`

The usual distance from one suspension cadence to the next: the median, in crotchets. 32 crotchets is eight semibreves. A larger number would mean cadences further apart. Measured in Palestrina's music (an older, smaller sample). The program does not read it while composing, so changing it changes nothing in the music written.

### Last point on final rate
`CadenceProfile/LastPointOnFinalRate`

The share of pieces whose last point of imitation closes on the mode's final; in the rest, the last point closes on another degree drawn at Palestrina's cadence-degree weights. A share from 0 to 1, drawn once per piece; 1 means every piece ends on its final. Measured: every one of his movements ends on its final when its mode is named from the lowest tone of its last sonority. Read where the program plans the form itself, the given chant serving only as a source of soggetti.

### Last sonority major third
`CadenceProfile/LastSonorityMajorThird`

For each mode, the share of Palestrina's four-voice movements whose last sonority holds a major third over its lowest tone (the rest hold only the final and the fifth). Drawn once per piece: where it falls, one voice above the bottom is planned to close on the major third, raised where the mode's third is minor; otherwise no voice is planned a third. Where the bottom voice comes by one of the three planned last-bass ways, that way's share is used instead. A share from 0 to 1; measured. Planned only where the given chant is not sung.

### Last bass ways · From the fifth
`CadenceProfile/LastBassWays/FromTheFifth`

The share of Palestrina's four-voice movements of the mode in which the bottom voice comes to the final of the last sonority from the fifth above it (falling a fifth or rising a fourth). Drawn once per piece with "From the fourth" and "By step from above", the three in proportion; his other ways (from below, the final held, rarer leaps) are not planned. A way whose approach note does not fit the voice's range, or the sung chant, gives place to the others, commonest first. A share from 0 to 1; measured.

### Last bass ways · From the fourth
`CadenceProfile/LastBassWays/FromTheFourth`

The share of Palestrina's four-voice movements of the mode in which the bottom voice comes to the final of the last sonority from the fourth above it (rising a fifth or falling a fourth: the plagal close). Drawn once per piece with the other two ways, in proportion to them. In this close no voice rises by step onto the final: the voice that would carry the leading note closes on the final's octave without that step. A share from 0 to 1; larger makes the plagal close more frequent; measured.

### Last bass ways · By step from above
`CadenceProfile/LastBassWays/ByStepFromAbove`

The share of Palestrina's four-voice movements of the mode in which the bottom voice comes to the final of the last sonority by step from the tone above it (the mode's own second: a whole tone, a semitone in Phrygian). Drawn once per piece with the other two ways, in proportion to them. A share from 0 to 1; larger makes this close more frequent; measured.

### Last bass ways · Fifth falls
`CadenceProfile/LastBassWays/FifthFalls`

Of his closes in which the bottom voice comes to the final from the fifth, the share in which it falls a fifth onto the final; in the rest it rises a fourth. Drawn once per piece; where the drawn direction does not fit the voice's range, the other direction is tried. A share from 0 to 1; larger gives more falling fifths; measured in Palestrina's four-voice movements of the mode.

### Last bass ways · Fourth rises a fifth
`CadenceProfile/LastBassWays/FourthRisesAFifth`

Of his closes in which the bottom voice comes to the final from the fourth above it (the plagal close), the share in which it rises a fifth onto the final from below; in the rest it falls a fourth. Drawn once per piece; where the drawn direction does not fit the voice's range, the other direction is tried. A share from 0 to 1; larger gives more rising fifths; measured in Palestrina's four-voice movements of the mode.

### Last bass ways · Third from the fifth
`CadenceProfile/LastBassWays/ThirdFromTheFifth`

Of his closes in which the bottom voice comes to the final from the fifth, the share whose last sonority holds a major third over the final. When that way is drawn, a draw at this share decides whether a voice above the bottom is planned to close on the major third; otherwise none is. A share from 0 to 1; larger gives more final major thirds after this way; measured. Not used where the last close is written major third first.

### Last bass ways · Third from the fourth
`CadenceProfile/LastBassWays/ThirdFromTheFourth`

Of his closes in which the bottom voice comes to the final from the fourth (the plagal close), the share whose last sonority holds a major third over the final. When that way is drawn, a draw at this share decides whether a voice above the bottom is planned to close on the major third; otherwise none is. A share from 0 to 1; measured: in every mode every such close of his holds it. Not used where the last close is written major third first.

### Last bass ways · Third by step
`CadenceProfile/LastBassWays/ThirdByStep`

Of his closes in which the bottom voice comes to the final by step from above, the share whose last sonority holds a major third over the final. When that way is drawn, a draw at this share decides whether a voice above the bottom is planned to close on the major third; otherwise none is. A share from 0 to 1; larger gives more final major thirds after this way; measured. Not used where the last close is written major third first.

### Last bass ways · Third after the fifth · From the second
`CadenceProfile/LastBassWays/ThirdAfterTheFifth/FromTheSecond`

"Third after the fifth": the bottom voice has come to the final from the fifth. "From the second": the voice closing on the major third comes to it from the second above the final, rising a step. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fifth · From the fourth
`CadenceProfile/LastBassWays/ThirdAfterTheFifth/FromTheFourth`

"Third after the fifth": the bottom voice has come to the final from the fifth. "From the fourth": the voice closing on the major third comes to it from the fourth above the final, falling a semitone. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fifth · From the fifth
`CadenceProfile/LastBassWays/ThirdAfterTheFifth/FromTheFifth`

"Third after the fifth": the bottom voice has come to the final from the fifth. "From the fifth": the voice closing on the major third comes to it from the fifth above the final, falling a third. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fifth · Itself
`CadenceProfile/LastBassWays/ThirdAfterTheFifth/Itself`

"Third after the fifth": the bottom voice has come to the final from the fifth. "Itself": the voice closing on the major third is already on it, and holds it over or strikes it again. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fourth · From the second
`CadenceProfile/LastBassWays/ThirdAfterTheFourth/FromTheSecond`

"Third after the fourth": the bottom voice has come to the final from the fourth (the plagal close). "From the second": the voice closing on the major third comes to it from the second above the final, rising a step. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fourth · From the fourth
`CadenceProfile/LastBassWays/ThirdAfterTheFourth/FromTheFourth`

"Third after the fourth": the bottom voice has come to the final from the fourth (the plagal close). "From the fourth": the voice closing on the major third comes to it from the fourth above the final, falling a semitone. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fourth · From the fifth
`CadenceProfile/LastBassWays/ThirdAfterTheFourth/FromTheFifth`

"Third after the fourth": the bottom voice has come to the final from the fourth (the plagal close). "From the fifth": the voice closing on the major third comes to it from the fifth above the final, falling a third. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after the fourth · Itself
`CadenceProfile/LastBassWays/ThirdAfterTheFourth/Itself`

"Third after the fourth": the bottom voice has come to the final from the fourth (the plagal close). "Itself": the voice closing on the major third is already on it, and holds it over or strikes it again. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after a step · From the second
`CadenceProfile/LastBassWays/ThirdAfterAStep/FromTheSecond`

"Third after a step": the bottom voice has come to the final by step from above. "From the second": the voice closing on the major third comes to it from the second above the final, rising a step. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after a step · From the fourth
`CadenceProfile/LastBassWays/ThirdAfterAStep/FromTheFourth`

"Third after a step": the bottom voice has come to the final by step from above. "From the fourth": the voice closing on the major third comes to it from the fourth above the final, falling a semitone. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after a step · From the fifth
`CadenceProfile/LastBassWays/ThirdAfterAStep/FromTheFifth`

"Third after a step": the bottom voice has come to the final by step from above. "From the fifth": the voice closing on the major third comes to it from the fifth above the final, falling a third. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last bass ways · Third after a step · Itself
`CadenceProfile/LastBassWays/ThirdAfterAStep/Itself`

"Third after a step": the bottom voice has come to the final by step from above. "Itself": the voice closing on the major third is already on it, and holds it over or strikes it again. The value is that approach's share among his voices on the third after this way (the four approaches' shares add up to 1). The approach is drawn at these shares; the others follow as fallbacks, most common first; 0 means never planned. Measured.

### Last close procedures · Procedure
`CadenceProfile/LastCloseProcedures/Procedure`

For each mode, the procedure that writes the piece's last close. "LowestVoiceFirst": the bottom voice's way to the final is drawn first, then whether the last sonority holds the major third; the third is given up where no voice can take it. "MajorThirdFirst": the last sonority always holds the major third; its voice is drawn first, at the "Third voice" counts, and its approach and third are binding, the bottom voice's way yielding instead. Shipped: Phrygian major third first (all 35 of his Phrygian movements end with it), the other modes lowest voice first. Major third first applies only where the given chant is not sung.

### Last close procedures · Third voice · Top
`CadenceProfile/LastCloseProcedures/ThirdVoice/Top`

For each mode, how many of Palestrina's four-voice movements whose last sonority holds a major third have it in the top voice. A count used as a relative weight with the counts for the second and third voices from the top: under "MajorThirdFirst" the voice that takes the third is drawn in proportion to the three, and a voice whose range cannot hold the third gives way to the next by weight; "LowestVoiceFirst" does not read it. Larger makes the top voice take the third more often. Measured.

### Last close procedures · Third voice · Second from top
`CadenceProfile/LastCloseProcedures/ThirdVoice/SecondFromTop`

For each mode, how many of Palestrina's four-voice movements whose last sonority holds a major third have it in the second voice from the top. A count used as a relative weight with the counts for the top voice and the third from the top: under "MajorThirdFirst" the voice that takes the third is drawn in proportion to the three, and a voice whose range cannot hold the third gives way to the next by weight; "LowestVoiceFirst" does not read it. Larger makes this voice take the third more often. Measured.

### Last close procedures · Third voice · Third from top
`CadenceProfile/LastCloseProcedures/ThirdVoice/ThirdFromTop`

For each mode, how many of Palestrina's four-voice movements whose last sonority holds a major third have it in the third voice from the top (in four voices, the voice just above the bottom; with more voices, every voice from there down to the one above the bottom takes this weight). A count used as a relative weight with the other two: under "MajorThirdFirst" the voice that takes the third is drawn in proportion to them; "LowestVoiceFirst" does not read it. Larger makes this voice take the third more often. Measured.

### Leading note tritone share
`CadenceProfile/LeadingNoteTritoneShare`

The share of the closes inside the piece, among those that qualify, at which the cadence is planned with the leading note's tritone. A share from 0 to 1; 0 means never. A close qualifies when all of this holds: the chant sounds and steps down a tone onto its last note of the phrase; a voice above the chant rises a semitone onto the closing tone (the leading note); that leading note can be struck on the weak minim and last a minim (the chant's note before its last is a semibreve from the bar's start or a minim from the bar's middle, or the cadence's suspension is staged); the close is not evaded; it is not the piece's last close. At such a close every written voice below the chant is silent through the chant's last two notes of the phrase, so the chant is the lowest voice and steps down a tone; one voice above the chant, other than the voice with the leading note, holds the fourth degree above the closing tone through the chant's note before its last and then goes down to the third of the close (four times in five) or up to its fifth. While the leading note sounds, it stands a tritone from that held fourth degree, with the chant's note the lowest: a diminished triad with its third lowest, for a minim. The two notes of the tritone show "Dissonance treatment: tritone of the cadence" on the Annotations tab of their Event Properties window. Measured in Palestrina's four-voice movements: the leading note stands a tritone from another voice just before the arrival in 25.1% of the suspension cadences (1.9 a movement), and in 81.9% of those the lowest sounding voice is the one that steps down to the closing tone. The shipped value is fitted, not Palestrina's share: the closes that qualify are far fewer than his suspension cadences, and at 1 the program's diminished triads still stand below his count. The second writing technique plans no closes of this kind, so the value changes nothing there. Larger: more such closes. Shipped: 1.

### Tritone partner closes on the third share
`CadenceProfile/TritonePartnerClosesOnTheThirdShare`

At a cadence planned with the leading note's tritone: the share at which the voice that holds the tritone goes down to the third above the closing tone. At the others it goes up to the fifth. A share from 0 to 1. Read only where "Leading note tritone share" plans such a cadence. 0.805, measured in Palestrina's four-voice movements.

### Chant lengthened for the suspension
`CadenceProfile/ChantLengthenedForTheSuspension`

Yes: at a close inside the piece where the sung chant lands on the mode's final, the chant's note before its last is held a semibreve, so that the voice above can sing the cadence's suspension against it; every later note of the chant moves later by the time added and the piece is that much longer. The pitches, and every earlier note, stay as they were. It is done only where the suspension then takes Palestrina's form: the chant's note before its last already begins a semibreve (the dissonance falls on the strong minim), and the note before that runs into it with no rest and is a whole number of minims (the voice above holds its preparation over it, for a minim or more). The lengthened note shows "Relation to source: lengthened for the cadence's suspension" on the Annotations tab of its Event Properties window. Measured in Palestrina's four-voice movements: the voice that steps down to the final holds its note before the final a semibreve or longer in 99.8% of his suspension cadences, the dissonance begins at the start of a semibreve in 98.1%, and the suspended note is prepared for more than a crotchet in 99.8%. It applies where the chant is sung as the cantus firmus and the piece takes the melody's own length (the Studio's Audit); a span in a score is not lengthened, and the second writing technique does not sing the chant. No: the chant keeps its rhythm, and the suspension is staged only where both of its notes before the close are a semibreve or longer. Shipped: yes.

### Chant note before also lengthened for the suspension
`CadenceProfile/ChantNoteBeforeAlsoLengthenedForTheSuspension`

An experiment, read only while "Chant lengthened for the suspension" is yes. Yes: at a close inside the piece where the pitches allow the cadence's suspension but the chant's note before its last does not begin a bar, the chant's note before that one is lengthened as well, by the one to three crotchets that bring the next note to the start of a bar; then the note before the last is held a semibreve and the suspension is sung against it. It is done only where the lengthened note comes out a minim or a semibreve: a crotchet becomes a minim (one crotchet added) or a semibreve (three added), a minim becomes a semibreve (two added); where it would come out any other length the close is left as it is. Every later note of the chant moves later by the time added. The lengthened note shows "Relation to source: lengthened to bring the cadence's suspension to a bar's start" on the Annotations tab of its Event Properties window. Measured in Palestrina's four-voice movements: at his suspension cadences the voice that steps down to the final sings a minim before its semibreve in 54.1% and a semibreve in 21.1% (a crotchet or less in 21.3%; a dotted minim in 0.6%). No: only the note before the last is lengthened, and only where it already begins a bar. Shipped: no.

### Suspension at the Phrygian close
`CadenceProfile/SuspensionAtThePhrygianClose`

An experiment. Yes: the cadence's suspension is staged where the sung chant comes down a semitone onto its last note of the phrase (F to E), as it is where the chant comes down a tone. The voice above holds the closing tone's octave over the chant's note before its last (a seventh), falls a whole tone (to a sixth), and rises a whole tone back as the chant lands; no note is raised. With "Chant lengthened for the suspension" on, the chant's note before its last is held a semibreve at these closes too. Measured in Palestrina's four-voice movements: the voice that steps down to the closing tone comes down a semitone in 16.8% of the suspension cadences that have such a voice (1.04 a movement; 35.9% in his Phrygian movements), and the program as shipped writes none. No: no suspension is staged at such a close. Shipped: no.

### Suspension cadences on other degrees
`CadenceProfile/SuspensionCadencesOnOtherDegrees`

An experiment. Yes: the cadence's suspension is staged at a close inside the piece where the sung chant's phrase ends on a degree other than the mode's final (the fifth, the fourth, the third, the sixth), wherever its pitches and note lengths allow it; such a close is then a full close and is not evaded. A close on another degree where no suspension can be staged stays as it was. With "Chant lengthened for the suspension" on, the chant's note before its last is held a semibreve at these closes too. Measured in Palestrina's four-voice movements: 58.9% of his suspension cadences fall on a degree other than the final (4.45 a movement: the fifth 24.4%, the fourth 14.6%, the third 6.6%, the second 5.0%, the sixth 4.5%, the seventh 3.8%), and the program as shipped writes none there. No: inside the piece the suspension is staged only where the chant lands on the mode's final. Shipped: yes (no before 31 December 2026).

### Suspension cadences between two written voices
`CadenceProfile/SuspensionCadencesBetweenTwoWrittenVoices`

An experiment. Yes: at a close inside the piece where no suspension is staged against the sung chant as the voice that steps down, two written voices make the suspension cadence, and the chant holds another tone of it through its note before the last, a semibreve from the start of a bar. One written voice steps down onto the arrival tone (the tone the two reach together); the other holds the arrival tone over as the dissonance, falls to the leading note on the weak minim, and returns to it. Three cases, by the tone the chant holds; the examples are for an arrival on D. The chant holds the fifth above the arrival tone (A): the two written voices above the chant make the cadence, and the written voice below the chant holds the fifth through the chant's held note and then falls a fifth or rises a fourth to the arrival tone, or is silent through the chant's last two notes where its range does not hold that. The chant holds the fourth above the arrival tone (G): the lowest written voice below the chant steps down onto the arrival tone and a written voice above carries the leading note; where the stepping voice falls a whole tone the leading note stands a tritone from the chant's tone, and this case is drawn at "Leading note tritone share". The chant holds the stepping voice's own tone (E): a written voice above sings that tone an octave higher and steps down, or the lowest written voice sings it an octave lower and steps down. The chant's last note is then the third or the sixth of the arrival, or the arrival tone itself. A close where the chant's last note is the fifth of the arrival is left as it was: the arrival tone would stand a fourth above the chant in the top voice, which the program writes before any voice under the chant. Where the chant's notes fit several arrival tones, one is drawn at the style's seven cadence-degree shares. Such a close is a full close and is not evaded. With "Chant lengthened for the suspension" on, the chant's note before its last is held a semibreve at these closes too. Measured in Palestrina's four-voice movements: another voice sings on through the arrival in 81.7% of the suspension cadences; a voice that is neither of the two cadencing voices holds one note through the semibreve before the arrival in 56.0%, and that note is the fifth above the arrival tone in 64.3%, the fourth in 21.1%, the stepping voice's own tone in 13.2%. It applies where the chant is sung as the cantus firmus; the second writing technique does not sing the chant. No: a suspension cadence is planned only where the chant itself steps down onto its last note of the phrase. Shipped: no.

### Between two written voices share
`CadenceProfile/BetweenTwoWrittenVoicesShare`

Read only while "Suspension cadences between two written voices" is yes. The share of the closes that fit that cadence at which it is planned. A share from 0 to 1; 0 means never. A close fits when the chant's last three notes of the phrase allow one of the three cases on an arrival tone of the mode that has a perfect fifth above it in the mode, the chant's note before its last is, or is lengthened to, a semibreve from the start of a bar, and written voices have the cadence's tones in their ranges. Smaller: fewer such cadences. Shipped: 1.

### Chant two notes before lengthened for the suspension
`CadenceProfile/ChantTwoNotesBeforeLengthenedForTheSuspension`

An experiment, read only while "Chant note before also lengthened for the suspension" is yes. Yes: at a close inside the piece where the pitches allow the cadence's suspension, and lengthening the chant's one note before the held note does not bring the held note to the start of a bar with a minim or a semibreve before it, the chant's two notes before the held note are lengthened: each to a minim or a semibreve, by the least time that serves, and where two ways add the same time, the one that adds less to the earlier note. So a crotchet before a held note on the bar's third crotchet becomes a minim, and the crotchet before it a minim too (one crotchet added to each); a crotchet before a held note that already begins a bar becomes a semibreve, and the crotchet before it a minim (four crotchets added). The three notes must run into each other with no rest. Every later note of the chant moves later by the time added. Each lengthened note shows "Relation to source: lengthened to bring the cadence's suspension to a bar's start" on the Annotations tab of its Event Properties window. Why: with only the one note lengthened, the chant's notes take the suspension at about half of the closes whose pitches allow it (3.46 of 6.90 a piece). No: only the one note before the held note is lengthened, and only where it comes out a minim or a semibreve. Shipped: no.

### Rising voice closes in its own range
`CadenceProfile/RisingVoiceClosesInItsOwnRange`

Yes as shipped since 31 December 2026 (an experiment of 2026-12-08, off before). It acts only in pieces whose frame is silent (a composed cantus voice). No: at a cadence the voice that rises a step onto the arrival note takes the note an octave above the frame's closing tone, and where that note lies outside its range it takes no part in the cadence, so that no suspension is sung there (39 planned cadences in 100, measured). Yes: where that note lies outside its range, the voice arrives on the highest note of the same name its range holds, and the cadence keeps its rising voice and its suspension. Where the note an octave above the frame's tone lies inside the range, nothing changes.

### Inner voice rises to the goal share
`CadenceProfile/InnerVoiceRisesToTheGoalShare`

It acts only in pieces whose frame is silent (a composed cantus voice). The share of the cadences, 0 to 1, at which an inner voice, and not the top voice, rises by step to the closing note. The top voice then closes on that note, its third or its fifth, by the three "Top voice closes on" weights. 0, as shipped for Palestrina and Lassus: the top voice rises wherever its range lets it. 0.85 for Gesualdo: in the finished pieces an inner voice rises at 74 cadences of 100, in Gesualdo's madrigals at 73.

### Lower inner voice rises share
`CadenceProfile/LowerInnerVoiceRisesShare`

Read only where "Inner voice rises to the goal share" is above 0. Of the cadences at which an inner voice rises to the closing note, the share, 0 to 1, at which it is the lower of the two inner voices. 0.33 as shipped for Gesualdo.

### Full cadence share on the final
`CadenceProfile/FullCadenceShareOnTheFinal`

It acts only in pieces whose frame is silent (a composed cantus voice). The share, 0 to 1, of the sections inside the piece closing on the mode's final whose cadence is carried out as a full cadence; the other sections of that kind end in a weak close with no suspension. The piece's last cadence is always full. 1 as shipped: every one; 0.3 for Gesualdo. Measured on 2026-12-08 with the cadence experiments on: at 1 the pieces hold 5.84 full cadences on the final in 100 semibreves against Palestrina's 2.48, which gives 0.42.

### Full cadence share on the fifth
`CadenceProfile/FullCadenceShareOnTheFifth`

The same share for the sections closing on the mode's fifth. Read only while "Suspension cadences on other degrees" is yes. 0.9 as shipped for Palestrina since 31 December 2026 (1 before); 1 for Lassus, 0.7 for Gesualdo. Measured at 1: 1.76 in 100 semibreves against Palestrina's 1.35, which gives 0.77.

### Full cadence share on other degrees
`CadenceProfile/FullCadenceShareOnOtherDegrees`

The same share for the sections closing on any degree other than the final and the fifth. Read only while "Suspension cadences on other degrees" is yes. 1 as shipped, 0.7 for Gesualdo. Measured at 1: 2.16 in 100 semibreves against Palestrina's 2.01, which gives 0.93.

### Suspension at a full stop share
`CadenceProfile/SuspensionAtAFullStopShare`

It acts only where "Full stop at section end share" is above 0, as in Gesualdo's style. The share, 0 to 1, of the full stops (the places inside the piece where all voices stop together and rest) whose cadence has a suspension: a voice holds its note into the next chord, where it is dissonant, and then steps down. At the others the voices come to the same chord without the held note. The three shares above do not act on full stops. Shipped: 1, every one, for Palestrina and Lassus, who have no full stops as shipped; 0.25 for Gesualdo. Measured: Gesualdo has a suspension cadence before 19 of 100 silences of all voices in his madrigals; at 1 the program has one before 85.

### Lowest voice steps down under the suspension share
`CadenceProfile/LowestVoiceStepsDownUnderTheSuspensionShare`

Shipped: 0.95 for Palestrina (0.78 before 31 December 2026), 0.25 for Lassus, 0.35 for Gesualdo. Where the given melody is not sung as written (a composed cantus voice): the share of the full cadences inside the piece at which the lowest voice comes to its closing note by a whole-tone step from above, the held note a seventh over it and resolving to a sixth, in place of leaping from the fifth above or the fourth below. Not taken where the mode's note above the closing note is a semitone, nor at the piece's last cadence. At 0 the lowest voice steps only where neither leap fits its range. Measured: at Palestrina's full cadences the lowest voice sounding is the voice that steps down at 64 in 100 (60 to 73 by mode) and leaps at 36; in the program's pieces at 0 it steps at 9 in 100.

### Voice above steps down over the suspension share
`CadenceProfile/VoiceAboveStepsDownOverTheSuspensionShare`

Shipped: 0.26 for Palestrina, 0 for Lassus and Gesualdo. Where the given melody is not sung as written (a composed cantus voice): the share of the full cadences inside the piece at which the highest voice steps down a whole tone onto the closing note, and a voice under it holds the note and rises: the held note a second or a ninth under the stepping voice's, resolving to a third. The lowest voice leaps from the fifth above or the fourth below. It is drawn before "Lowest voice steps down under the suspension share", which is read at the cadences this share leaves. Not taken where the mode's note above the closing note is a semitone, nor at the piece's last cadence. At 0 the held note is always above the voice that steps down. Measured: a fifth of Palestrina's suspension cadences have the held note under the stepping voice (1.52 in 100 semibreves); the highest voice steps down in 62 of 100 of them.

### Voice above steps down also around a given melody
`CadenceProfile/VoiceAboveStepsDownAlsoAroundAGivenMelody`

No: in a piece written around a melody that stands in the score, or around any notes on the page, "Voice above steps down over the suspension share" is read as 0. Yes: it is read there too. No as shipped. Measured on 96 pieces around a melody: the typical time to write one was 4.6 seconds with that cadence and 2.7 without it.

### Inner voice steps down under the suspension share
`CadenceProfile/InnerVoiceStepsDownUnderTheSuspensionShare`

Where the given melody is not sung as written (a composed cantus voice): the share of the full cadences inside the piece at which a voice between the lowest and the highest steps down a whole tone onto the goal note. It strikes the note above the goal together with the dissonance and holds it for the measure. The lowest such voice is taken first. At half of these places it comes down from the fourth above the goal in two half notes before the step. The voice beside it takes the third over the goal note at four places of five. Only where the lowest voice comes from the fifth; not at the piece's last cadence. Where such a note cannot be sung, the voice is written freely there. 0, as shipped for Palestrina: never planned. 0.9 as shipped for Lassus. Measured: at 56 of 100 suspension cadences of Lassus's four-voice Masses and motets some voice steps down so, the tenor under the soprano at 32; in the program's Lassus pieces at 50, the tenor under the soprano at 35 (at 0: 26 and 5).

### Higher inner voice steps down share
`CadenceProfile/HigherInnerVoiceStepsDownShare`

Read only where "Inner voice steps down under the suspension share" is above 0. Where the lowest inner voice cannot step down to the closing tone: the share at which a higher inner voice does so in its place. A share from 0 to 1. 0.25, set from Lassus's 119 suspension cadences for four voices.

### Inner step comes down from the fourth share
`CadenceProfile/InnerStepComesDownFromTheFourthShare`

Read only where "Inner voice steps down under the suspension share" is above 0. The share of those cadences at which the inner voice comes down to its step from the fourth above the closing tone, in two half notes. A share from 0 to 1. 0.5, chosen by the program's builder; the finished pieces keep about one in three of them.

### Third beside the inner step share
`CadenceProfile/ThirdBesideTheInnerStepShare`

Read only where "Inner voice steps down under the suspension share" is above 0. The share of those cadences at which the voice beside the stepping one closes on the third above the closing tone. A share from 0 to 1. 0.8, set so that the third sounds there as often as in Lassus (70 of 100).

### Inner voice closes on the goal weight
`CadenceProfile/InnerVoiceClosesOnTheGoalWeight`

Where the given melody is not sung as written: the note an inner voice is planned to close on at a cadence. This is the weight of the closing tone itself, in any octave, beside the weights of its fifth and its third; only the proportions matter. 21.8, from 48,958 arrivals of Palestrina's inner voices.

### Inner voice closes on the fifth weight
`CadenceProfile/InnerVoiceClosesOnTheFifthWeight`

Where the given melody is not sung as written: the note an inner voice is planned to close on at a cadence. This is the weight of the fifth above the closing tone; only the proportions matter. 17.7, from the same arrivals of Palestrina's inner voices.

### Inner voice closes on the third weight
`CadenceProfile/InnerVoiceClosesOnTheThirdWeight`

Where the given melody is not sung as written: the note an inner voice is planned to close on at a cadence. This is the weight of the third above the closing tone; only the proportions matter. 14, from the same arrivals of Palestrina's inner voices.

### Top voice closes on its highest note share
`CadenceProfile/TopVoiceClosesOnItsHighestNoteShare`

Where the given melody is not sung as written, and the closing note of a cadence is also the highest note of the top voice's range: the share of those cadences at which the top voice closes on that note. At the others it rises to the same note an octave lower, or an inner voice takes the rising step and the top voice closes on another note of the chord. A share from 0 to 1; 1 = always. 0.08 as shipped for Palestrina and 0.07 for Lassus, each his own share. 0.05 for Gesualdo.

### Top voice rises to the lower octave share
`CadenceProfile/TopVoiceRisesToTheLowerOctaveShare`

Read where the top voice does not close on its highest note ("Top voice closes on its highest note share"). The share of those cadences at which it rises by step to the closing note an octave lower, if its range holds that note. A share from 0 to 1. 0.15 as shipped for Palestrina and 0.12 for Lassus, each his own share.

### Top voice closes on the lower goal weight
`CadenceProfile/TopVoiceClosesOnTheLowerGoalWeight`

Read where an inner voice takes the rising step because the closing note is the top voice's highest note. The weight of the closing note in a lower octave as the top voice's last note, beside the weights of its third and its fifth; only the proportions matter. 22.1 as shipped for Palestrina, measured in his four-voice movements; 7.2 for Lassus, measured in six of his Masses.

### Top voice closes on the third weight
`CadenceProfile/TopVoiceClosesOnTheThirdWeight`

Read where an inner voice takes the rising step because the closing note is the top voice's highest note. The weight of the third above the closing note as the top voice's last note; only the proportions matter. 32.5 as shipped for Palestrina, measured in his four-voice movements; 52.4 for Lassus, measured in six of his Masses.

### Top voice closes on the fifth weight
`CadenceProfile/TopVoiceClosesOnTheFifthWeight`

Read where an inner voice takes the rising step because the closing note is the top voice's highest note. The weight of the fifth above the closing note as the top voice's last note; only the proportions matter. 11.5 as shipped for Palestrina, measured in his four-voice movements; 7.1 for Lassus, measured in six of his Masses.

### Supplementum share
`CadenceProfile/SupplementumShare`

The share of the pieces that go on after the last cadence. The highest voice that ended on the final keeps it to the end, and the others move under or around it, a new chord every measure for one to three measures: to the fourth degree and back, to the fourth degree twice, or to the sixth degree and the fourth. The lowest voice then rises a fifth or falls a fourth to the final, and the last chord, two measures long, has the major third. The word is Joachim Burmeister's. Where no voice but the lowest ends on the final, the piece ends as composed. Only for a piece composed from its own plan, not over a span of a score. 0, as shipped for Palestrina: never. 0.45 as shipped for Lassus: 8 of 17 four-voice motets and songs of Lassus go on so.

### Closing repetition share
`CadenceProfile/ClosingRepetitionShare`

The share of the pieces whose closing passage is sung again: three to twelve measures, note for note, in the same voices. The passage begins where no voice holds a note over, best where the voices breathe or a phrase begins; where no place fits, the piece ends as composed. Only for a piece composed from its own plan, not over a span of a score. 0, as shipped for Palestrina: never. 0.4 as shipped for Lassus: 8 of 21 four-voice motets and songs of Lassus repeat a passage in their second half.

### Cadence formula share
`CadenceProfile/CadenceFormulaShare`

0 as shipped for Palestrina and Lassus, 1 for Gesualdo. Read under the writing technique "By length pitch together", in a piece of four generated voices.

Gesualdo's style has formulas of its own, counted in 107 madrigals for five voices. They are drawn at all three kinds of cadence: the rising voice comes from a sharpened note, or rises a semitone of the scale, or rises a whole tone while the lowest voice falls a semitone. "Inner voice rises to the goal share" says which voice rises. The piece's last cadence has no formula, nor has a cadence at which a soggetto's entry needs other notes.

The rest of this entry is about Palestrina's formulas. 0: at a cadence only the rising voice's notes and the lowest voice's two notes are fixed, and the two other voices are free. Above 0 (1 = wherever it can be done): at that share of the cadences inside the piece where a voice rises a semitone from a sharpened note onto the goal note, one formula is drawn for the three lower voices from Palestrina's commonest (twelve where all four voices sound, seven where one voice rests through the cadence). The lowest voice's two notes are fixed. Each of the two other voices is required to sing its note of the formula, in any octave of its range, for as long as the sharpened note sounds, and its next note at the arrival, in a rhythm of its own. Where the formula has a voice hold the fourth over the arrival and fall to the third a minim later, and where a voice's two notes of the formula are one and the same note (the fifth, mostly), the voice may hold that note over the arrival, for a minim or to the end of the arrival's bar; where it cannot, it strikes its note at the arrival. When the piece is finished, its cadences of this kind are gone over once more, each change made only where the rules of the style allow it. Where the lowest voice comes from the fifth, another voice that stands on the fifth and leaves it strikes it again. A fifth struck again is made one held note at 45 in 100 of the places, and a fourth falling to the third is held a minim longer. Beside a held fourth the other voice may strike the sixth and fall to the fifth with it. A voice the formula does not govern is held to the chord while the sharpened note sounds: the three lower voices do not stand on one note name, two voices above the lowest do not both take the second above the goal note, over the lowest voice's fifth such a voice takes the second or the fifth, and over the lowest voice's second it takes the fourth where it can. At the arrival such a voice does not take the sixth above the goal note, the two voices beside the rising and the lowest do not both take the third or both the fifth, and they seldom leave the chord without a fifth. Example on D, the rising voice singing D, C sharp, D: lowest voice A to D, one voice E to F sharp, one voice staying on A. A voice that sings a soggetto's entry through the cadence keeps the entry's notes, and the formula is drawn to agree with them. At those cadences the voice that rises is drawn too: the highest voice at 40 in 100, the voice between the two others at 33, the voice below them at 27. Where a voice cannot sing its note of the formula it is written freely there. Measured at 1 (96 pieces, 2026-12-14; Palestrina's figure, then the program's). While the sharpened note sounds: lowest voice on the fifth with the two others on the second and the fifth 56.5 and 56.3 in 100 cadences; the lowest voice coming from the fifth 60.9 and 62.1. At the arrival: the two other voices on the goal note and the third 12.5 and 13.0, on the goal note and the fifth 14.1 and 14.6, a sixth in the chord 6.2 and 6.1. Not met: with the lowest voice on the second, the others on the second and the fourth 7.0 and 14.9, both on the fourth 24.2 and 20.5. Within a tenth of his figure: a voice striking the fifth again at the arrival 28.2 and 25.5, a voice holding the fourth over the arrival 15.2 and 14.2, a voice holding the fifth over the arrival 20.5 and 19.1, the fourth and the fifth together at the arrival 12.8 and 11.6 (576 cadences, 2026-12-16). 80 to 87 of the 96 pieces were generated within the time limit, 92 at 0. Not yet done for Palestrina: the piece's last cadence, cadences on C, F and E, and a cadence at which a voice stops before the arrival.

### Cadence formula third raised share
`CadenceProfile/CadenceFormulaThirdRaisedShare`

Read only where "Cadence formula share" is above 0. Where the scale's own third above the goal note is minor (F above D): the share of those cadences at which the formula's third is the major one (F sharp). 0.25 as shipped, Palestrina's share inside a movement; 0.86 for Gesualdo.

## Sonority profile
`SonorityProfile`

Figures and prices for what the voices sound together: the tension ceilings by place in the bar, how long a dissonance may last, the suspension and the voice that strikes against the held note, the voices beside a sung chant, the third in the lowest voice, the two forms of a degree such as B flat and B natural, and the piece's last sonority. The search for the next notes reads them as refusals and prices; the five measured shares at the top are not read yet.

### Triad time share
`SonorityProfile/TriadTimeShare`

The share of the music's sounding time in which a complete triad sounds. A share from 0 to 1 of the time; a larger number would mean more complete triads. Measured in Palestrina's music: 58.2% (64.2% of the time three or more voices sound; the old 37-movement sample gave 60.8%). The program does not read it while composing, so changing it changes nothing in the music written.

### Root position share
`SonorityProfile/RootPositionShare`

Of the time a complete triad sounds, the share in which it stands in root position (first inversion 19.9%, six-four 2.9%). A share from 0 to 1; a larger number would mean fewer inversions. Measured in Palestrina's music: 77.2% (the old sample gave 79.3%). The program does not read it while composing, so changing it changes nothing in the music written.

### Root doubled share
`SonorityProfile/RootDoubledShare`

In complete triads of four or more voices, the share of their time in which the root is doubled (the fifth 30.1%, the third 24.4%: a doubled third is ordinary). A share from 0 to 1. Measured in Palestrina's music: 72.8% (the old sample gave 74.3%). The program does not read it while composing, so changing it changes nothing in the music written.

### Root motion fifth class share
`SonorityProfile/RootMotionFifthClassShare`

Of the moves from one complete triad straight to another with a different root, the share in which the root moves by a fifth or a fourth (by step 17.2%, by a third 26.3%). A share from 0 to 1 of such moves. Measured in Palestrina's music: 48.8%, counted by time slices (other ways of counting give 46.1%, 38.6% and 32.2%; the old sample gave 52.8%). The program does not read it while composing, so changing it changes nothing in the music written.

### Dissonance resolves to triad share
`SonorityProfile/DissonanceResolvesToTriadShare`

Of the dissonant sonorities, the share that go on to a complete triad. A share from 0 to 1. Measured in Palestrina's music: 83.1% (the old sample gave 85.1%). The program does not read it while composing, so changing it changes nothing in the music written.

### Dissonant vertical cap quarters
`SonorityProfile/DissonantVerticalCapQuarters`

The longest time, in crotchets, a note may stand dissonant without a break: a second or seventh against any sounding voice, or a fourth or tritone above the lowest voice. A note whose dissonant stretch is longer is refused. It applies to struck dissonances and to held notes dissonant from the start of a bar (the suspension's form). Shipped 2, a minim; a suspension's minim sits exactly at it and passes. Larger admits longer dissonances; 0 means no limit. Measured: 99.1% of Palestrina's dissonant notes lie within a minim.

### Off grid ceiling scale
`SonorityProfile/OffGridCeilingScale`

Multiplies the tension ceiling (the program's measure of all the pitches sounding at once) for notes struck off the minims: on the bar's second or fourth crotchet, or on shorter values. Above its ceiling a sonority is admitted only where the tone causing it is prepared or bound to resolve; otherwise the note is refused. 1 keeps the flat ceiling; larger admits harsher sonorities there. Shipped 2.5, set by hand from a measured figure: off the minims Palestrina stands above the flat ceiling 58.4% of the time, his top tenth at 2.67 times it.

### Strong minim ceiling scale
`SonorityProfile/StrongMinimCeilingScale`

Multiplies the tension ceiling (the program's measure of all the pitches sounding at once) for notes struck on the bar's first minim. Above its ceiling a sonority is admitted only where the tone causing it is prepared or bound to resolve; otherwise the note is refused. 1 keeps the flat ceiling; larger admits harsher sonorities there. Shipped 1: Palestrina stands above the flat ceiling 13.4% of the time there, which the prepared suspension already accounts for.

### Weak minim ceiling scale
`SonorityProfile/WeakMinimCeilingScale`

Multiplies the tension ceiling (the program's measure of all the pitches sounding at once) for notes struck on the bar's second minim, its middle (a single note struck after the bar's start counts here too). Above its ceiling a sonority is admitted only where the tone causing it is prepared or bound to resolve. 1 keeps the flat ceiling; larger admits harsher sonorities there. Shipped 1: Palestrina stands above the ceiling only 7.9% of the time there; that strictness lies in the dissonance devices, not in the ceiling.

### Outlier tension scale
`SonorityProfile/OutlierTensionScale`

A sonority whose tension exceeds its ceiling for its place in the bar (the ceiling times that place's scale) by more than this factor is refused outright: no preparation or resolution can admit it, and the search tries other notes. A factor; larger lets harsher sonorities through by way of a resolution, smaller refuses more. Shipped 2, set by hand; no measurement backs it yet. The case that led to it: a C natural struck against a planned C sharp.

### Dissonant hold cap quarters
`SonorityProfile/DissonantHoldCapQuarters`

A tighter limit, in crotchets, for a held note that becomes dissonant while it is held, the dissonance beginning after the start of a bar (not in the suspension's form): that dissonant stretch may last at most this long, or the note is refused. Struck dissonances and suspensions keep the longer limit of "Dissonant vertical cap quarters". Shipped 1, a crotchet: Palestrina's such holds lie within a crotchet 98% of the time. Larger admits longer dissonant holds; 0 means no separate limit.

### Held suspension preference
`SonorityProfile/HeldSuspensionPreference`

Lowers the cost of a note that makes a suspension: it strikes against a held note that thereby becomes a suspension, or it will be held over the bar line against a voice already written there, or it is the consonant fourth on the bar's middle. A preference, taken once per note; larger makes suspensions more frequent. Shipped 30, fitted: held-over notes made suspensions rose from 6.6% at 0 to 8.9% at 30 and levelled off after (Palestrina 43.8%, out of reach). The technique that takes length and pitch together uses its own value for each mode.

### Agent octave at resolution price
`SonorityProfile/AgentOctaveAtResolutionPrice`

At a suspension, the striking voice (the voice that struck against the held note) standing an octave from the resolution tone when the held note resolves. This price is added to the note's cost once for each such octave; larger makes it rarer, 0 leaves it free. Shipped 300, fitted toward Palestrina's 0.66% of striking voices. The unison with the resolution tone (his 0.15%) is refused outright.

### Agent moves at resolution price
`SonorityProfile/AgentMovesAtResolutionPrice`

Added to the cost of a note that makes a suspension whose striking voice (the voice that struck against the held note) strikes a new note at the moment the held note resolves, instead of holding through the resolution. Larger makes the striking voice hold through more often; 0 leaves it free. Shipped 30, fitted: Palestrina's striking voice holds through the resolution 64.8% of the time, moves by step 30.0%, leaps 5.2%.

### Agent leap at resolution price
`SonorityProfile/AgentLeapAtResolutionPrice`

Added to the cost of a note when the striking voice of a suspension (the voice that struck against the held note) leaves its strike note by a leap, more than a whole tone, at the resolution. Larger makes such leaps rarer; 0 leaves them free. Shipped 30, fitted: Palestrina's striking voice leaps there 5.2% of the time, moves by step 30.0%, holds through 64.8%.

### Held dissonance against one note name refused
`SonorityProfile/HeldDissonanceAgainstOneNoteNameRefused`

Read where four or more voices sound. Yes: while a note held over the beginning of a bar is dissonant with a note struck there, the other voices sound at least two note names besides the held note's own. C held against D in three octaves is refused, and so is C held in two voices against D in two; C held against D and F is not. A note that a cadence plan or an imitation plan fixes is not judged. No: the other voices may all be on one note name. In Palestrina's four-voice movements they are in 7 of 5,426 such places. Shipped yes.

### Held dissonance others on one pitch refused share
`SonorityProfile/HeldDissonanceOthersOnOnePitchRefusedShare`

Read where three or more voices sound. The share of the bars in which no two of the other voices may stand on the same pitch, in the same octave, while a note held over the beginning of the bar is dissonant with a note struck there. A note that a cadence plan or an imitation plan fixes is not judged. 0: no such rule; 1: every bar. In Palestrina's four-voice movements two of the others stand on one pitch in 1.6 of 100 such places. Shipped 0.95, fitted by measurement.

### Held dissonance straight back refused
`SonorityProfile/HeldDissonanceStraightBackRefused`

Yes: where a note held over the beginning of a bar is dissonant there and falls a step onto a note of a crotchet or less, the voice does not go straight back to the pitch it held. C held, B for a crotchet, C again is refused. A note that a cadence plan or an imitation plan fixes is not judged. No: it may go back. In Palestrina's four-voice movements it does so in 1 of 5,426 such places. Shipped yes.

### Held dissonance doubled refused
`SonorityProfile/HeldDissonanceDoubledRefused`

Read where three or more voices sound. Yes: while a note held over the beginning of a bar is dissonant there with the lowest voice, no other voice sounds its note name, in any octave. C held over G in the lowest voice, with another C beside it, is refused. A held note that is consonant with the lowest voice and dissonant only with a higher one may be doubled. A note that a cadence plan or an imitation plan fixes is not judged. No: it may be doubled anywhere. In Palestrina's four-voice movements it is doubled in 3 of 5,087 such places. Shipped yes.

### Restruck dissonance resolution sounding refused
`SonorityProfile/RestruckDissonanceResolutionSoundingRefused`

Read where three or more voices sound. A restruck dissonance is a note that is struck on the first or the third beat of a bar, repeats the voice's note before it, is dissonant with the lowest voice or with a note struck there, and then falls a step. Yes: no other voice sounds the note it falls to, in any octave, on that beat. D struck again over A in the lowest voice, with a C beside it, is refused. A note that a cadence plan or an imitation plan fixes is not judged. No: another voice may sound it. In Palestrina's movements one does in 2 of 368 such places on the first beat and 3 of 476 on the third. Shipped yes.

### Restruck dissonance under a minim refused
`SonorityProfile/RestruckDissonanceUnderAMinimRefused`

Read where three or more voices sound. Yes: a restruck dissonance (a note that is struck on the first or the third beat of a bar, repeats the voice's note before it and is dissonant with the lowest voice or with a note struck there) lasts a minim or longer before it falls a step. A dissonant note held over that beat may fall sooner. A note that a cadence plan or an imitation plan fixes is not judged. No: it may be shorter. In Palestrina's movements it is in 4 of 368 such places on the first beat and 17 of 476 on the third. Shipped yes.

### Every voice on one note name refused
`SonorityProfile/EveryVoiceOnOneNoteNameRefused`

Read where four or more voices sound. Yes: from the third bar on, no bar begins with every voice on one note name, in any octaves. The piece's last chord is not judged, nor is a note that a cadence plan or an imitation plan fixes. No: it may. It happens 3 times in Palestrina's 499 four-voice movements. Shipped yes.

### Return to a pitch another voice holds refused
`SonorityProfile/ReturnToAPitchAnotherVoiceHoldsRefused`

Yes: a voice that steps down onto a crotchet on the second or the fourth beat of a bar does not go back to the pitch it left while another voice holds that very pitch, in the same octave. B, A, B in the Tenor while the Alto holds the same B is refused; the voice may go on down instead. A note that a cadence plan or an imitation plan fixes is not judged. No: it may go back. In Palestrina's four-voice movements another voice holds the pitch at 56 of 3,063 such dissonant notes. Shipped yes.

### Four pitches step by step not struck in parallel refused
`SonorityProfile/FourPitchesStepByStepNotStruckInParallelRefused`

Read at each crotchet. Yes: four pitches that lie step by step, each a second from the next (G, A, B, C in one octave), sound together only where exactly two voices strike, both come from the note before in the same direction and both leave in the same direction. A note that a cadence plan or an imitation plan fixes is not judged. No: they may sound together anywhere. In Palestrina's 499 four-voice movements four such pitches sound together 21 times, 14 of them in this form. Shipped yes.

### Four note names step by step struck by three voices refused
`SonorityProfile/FourNoteNamesStepByStepStruckByThreeVoicesRefused`

Read at each crotchet. Yes: where four note names that lie step by step sound together, three of the pitches a second apart and the fourth in another octave (D, E, F with the C a seventh above the D), no more than two voices strike; a third holds its note or rests. A note of a given melody struck there is counted. A note that a cadence plan or an imitation plan fixes is not judged. No: three or four voices may strike there. In Palestrina's 499 four-voice movements such a place stands 84 times; exactly two voices strike at 81 of them, three at 2. Shipped yes.

### Cantus crossing price top
`SonorityProfile/CantusCrossingPriceTop`

Where the voices sing in their parts' ranges around a sung chant, the rule that keeps each voice on its own side of the chant is lifted. This price is added to the cost of a note in the top written voice that sounds below the chant. Larger makes such crossings rarer; 0 leaves them free. Shipped 0, fitted: unpriced, the top voice crosses 0.3% of the time, already under Palestrina's cantus below a tenor (0.6%).

### Cantus crossing price inner
`SonorityProfile/CantusCrossingPriceInner`

Where the voices sing in their parts' ranges around a sung chant, the rule that keeps each voice on its own side of the chant is lifted. This price is added to the cost of a note in an inner written voice that sounds on the other side of the chant from its place. Larger makes such crossings rarer; 0 leaves them free. Shipped 100, fitted: unpriced, the voice next above the chant crosses below it 17.9% of the time, at 100 about 12%; Palestrina's altus below a tenor 11.5%.

### Cantus crossing price bottom
`SonorityProfile/CantusCrossingPriceBottom`

Where the voices sing in their parts' ranges around a sung chant, the rule that keeps each voice on its own side of the chant is lifted. This price is added to the cost of a note in the bottom written voice that sounds above the chant. Larger makes such crossings rarer; 0 leaves them free. Shipped 100, fitted: the bottom voice crosses 4.9% of the time unpriced, 2.3% at 100; Palestrina's bassus above a tenor 2.8%.

### Cantus unison price top
`SonorityProfile/CantusUnisonPriceTop`

Where the voices sing in their parts' ranges around a sung chant, the unison with the chant is no longer refused. This price is added to the cost of a note in the top written voice in unison with the chant. Larger makes such unisons rarer; 0 leaves them free. Shipped 0: unpriced, the top voice is already under Palestrina's rate (0.3% against his cantus's 1.0% with a tenor), which a price cannot raise.

### Cantus unison price inner
`SonorityProfile/CantusUnisonPriceInner`

Where the voices sing in their parts' ranges around a sung chant, the unison with the chant is no longer refused. This price is added to the cost of a note in an inner written voice in unison with the chant. Larger makes such unisons rarer; 0 leaves them free. Shipped 300, fitted: unpriced 8.9%, at 300 about 6.9%, against Palestrina's altus in unison with a tenor 4.6%; above 300 nothing changes, the unison being tried last already.

### Cantus unison price bottom
`SonorityProfile/CantusUnisonPriceBottom`

Where the voices sing in their parts' ranges around a sung chant, the unison with the chant is no longer refused. This price is added to the cost of a note in the bottom written voice in unison with the chant. Larger makes such unisons rarer; 0 leaves them free. Shipped 0: unpriced, the bottom voice is already under Palestrina's rate (4.4% against his bassus's 5.3% with a tenor), which a price cannot raise.

### Last sonority other tones refused
`SonorityProfile/LastSonorityOtherTonesRefused`

Yes: at the piece's end each voice closes on the final, its fifth or its major third; the minor third and every other tone are refused. The major third is then admitted above the bottom voice even outside the mode (raised), reached only from the second, fourth or fifth above the final, or held. No: the other tones pay "Last sonority other tone price" instead; with that price at 0 the last sonority is not ruled. Measured: Palestrina's last sonority holds a minor third in 1% of Dorian and 2% of Aeolian movements, in none of the other modes.

### Last sonority other tone price
`SonorityProfile/LastSonorityOtherTonePrice`

The price on a voice closing the piece on a tone other than the final, its fifth or its major third, where those tones are not refused. A piece that cannot be finished in its last phrase under the refusal is written once more with the refusal lifted to this price, so that such a close is taken only where nothing else closes. Larger keeps those tones rarer; 0 means no second writing. Shipped 1000, set by hand.

### Last sonority unplanned major third price
`SonorityProfile/LastSonorityUnplannedMajorThirdPrice`

The price on a voice closing the piece on the major third over the final where the cadence plan did not put it there, so that the final and the fifth are tried first and the plan's draw governs how often the third is heard. It acts where such a third is not refused, as in a piece written again because it could not be closed. Larger makes unplanned thirds rarer. Shipped 300, fitted by measurement; below the 1000 of the other tones, so an unplanned major third is still preferred to a minor third.

### Third in lowest voice price
`SonorityProfile/ThirdInLowestVoicePrice`

The price on a note that puts the third of the sonority in the lowest voice: the sonority, as it stands at the note's attack, holds a sixth and no fifth over its lowest tone, and the note is that lowest tone or that sixth. Voices written note against note are not charged. Larger makes sixth chords rarer; 0 leaves them free. Shipped 100, fitted in Dorian: Palestrina's lowest voice carries the third in 20.3 to 22.2% of sonorities by mode; unpriced the writing gave 35 to 37%, at 100 about 21 to 24%.

### Two form degree price per bit
`SonorityProfile/TwoFormDegreePricePerBit`

The price on a note on either form of the one degree the mode holds in two forms (B flat beside B natural, or their transposed equals): this value times the bits of that form's rarity, that is, minus the base-2 logarithm of its share in Palestrina's movements of the mode ("Two form flat share"). The commoner form costs little, the rarer much. Voices written note against note are not charged. Larger holds the two forms closer to his proportion; 0 means no price. Shipped 25, fitted in Dorian, where the two forms then differ by 40.

### Two form flat share
`SonorityProfile/TwoFormFlatShare`

For each mode, the flat form's share of the note time of the degree held in two forms, in Palestrina's four-voice movements of that mode (Dorian, Mixolydian, Lydian and Phrygian; Aeolian and Ionian hold no value and take no price). It sets what each form pays under "Two form degree price per bit": a larger share makes the flat form cheaper and the natural dearer. A share from 0 to 1; measured. In Lydian he sings the flat form, the reverse of the other three modes.

### Last sonority unplanned major third refused
`SonorityProfile/LastSonorityUnplannedMajorThirdRefused`

Yes: at the piece's end a voice the cadence plan did not give the major third over the final may not close on it, so the plan's draw alone decides how often the last sonority holds it. A piece that cannot then be finished is written once more with this refusal lifted to its price, and the program may ask whether to keep it. No: only the price applies. Read only where the last sonority is ruled. Measured reason: with the price alone, 94% of Mixolydian and 92% of Lydian pieces ended with a major third, against Palestrina's 80 and 75%.

### Diminished triads admitted
`SonorityProfile/DiminishedTriadsAdmitted`

Yes: a complete diminished triad whose third is the lowest note (D below F and B) may be written, and a tritone between two notes that both stand above the lowest note is not judged a dissonance. Every tritone between two voices is then bound: neither of its two notes leaves it by more than a tone, and the two leave it together in the same direction only where "Tritone left together onto a fourth" allows it. The root of a diminished triad (the B of B, D and F) is bound as well: the note its voice strikes next lies a semitone above it or a tone below it, and while the root sounds on no voice strikes a note outside the triad. The six values after this one are read only while this one is yes. No: the program refuses the diminished triad, and none of these rules and amounts is applied. Shipped yes.

In Palestrina's four-voice movements a diminished triad lasts a minim or less, has its third lowest in 83 of 100, and is followed by a sonority on the note a semitone above its root in 64 of 100. Its root goes up a semitone in 78 of 100 and down a tone in 16 of 100. Diminished triads take 4.4% of the time his complete triads sound.

### Tritone left together onto a fourth
`SonorityProfile/TritoneLeftTogetherOntoAFourth`

Read only while "Diminished triads admitted" is yes. Yes: the two notes of a tritone may leave it at the same moment in the same direction where they arrive a fourth apart (the lower F up a tone to G while the upper B goes up a semitone to C). No: the two never leave it together in the same direction. In Palestrina's four-voice movements the two notes of a diminished triad's tritone leave it together in the same direction at 25 of 100 tritones: at 46 of 100 where the F lies below the B, nearly all of them this rise onto a fourth, and at 3 of 100 where the B lies below the F. Shipped yes.

### Diminished triads off the strong minim
`SonorityProfile/DiminishedTriadsOffTheStrongMinim`

Read only while "Diminished triads admitted" is yes. Yes: no diminished triad begins on a strong minim, the first of the bar's two minims (the bar is a semibreve). One that began before the strong minim may sound on across it. A note that a cadence plan or an imitation plan fixes is not judged. No: a diminished triad may begin on any crotchet. Palestrina's four-voice diminished triads with the third lowest begin on a strong minim in 12 of 100, on the weak minim in 66 of 100 and between minims in 22 of 100. Shipped yes.

### Diminished triads a minim at most
`SonorityProfile/DiminishedTriadsAMinimAtMost`

Read only while "Diminished triads admitted" is yes. Yes: no diminished triad stands longer than a minim. A note that a cadence plan or an imitation plan fixes is not judged. No: a diminished triad lasts as long as the notes that form it. Of 100 of Palestrina's diminished triads, 97 last a minim or less. Shipped yes.

### Diminished root rises preference
`SonorityProfile/DiminishedRootRisesPreference`

Read only while "Diminished triads admitted" is yes. The amount taken from the cost of a note that lies a semitone above the note its voice sang before, where that earlier note was the root of a diminished triad sounding up to its end. Larger: the root goes up a semitone more often and down a tone less often. 0: no preference. Palestrina's root goes up a semitone in 78 of 100 and down a tone in 16 of 100. Shipped 200, fitted by measurement together with the two values after this one.

### Diminished over descending lowest preference
`SonorityProfile/DiminishedOverDescendingLowestPreference`

Read only while "Diminished triads admitted" is yes. The amount taken from the cost of a note that completes a diminished triad over a lowest note whose voice is already written to step down a tone no later than the end of that note. A note completes a diminished triad where, struck or held, it supplies the pitch the other voices' notes lack. Larger: more of the diminished triads written stand over a lowest note that steps down a tone. 0: no preference. A note that completes a diminished triad never pays "Third in lowest voice price": the third lowest is this triad's own position. Palestrina's lowest note steps down a tone in 73 of 100 of his four-voice diminished triads with the third lowest. Shipped 400, fitted by measurement.

### Diminished over standing lowest price
`SonorityProfile/DiminishedOverStandingLowestPrice`

Read only while "Diminished triads admitted" is yes. The amount added to the cost of a note that completes a diminished triad over a lowest note whose voice is written to do anything other than step down a tone by the end of that note: to sound on, to leap, to step up. Not applied where the completing note is itself the lowest note, because its own next note is not yet written. Larger: fewer diminished triads over such a lowest note, and fewer triads on that lowest note after them (D minor after D, F and B). 0: no price. Palestrina's lowest note stays in 11 of 100 of his four-voice diminished triads with the third lowest, and the triad on the lowest note follows in 10 of 100. Shipped 400, fitted by measurement.

### Diminished fifth silent under its root refused
`SonorityProfile/DiminishedFifthSilentUnderItsRootRefused`

Yes: the voice that has the fifth of a diminished triad (the F of B, D and F) may not fall silent while the root (the B) sounds on. A note that a cadence plan or an imitation plan fixes is not judged. No: it may. In Palestrina's four-voice movements it happens at 1 of 3,449 diminished triads. Shipped yes.

### Other form straight after refused
`SonorityProfile/OtherFormStraightAfterRefused`

Yes: where the mode has a degree in two forms, such as B natural and B flat, one voice may not sing the one form straight after another voice has sung the other, in any octave. A note sharpened at a cadence is not judged. No: it costs only the weight "Cross relation". Palestrina's four-voice movements do it 0.4 times in 1,000 bars. Shipped yes.

### Opening chord on its root
`SonorityProfile/OpeningChordOnItsRoot`

Read where three or more voices begin the piece together. Yes: the first chord has a third or a fifth above its lowest note, and no fourth and no sixth. No: any consonant chord may begin the piece. Of Palestrina's 101 four-voice movements that begin with three or four voices together, 100 begin so. Shipped yes.

### Opening consonant minims for crotchets
`SonorityProfile/OpeningConsonantMinimsForCrotchets`

Read where three or more voices begin the piece together. For this many crotchets from the start, no minim begins with a dissonance, struck or held. 8 is two bars. 0: no such rule. Of Palestrina's 101 movements that begin so, 99 have no such dissonance in the first two bars. Shipped 8.

### Opening sixth refused share
`SonorityProfile/OpeningSixthRefusedShare`

Read where three or more voices begin the piece together. The share of the pieces in which no chord of three or more voices in the first two bars has a sixth above its lowest note. 0: no such rule; 1: every piece. Of Palestrina's 101 movements that begin so, 91 have no such chord there. Shipped 0.81, fitted by measurement.

### Opening passing dissonance refused share
`SonorityProfile/OpeningPassingDissonanceRefusedShare`

Read where three or more voices begin the piece together. The share of the pieces in which no dissonance stands between the minims of the first two bars either. 0: no such rule; 1: every piece. Of Palestrina's 101 movements that begin so, 94 have none in a chord of three or more voices. Shipped 0.91, fitted by measurement.

### Opening lowest voice other degree price
`SonorityProfile/OpeningLowestVoiceOtherDegreePrice`

Read where three or more voices begin the piece together. The amount added to the cost of the lowest voice's first note where it is not the mode's final. The fifth and the fourth above the final pay only the parts of it that the next two values give. Larger: the lowest voice begins on the final more often. 0: no preference. In Palestrina's 101 movements that begin so, it begins on the final in 41, on the fifth in 24 and on the fourth in 13. Shipped 1000, fitted by measurement.

### Opening lowest voice fifth price share
`SonorityProfile/OpeningLowestVoiceFifthPriceShare`

The part of "Opening lowest voice other degree price" that the fifth above the final pays. 0: nothing, as the final; 1: all of it. Shipped 0, fitted by measurement.

### Opening lowest voice fourth price share
`SonorityProfile/OpeningLowestVoiceFourthPriceShare`

The part of "Opening lowest voice other degree price" that the fourth above the final pays. 0: nothing, as the final; 1: all of it. Shipped 0.8, fitted by measurement.

### Parallel fifths and octaves only as the last choice
`SonorityProfile/ParallelFifthsAndOctavesOnlyAsTheLastChoice`

Acts on two voices that strike new notes at the same moment, both moving the same way, and that stand a perfect fifth apart before and after, or an octave or a unison apart before and after: parallel fifths, parallel octaves, parallel unisons.

**Yes** (shipped for Palestrina)
  A note that would move so is put behind every other note the voice may sing at that moment. It is written only when every other note there was refused by another rule or led to a place where the piece could not go on.
  A note that a cadence plan or a planned entry fixes is refused when it would move so; the plan for that phrase is then given up, as for any planned note that is refused.

**No**
  Such motion only costs the weight of "No parallel fifths" and "No parallel octaves/unisons" in the group Rule weight settings, as before 2026-11-28.

**Why it is not refused outright**
  Measured 2026-11-28, first writing technique: refused outright, 6 pieces of 240 were written in the time allowed. The written voices move in crotchets together with the chant, a voice has one note to choose from at nearly half of its decisions, and without such a note the search finds no way through. Under the writing technique Note by note it is refused outright: see "Parallel fifths and octaves refused under note by note".

**Measured**
  In Palestrina's four-voice movements such motion occurs 0.23 times in 1,000 moments where two voices both move. The program's pieces, 240 over the eight modes: 184 with No, 144 with Yes; pieces written 210 and 217 of 240. Of the suspension cadences, 33 in 100 carried such motion into the arrival with No, 15 in 100 with Yes. The rest cannot be removed by a rule in the present way of writing.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Parallel fifths and octaves refused under note by note
`SonorityProfile/ParallelFifthsAndOctavesRefusedUnderNoteByNote`

Read only while "Parallel fifths and octaves only as the last choice" is yes, and only under the writing technique Note by note.

**Yes** (shipped for Palestrina)
  A note that would move in parallel fifths, octaves or unisons with a voice striking at the same moment is not written at all, in a piece of fewer voices than "Lowest two voices may move in octaves from voices" names. Measured 2026-11-28: 233 pieces of 240 written (238 with the last choice), and none of them holds such motion.

**No**
  Such a note is the voice's last choice, as under Rhythm figures.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Lowest two voices may move in octaves from voices
`SonorityProfile/LowestTwoVoicesMayMoveInOctavesFromVoices`

Read only where "Parallel fifths and octaves refused under note by note" refuses such motion. In a piece of this many voices or more, the two lowest voices may move in parallel octaves or unisons: such a note is their last choice, written only where every other note there was refused or led to a place where the piece could not go on. Their parallel fifths, and every other pair of voices' parallel fifths, octaves and unisons, stay refused. 0: never. Shipped 7. The program writes five voices at most at present, so the value has no effect yet.

**Measured**
  Palestrina's rate in 1,000 moments where two voices both move: 0.23 in four voices, 0.32 in five, 0.49 in six, 2.01 in seven, 1.31 in eight (mostly octaves or unisons), one movement with two doubled bass parts left out.

### Root position triads by step as heard refused
`SonorityProfile/RootPositionTriadsByStepAsHeardRefused`

Read at each crotchet. Yes: a complete triad in root position does not move to another a crotchet later with every sounding pitch one step away in the same direction (F, A, C to E, G, B), whichever voices carry the pitches. The same move in first inversion is not judged. A note that a cadence plan or an imitation plan fixes is not judged. No: such moves may stand anywhere. In 1,000 bars of Palestrina's four-voice movements there are 4.0 such moves in root position and 12.3 in first inversion. Shipped yes.

### Every voice moving at once on beat two or four refused
`SonorityProfile/EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused`

Read where four or more voices sound. Yes: the voices do not all leave their notes for new pitches at once on the second or the fourth crotchet of a bar; one voice at least holds, repeats its note or rests. A note that a cadence plan or an imitation plan fixes is not judged. No: they may. In Palestrina's 499 four-voice movements all four voices move at once there 17 times (0.34 in 1,000 bars); on the first and the third crotchet it is ordinary. Shipped yes.

## Texture profile
`TextureProfile`

Figures of Palestrina's texture, measured in his 1,319 movements (chordal blocks, full and reduced scoring, the thin opening), the rests of a voice at the joins between phrases, and the experimental chordal blocks: a switch, "Chordal blocks planned", and two values of their own. With the switch at yes, the block planner reads the strict block share and the block's median length.

### Strict block time share
`TextureProfile/StrictBlockTimeShare`

The share of sounding time in chordal blocks: stretches in which every sonority is a complete triad, lasting at least a breve. Palestrina 0.255, measured in his 1,319 movements (the old 37-movement sample gave 0.256). Read only while "Chordal blocks planned" is yes: the block planner then draws blocks until this share of the piece's length lies in them, as far as the other plans leave room. Larger: more of the piece in blocks. While the switch is at no, changing this value changes nothing in the music written.

### Tolerant block time share
`TextureProfile/TolerantBlockTimeShare`

The share of sounding time in chordal blocks when an interruption of up to a crotchet (one passing note against the triad) does not break the block. Palestrina 0.466, measured in his 1,319 movements (the old sample gave 0.50). Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Block median quarters
`TextureProfile/BlockMedianQuarters`

The median length of a strict chordal block, in crotchets: 11, about two and three-quarter semibreves, typically holding three chord changes; about 7 such blocks a movement. Measured in Palestrina's 1,319 movements. Read only while "Chordal blocks planned" is yes: each planned block's length is then drawn between eight elevenths and sixteen elevenths of this value (8 to 16 crotchets at 11), never under a breve. Larger: longer blocks. While the switch is at no, changing this value changes nothing in the music written.

### Full ensemble time share
`TextureProfile/FullEnsembleTimeShare`

The share of time in which every voice of the movement is active, a voice counting as active if it sounds anywhere within one bar either side (so a short rest does not count as leaving). Palestrina 0.808, measured in his 1,319 movements. Under the writing technique Rhythm figures, one voice is planned to rest at the remaining share of the joins between phrases: at 0.808, about one join in five. Smaller: more such rests. The technique By length pitch together has its own value for this, "Seam rest rate".

### Subset rotation share
`TextureProfile/SubsetRotationShare`

When a voice is planned to rest at a join between phrases: the share at which it is another voice than the one that rested the time before. A share from 0 to 1. Palestrina 0.838, measured in his 1,319 movements as the share of consecutive reduced sections with different voices. Smaller: the same voice rests more often twice in a row.

### Rest into the next phrase given notes
`TextureProfile/RestIntoTheNextPhraseGivenNotes`

How far a voice's planned rest at a join between phrases runs into the next phrase, in notes of the given melody (or of the piece's plan). A whole number, 1 or more. Read by the writing technique Rhythm figures; By length pitch together has its own value for this, "Seam rest extension given notes". 3 as shipped, close to the median length of Palestrina's reduced sections. Larger: longer rests.

### Opening first triad quarters
`TextureProfile/OpeningFirstTriadQuarters`

How far into a movement the first complete triad sounds, in crotchets: a median of 16, two breves. 72.9% of Palestrina's movements open on one pitch class: one voice, or voices in unison or octaves. Measured in his 1,319 movements (the old sample gave 24). Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Chordal blocks planned
`TextureProfile/ChordalBlocksPlanned`

An experiment, on a switch. Yes: before the search, chordal blocks are planned inside the phrases, in the room the cadence, imitation, seam and suspension plans leave, never on a phrase's first or last given note. Over a block's given notes all the voices sing one rhythm (each given note as one note or as two minims), and a tone that keeps the block's sonority from being a complete major or minor triad pays the block triad price. Where the search fails, the blocks are given up together with the seam plans at the first relief. No (the shipped value): no block is planned, and every piece is composed as before.

In Palestrina's music the blocks are text declamation. The program has no text, so it places blocks by the room the other plans leave. Where a melody sounds with the piece (a melody standing in a span of a score), the value "Chordal blocks placed by the sounding melody" decides whether that melody is read when the blocks are placed.

### Block triad price
`TextureProfile/BlockTriadPrice`

Read only while "Chordal blocks planned" is yes. The price added to the cost of a candidate note inside a planned block that keeps the sonority from being a complete major or minor triad: the whole price where the tones standing cannot belong to one triad, or where every voice has its tone and fewer than three different tones stand; half the price where a third or later voice only doubles a tone while fewer than three stand. Larger: more of a block's sonorities are complete triads, and more pieces may fail to finish. Set by hand: 300, on the scale of the price on two voices in unison.

### Block two minim share
`TextureProfile/BlockTwoMinimShare`

Read only while "Chordal blocks planned" is yes. The share of a block's given notes that all the voices sing as two minims; the other given notes they sing as one note. Larger: quicker chord changes inside a block. Set by hand from a measured figure: inside Palestrina's blocks a chord lasts 2.86 crotchets on average, which a share of 0.4 gives.

### Chordal blocks placed by the sounding melody
`TextureProfile/ChordalBlocksPlacedByTheSoundingMelody`

An experiment, off as shipped (ruling C169, 2026-12-04). Read only while "Chordal blocks planned" is yes, and only where given notes sound with the piece: a melody standing in a span of a score to which an agent is applied, and the notes on the span's other staves.

**Yes**
  A measure is open to a block only where every sounding given note struck inside it is struck at the measure's start or at its middle. Those are the two moments at which a block's voices strike. Inside the block the generated voices take the melody's rhythm for that measure: two half notes where the melody strikes at the middle, one whole note where it strikes at the start only. Where the melody strikes nothing in the measure (it holds a note, or rests), the rhythm is drawn as before. So the melody strikes with the generated voices all through the block. The sounding given voices are counted among the block's voices when a sonority is judged a complete triad.

  A melody that moves in quarter notes or shorter notes in every measure gets no block at all. A block is still at least two measures long, and never stands on a phrase's first or last measure.

**No**
  The blocks are placed by the room the other plans leave, and the sounding melody is not read. The generated voices may then hold a block's chords while the melody moves on its own under or over them.

Where nothing sounds with the piece (an Audit, where the melody is not heard), this value changes nothing.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Written voices hold through chant notes
`TextureProfile/WrittenVoicesHoldThroughChantNotes`

An experiment, off as shipped (2026-11-28). Acts where the chant sings a note shorter than a minim, under the writing technique Rhythm figures.

**Yes**
  A written voice may hold the note it is singing instead of striking a new one when the chant moves, where it struck that note on the bar's start or middle. The search tries the hold in its random order beside striking a new note, as often as Palestrina's notes struck at that place last longer. It gives the hold up at once where the held note does not fit: a chant note struck under it must be consonant with it, or be a crotchet on the second or fourth crotchet of the bar that comes and goes by step; and the written voices that strike under it are judged against it as against any sounding note.

**No**
  Every written voice strikes a new note with every chant note, as before.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Chant sounds under note by note
`TextureProfile/ChantSoundsUnderNoteByNote`

An experiment, off as shipped (ruling C159, 2026-11-29). Acts under the writing technique Note by note, for an agent whose Soggetto source is Cantus firmus.

**Yes**
  The melody sounds in its own rhythm in the place of the voice written in the chant's register, and every written voice is judged against it. The written voices keep the bar's beats, so they do not strike a new note with every chant note. Where the chant strikes a note dissonant with a written voice's held note (rulings C162 and its first amendment, 2026-11-30):
  - On the first crotchet of the bar, the held note is a suspension, and its voice must step down next.
  - On the third crotchet of the bar, the chant's note must be reached and left by step: a minim passing note or neighbour, a crotchet passing downward, or a note longer than a minim. The held voice then owes nothing and goes on as its own line allows.
  - On the second or fourth crotchet of the bar, the chant's note must be a crotchet or shorter, reached and left by step as a passing note or a lower neighbour. The held voice then owes nothing.
  - Any other dissonant chant note refuses the held note.

  As measured on 2026-11-30, few pieces are finished with this on: 2 of 96, and 6 of 32 with the chant at twice its lengths. What is refused most is the chant's crotchets on the second and fourth crotchets of the bar that are reached or left by leap or are upper neighbours; Palestrina's voices seldom strike such notes under a held note.

**No**
  The melody is not heard under Note by note: it is the source of the plan and of the soggetti only.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Outer voices found together under note by note
`TextureProfile/OuterVoicesFoundTogetherUnderNoteByNote`

An experiment, off as shipped (ruling C160, 2026-11-30). Acts under the writing technique Note by note.

**Yes**
  The top voice and the bottom voice are written together, one note after another in the order of time, in place of the top voice whole and then the bottom voice whole. Where both are due to strike at the same moment the top voice chooses first. Before they are written the program works out, for every crotchet of the piece and for everything the two voices could be sounding there, whether both voices can still be continued to the end of the piece with consonant notes. A voice is then offered only the notes from which both can be continued (or, where no note allows that, the notes that leave the fewest crotchets without a note). The same is worked out for the inner voice before it is written, against the top and bottom voices as written. The Inspector log names the bars where a voice cannot be continued. Working this out takes a quarter to half a second each time the voices are begun again. As measured on 2026-11-30: with "Chant sounds under note by note" on it does not finish more pieces (0 of 32 against 1 of 32); with that value off as many pieces are finished as without it (235 of 240), and every piece is other music than without it.

**No**
  The top voice is written whole, then the bottom voice whole, then the inner voices, and nothing is worked out ahead.

Set to yes or no with the tick box, then press Apply at the bottom right of the tab.

### Written voices lengthened by under note by note
`TextureProfile/WrittenVoicesLengthenedByUnderNoteByNote`

An experiment, 1 as shipped (ruling C164, 2026-12-01). A whole number from 1 to 8. Acts under the writing technique Note by note where the melody sounds, that is, with "Chant sounds under note by note" at yes and an agent whose Soggetto source is Cantus firmus.

**1**
  The written voices take the technique's own note lengths, from a crotchet to a breve.

**2 or more**
  The melody keeps its own note lengths, and every note the agent writes is that many times as long as the technique's own lengths. At 2 a written voice's shortest note is a minim and its longest two breves; at 4 its shortest note is a semibreve. The written voices' bar is that many semibreves long, so a suspension is prepared, struck and resolved over that many times the usual time. The melody then moves under the written voices' long notes as the written voices move under the long notes of a cantus firmus. A melody whose notes cannot be divided by the number is refused, and nothing is written.

  Not carried over: the stops for your approval, the continuation after a change and the suggestion at a dead end work on the search's own times and were not tried with a number above 1.

  As measured on 2026-12-01 against chants, few pieces are finished: 1 of 32 at 2, none of 32 at 4 (2 of 32 at 1). A chant moves mostly in crotchets and often by leap, so two of its notes seldom fit under one written minim: lines in minims and longer exist against 3% to 5% of chants, and against 74% to 79% of Palestrina's own voices. It has not yet been tried against a melody that is not a chant.

Type the number, then press Apply at the bottom right of the tab.

## Imitation profile
`ImitationProfile`

How the points of imitation are planned: how soon each voice enters, at which interval, how many voices take the soggetto, how long a voice rests before it enters, and the rhythm of the soggetto's first notes. Three measured figures are kept here and are not read yet.

### Imitative entry share
`ImitationProfile/ImitativeEntryShare`

The share of phrase entries (a voice beginning a phrase) that take part in a point of imitation: 0.59 in Palestrina, measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Entry lag weights
`ImitationProfile/EntryLagWeights`

How long after the voice before it each voice enters with the soggetto: a weight for each distance of 1 to 6 semibreves, 1 first. Only the proportions matter. One distance is drawn for each soggetto, among those at which the soggetto sounds well against itself. Counted in 26,497 of Palestrina's entries; half of them come within 3 semibreves. Lassus's own are counted in 787 of his entries. Gesualdo's near distances stand higher than counted, because close entries are the hardest to sing. A larger last weight: the voices enter further apart.

### Entry half lag weights
`ImitationProfile/EntryHalfLagWeights`

The same for the distances between: a weight for half a semibreve, then for one and a half, and so on to five and a half. They stand beside the weights of the whole distances; only the proportions matter. All 0: the entries stand whole semibreves apart. Counted in Palestrina's entries: 3,282 stand at such a distance. Lassus: 126 of his 394 entries within six semibreves. Gesualdo's first weight stands high: in his madrigals about one entry in ten comes after half a semibreve. Read only where "Point enters at bar middle share" is above 0.

### Entry distance drawn for each answer
`ImitationProfile/EntryDistanceDrawnForEachAnswer`

No, as shipped for Palestrina and Lassus: one distance is drawn for each soggetto, and its voices enter at that distance or near it. Yes, for Gesualdo: the distance is drawn anew for each voice, so that one voice can follow closely and the next much later. Read only where "Point enters at bar middle share" is above 0.

### Entry octave weight
`ImitationProfile/EntryOctaveWeight`

How often a soggetto is answered at the same pitch or an octave away. A weight beside those of the fourth and the fifth; only the proportions matter. The interval is drawn once for each soggetto, among those at which it sounds well against itself. 373, from Palestrina's entries (37.3% of them). Lassus: 39%. Gesualdo: 13%.

### Entry fourth weight
`ImitationProfile/EntryFourthWeight`

How often a soggetto is answered a fourth away. A weight beside those of the octave and the fifth; only the proportions matter. 247, from Palestrina's entries (24.7% of them). Lassus: 13%. Gesualdo: 13%.

### Entry fifth weight
`ImitationProfile/EntryFifthWeight`

How often a soggetto is answered a fifth away. A weight beside those of the octave and the fourth; only the proportions matter. 237, from Palestrina's entries (23.7% of them). Lassus: 23%. Gesualdo: 20%.

### Entry other interval weight
`ImitationProfile/EntryOtherIntervalWeight`

How often a soggetto is answered at any other interval: a second, a third, a sixth or a seventh away. A weight beside those of the octave, the fourth and the fifth; only the proportions matter. 0: never. 143, from Palestrina's entries (14.3% of them). Lassus: 25%. Gesualdo: 54%. Read only where "Point enters at bar middle share" is above 0.

### Answer first note changed share
`ImitationProfile/AnswerFirstNoteChangedShare`

The share of the answers whose first note alone has another length than the soggetto's: a semibreve for the soggetto's minim, or a minim for its semibreve. The rest of the answer keeps the soggetto's rhythm. 0: every answer has the soggetto's rhythm. 0.16 as shipped, from Palestrina's answers. 0.2 for Lassus. 0.08 for Gesualdo: his altered notes and other changes add to it, and about 19 of 100 answers are then heard so, as in his own music. Read only where "Point enters at bar middle share" is above 0.

### Point enters at bar middle share
`ImitationProfile/PointEntersAtBarMiddleShare`

The share of the points of imitation inside a piece whose first voice enters at the middle of a measure, after a rest, with a minim. The other voices follow at the distances drawn for the soggetto, on the measure's start or at its middle. 0: the entries begin with the measure. 0.75 as shipped: 73% of the phrases in Palestrina's four-voice music begin at the middle of a measure, and 64% of Lassus's; 51% of Gesualdo's points of imitation do. Above 0, each statement is given to a voice that can sing the whole soggetto there. Not read where a given melody is heard with the voices.

### Room for a second statement
`ImitationProfile/RoomForASecondStatement`

No: a soggetto's rhythm and the distance between its entries are drawn so that one statement has room before the section's cadence. Yes, as shipped: they are drawn so that two have room, wherever that can be done. More phrases then begin in imitation.

### Statements after a rest share
`ImitationProfile/StatementsAfterARestShare`

The share of the statements of a soggetto that have a rest before them, so that each begins a phrase. 1 as shipped: every statement with room for a rest. 0, as in Lassus: the voice that enters first in a point of imitation mostly sings straight on into its statement. Not read where a given melody is heard with the voices.

### Statements moved to another pitch
`ImitationProfile/StatementsMovedToAnotherPitch`

Yes, as shipped in every style: a statement that cannot be sung on the note planned for it begins on another note, and the voices go back a few measures and try other notes before a statement is given up. No: the voice enters with other notes than the soggetto's. With Yes about 63 of 100 phrases in Palestrina begin in imitation, with No about 42; his own four-voice music has 66. Not read where a given melody is heard with the voices.

### Sections with a point share
`ImitationProfile/SectionsWithAPointShare`

The share of the sections after a piece's first that are a point of imitation. In the other sections the voices rest and enter at the same places, each with notes of its own. 1, as in Palestrina and Gesualdo: every section with room for a point is one. 0.56 in Lassus, who has fewer points of imitation. Not read where a given melody is heard with the voices.

### Stuck voice rests early
`ImitationProfile/StuckVoiceRestsEarly`

Yes, as in Palestrina and Gesualdo: a voice that finds no note to go on with, at a place where nothing is planned for it, soon rests until its next statement of a soggetto. No, as in Lassus: it rests so only where a statement would otherwise be given up, and his four voices sing together more of the time. Read only where "Statements moved to another pitch" is Yes.

### Statements at other intervals share
`ImitationProfile/StatementsAtOtherIntervalsShare`

Where a statement is moved to another note, the share that may stand a second, a third, a sixth or a seventh from the statement before it. The others stand a fourth, a fifth or an octave from it wherever that can be sung. 0.15 for Palestrina and Lassus. 0.54 for Gesualdo, whose voices answer at such an interval more often than not. Read only where "Statements moved to another pitch" is Yes.

### Statements run past the cadence
`ImitationProfile/StatementsRunPastTheCadence`

No: a voice states the soggetto only where the statement ends before the section's cadence. Yes, as shipped: a voice that enters late sings its statement on through the cadence into the next section, and the other voices make the cadence. Read with the writing technique By length pitch together only.

### Soggetto notes kept clear
`ImitationProfile/SoggettoNotesKeptClear`

No: the voices written first are only made less likely to disagree with a soggetto that another voice is still to sing, and where they do disagree that voice enters with other notes. Yes, as shipped: they leave its notes free. They sing no second, seventh, fourth or tritone against a note of the soggetto, except a passing crotchet or a suspension, and no parallel fifths or octaves with it. Most of the planned statements are then heard whole. With No in Lassus, about 3 of 100 phrases begin in imitation; with Yes, about 41, as in his own music. In Palestrina, this and the other values of this group together raise the share from about 3 to about 63 of 100; his own four-voice music has 66.

### Soggetto designs tried
`ImitationProfile/SoggettoDesignsTried`

How many ways a soggetto is tried in, each with another rhythm, distance, interval or first voice, until as many voices can sing it as "Voices stating weights" asks for. If none allows that many, the way with the most voices is taken. 1, as shipped for Palestrina and Lassus: only the first way drawn. 40 for Gesualdo. A larger number: more voices in imitation, and a longer wait for the piece. Read only where "Point enters at bar middle share" is above 0.

### Head rhythm weights
`ImitationProfile/HeadRhythmWeights`

The rhythm of a soggetto's first four notes where its first voice enters with the measure: a weight for each of the twenty-one rhythms the program can write, named by its note values in order. Only the proportions matter; 0: that rhythm is never used. Counted in 1,678 of Palestrina's phrases in imitation, those that begin with the measure, and in 364 of Gesualdo's. Where a given melody is heard, or a voice sings the soggetto before it, a rhythm with a dotted minim or crotchets is replaced by four minims.

### Head rhythm weights from bar middle
`ImitationProfile/HeadRhythmWeightsFromBarMiddle`

The same weights where the first voice enters at the middle of a measure. Counted in 5,358 of Palestrina's phrases in imitation, those that begin there. In many of them a note is held over the bar line. All 0: the weights of "Head rhythm weights" are used there too, and no note of a soggetto is held over a bar line. All 0 for Lassus. Gesualdo's are counted in 460 of his phrases. Read only where "Point enters at bar middle share" is above 0.

### Soggetto carried on share
`ImitationProfile/SoggettoCarriedOnShare`

The share of the sections that have no soggetto of their own: their voices go on with the soggetto of the section before. 0: every section has its own. 0.4 as shipped for Palestrina and Gesualdo, 0.2 for Lassus: their points have 3 to 4 entries, more than one section has room for. Not read where a given melody is heard with the voices.

### Voices stating weights
`ImitationProfile/VoicesStatingWeights`

How many voices take the soggetto in one point of imitation: for pieces of three, four, five and six voices, the weight of two voices first, then of three, and so on; the last is for every voice. Only the proportions matter. A piece of two voices reads those for three. Counted in Palestrina, but for four voices: there two of them take it in 47.5% of his points, three in 25.2%, all four in 27.3%. As the program does not write every entry it plans, the weights for four voices ask for more voices than that. Lassus's own, for four voices: two of them 61%, three 18%, all four 21%. Gesualdo's, for four voices: two of them 61%, three 25%, all four 14%. In pieces for three and six voices Gesualdo has Lassus's weights.

### Rest before entry weights
`ImitationProfile/RestBeforeEntryWeights`

How long a voice rests before it enters with the soggetto: for pieces of three, four, five and six voices, a weight for each rest of 1 to 24 minims, 1 first; the last is for 24 or more. Only the proportions matter. A piece of two voices reads those for three. Counted in Palestrina's entries inside a movement; for four voices, 40% of the rests last a minim or less, and half of Lassus's. For four and five voices Gesualdo's are counted in his own madrigals. Larger weights further on: longer rests.

### Rhythm preservation share
`ImitationProfile/RhythmPreservationShare`

The share of successive entries in a point whose head keeps the rhythm of the entry before (its first three note lengths equal): 0.673 in Palestrina, measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Opens imitatively share
`ImitationProfile/OpensImitativelyShare`

The share of movements that open with a point of imitation: 24 of 37 in the sample, 0.65, measured. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Paired opening share
`ImitationProfile/PairedOpeningShare`

The share of the pieces that open in paired imitation. The two upper voices begin alone, one a fifth or a fourth from the other, with the same soggetto, and come to a cadence after seven to nine measures. Where that cadence arrives the two lower voices enter and sing the same music an octave lower, while the upper voices go on. The opening takes the place of the first section. 0, as shipped for Palestrina: never. 0.4 as shipped for Lassus: about four in ten of his four-voice works open so (Andreas Pfisterer's count). 0.03 for Gesualdo. Read with the writing technique By length pitch together only, in a new piece for four voices without a given melody that is heard. Where no such opening can be written, the piece opens as it otherwise would.

### One voice begins the piece share
`ImitationProfile/OneVoiceBeginsThePieceShare`

The share of the pieces that one voice begins alone; the others come in one after another. 0.5 as shipped for Gesualdo: 55 of his 107 madrigals begin so. 0 for every other style: there a piece opens as its first point of imitation is planned. This value and the five after it are read with the writing technique By length pitch together only, in a new piece without a given melody that is heard.

### Two voices begin the piece share
`ImitationProfile/TwoVoicesBeginThePieceShare`

The share of the pieces that two voices begin together, before the others. 0.06 as shipped for Gesualdo, 0 for every other style.

### Three voices begin the piece share
`ImitationProfile/ThreeVoicesBeginThePieceShare`

The share of the pieces that three voices begin together, before the others. 0.17 as shipped for Gesualdo, 0 for every other style. In his madrigals, which have five voices, it is most often four voices and then the fifth.

### All voices begin the piece share
`ImitationProfile/AllVoicesBeginThePieceShare`

The share of the pieces that every voice begins at once. The first section of such a piece has no point of imitation. 0.27 as shipped for Gesualdo, 0 for every other style. Where the four shares make less than 1, the rest of the pieces open as their first point of imitation is planned.

### Opening distances
`ImitationProfile/OpeningDistances`

How long a voice that does not begin the piece waits after the voice before it: a weight for each distance, from none at all to 24 crotchets or more, in steps of two crotchets. There is a list for the second voice, one for the third and one for the later voices, and one for the first voice that comes in after two or three have begun together. Only the proportions matter. Counted in Gesualdo's madrigals: his second voice comes in after two crotchets in half of the pieces that one voice begins. All 0 for every other style.

### Voice that begins alone weights
`ImitationProfile/VoiceThatBeginsAloneWeights`

Which voice begins a piece alone: the highest, an inner voice or the lowest. Only the proportions matter. Where the voice drawn cannot sing the first soggetto, another begins. 27, 55 and 18 as shipped for Gesualdo, counted in his madrigals. All 0 for every other style.

### Voices' first note weights
`ImitationProfile/VoicesFirstNoteWeights`

On which degree of the mode a voice sings its first note: a weight for each of the seven degrees, from the final up. There is a list for the highest voice and one for the inner voices, and two for the lowest voice: one for where it begins the piece, one for where it comes in later. Only the proportions matter. Voices that begin together sing the notes of one triad, with its root in the lowest voice. Where the degree drawn cannot be sung, the voice begins on another. Counted in Gesualdo's madrigals, where the lowest voice begins on the final in 61 of 100; its final and fifth are fitted higher, by measurement. Used only in the pieces whose opening the four shares above decide. All 0 for every other style: no degree is preferred.

## Voice range profile
`VoiceRangeProfile`

The ranges of the voices. For each new piece the program draws the tenor's lowest note against the mode's final, then the other voices' lowest notes against the tenor's, then each voice's span. The figures are measured in Palestrina's 1,319 movements.

### Lowest note
`VoiceRangeProfile/LowestNote`

The lowest note any voice may be given, as a MIDI note number. 40 (E2): no movement of Palestrina's goes lower. A range drawn below it is drawn again.

### Highest note
`VoiceRangeProfile/HighestNote`

The highest note any voice may be given, as a MIDI note number. 79 (G5): one of Palestrina's 1,319 movements goes higher. A range drawn above it is drawn again.

### Tenor median lowest note
`VoiceRangeProfile/TenorMedianLowestNote`

The usual lowest note of the tenor, as a MIDI note number: 53 (F3), the median of Palestrina's tenors. It helps to choose the octave a given melody is sung in. In a new piece without a sung melody it changes nothing; there "Tenor lowest note octave from" sets the tenor's octave.

### Tenor lowest note octave from
`VoiceRangeProfile/TenorLowestNoteOctaveFrom`

The tenor's lowest note always lies in the octave that begins at this MIDI note. 48 (C3): so in 488 of Palestrina's 493 four-voice movements with a mode named. Larger: the whole piece lies higher.

### Ranges by mode
`VoiceRangeProfile/RangesByMode`

For each mode, each voice's lowest and highest note in semitones from the mode's final: the median in Palestrina's movements, the lowest note at the 10th percentile (one movement in ten goes lower), and the highest at the 90th (one in ten goes higher). A plagal mode reads the line of its authentic mode. The tenor's figures give the tenor its range in a new piece. The other voices' figures choose the octave a given melody is sung in.

### Tenor lowest note at 90th
`VoiceRangeProfile/RangesByMode/TenorLowestNoteAt90th`

The tenor's lowest note, in semitones from the mode's final, at the 90th percentile of Palestrina's movements in the mode (in one movement in ten it lies higher). The program draws the tenor's lowest note between the 10th and this one.

### Lowest note against the tenors
`VoiceRangeProfile/LowestNoteAgainstTheTenors`

Each voice's lowest note against the tenor's lowest note, in semitones (below 0: lower than the tenor's). Nine figures a voice, from the smallest to the largest; the program draws one between the first and the last. They stand at the 10th, 20th and so on to the 90th percentile of Palestrina's movements.

### Spans
`VoiceRangeProfile/Spans`

The distance from a voice's lowest note to its highest, in semitones (12 is an octave). Nine figures a voice, from the smallest to the largest; the program draws one between the first and the last. They stand at the 10th, 20th and so on to the 90th percentile of Palestrina's movements. Larger: the voice has a wider range.

### Middle against the tenors half semitones
`VoiceRangeProfile/MiddleAgainstTheTenorsHalfSemitones`

Read where a given melody is the tenor. The middle of each voice's range against the middle of the tenor's, in half semitones (24 is an octave; below 0: lower than the tenor). Nine figures a voice, from the smallest to the largest; the program draws one between the first and the last. Measured in 329 of Palestrina's four-voice movements.

### Ranges by place
`VoiceRangeProfile/RangesByPlace`

The range of each voice in a passage of five or six voices, by the voice's place from the top. The rows are marked "five voices" and "six voices"; no other number of voices reads them. The tenor is the voice second from the bottom. Nine figures each, from the smallest to the largest; the program draws one between the first and the last.

  **Lowest note against the tenors:** the voice's lowest note, in semitones from the tenor's lowest note.
  **Span:** from the voice's lowest note to its highest, in semitones.
  **Middle against the tenors half semitones:** read where a given melody is the tenor. The middle of the voice's range against the middle of the tenor's.

## Form profile
`FormProfile`

How a new piece without a given melody is laid out by the writing technique Rhythm figures: how long its points of imitation are, how one leads into the next, which soggetti come back, and the runs handed from voice to voice. The technique By length pitch together takes its sections from the melody and does not read these values.

### Point length weights
`FormProfile/PointLengthWeights`

The length of a point of imitation, from its beginning to its cadence. Each line has two numbers: a length in semibreves, and its weight. Only the proportions of the weights matter. From 3,024 distances between structural cadences in Palestrina's four-voice movements: the median is 7 semibreves. Larger weights on the longer lengths: longer points. A point always holds its soggetto and at least one semibreve after it.

### Elision rate
`FormProfile/ElisionRate`

The share of the joins between points at which the first voice of the next point enters while the cadence before it still sounds. At the others a breath stands between the two. A share from 0 to 1. 0.72, measured in Palestrina's movements.

### Repeat rate by tercile
`FormProfile/RepeatRateByTercile`

The share of the points that take a soggetto already heard, in the first, the second and the last third of the piece. Shares from 0 to 1. Palestrina: 0.02, 0.109 and 0.225, measured. Larger: soggetti come back more often. Once every soggetto of the piece has been heard, each further point takes one of them up again.

### Repeat recent window
`FormProfile/RepeatRecentWindow`

When a soggetto comes back, it is one of this many most recent ones. A whole number, 1 or more. 2, chosen by the program's builder: in Palestrina's movements the soggetti that return are mostly recent ones, and the opening's soggetto came back in 1 movement of 37.

### Handed chains per 100 semibreves
`FormProfile/HandedChainsPer100Semibreves`

How many runs handed from one voice to the next are planned in 100 semibreves of music. 0: none. 2.02, measured in Palestrina's movements.

### Chain segment weights
`FormProfile/ChainSegmentWeights`

How many times in turn a handed run is taken up. Each line has two numbers: the number of parts the run has, one voice after another, and its weight. Only the proportions of the weights matter. Counted in Palestrina: 2 parts in 82% of them.

### First point run rate scale
`FormProfile/FirstPointRunRateScale`

In the piece's first point of imitation the number of handed runs is multiplied by this. 0.81, measured at the beginnings of Palestrina's movements. 1: as many as elsewhere.

### Last point run rate scale
`FormProfile/LastPointRunRateScale`

In the piece's last point of imitation the number of handed runs is multiplied by this. 0.77, measured at the ends of Palestrina's movements. 1: as many as elsewhere.

## Run profile
`RunProfile`

A run is three or more short notes (crotchets or shorter) in a row in one voice. These values hold Palestrina's figures for runs (rate, length, contour, arrival, place in the phrase, passing between voices, coverage) and the factors that turn some of them into odds and prices. They are read where each voice's rhythm is drawn, given note by given note (a given note is one note of the line the voices are written against; its quick figures divide it into short notes), and in the search. With the writing technique By length pitch together, the note lengths of the bars it writes come from that technique's own table, so the values read where the rhythm is drawn are not used there.

### Runs per100 notes
`RunProfile/RunsPer100Notes`

How often runs begin: Palestrina's runs per 100 notes, 3.13, the same in both measured sets. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Length shares
`RunProfile/LengthShares`

Run lengths: the share of runs 3, 4, 5, 6, 7, 8 and 9 short notes long, and 10 or more; the eight shares sum to 1 (halfway between two measured sets of Palestrina's music). Read while a run is under way: when a voice has sung some short notes in a row, the quick figures of its next given note are weighted so that the run goes on with the chance that a run of that length is longer still. Larger at one length: more runs stop at that length.

### All step share
`RunProfile/AllStepShare`

Smoothness: the share of runs that move by step throughout, 0.818, halfway between two measured sets (0.840 and 0.796). The other run values of the style were worked out from it, between those two sets, when the style was built. The program does not read it while composing, and the other run values do not follow a change to it, so changing it changes nothing in the music written.

### One leap share
`RunProfile/OneLeapShare`

The share of runs with exactly one leap, 0.172, worked out from the smoothness as the measured leap part of the runs that are not wholly stepwise. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Intra run step share
`RunProfile/IntraRunStepShare`

The share of intervals inside runs that are steps, 0.940 (halfway between two measured sets). Read in the search: a leap (more than a tone) to a note inside a run pays ln(share / (1 − share)) times the discipline cost scale, about 0.41 at the shipped values, added to the cost of the candidate note. Larger: leaps inside runs are dearer; at 0.5 or below they cost nothing.

### Descent share
`RunProfile/DescentShare`

The share of runs that only fall, never turning: 0.337, halfway between two measured sets. Runs of repeated notes only are the remainder after the six shapes. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Ascent share
`RunProfile/AscentShare`

The share of runs that only rise, never turning: 0.330, halfway between two measured sets. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Bowl share
`RunProfile/BowlShare`

The share of runs that turn once, falling first and then rising: 0.135, halfway between two measured sets; it grows as smoothness falls. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Arch share
`RunProfile/ArchShare`

The share of runs that turn once, rising first and then falling: 0.112, halfway between two measured sets. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Double bend share
`RunProfile/DoubleBendShare`

The share of runs that change direction twice: 0.068, halfway between two measured sets. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Winding share
`RunProfile/WindingShare`

The share of runs that change direction three times or more: 0.014, halfway between two measured sets. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Longest sweep shares
`RunProfile/LongestSweepShares`

A sweep is a stretch of a run that moves in one direction without turning. The share of runs whose longest sweep is 1, 2, 3, 4, 5, 6 and 7 notes, and 8 or more (halfway between two measured sets); "1 note" means a run of repeated notes only. Most runs' longest sweep is 3 or 4 notes. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Arrival by step share
`RunProfile/ArrivalByStepShare`

The arrival is the longer note that follows a run. The share of runs that reach their arrival by step: 0.944, halfway between two measured sets. Read in the search: a leap onto the arrival pays ln(share / (1 − share)) times the discipline cost scale, about 0.42 at the shipped values, added to the cost of the candidate note. Larger: arrivals by leap are rarer.

### Arrival duration ratio median
`RunProfile/ArrivalDurationRatioMedian`

How much longer the arrival is than the run's notes: the median of the arrival's length over the mean length of the run's notes, 3 in both measured sets (a crotchet run landing on a dotted minim, for instance). Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Opening third share
`RunProfile/OpeningThirdShare`

The share of runs that begin in the first third of a passage between rests: 0.428, halfway between two measured sets. Read where a voice may begin quick notes: over a given note in the first third of its phrase, the weight of the quick figures is multiplied by three times this share (1.28 at the shipped value). Larger: more runs begin early in phrases.

### Middle third share
`RunProfile/MiddleThirdShare`

The share of runs that begin in the middle third of a passage between rests: 0.426, halfway between two measured sets. Read where a voice may begin quick notes: over a given note in the middle third of its phrase, the weight of the quick figures is multiplied by three times this share (1.28 at the shipped value). Larger: more runs begin mid-phrase.

### Closing third share
`RunProfile/ClosingThirdShare`

The share of runs that begin in the last third of a passage between rests: 0.148, halfway between two measured sets; runs die away before the close. Read where a voice may begin quick notes: over a given note in the last third of its phrase, the weight of the quick figures is multiplied by three times this share (0.44 at the shipped value). Larger: more runs begin near the close.

### Bottom voice run rate scale
`RunProfile/BottomVoiceRunRateScale`

How much less often the bottom voice runs: its run rate over the mean rate of the other voices, 0.745, halfway between two measured sets. Read where the lowest voice written below the given line may begin quick notes: the weight of its quick figures is multiplied by this. Smaller: the bottom voice runs less.

### Passed run share
`RunProfile/PassedRunShare`

A passed run is quick motion handed from one voice to another: one voice's run ends and another voice's run begins at that moment or within twice the short-note length. The join is the seam. This is the share of runs that are passed: 0.137, halfway between two measured sets. Kept as the figure to tune the handoff initiation scale against. The program does not read it while composing, so changing it changes nothing in the music written.

### Seamless seam share
`RunProfile/SeamlessSeamShare`

Of the seams, the share where the second voice's run begins exactly as the first ends: 0.370, halfway between two measured sets. Read at a handoff (a voice may begin quick notes just after another voice's run has ended): the three gaps, none, up to one short note and up to two, are weighted this share, (1 − this share) × the one slot share and (1 − this share) × the two slot share; the largest takes the full handoff scale, the others proportionally less. Larger: more runs taken up with no gap.

### One slot delay share
`RunProfile/OneSlotDelayShare`

Of the delayed seams (a gap between the two voices' runs), the share whose gap is up to one short note: 0.676, halfway between two measured sets. Read with the seamless share to weight the handoff at that gap; at the shipped values this gap has the largest weight and takes the full handoff scale, 4. Larger: quick notes are taken up more readily one short note after another voice's run ends.

### Two slot delay share
`RunProfile/TwoSlotDelayShare`

Of the delayed seams, the share whose gap is between one and two short notes: 0.283, halfway between two measured sets. Read with the seamless share to weight the handoff at that gap; at the shipped values the weight of the quick figures there is multiplied by about 2.25. Larger: quick notes are taken up more readily two short notes after another voice's run ends.

### Seam within step share
`RunProfile/SeamWithinStepShare`

The share of seams where the second voice begins on the same pitch as the first voice's last note, or a step from it: 0.149, halfway between two measured sets. It shows that the motion passes between the voices, not the melodic line. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

### Handoff initiation scale
`RunProfile/HandoffInitiationScale`

The factor on the weight of a voice's quick figures over a given note that begins within two short notes after another voice's run has ended, at the gap with the largest seam share; the other gaps take proportionally less (shipped: 4 at a gap of one short note, about 3.6 with no gap, about 2.25 at two). 1 = no handoff tendency. Larger: runs pass from voice to voice more often. Set by hand; the passed run share is the figure to tune it against.

### Intent initiation scale
`RunProfile/IntentInitiationScale`

Where the piece's plan asks for a run in this voice at this given note (a planned chain of runs passed between two voices), the weight of the quick figures is multiplied by this, and by the plan's own strength on a retry. 1 = planned runs are not favoured. Set by hand; the shipped 12 is stronger than the handoff, so a planned run nearly always sounds, while the search can still refuse its notes.

### Continuation beyond table share
`RunProfile/ContinuationBeyondTableShare`

Once a run has reached 10 short notes, where the length shares stop, the chance that the next given note continues it with quick figures: 0.25, set by hand, not measured. Larger: very long runs go on longer.

### Turn per interval share
`RunProfile/TurnPerIntervalShare`

The share of intervals inside runs that change direction: 0.132, worked out from the measured shape shares and run lengths. Read in the search: a note inside a run that reverses the voice's direction pays ln((1 − share) / share) times the discipline cost scale, about 0.28 at the shipped values, added to the cost of the candidate note. Larger: turns cost less and runs wind more; at 0.5 or above a turn costs nothing.

### Discipline cost scale
`RunProfile/DisciplineCostScale`

Turns the three run shares into prices: a leap inside a run, a turn inside a run and a leap onto the arrival each pay ln(p / (1 − p)) times this scale, where p is the share of the usual case, added to the cost of the candidate note. At the shipped 0.15 they pay about 0.41, 0.28 and 0.42. Larger: runs keep more strictly to steps and to one direction, and arrive by step. Set by hand; 0 turns the three prices off.

### Work coverage share
`RunProfile/WorkCoverageShare`

The share of a movement's length covered by runs in any voice: 0.163 as the mean over works, halfway between two measured sets; most works lie between about 0.06 and 0.28. Kept as a measured figure. The program does not read it while composing, so changing it changes nothing in the music written.

## Writing technique: By length pitch together
`ByLengthPitchTogether`

The values of the writing technique that writes a new piece from a given melody that is not heard: the melody's sections give the plan, and each section's first notes give its soggetto. The top voice is written whole, then the bottom voice, then the inner voices; in bars with nothing planned each note's length and pitch are chosen together in the search, and planned bars take Palestrina's bar rhythms. The values were fitted to Palestrina's movements, mode by mode.

The modes are twelve: Dorian, Phrygian, Lydian and Mixolydian with their plagal modes (Hypodorian and so on), fitted on 2026-11-22, and Aeolian, Hypoaeolian, Ionian and Hypoionian, added and fitted on 2026-12-04 (ruling C170). Each of the four new modes was fitted to Palestrina's own movements of that mode. Of the 55 values measured, those within a tenth of his: Aeolian 44, Hypoaeolian 41, Ionian 34, Hypoionian 42; the eight earlier modes score 34 to 41 by the same measure.

### Shortest melody note read as crotchet
`ByLengthPitchTogether/ShortestMelodyNoteReadAsCrotchet`

Yes: before the plan is cut, every note of the given melody is lengthened by the smallest whole-number factor that makes its shortest note at least a crotchet (a melody in quavers is read at twice its length); a melody whose shortest note is already a crotchet or longer is read as written. The plan's sections and their bars are then taken from the melody so read. No: the melody is read at its written lengths.

### Repeated melody notes joined
`ByLengthPitchTogether/RepeatedMelodyNotesJoined`

Yes: each run of repeated notes in the given melody with no rest between is read as one longer note before the plan and the soggetti are cut from it, so a soggetto (a section's first notes) does not count a repeated note twice, and a closing note counts its whole length. No: repeated notes stay separate notes.

### Section length aimed at measures
`ByLengthPitchTogether/SectionLengthAimedAtMeasures`

The length, in measures, that each section of the piece aims at. The melody is cut into sections; of the notes a section may end on, the one nearest to this length is tried first. A whole number. 7 as shipped. Larger: fewer and longer sections.

### Shortest section measures
`ByLengthPitchTogether/ShortestSectionMeasures`

The shortest length of a section, in measures. No section ends sooner, or where less than this is left of the melody. A whole number. 4 as shipped.

### Longest section measures
`ByLengthPitchTogether/LongestSectionMeasures`

The longest length of a section, in measures. A section runs on beyond it only where the melody has no note it could end on. A whole number. 12 as shipped.

### Section measures more for each soggetto tone
`ByLengthPitchTogether/SectionMeasuresMoreForEachSoggettoTone`

The three section lengths above are for a soggetto of five notes. A section whose soggetto has more notes is longer by this many measures for each note beyond five; the sum is rounded to whole measures. 2 as shipped. 0: every section as the three lengths say, however long its soggetto.

### Section measures more for each soggetto tone around a given melody
`ByLengthPitchTogether/SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody`

The same number for a piece written around a melody that stands in the score. Palestrina: 1 as shipped since 31 December 2026; with 2 a section could take in a whole short melody, and such a piece was written less often and more slowly. Lassus and Gesualdo: 2.

### Soggetto tone weights where the program sets
`ByLengthPitchTogether/SoggettoToneWeightsWhereTheProgramSets`

Read only where the agent's "Soggetto tones" stands at "Set by the program". Six weights, for a soggetto of 4, 5, 6, 7, 8 and 9 notes: each section takes its own number, a larger weight making that number more frequent. A section's number does not depend on the section before. Palestrina: 41, 393, 440, 416, 393 and 243, his soggetti of those lengths in the movements for four voices. Lassus and Gesualdo: 5 notes alone, until their soggetti are counted.

### Strict cadence test
`ByLengthPitchTogether/StrictCadenceTest`

How the plan decides where a section of the melody may end. Yes: only on a melody note that is the mode's final, fifth or third, reached by step from the note before it. No: on any note of a chord built on one of those degrees; the close is then on that degree. Either way the note must last a minim or longer; where no note passes, the section ends on such a note and closes on the final. No as shipped for Palestrina since 31 December 2026 (yes before); yes for Lassus and Gesualdo.

### Voices rest until their entry
`ByLengthPitchTogether/VoicesRestUntilTheirEntry`

For a voice whose entry in a section's point of imitation comes after the section begins. Yes: the voice rests through the whole delay until it enters. No: it sings on through the delay and rests only just before its entry, for a length drawn from Palestrina's rests before imitative entries. No as shipped since 2026-12-06: with yes, two voices were often out together, and the pieces sounded two voices 22.8% of the time against Palestrina's 10.0% and three voices 18.8% against his 37.5%; with no, 13.0% and 30.1%.

### Close sing through share
`ByLengthPitchTogether/CloseSingThroughShare`

A share from 0 to 1. At every close but the piece's last, each voice that is neither the close's cantizans nor its basizans sings through the close at this share of cases: it loses its planned closing note and no close rule binds it there. 1: every such voice sings through; 0: every voice keeps its planned part in the close. Fitted in the test program.

### Close opens at bar middle
`ByLengthPitchTogether/CloseOpensAtBarMiddle`

Yes: at every close but the piece's last, a voice that keeps its part in the close arrives on its closing note at the bar's start, but its closing bar is planned as two minims, so it may leave the closing note at the bar's middle. No: it holds the closing note through the whole bar. Read only while the close sing-through share is above 0.

### Suspension figures planned
`ByLengthPitchTogether/SuspensionFiguresPlanned`

Yes: suspension figures are planned before the notes are written (the bar, the held voice and the striking voice drawn in advance), as in the other writing technique. No: none are planned; the suspensions come from the note-by-note choices, steered by the held-suspension preference and the suspender-only shares of this technique.

### Seam rest rate
`ByLengthPitchTogether/SeamRestRate`

A share from 0 to 1 of the seams between the plan's sections (where more than one voice could rest) at which one voice is planned to rest across the seam and into the next section. The voice that leads the next point never rests there; the top voice is chosen half as often as each other voice. Larger: more seams with a resting voice. The planner's own default is 0.27, from Palestrina's full ensemble sounding 72.9% of the time; this value was fitted in the test program, and set to 1 on 2026-12-06, when the voices stopped resting until their entry.

### Seam rest extension given notes
`ByLengthPitchTogether/SeamRestExtensionGivenNotes`

A whole number: how far into the next section the voice planned to rest at a seam stays silent, counted in notes of the plan's line after the section's first. Here the plan's line has one note to a bar, so this counts bars. The rest always ends before the next section's last three bars. Larger: longer rests at the seams. Fitted in the test program; set to 8 on 2026-12-06 (it was 6), when the voices stopped resting until their entry.

### Seam rest ends at bar middle share
`ByLengthPitchTogether/SeamRestEndsAtBarMiddleShare`

An experiment of 2026-12-10, off as shipped. 0: the rest a voice takes at a seam between two sections is a whole number of measures, so the voice enters again at a measure's start. Above 0 (1 = wherever it can be done): at that share of those rests the voice enters half a measure earlier, at the middle of the rest's last measure, so the rest is half a measure shorter and an odd number of half measures long. Measured in 96 pieces: 953 of the 1,321 rests that ended on a measure's start were rests at a seam, most of them three measures long or longer. Palestrina's rests of a measure or more inside a voice end at a measure's middle 61 times in 100.

### Note length weights by place · Crotchets
`ByLengthPitchTogether/NoteLengthWeightsByPlace/Crotchets`

The table of note lengths for bars written note by note has one line for each crotchet of the bar on which a note is struck, listing the lengths such a note may take. This is one such length, in crotchets: 1 crotchet, 2 minim, 3 dotted minim, 4 semibreve, 6 dotted semibreve, 8 breve. A length past the bar's end carries the note over the bar line, only where the bars it enters are also written note by note. A length not in a line is never written there.

### Note length weights by place · Weight
`ByLengthPitchTogether/NoteLengthWeightsByPlace/Weight`

The relative weight of that length for a note struck on that crotchet of the bar. With the pitch costs level, the search writes the lengths of a line at the rates weight ÷ total of the line's weights (of the lengths that fit there), after each weight is multiplied by the voice's length factor and, for a length over the bar line, by the bar-line factor. Larger: that length more often at that place. Fitted place by place to Palestrina's rates.

### Note length factors by voice
`ByLengthPitchTogether/NoteLengthFactorsByVoice`

A table of factors on each note length's weight, by the voice's place in the texture: rows top voice, inner voices, bottom voice; columns the lengths of 1, 2, 3, 4, 6 and 8 crotchets. A factor above 1 makes that length more frequent in that voice, below 1 rarer. Fitted mode by mode: with one table for every voice the totals matched Palestrina's but the voices did not (his top voice writes 21.8% crotchets; the pieces wrote 9.8%).

### Note length scale
`ByLengthPitchTogether/NoteLengthScale`

How many cost points one unit of the length draw is worth against the pitch costs, in bars written note by note. Each length a note may take gets a random cost, smaller on average the larger its weight; this value multiplies that cost. Larger: the lengths written follow the length table more closely and the pitch costs have less say in the length; smaller: the pitch costs decide the lengths more. Fitted in the test program.

### Length with passing note ahead preference
`ByLengthPitchTogether/LengthWithPassingNoteAheadPreference`

A preference, subtracted from the cost, for a note length that puts the voice's next note on the bar's second or fourth crotchet where that next note could pass: a step from the candidate pitch would there be dissonant with a note another voice holds, and the step beyond in the same direction would land without dissonance. Larger: more lengths that lead into a passing crotchet. Fitted in the test program.

### Length with no passing note ahead price
`ByLengthPitchTogether/LengthWithNoPassingNoteAheadPrice`

A price, added to the cost, on a note length that puts the voice's next note on the bar's second or fourth crotchet where that next note could not pass (no step from the candidate pitch would there be dissonant with a held note and go on by step without dissonance). Larger: fewer lengths that lead to a weak crotchet that cannot be a passing note. Fitted in the test program.

### Length over bar line factor lowest
`ByLengthPitchTogether/LengthOverBarLineFactorLowest`

A factor on the weight of every note length that carries a note of the bottom voice over the bar line, in bars written note by note (0 is read as 1). Below 1: the bottom voice holds fewer notes over the bar line; above 1, more. Fitted in the test program: per 1,000 notes Palestrina's bottom voice holds 34 over the bar's start, his upper voices 122.

### Length over bar line factor upper
`ByLengthPitchTogether/LengthOverBarLineFactorUpper`

The same factor for the top voice and the inner voices: it multiplies the weight of every note length that carries their note over the bar line, in bars written note by note (0 is read as 1). Above 1: more notes held over the bar line; below 1, fewer. Fitted in the test program against Palestrina's 122 such notes per 1,000 in his upper voices.

### Length ending where all voices strike factor
`ByLengthPitchTogether/LengthEndingWhereAllVoicesStrikeFactor`

A factor on the weight of a note length that would end where every other sounding voice begins a note, two of them at the least. Below 1: the voices less often all begin a note at the same moment. 1, or 0: no factor. 0.01 as shipped; 1 for Lassus and Gesualdo. With this value and the two before it, the voices move in one common rhythm about 35% of the time, against 51% before; in Palestrina, 34%.

### Entry on a minim at bar start begins a minim earlier share
`ByLengthPitchTogether/EntryOnAMinimAtBarStartBeginsAMinimEarlierShare`

Of the voices that enter with a minim at the start of a bar, after a rest of a semibreve or more, the share that begin a minim earlier: the first note is then a semibreve held over the bar line. It is done only where the longer note agrees with the other voices. 0: none. In Palestrina a voice enters with a minim at the start of a bar in 0.2 of 100 entries. 1 as shipped for Palestrina since 31 December 2026; 0 for Lassus and Gesualdo.

### Entry on a minim at bar middle begins a minim earlier share
`ByLengthPitchTogether/EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare`

Of the voices that enter with a minim at the middle of a bar, after a rest of a semibreve or more, the share that begin a minim earlier: the first note is then a semibreve begun with the bar. It is done only where the longer note agrees with the other voices. 0: none. In Palestrina the entering voice's first note is a semibreve or longer in 49.5 of 100 entries. 0.4 as shipped for Palestrina since 31 December 2026; 0 for Lassus and Gesualdo.

### Short last note before a rest held a bar longer share
`ByLengthPitchTogether/ShortLastNoteBeforeARestHeldABarLongerShare`

Of the voices whose last note before a rest of three minims or more is a minim or shorter and ends with its bar, the share that hold that note one bar longer. It is done only where the held note agrees with the other voices. 0: none. In Palestrina a voice's last note before a rest is longer than a semibreve in 22.5 of 100 endings, and a minim or shorter in 2.6. 1 as shipped for Palestrina since 31 December 2026; 0 for Lassus and Gesualdo.

### Crotchet after crotchet factor
`ByLengthPitchTogether/CrotchetAfterCrotchetFactor`

A factor on the weight of a crotchet where the voice's note before it is a crotchet that ends there, in bars written note by note. Above 1: crotchets more often follow one another in runs; below 1, less often. 1, or 0: no factor. Fitted in the test program against Palestrina's runs of crotchets: of his crotchets 27 in 100 semibreves stand in runs of five or more. 28 as shipped for Palestrina since 31 December 2026; 1 for Lassus and Gesualdo.

### Crotchet runs also around a given melody
`ByLengthPitchTogether/CrotchetRunsAlsoAroundAGivenMelody`

No: in a piece written around a melody that stands in the score, or around any notes on the page, "Crotchet after crotchet factor" is read as 1. Yes: it is read there too. No as shipped. Measured on 96 pieces around a melody: the typical time to write one was 4.6 seconds with the factor and 2.3 without it.

### Soggetto rhythm statement discount
`ByLengthPitchTogether/SoggettoRhythmStatementDiscount`

A discount, subtracted from the cost, in bars that take one of Palestrina's bar rhythms: a bar rhythm whose note lengths would state part of a soggetto's rhythm (continuing a statement, or beginning one with at least two notes) is discounted by this amount for each soggetto note it states. It applies only inside a section, not in its first four bars nor its last two. 0: no discount; larger: soggetto rhythms restated more often. The other writing technique uses 7.5.

### Move prices · Same
`ByLengthPitchTogether/MovePrices/Same`

The price on a note that repeats the voice's note before. A negative price is a preference: it lowers the cost. Larger: fewer repeated notes. Fitted with the other move prices and the voice table so the shares of each kind of move in the pieces match Palestrina's.

### Move prices · Step
`ByLengthPitchTogether/MovePrices/Step`

The price on a step (one or two semitones) from the voice's note before. A negative price is a preference: it lowers the cost. Larger: fewer steps. Fitted with the other move prices and the voice table so the shares of each kind of move in the pieces match Palestrina's.

### Move prices · Third
`ByLengthPitchTogether/MovePrices/Third`

The price on a third (three or four semitones) from the voice's note before. A negative price is a preference: it lowers the cost. Larger: fewer thirds. Fitted with the other move prices and the voice table so the shares of each kind of move in the pieces match Palestrina's.

### Move prices · Leap
`ByLengthPitchTogether/MovePrices/Leap`

The price on a leap larger than a third (five semitones or more) from the voice's note before. A negative price would be a preference. Larger: fewer larger leaps. Fitted with the other move prices and the voice table so the shares of each kind of move in the pieces match Palestrina's.

### Move prices · Turn back
`ByLengthPitchTogether/MovePrices/TurnBack`

A price added to any move (step, third or leap) that goes in the opposite direction to the move before it; it is not charged after a repeated note. A negative price is a preference for turning back. Larger: lines that keep their direction longer. Fitted mode by mode so the share of moves that turn back matches Palestrina's.

### Move prices by voice
`ByLengthPitchTogether/MovePricesByVoice`

A table of prices added to the move prices by the voice's place in the texture: rows top voice, inner voices, bottom voice; columns the same note again, a step, a third, a larger leap (a fourth or more). Negative values are preferences. Fitted mode by mode so each voice's moves match Palestrina's: his bottom voice leaps 19.8% of the time, his top voice 5.8%.

### Weak crotchet move prices · Same
`ByLengthPitchTogether/WeakCrotchetMovePrices/Same`

The price on a crotchet struck on the bar's second or fourth crotchet, straight after the voice's note before, that repeats that note. A price of a million or more refuses such a crotchet outright; below that it is added to the cost. Larger: fewer repeated notes on the weak crotchets.

### Weak crotchet move prices · Leap
`ByLengthPitchTogether/WeakCrotchetMovePrices/Leap`

The price on a crotchet struck on the bar's second or fourth crotchet, straight after the voice's note before, reached by a third or a larger leap. A price of a million or more refuses such a crotchet outright, so the weak crotchets are reached only by step; below that it is added to the cost.

### Rocking price
`ByLengthPitchTogether/RockingPrice`

A price added to the cost of a note that continues a rocking between two pitches: the voice has sung A B A and the candidate is B again. Larger: fewer such rockings. Fitted in the test program; Palestrina's notes inside such rocking are 7.7% of his notes.

### Rocking fourth note withheld share
`ByLengthPitchTogether/RockingFourthNoteWithheldShare`

A share from 0 to 1 of the places where the voice has sung A B A at which B again is not offered at all, while another pitch remains. Larger: fewer rockings between two pitches. Fitted mode by mode to Palestrina's rate of notes inside such rocking.

### Steps only share
`ByLengthPitchTogether/StepsOnlyShare`

A share from 0 to 1 of the places, where a note follows the voice's note before with no rest and a step from it survives the rules, at which thirds and leaps are not offered at all: the search takes a step or the same note, or goes back to an earlier note. A price could not raise the share of steps, because a search that backs up takes its later choices. Larger: more steps. Fitted in the test program.

### Steps only same note withheld share
`ByLengthPitchTogether/StepsOnlySameNoteWithheldShare`

Of the places where the steps-only share withholds thirds and leaps, the share (0 to 1) at which the same note again is not offered either, so only steps remain. Larger: fewer repeated notes at those places. Fitted in the test program.

### Steps only counts consonant steps over held lowest
`ByLengthPitchTogether/StepsOnlyCountsConsonantStepsOverHeldLowest`

Yes: in the steps-only test, on the bar's start, a step that would land on a dissonance above the lowest sounding note, while that note is held from before, does not count as a surviving step; where only such steps are left, the leaps and the same note stay on offer. No: every surviving step counts. Set in the test program: Palestrina's steps up there land on such a dissonance 6.5% of the time, the pieces' 20.3%.

### Inflected return refused
`ByLengthPitchTogether/InflectedReturnRefused`

Yes: a voice may not step away and step back to a note a semitone from where it started (B natural, C, B flat; B flat, A, B natural): that third note is refused. No: the figure is allowed. Set in the test program: nearly every upper neighbour among the pieces' dissonant weak crotchets was this figure.

### Passing crotchet preference
`ByLengthPitchTogether/PassingCrotchetPreference`

A preference, subtracted from the cost, for the passing crotchet: a crotchet on the bar's second or fourth crotchet, reached by step from the voice's note before, dissonant with a note another voice holds. While the lower-neighbour price is not 0, it is given only where the step on in the same direction would land without dissonance; a crotchet stepped down into that cannot pass on pays the lower-neighbour price instead. Larger: more passing crotchets. Fitted to Palestrina, three in four of whose crotchets there are such passing notes.

### Held under passing crotchet preference
`ByLengthPitchTogether/HeldUnderPassingCrotchetPreference`

A preference, subtracted from the cost of a note that will be held through a crotchet another voice has already written on the bar's second or fourth crotchet, passing through by step in one direction, where the held note is dissonant with that crotchet; once for each such crotchet. This is the held note's side of the passing crotchet, for a voice written after the one that passes. Larger: more passing crotchets against held notes. Fitted in the test program.

### Passing crotchet skips chord test
`ByLengthPitchTogether/PassingCrotchetSkipsChordTest`

Yes: a passing crotchet (on the bar's second or fourth crotchet, reached by step, dissonant with a held note and with no note struck against it at the same moment) is not put to the whole-chord test, which would read it as an unprepared dissonant chord; the rules between two voices and the rule that the dissonance be left by step still judge it. A note held through such a crotchet already written is likewise not chord-tested there. No: the whole-chord test judges it like any note.

### Passing only share
`ByLengthPitchTogether/PassingOnlyShare`

A share from 0 to 1 of the places on the bar's second or fourth crotchet (a crotchet straight after the voice's note before) where a crotchet that can pass survives the rules, at which only such passing crotchets are offered. A crotchet can pass when it is a step from the note before, dissonant with a held note, and the step on in the same direction lands without dissonance. Larger: more passing crotchets. Palestrina's crotchets there are dissonant 74.6% of the time, 83.3% of these passing.

### Turning step withheld share
`ByLengthPitchTogether/TurningStepWithheldShare`

Where the passing-only test applies at a weak crotchet but no crotchet can pass, the share (0 to 1) of those places at which a step dissonant with a held note, which could then only turn back as a neighbour note, is not offered while another pitch remains. Larger: fewer dissonant neighbour crotchets. Fitted mode by mode; Palestrina's dissonant crotchets are lower neighbours 13.1% of the time, upper neighbours 0.5%.

### Lowest falling crotchet dissonant with all on the second withheld share
`ByLengthPitchTogether/LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare`

For pieces of four voices. Where the lowest voice has a passing crotchet that steps down on a semibreve's second crotchet and is already dissonant with two of the voices above it: the share (0 to 1) of those crotchets at which the third voice above is not given a note dissonant with it too, while another pitch remains. A fourth above the lowest voice counts as a dissonance. Larger: fewer passing crotchets dissonant with all three voices. 0: no note withheld. Palestrina's falling passing crotchets on the second crotchet are dissonant with all three voices at 12.2 in 100. 1 as shipped for Palestrina; 0 for Lassus and Gesualdo.

### Lowest falling crotchet dissonant with all on the fourth withheld share
`ByLengthPitchTogether/LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare`

The same on a semibreve's fourth crotchet. Palestrina: 8.4 in 100. 1 as shipped for Palestrina; 0 for Lassus and Gesualdo.

### Lowest step into unison after the second crotchet withheld share
`ByLengthPitchTogether/LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare`

For pieces of four voices. Where the lowest voice has a passing crotchet that steps up on a semibreve's second crotchet and steps up again: the share (0 to 1) of those crotchets at which a voice between the lowest and the highest is not given the note the lowest voice steps up to, where it would still be holding it then and the two would meet in unison, while another pitch remains. Larger: fewer such unisons. 0: no note withheld. Palestrina's rising passing crotchets on the second crotchet go on into a unison at 17.9 in 100. 1 as shipped for Palestrina; 0 for Lassus and Gesualdo.

### Lowest step into unison after the fourth crotchet withheld share
`ByLengthPitchTogether/LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare`

The same after a semibreve's fourth crotchet. Palestrina: 5.5 in 100. 1 as shipped for Palestrina; 0 for Lassus and Gesualdo.

### Middle crotchet judged weak share
`ByLengthPitchTogether/MiddleCrotchetJudgedWeakShare`

A share from 0 to 1 of the crotchets struck on the bar's middle, in bars written note by note, that are judged as weak notes: such a crotchet may be dissonant with a held note only as a passing note (reached by step, the next note going on by step in the same direction without dissonance). 0: every crotchet on the bar's middle is judged strong and may not be dissonant there. Palestrina's crotchets there are dissonant with a held note 11.1% of the time.

### Strong crotchet withheld share
`ByLengthPitchTogether/StrongCrotchetWithheldShare`

A share from 0 to 1 of the places on the bar's start or middle, in bars written note by note, where a note of a minim or longer survives the rules, at which a crotchet is not offered. Larger: fewer crotchets on the strong places. Palestrina's notes there are crotchets 6.1% of the time on the bar's start and 10.9% on its middle.

### Upper neighbour refused
`ByLengthPitchTogether/UpperNeighbourRefused`

Yes: a dissonant upper neighbour of a minim or shorter (a step up into a dissonance and a step back down to the starting note) has no licence, in the voice being written; and a voice written later may not hold a note that makes an earlier voice's step up and back such a dissonance. No: it is licensed as a neighbour note. Set in the test program: Palestrina's dissonant crotchets are upper neighbours 0.5% of the time, his dissonant minims 1.6%.

### Upper neighbour under held note refused
`ByLengthPitchTogether/UpperNeighbourUnderHeldNoteRefused`

Yes: a voice written later may not hold a note that turns an earlier voice's step up and back (the middle note a minim or shorter) into a dissonant upper neighbour; it takes another pitch. No: such a held note is allowed. While the upper-neighbour refusal is yes, that refusal already covers this case and this value changes nothing.

### Lower neighbour price
`ByLengthPitchTogether/LowerNeighbourPrice`

A price on the dissonant lower neighbour. It is added when a voice returns to the note it stepped down from, where the note between (a minim or shorter) was dissonant with another voice; and at once on a crotchet on the bar's second or fourth crotchet reached by a step down, dissonant with a held note, that cannot pass on. Larger: fewer dissonant lower neighbours. Fitted in the test program; Palestrina's dissonant crotchets are lower neighbours 13.1% of the time.

### Lower neighbour under held note over fourth only
`ByLengthPitchTogether/LowerNeighbourUnderHeldNoteOverFourthOnly`

Yes: a voice written later may not hold a note that makes an earlier voice's lower neighbour (a step down and back up, the middle note a minim or shorter) dissonant where that neighbour stands on the bar's fourth crotchet; on the bar's other crotchets a lower neighbour under a held note stays licensed. No: no such refusal anywhere. "Fourth" here is the bar's fourth crotchet, not the interval. Set in the test program.

### Held over lower neighbour price
`ByLengthPitchTogether/HeldOverLowerNeighbourPrice`

A price added to the cost of a note that will be held through a crotchet another voice has already written on the bar's second or fourth crotchet as a lower neighbour (a step below the notes on either side), where the held note makes that crotchet dissonant; once for each such crotchet. Larger: fewer dissonant lower neighbours against held notes. Read only while the preference for a note held under a passing crotchet is not 0. Fitted in the test program, where the pieces wrote near twice Palestrina's share.

### Dissonance before rest refused
`ByLengthPitchTogether/DissonanceBeforeRestRefused`

Yes: a note of a crotchet or shorter that is dissonant with a sounding voice (a second, tritone or seventh, or a fourth above the lowest note) and is followed by a rest in its own voice is refused, since it can never be left by step; and a bar rhythm that begins with a rest is not written straight after a note of a crotchet or shorter. No: both are allowed. Set in the test program: no voice of Palestrina's breaks off on a crotchet.

### Closing on a held tone refused
`ByLengthPitchTogether/ClosingOnAHeldToneRefused`

Yes: two voices may not step at the same moment, one up and one down, onto the note a third voice is holding (C and E both stepping to D while another voice holds a D, in any octave). The note that would complete the figure is refused, and so is a held note that two voices already written would close on. The same holds where the third voice strikes its D again at that moment instead of holding it. No: the figure is allowed. Measured 2026-12-06: Palestrina writes it 33 times in his 499 four-voice movements, once with the three notes inside one third, and twice with the middle note struck again; the program wrote it 793 and 158 times in 1,136 pieces, and 187 times with the middle note struck again. A note pinned by a cadence plan is not judged.

### Last note before a rest held the whole bar
`ByLengthPitchTogether/LastNoteBeforeARestHeldTheWholeBar`

Yes: the bar before a voice's rest of whole bars is one note held to the bar's end, so the voice ends on a semibreve begun on the bar's start; a close's tone that the plan let go at the bar's middle is held to the bar's end instead. Where a piece cannot be finished that way, it is written once more with that held note only preferred in the bars no plan touches, so no piece is lost to the rule. No: that bar is written as any other. Not applied where a cadence or imitation plan gives that bar another rhythm or more than one planned note. Measured 2026-12-06: before a rest of a minim or longer, a voice of Palestrina's ends on a semibreve or longer in 96.8% of 13,664 cases, never on a crotchet; the program's voices ended on a minim in 75% and on a crotchet in 4%; with this value yes, on a semibreve or longer in 92%.

### Entry rests of whole bars
`ByLengthPitchTogether/EntryRestsOfWholeBars`

Read only while "Voices rest until their entry" is no. Yes: the short rest a voice takes just before its imitative entry is a whole number of bars (a rest drawn as one or three minims takes one more), so that it begins on a bar's start and the voice's last note before it is held the whole bar. No: an odd rest takes the second half of a bar, the voice singing a minim in the first half. Measured: Palestrina's rests begin on the bar's start 98.2% of the time.

### Entry rest ends at bar middle share
`ByLengthPitchTogether/EntryRestEndsAtBarMiddleShare`

Shipped: 1 for Palestrina, 0 for Lassus and Gesualdo. Read only while "Entry rests of whole bars" is yes and "Voices rest until their entry" is no. 0: the rest a voice takes just before its imitative entry is a whole number of bars, so the voice enters at a bar's start. Above 0 (1 = wherever it can be done): at that share of those rests whose drawn length is an odd number of minims, the rest keeps that length. It begins on a bar's start and ends at the middle of the entry's bar: the voice's last note before it is held the whole bar, and the soggetto's first note, otherwise a whole bar long, is a minim long and begins at the bar's middle. A voice that enters without stating the soggetto begins at the bar's middle in the same way. A soggetto that begins with two minims is not moved; its rest stays a whole number of bars. Measured: 79 in 100 of Palestrina's rests inside a voice end at a bar's middle; the program's at 1, 78 in 100, at 0, 69 in 100.

### Opening voices silent until they enter
`ByLengthPitchTogether/OpeningVoicesSilentUntilTheyEnter`

Read only while "Voices rest until their entry" is no. Yes: in the piece's first section a voice whose entry is delayed is silent until it enters, so the piece opens with the leading voice and the others come in one after another. No: such a voice sings freely from the piece's start and rests only just before its entry, as in the later sections. Measured 2026-12-06: Palestrina's four-voice movements begin with one voice alone for a semibreve or more about two times in three; the program's pieces never did.

### Incomplete triad price
`ByLengthPitchTogether/IncompleteTriadPrice`

A price added to the cost of a note that leaves three or more voices short of a complete major or minor triad: the whole price where the voices still to take a note at that moment are too few to complete it, half where a third or fourth voice only doubles a note already sounding. Nothing where only two voices sound, and nothing for a dissonance. Larger: more complete triads, fewer bare octaves, fifths, thirds and sixths. 0: no price. An experiment of 2026-12-06: Palestrina's four-voice movements sound a complete triad half of the time, the program's pieces under a third.

### Complete triad strength
`ByLengthPitchTogether/CompleteTriadStrength`

How strongly the voices generated last, one or two of them, work to complete the triad. 0: they weigh only the moment a note is struck. Above 0 (1000 as shipped for Palestrina, 3000 for Lassus): they look ahead over the whole piece, the other voices standing, and a note pays this price for each quarter note in which three or more voices would sound without a complete major or minor triad after it. No rule is relaxed, and no note is refused for this. It prefers, less strongly, the root doubled and the root in the lowest voice. Measured with four voices sounding: complete triads 59% of the time at 0 and 72% at 3000 alone; 65% together with Lassus's other values, which keep the four voices sounding longer; Lassus 74 to 95%. It does nothing where three or more voices are generated together after the others, and only the technique "By length pitch together" reads it.

### Voice crossing price
`ByLengthPitchTogether/VoiceCrossingPrice`

A price added to the cost of a note for each voice it is crossed with: the note stands above a voice that is by its place the higher one, or below one that is the lower. Where "Complete triad strength" is above 0 it is counted in the look ahead too, for each quarter note. 0, as shipped for Palestrina: a crossing costs nothing. 1500 as shipped for Lassus. In Lassus's four-voice pieces the two middle voices are crossed 5% of the time, in Palestrina's 12%; in the program's Lassus pieces 20% at 0 and 6% at 1500.

### Minor triad price
`ByLengthPitchTogether/MinorTriadPrice`

A price added to the cost of a note that completes a minor triad, counted in the look ahead for complete triads too. 0, as shipped for Palestrina: major and minor triads cost the same. 700 as shipped for Lassus. Of the time of all triads, major ones fill 69% in Lassus's four-voice pieces and 59% in Palestrina's; in the program's Lassus pieces 53% at 0 and 56% at 700.

### Root move prices
`ByLengthPitchTogether/RootMovePrices`

Seven prices on how the root moves from one triad to the next: it falls a fifth, rises a fifth, falls a third, rises a third, falls a step, rises a step, or moves a tritone. (A fall of a fifth and a rise of a fourth are the same move.) A root that stays costs nothing. A larger price makes the move rarer; a price below 0 makes it more frequent. They are counted in the look ahead for complete triads too. All 0, as shipped for Palestrina: the root's move is not weighed. For Lassus: -150, 0, 300, 450, 200, 150 and 1000. Lassus's root falls a fifth in 27 of 100 moves, Palestrina's in 20; in the program's Lassus pieces 15 at 0 and 22 with these prices.

### Last note before a rest price per bit
`ByLengthPitchTogether/LastNoteBeforeARestPricePerBit`

An experiment of 2026-12-07, off as shipped. 0: no price; a voice's last note before a rest is chosen like any other note. Above 0 (200 is the value it was fitted at): the note a voice ends on before a rest of whole measures is priced by four things, each fitted to Palestrina's four-voice movements. Its degree above the mode's final, mode by mode (his lines end on the final or the fifth more than half of the time). The move that reaches it (his lines end by step seven times in ten, the lowest voice also by a fall of a fourth or fifth; almost never by a leap upward). Whether it stands a sixth above the lowest note sounding (his almost never do). And whether the voice and another voice come onto the same note name at that moment by step from opposite sides, which is a close and is preferred. The note before the last is placed where such an ending can follow among the notes the other voices allow, and is more often a long note. A thing the program generated twice as often as Palestrina writes it costs one bit; the value is the price of one bit, so a larger value makes these endings count for more against every other price. It applies before a rest of whole measures only (the rest before an imitative entry, the rest at a seam), not before a rest of a half measure.

### Close planned at a line ending share
`ByLengthPitchTogether/ClosePlannedAtALineEndingShare`

An experiment of 2026-12-07, off as shipped. 0: no close is planned where a voice stops before a rest; the phrases' own cadences are planned as before. Above 0 (1 = at every line ending where one can be planned): before any note is generated, the program plans a close at that share of the voices' line endings. A line ending is a voice's last measure before a rest of whole measures. A close is two voices coming onto the same note name at the same moment by step from opposite sides: one rises a step, the other falls a step. For a line ending the program chooses a second voice that sings through the measure before and the ending's measure, and gives each of the two its note before the step and its arrival note. Where the phrase's own cadence already gives a voice the step up onto the phrase's closing note, no second pair is planned: one voice is given the step down that answers it. Each choice is drawn at Palestrina's own share in his four-voice movements: which of the two rises (the top voice in two closes of three, the lowest voice in one of six), which voice the second one is, whether the two arrive an octave apart or in unison, and the arrival note's degree above the mode's final, mode by mode. The rising voice comes from a semitone below the arrival note (raised where the mode has a whole tone there), except onto a note the mode closes on by the semitone from above (E with F), where it rises a whole tone. The search gives a planned close up where its notes cannot be generated beside the other voices, so fewer are heard than are planned. Measured with the value at 1: the ending voice is one of a close's two voices at about 3 line endings in 10 (Palestrina: 4 in 10; with the value at 0: 1.4 in 10), and more pieces take longer than a minute to generate.

### Close planned at a line ending suspended share
`ByLengthPitchTogether/ClosePlannedAtALineEndingSuspendedShare`

Read only where "Close planned at a line ending share" is above 0. The share of the planned closes, where both voices are planned, in which the rising voice is suspended: it sings the arrival note on the weak half of the measure two before, holds it over into the next measure, where the falling voice strikes the note a step above its own arrival (a seventh or a second against the held note), comes down a step on that measure's weak half, and rises again onto the arrival note. In the other closes each voice sings its note before the step for a whole measure or a half measure and then steps. Palestrina: 58 closes in 100 at his line endings hold such a suspension (the value as shipped, 0.583). 0: none is suspended.

### Full stop at section end share
`ByLengthPitchTogether/FullStopAtSectionEndShare`

An experiment of 2026-12-12, off as shipped. 0: every section runs into the next. Above 0 (1 = wherever it can be done): at that share of the section ends inside the piece there is a full stop. Every voice comes to one chord, holds it for two measures, and all end together; every voice rests for one measure (other lengths: "Full stop length weights" and "Rest after full stop weights"); the next section begins with one voice, and the others enter after it. The cadence before the chord is a full cadence, with a suspension at the share "Suspension at a full stop share" says, and the chord is the major triad on its arrival note where the voices can reach it. Only after a section of five measures or more that closes on the mode's final, its fifth or its fourth, where the next section has six measures or more, and never at two section ends in a row. Palestrina: in 100 semibreves of his Masses every voice holds one chord a breve or longer and all end together 0.33 times (in a Kyrie 0.98: Kyrie, Christe, Kyrie); the value 0.03 gives about that many, the value 0.1 about a Kyrie's.

### Chromatic turn at full stop share
`ByLengthPitchTogether/ChromaticTurnAtFullStopShare`

Gesualdo's; 0 for Palestrina and Lassus. Read only where "Full stop at section end share" is above 0. The share of the full stops that are given the chromatic turn. At such a full stop the voices sing two triads, each for half the time, in place of one held chord: the triad the cadence arrives on, then the major triad a major third below it (A major, then F major). The two triads have one note in common. The voice on the first triad's major third falls a chromatic semitone (C sharp to C), the voice on its fifth rises a semitone, and the lowest voice falls to the second triad's root. A full stop can take the turn only where the given melody's note is the note the cadence arrives on, and where that note is G, D, A, E or B.

### Tempo
`ByLengthPitchTogether/Tempo`

The tempo a new piece is given, in crotchets a minute. A piece written into a score you have open keeps that score's tempo.

### Full stop length weights
`ByLengthPitchTogether/FullStopLengthWeights`

How long every voice holds the chord before a rest of all voices: a weight for each length. Only one above 0: always that length. The piece's last chord lasts a semibreve or to the end of its measure; with "A breve", a breve. Where the chord changes while it is held, it lasts a semibreve at the least. Gesualdo's Books V and VI: a minim in 76 of 100, a semibreve in 10, never a breve.

### Rest after full stop weights
`ByLengthPitchTogether/RestAfterFullStopWeights`

How long every voice rests after that chord. With "A minim", the rest is a crotchet where the next section begins with a crotchet's rest of its own. Gesualdo's Books V and VI: a minim in 56 of 100, a crotchet in 40.

### Section pace weights
`ByLengthPitchTogether/SectionPaceWeights`

How a piece's time is divided among three paces. The three weights are read against one another: 35, 29 and 36 ask for 35 measures in 100 slow. Only "Slow" above 0: the whole piece is slow.

**Slow**
  Mostly minims and longer notes, with some crotchets.
**In crotchets**
  Twice as fast, with almost no quavers.
**With quavers**
  Twice as fast, with quavers and semiquavers.

The held triads between sections count as slow: with "Full stop at section end share" at 0.8 at least 24 measures in 100 are slow, whatever the weights. A section has one pace, so a piece comes near the weights and seldom meets them exactly. Gesualdo's Books V and VI: 35, 29 and 36.

### Pace change share
`ByLengthPitchTogether/PaceChangeShare`

How often the pace changes where one section ends and the next begins. 1: at every such place. A small number gives long stretches at one pace.

### Piece begins slow share
`ByLengthPitchTogether/PieceBeginsSlowShare`

The share of the pieces that begin slow. 1: every piece. 0: none. With 0.8 the first measure is slow in 59 pieces of 100; in Gesualdo's Books V and VI in 61.

### Slow measures at the end
`ByLengthPitchTogether/SlowMeasuresAtTheEnd`

How many measures at the end of a piece are always slow.

### Quick section length factor
`ByLengthPitchTogether/QuickSectionLengthFactor`

A section in crotchets or with quavers is twice as fast, so its phrase is over in half the time. This value makes such sections longer. 1: they last about half as long as the slow ones. 2: about as long as the slow ones, and a piece has fewer sections. Not used where the piece is composed around a given melody.

### One quaver share
`ByLengthPitchTogether/OneQuaverShare`

Read only where "With quavers" is above 0 in "Section pace weights". In a section with quavers, where a voice goes from a minim or a longer note to its next note, the share of the places at which the last quaver of the first note is sung as a note of its own; a minim becomes a dotted crotchet and a quaver. The quaver is the note between where the voice moves a third, the note beside where it sings the same note again, and the next note sung early where it steps down. Gesualdo: 26 in 100 of his groups of quick notes are one note.

### Two quavers share
`ByLengthPitchTogether/TwoQuaversShare`

Read only where "With quavers" is above 0 in "Section pace weights". In a section with quavers, the share of the places at which a voice sings two quavers before its next note. A crotchet is sung as two quavers, the first on its own pitch and the second leading to the next note; of a longer note the last crotchet is sung as two quavers that lead by step to the next note. Gesualdo: 38 in 100 of his groups of quick notes are two notes.

### Four quavers share
`ByLengthPitchTogether/FourQuaversShare`

Read only where "With quavers" is above 0 in "Section pace weights". In a section with quavers, the share of the places at which the last minim of a note is sung as four quavers that lead by step to the next note. A minim keeps its own pitch as the first of the four. Where "Quaver runs per hundred crotchets" is above 0 this value has no effect: four quavers are then a run. Gesualdo: 16 in 100 of his groups of quick notes are four notes.

### Repeated quaver share
`ByLengthPitchTogether/RepeatedQuaverShare`

Read only where "With quavers" is above 0 in "Section pace weights". In a section with quavers, the share of the crotchet places at which a crotchet that takes no other quavers is sung as two quavers on its own pitch. The draw is made for the place and not for the voice, so the voices that strike a crotchet there are divided together. Gesualdo: 23 in 100 of his groups of two or more quick notes are one note repeated.

### Dissonant quaver share
`ByLengthPitchTogether/DissonantQuaverShare`

Read only where "With quavers" is above 0 in "Section pace weights". Of the groups of quavers that hold a quaver dissonant with a note another voice holds, the share that is written. A group that agrees with every sounding voice is always written. A dissonant quaver stands off the crotchet's place and is reached and left by step. 0: every quaver agrees with the voices sounding with it. Gesualdo: 35 in 100 of his quick notes off the crotchet's place are dissonant with a sounding voice.

### Semiquaver share
`ByLengthPitchTogether/SemiquaverShare`

Read only where "With quavers" is above 0 in "Section pace weights". How often a section with quavers has small groups of semiquavers: the part of "One quaver share", "Two quavers share" and "Four quavers share" at which they are written. 0: none. The runs may have semiquavers of their own. Gesualdo: 4 in 100 of his notes are shorter than a quaver.

### Quaver runs per hundred crotchets
`ByLengthPitchTogether/QuaverRunsPerHundredCrotchets`

Gesualdo's; 0 for Palestrina and Lassus. A run is three or more notes shorter than a crotchet, sung by one voice with no rest between them. The value is how many runs a piece holds in 100 crotchets, all voices together. They are written in the sections with quavers, in the shapes under "Quaver run shape weights". A run takes the place of the notes the voice was composed with there. The runs in the figures of "Quick figure points per hundred crotchets" count among them, so this value adds only those that are still missing. 0: none is added. As shipped for Gesualdo: 10.

### Answered run share
`ByLengthPitchTogether/AnsweredRunShare`

Read only where "Quaver runs per hundred crotchets" is above 0. Of the runs, the share whose shape is sung by another voice too, begun within eight crotchets. 0: no run is answered. Gesualdo: 0.51.

### Run answers together share
`ByLengthPitchTogether/RunAnswersTogetherShare`

Read only where "Answered run share" is above 0. An answer begins together with the voice before it, a third apart where that can be, or it begins later. The value is how often the program first looks for a place to begin together. It does not always find one: at 0.6, the value as shipped for Gesualdo, 25 in 100 begin together. In Gesualdo's madrigals 30 in 100 do.

### Run answer count weights
`ByLengthPitchTogether/RunAnswerCountWeights`

Read only where "Answered run share" is above 0. How many answers a run gets: six weights, for one answer to six. A larger weight makes that number more frequent. A run gets fewer where the voices leave no place for more. Gesualdo: one answer in 172 cases, two in 73, three in 59, four in 28, five in 27, six or more in 33.

### Run answer delay weights
`ByLengthPitchTogether/RunAnswerDelayWeights`

Read only where "Answered run share" is above 0. How long after one voice begins a run's shape the next voice begins it: eight weights, for one crotchet to eight. A larger weight makes that distance more frequent. Gesualdo's voices follow one another most often after two crotchets.

### Back and forth beside run weight
`ByLengthPitchTogether/BackAndForthBesideRunWeight`

Read only where "Quaver runs per hundred crotchets" is above 0. Four notes in a row can go back and forth between two pitches (G A G A) where a run meets the longer note before it or after it. The value is how a place that makes this figure is weighed against one that does not. 1: both alike. 0: the figure is never made there. At 0.2, the value as shipped for Gesualdo, it stands beside 8.6 of 100 runs, as in Gesualdo's madrigals. This is for two pitches a step apart; with a third or more between them (A F A F) the figure is never made. Inside a run the figure comes from the shapes that hold it, under "Quaver run shape weights".

### Quaver run shape weights
`ByLengthPitchTogether/QuaverRunShapeWeights`

Read only where "Quaver runs per hundred crotchets" is above 0. The shapes a run can have, each with a weight; a larger weight makes the shape more frequent, and a shape at 0 is not sung. In a passage of quick notes of six crotchets or less, shapes with a leap are sung less often, as in Gesualdo's madrigals. A shape's name gives its notes and then the moves from each note to the next: "3 quavers: down a third, up" is three quavers, the second a third below the first and the third a step above the second. "Down" and "up" alone are a step, "same" is the same note again. The shapes are those that stand in two or more of Gesualdo's five-voice madrigals. The weights are not his counts: they were adjusted until the program's runs were as he divides his among scales, turns, leaps and repeated notes. Three shapes go back and forth between two pitches (G A G A): "4 quavers: up, down, up", "4 semiquavers and 2 quavers: up, up, down, up, same" and "2 quavers and 4 semiquavers: up, up, up, down, up". Three begin with a note, its neighbour, the note again and a leap (A B A F): "4 quavers: down, up, down a third", "4 quavers: up, down, down a third" and "4 semiquavers: down, up, down a third".

### Quick figure points per hundred crotchets
`ByLengthPitchTogether/QuickFigurePointsPerHundredCrotchets`

Gesualdo's; 0 for Palestrina and Lassus. How often a figure with quick notes is imitated. In a section with quavers one voice sings the figure, four to nine notes long, and other voices sing it after that one. The value is how many such passages the program tries to place in 100 crotchets; at 10, the value as shipped for Gesualdo, about four find room. A smaller number gives fewer; one above 10 adds few. 0: none.

### Quick figure statement count weights
`ByLengthPitchTogether/QuickFigureStatementCountWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. How many times the voices sing the figure in one passage: seven weights, for two times to eight. A larger weight makes that number more frequent. Where the music has no room for so many, the figure is sung fewer times: two is the most frequent, whatever the weights.

### Quick figure delay weights
`ByLengthPitchTogether/QuickFigureDelayWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. How long after one voice begins the figure the next one begins it: eight weights, for one crotchet to eight. A larger weight makes that distance more frequent. Small distances make the voices overlap. Gesualdo's voices follow one another most often after two crotchets.

### Quick figure entry interval weights
`ByLengthPitchTogether/QuickFigureEntryIntervalWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. How far from one voice's first note the next voice's first note stands, higher or lower: four weights. A larger weight makes that interval more frequent; one at 0 is not used. Gesualdo: a fourth or fifth in 31 of 100, a third or sixth in 29, a second or seventh in 22, the same note or an octave in 18.

### Quick figure together share
`ByLengthPitchTogether/QuickFigureTogetherShare`

Read only where "Quick figure points per hundred crotchets" is above 0. Of the times the figure is sung, the share at which a second voice sings it at the same moment, a third, a sixth or a tenth away. It is done only where the other voices leave room: at 0.6, the value as shipped for Gesualdo, about a quarter are sung so. In Gesualdo's madrigals 30 in 100 are.

### Quick figure after rest share
`ByLengthPitchTogether/QuickFigureAfterRestShare`

Read only where "Quick figure points per hundred crotchets" is above 0. Of the times the figure is sung, the share at which the voice rests for a crotchet or two before it. In the others the figure goes on from the voice's own melody. A larger value makes the figures stand out more.

### Quick figure return share
`ByLengthPitchTogether/QuickFigureReturnShare`

Read only where "Quick figure points per hundred crotchets" is above 0. How often a passage takes the figure of the passage before it instead of a new one. 0: each passage has its own figure. 1: the whole piece keeps to one where it can.

### Quick figure rhythm weights
`ByLengthPitchTogether/QuickFigureRhythmWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. The rhythm of the figures: four kinds, each with a weight. "Quavers alone" are quavers up to the last note; "Quavers and longer notes" mixes them with crotchets and minims; "With semiquavers" has at least one semiquaver; "Dotted notes" has a dotted crotchet and a quaver. A larger weight makes the kind more frequent, and a kind at 0 is not used. Every rhythm is one of Gesualdo's own.

### Quick figure note count weights
`ByLengthPitchTogether/QuickFigureNoteCountWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. How long the figures are: six weights, for four notes to nine. A larger weight makes that number of notes more frequent. Long figures find room less often than short ones, so the weights as shipped for Gesualdo rise steeply.

### Quick figure melody weights
`ByLengthPitchTogether/QuickFigureMelodyWeights`

Read only where "Quick figure points per hundred crotchets" is above 0. The melody of the figures: six kinds, each with a weight. "Falling scale" and "Rising scale" go by step in one direction; "Steps that turn" goes by step in both; "One leap" and "Several leaps" have a third or more in them; "Repeated notes" sings a note again in half of its moves or more. A larger weight makes the kind more frequent, and a kind at 0 is not used.

### Entered ornaments per hundred crotchets
`ByLengthPitchTogether/EnteredOrnamentsPerHundredCrotchets`

How many of your figures the program writes as ornaments in 100 crotchets of a piece. An ornament is sung by one voice. 0: none. Where the sections with quavers are full, the other sections take the rest. The number does nothing while every ornament weight is 0.

### Entered voice to voice passages per hundred crotchets
`ByLengthPitchTogether/EnteredVoiceToVoicePassagesPerHundredCrotchets`

How many times, in 100 crotchets of a piece, the voices sing one of your figures one after another. 0: never. Where the sections with quavers are full, the other sections take the rest. The number does nothing while every voice to voice weight is 0.

### Entered ornament weights
`ByLengthPitchTogether/EnteredOrnamentWeights`

How often the program picks this figure when it writes an ornament in one voice. A figure at 2 is picked twice as often as one at 1. 0: never.

It is sung only while Entered ornaments per hundred crotchets, above the list, is more than 0.

A figure with more than eight notes before its last, or longer than two crotchets, has no box here.

### Entered voice to voice weights
`ByLengthPitchTogether/EnteredVoiceToVoiceWeights`

How often the program picks this figure for a passage in which one voice sings it and the others take it up. A figure at 2 is picked twice as often as one at 1. 0: never.

It is sung only while Entered voice to voice passages per hundred crotchets, above the list, is more than 0.

### Chromatic successions per hundred crotchets
`ByLengthPitchTogether/ChromaticSuccessionsPerHundredCrotchets`

Gesualdo's; 0 for Palestrina and Lassus. A chromatic succession is two major or minor triads, one after the other, whose notes no one major or minor scale without accidentals holds: C major and E major, or D minor and D major. The value is how many the program tries to place in 100 crotchets; not all find room. In the finished piece one or two notes of a triad are raised or lowered by a semitone where that makes such a succession, most often in slow music. A triad so altered lasts a minim or longer. A larger value also gives more triads outside the mode between them. The last triad of the piece and the notes of a cadence stay as composed. 0: no triad is altered. 16 for Gesualdo: the finished pieces then hold nearly as many as his Books V and VI, about 7 in 100 crotchets.

### Chromatic succession weights
`ByLengthPitchTogether/ChromaticSuccessionWeights`

Read only where "Chromatic successions per hundred crotchets" is above 0. The kinds of chromatic succession, each with a weight; a larger weight makes the kind more frequent, and a kind at 0 is not made. A name gives the first triad, the second, and how far the root moves: "major, then major a major third up" is C major and E major; "minor, then major on the same root" is D minor and D major. The weights are not the numbers counted in Gesualdo's Books V and VI: they were adjusted until the program's pieces held nearly every kind as often as those books do.

### Half step slides per hundred crotchets
`ByLengthPitchTogether/HalfStepSlidesPerHundredCrotchets`

Gesualdo's; 0 for Palestrina and Lassus. In a half-step slide two voices move a half step in the same direction at the same moment; one arrives on a note of the mode, the other on a note outside it. A minor to B major is one: E falls to D sharp while C falls to B. The value is how many a piece is to hold in 100 crotchets. A larger value gives more, but not in proportion: at 2.4 a piece holds about a third more than at 0.8, Gesualdo's. 0: the slides are left to chance. It is read only where "Chromatic successions per hundred crotchets" is above 0.

### Half step slide weights
`ByLengthPitchTogether/HalfStepSlideWeights`

The chords the two voices slide into, each with a weight: a larger weight, more slides into that chord. At 0 slides into it are avoided. E major and A major are common in Lassus and Palestrina too; B major and C sharp major are Gesualdo's own.

### Altered triad weights
`ByLengthPitchTogether/AlteredTriadWeights`

The triads with a sharp or a flat outside the mode, each with a weight. A larger weight makes the triad more frequent, and a triad at 0 is not made. The names are those of a piece without a flat in its signature; with one flat each triad stands a fourth higher. As shipped each weight is how many Gesualdo has in 100 crotchets in his Books V and VI.

### First triad length weights
`ByLengthPitchTogether/FirstTriadLengthWeights`

How long the first of the two triads of a chromatic succession lasts, as it sounds: a weight for each length. A larger weight makes the length more frequent, and a length at 0 is not made. A triad that has itself been altered always lasts a minim or longer. The weights are not counts: they were adjusted until the lengths were as in Gesualdo's Books V and VI.

### Second triad length weights
`ByLengthPitchTogether/SecondTriadLengthWeights`

The same for the second of the two triads.

### Chromatic writing by pace weights
`ByLengthPitchTogether/ChromaticWritingByPaceWeights`

How readily a triad is altered in slow, moderate and quick music: a larger weight, more readily; 0, never there. Slow is fewer than three notes struck in two crotchets, all voices together; quick is three or more in one crotchet. In Gesualdo's Books V and VI, 27.5, 18.5 and 4.7 in 100 successions of triads are chromatic there.

### Chromatic writing near cadence shares
`ByLengthPitchTogether/ChromaticWritingNearCadenceShares`

At how many of the cadences chords may be altered in the second measure before the cadence's chord, in the measure before it, at the chord itself and in the measure after it. 1: at every cadence, as elsewhere in the piece; 0.2: at one in five; 0: at none. The cadence's own chords are not counted: the major triads on its goal note and on the fifth above it. In Gesualdo's Books V and VI chords outside the mode grow fewer over the last two measures before a cadence, but some stand even there.

### Leaps into dissonance per hundred notes
`ByLengthPitchTogether/LeapsIntoDissonancePerHundredNotes`

Gesualdo's; 0 for Palestrina and Lassus. How many notes in 100 are dissonant when they are struck and reached by a leap. A note that clashes only with another voice's suspension is not counted. They are written into the finished piece; cadences, suspensions, entries of a point of imitation and runs stay as they are. 0.77 for Gesualdo, as in his Books V and VI: five or six in a piece of 80 measures. 0: none is written.

### Dissonances after a rest per hundred notes
`ByLengthPitchTogether/DissonancesAfterARestPerHundredNotes`

Gesualdo's; 0 for Palestrina and Lassus. The same for a note that is dissonant when a voice enters on it after a rest. 0.34 for Gesualdo, as in his Books V and VI: two or three in a piece of 80 measures. 0: none is written.

### Leap into dissonance weights
`ByLengthPitchTogether/LeapIntoDissonanceWeights`

The leap by which a voice reaches the dissonance: a larger weight, more often; 0, never. The weights are how many of each Books V and VI hold.

### Leapt dissonance way out weights
`ByLengthPitchTogether/LeaptDissonanceWayOutWeights`

How the voice goes on from the dissonance, whether it leapt into it or entered on it after a rest. The weights are how many of each Books V and VI hold.

### Leapt dissonance length weights
`ByLengthPitchTogether/LeaptDissonanceLengthWeights`

How long the dissonance lasts, as it sounds. The weights are how many of each Books V and VI hold.

### Leapt dissonance chord weights
`ByLengthPitchTogether/LeaptDissonanceChordWeights`

The chord that sounds when the dissonance is struck: a triad with its fifth in the lowest voice (six-four), a seventh chord in any position, or another. The weights are how many of each Books V and VI hold.

### Leading entry rests through the cadence share
`ByLengthPitchTogether/LeadingEntryRestsThroughTheCadenceShare`

An experiment of 2026-12-08, off as shipped. 0: the voice that begins the next point of imitation sings on into it without a rest, as before. Above 0 (1 = at every full cadence inside the piece where it can be done): at that share of the full cadences, the voice whose entry begins the next point rests through the measure before its entry, or the two measures before it, so that it enters on a fresh phrase on the cadence's arrival or in the measure after it. The cadence is then sung by the other voices. Palestrina: a voice begins a phrase in the two semibreves from the arrival on at 59 of his 100 full cadences; the program as shipped at 2 or 3.

### Leading entry begins at bar middle share
`ByLengthPitchTogether/LeadingEntryBeginsAtBarMiddleShare`

An experiment of 2026-12-08, off as shipped. Read only where "Leading entry rests through the cadence share" is above 0. 0: the voice that begins the next point of imitation enters on the cadence's arrival, or at the start of the measure after it. Above 0 (1 = wherever it can be done): at that share of those entries the voice enters at the middle of a measure. Where its first soggetto note stands on the second half of the arrival's measure, the voice is silent at the arrival: half a measure of rest, then the note. Where it enters in the measure after the arrival with a note a whole measure long, it sings the arrival's measure as one note, rests half a measure and enters, the note half a measure long. Palestrina, at 100 of his full cadences inside a movement: a voice begins a phrase on the arrival at 5, half a measure after it at 36, a measure and a half after it at 43; the program on the arrival at 47.

### Leading entry begins before the arrival share
`ByLengthPitchTogether/LeadingEntryBeginsBeforeTheArrivalShare`

An experiment of 2026-12-08, off as shipped. 0: the voice that begins the next point of imitation enters on the cadence's arrival or after it. Above 0 (1 = wherever it can be done): at that share of the full cadences inside the piece, that voice states its soggetto one measure earlier, so that the new soggetto is heard over the cadence: its first note on the second half of the measure before the arrival, its next note on the arrival. The voice rests before it, for one measure or two. This is done only for a voice that is neither of the cadence's two voices, and only where those two notes of the soggetto are consonant with the cadence's own notes; elsewhere the entry stands where it was. With "Leading entry begins at bar middle share" at 0 the voice sings one note of the search's choosing on the first half of that measure, before the soggetto's first note. Palestrina: a voice begins a phrase in the two measures before the arrival at 34 of his 100 full cadences inside a movement; the program at 2.

### Cadence voice rests a minim after the arrival share
`ByLengthPitchTogether/CadenceVoiceRestsAMinimAfterTheArrivalShare`

0.3 as shipped, 0 for Lassus. 0: a voice of a full cadence sings on after the cadence's arrival note unless another plan rests it. Above 0 (1 = wherever it can be done): at that share of the voices to which a full cadence inside the piece gives its arrival note, the voice holds that note for the whole measure, rests for the first half of the next measure and begins again at that measure's middle. Where the voice's own entry of the next point of imitation begins that measure with a note a whole measure long, that note begins at the measure's middle and is half a measure long. A voice that already rests in that measure or in the two measures after it is left as it is. Palestrina, at 100 of his full cadences inside a movement: a voice begins a phrase a measure and a half after the arrival at 43 (the program with the value at 0: 5; at 0.3, with "Seam rest ends at bar middle share" at 0.6: 40), and two or more voices end their phrase on the arrival note at 40 (the program with the value at 0: 14; at 0.3: 35).

### Sharpened note approached by step share
`ByLengthPitchTogether/SharpenedNoteApproachedByStepShare`

An experiment of 2026-12-11, off as shipped. 0: where a cadence's rising voice sings a sharpened note before the arrival with no suspension, the note before it is the program's free choice, and may be a leap or a rest. Above 0 (1 = wherever it can be done): at that share of those cadences, the measure of the sharpened note is two minims, and the first is the note a semitone above the sharpened note or the whole tone below it. Where neither fits, the first minim is a free choice and the cadence stays planned. Palestrina, before 100 of his sharpened notes: the note a semitone above at 75, the whole tone below at 21, a leap at 2.5, a rest at 0.6; the program at 75, 4, 19 and 2.

### Sharpened note from the tone below share
`ByLengthPitchTogether/SharpenedNoteFromTheToneBelowShare`

Read only where "Sharpened note approached by step share" is above 0. The share of those planned approaches that try the whole tone below the sharpened note first. The others try the note a semitone above first.

### Sharpened note fills the bar share
`ByLengthPitchTogether/SharpenedNoteFillsTheBarShare`

An experiment of 2026-12-11, off as shipped. Read only where "Sharpened note approached by step share" is above 0. 0: each of those sharpened notes is the second minim of its measure. Above 0 (1 = wherever it can be done): at that share of them, the sharpened note is one note the whole measure long, and the note before it is the voice's last note of the measure before. The cadence's other planned notes of that measure are held the whole measure with it. Palestrina, in 100 of the figures his voices sing from a sharpened note: a rising sharpened note with no suspension is a whole measure long, reached by step, at 4.8, and the second minim of its measure, reached by step inside that measure, at 14.4.

### Natural form before a sharpened note withheld share
`ByLengthPitchTogether/NaturalFormBeforeASharpenedNoteWithheldShare`

An experiment of 2026-12-11, off as shipped. 0: a voice may sing a note shortly before another voice sings the same letter sharpened, such as an F shortly before an F sharp. Above 0 (1 = always): at that share of the notes, such a note is not written where the sharpened note is struck while it sounds or within a semibreve after it ends. A note that a plan fixes is always written. Palestrina: the natural form sounds in another voice within the semibreve before 6 of 100 of his sharpened notes; the program's, 18.

### Cadence degree drawn by mode
`ByLengthPitchTogether/CadenceDegreeDrawnByMode`

Yes as shipped since 31 December 2026 (an experiment, no before). No: a section's cadence stands on the melody's own note at the section's end, which is the mode's final, fifth or third. Yes: the sections end where they did, and each cadence inside the piece stands on a note drawn among those whose chord holds the melody's note there: that note, the note a third below it, or the note a fifth below it. The draw is fitted to the piece so that the degrees its cadences stand on come as near as the melody allows to Palestrina's shares for the piece's mode (for instance in Mixolydian, the fourth degree at about a quarter of the cadences and the third at none). For Lassus, where it is yes as shipped, the shares are Lassus's own for each mode, from Andreas Pfisterer's count of the Glorias. The piece's last cadence stays on the melody's last note.

### Opening is first note only
`ByLengthPitchTogether/OpeningIsFirstNoteOnly`

The rules between two voices judge a section's opening strictly: a dissonance there has no licence, and an interval that is not a perfect consonance is charged. Yes: only a voice's first note in the section's first bar (or a note after a rest in that bar) counts as the opening; the notes it moves on to in that bar are judged as ordinary notes. No: every note of the section's first bar counts as the opening. Set in the test program.

### Previous note judged at its end
`ByLengthPitchTogether/PreviousNoteJudgedAtItsEnd`

The rules between two voices judge a voice's previous note against its partner. Yes: where the partner moved to a new note while that previous note sounded, and still holds it, the previous note is judged against that new note, what sounded when it ended. No: against the note the partner left. With yes, a long note dissonant only until the partner moved off is not counted as a dissonance, so a passing crotchet after it is not refused as a second dissonance in a row.

### Inflection clash refused
`ByLengthPitchTogether/InflectionClashRefused`

Yes: a pitch is refused if, at any moment it sounds, another voice sounds a note a semitone away in pitch class (in any octave) where one of the two lies outside the mode's notes, or where the two are the mode's two forms of one letter. So B natural never sounds against B flat, and a raised note never against the note a semitone from it. No: not refused here. A rule set by hand after listening; Palestrina almost never sounds a tone against its other form.

### Low pair refused
`ByLengthPitchTogether/LowPairRefused`

Yes: the two lowest notes sounding (the candidate one of them) may not stand a tritone apart in any octave, nor a second (one or two semitones) apart, unless one of the two is a passing or neighbour note reached by step against the other held. This is judged at the note's strike and wherever another voice strikes a new lowest pair while the note sounds. No: not refused here. A rule set by hand.

### Held suspension preference
`ByLengthPitchTogether/HeldSuspensionPreference`

A preference, subtracted once from the cost of a candidate that makes a suspension: a note struck against another voice's held note, which then becomes a prepared suspension; a note that will be held over the bar line where a voice already written strikes against it as a suspension; or the consonant fourth. Larger: more suspensions. Fitted mode by mode to Palestrina's movements in that mode.

### Held side sees coming suspension
`ByLengthPitchTogether/HeldSideSeesComingSuspension`

Yes: in bars written note by note, a note of the top or an inner voice carried over the bar line to the next bar's middle is examined from the held side: where a voice already written strikes at that bar line so that it becomes a suspension, the held-suspension preference is given and the resolution is checked against the striking voice. Not the bottom voice: Palestrina's lowest voice is the suspended one in 4% of his suspensions. No: such notes are seen as suspensions only from the striking side.

### Held step down only share
`ByLengthPitchTogether/HeldStepDownOnlyShare`

A share from 0 to 1 of the notes that follow a note held over the bar line (struck on the bar's second, third or fourth crotchet, with no rest between) at which, where a step down from the held note survives the rules, only the step down is offered, so a voice written later can make the held note a suspension. Larger: more held notes go on down by step. For the top and inner voices; the bottom voice has its own share. Fitted in the test program.

### Held step down only share lowest
`ByLengthPitchTogether/HeldStepDownOnlyShareLowest`

The same share for the bottom voice, in place of the share for the other voices (0 to 1): of the notes after a note the bottom voice holds over the bar line, the share at which only the step down is offered where it survives. Larger: the bottom voice goes on down by step from held notes more often. Fitted in the test program; Palestrina's lowest voice steps down from a note held over the bar's start 35% of the time, his upper voices 59%.

### Suspender only share
`ByLengthPitchTogether/SuspenderOnlyShare`

A share from 0 to 1 of the bar starts, for a note longer than a minim, at which, where a pitch survives that makes another voice's held note a suspension, only such pitches are offered. Larger: more suspensions struck on the bar's start. Fitted in the test program: a note longer than a minim struck on the bar's start is dissonant with a held note 34.3% of the time in Palestrina, 12.5% in the pieces before this test.

### Suspender only minim share
`ByLengthPitchTogether/SuspenderOnlyMinimShare`

The same share for a note of exactly a minim struck on the bar's start (0 to 1). Larger: more minims that strike a suspension. Read only while the suspender-only share is above 0. Palestrina's minims on the bar's start are dissonant with a held note 14.4% of the time, his longer notes 34.3%.

### Suspender counts held upper voice only
`ByLengthPitchTogether/SuspenderCountsHeldUpperVoiceOnly`

Yes: in the suspender-only test, a pitch that is dissonant above the lowest sounding note, while that note is held, is not counted as making a suspension, so only pitches that make a held upper voice the suspension count. No: every suspension-making pitch counts. Set in the test program: about 3% of Palestrina's bar-start strikes against a held note stand above the held lowest note; about a quarter of the pieces' did.

### Dissonant over held lowest withheld at bar start
`ByLengthPitchTogether/DissonantOverHeldLowestWithheldAtBarStart`

A share from 0 to 1 of the bar starts at which a note judged strong, whose pitch is dissonant above the lowest sounding note while that note is held from before (a second, fourth, tritone or seventh above it, in any octave), is not offered while another pitch remains. Larger: fewer such dissonances on the bar's start. Fitted mode by mode: Palestrina strikes such a note 2.3 times per 1,000 notes on the bar's start, the pieces before this test 11.1.

### Dissonant over held lowest withheld at bar middle
`ByLengthPitchTogether/DissonantOverHeldLowestWithheldAtBarMiddle`

The same share for the bar's middle (0 to 1): a note judged strong there, dissonant above the lowest sounding note while that note is held from before, is not offered while another pitch remains. Larger: fewer such dissonances on the bar's middle. Palestrina strikes such a note 2.7 times per 1,000 notes on the bar's middle, the pieces before this test 10.8.

### Long dissonant at bar middle withheld share
`ByLengthPitchTogether/LongDissonantAtBarMiddleWithheldShare`

A share from 0 to 1 of the bar middles at which a minim struck there that is dissonant with a note another voice holds (a second, tritone or seventh, or a fourth above the held lowest note) is not offered while another pitch remains. Larger: fewer dissonant minims on the bar's middle. Fitted mode by mode: Palestrina's minims there are dissonant with a held note 4.9% of the time, the pieces' 9% to 13%.

### Held lowest under dissonance withheld share
`ByLengthPitchTogether/HeldLowestUnderDissonanceWithheldShare`

The bar-start test from the held note's side, for a voice written after the striking one: a share from 0 to 1 of the places at which a note that would be the lowest sounding note, held over a bar's start where a voice already written strikes a second, fourth, tritone or seventh above it, is not offered while another pitch remains. Larger: fewer dissonances over a held lowest note. Fitted mode by mode.

### Held through bar middle under dissonance withheld share
`ByLengthPitchTogether/HeldThroughBarMiddleUnderDissonanceWithheldShare`

The bar's-middle test from the held note's side: a share from 0 to 1 of the places at which a note that would be held through a bar's middle, where a voice already written strikes a minim dissonant with it (a second, tritone or seventh, or a fourth above it where it is the lowest note), is not offered while another pitch remains. Larger: fewer dissonant minims on the bar's middle against held notes. Fitted mode by mode.

### Struck over held lowest not left down prices
`ByLengthPitchTogether/StruckOverHeldLowestNotLeftDownPrices`

Prices on a dissonance struck on the bar's start or middle above the lowest sounding note while that note is held from before, one for each interval above it within the octave: semitone, whole tone, fourth, tritone, minor seventh, major seventh. The price is added to the striking voice's next note when it does not step down; to the strike itself when it was reached by a step up and ends while the low note holds, so cannot step down; and to a held lowest note under such a strike already written that does not step down. Larger: more such dissonances leave by the step down. Fitted to Palestrina's rates of doing so.

### Struck over held lowest step down only share
`ByLengthPitchTogether/StruckOverHeldLowestStepDownOnlyShare`

A share from 0 to 1 of the notes that follow a dissonance the voice struck on the bar's start or middle above the held lowest sounding note, at which, where the step down from that dissonance survives, only the step down is offered. Larger: such dissonances leave by the step down more often. Fitted in the test program: Palestrina leaves such a note by the step down 77.0% of the time; the prices alone brought the pieces to 54%.

### Held under dissonance not left down withheld share
`ByLengthPitchTogether/HeldUnderDissonanceNotLeftDownWithheldShare`

From the held note's side: a share from 0 to 1 of the places at which a note that would be the lowest sounding note, held under a dissonance that a voice already written strikes on the bar's start or middle and does not leave by the step down, is not offered while another pitch remains. Only the intervals whose not-left-down price is above 0 count. Larger: fewer such dissonances. Fitted in the test program.

### Consonant fourth weight
`ByLengthPitchTogether/ConsonantFourthWeight`

A share in percent of the weak minims (the bar's middle) at which the consonant fourth is not offered: 0 = offered at every such place, 100 = at none. The consonant fourth is a note longer than a minim struck on the bar's middle a perfect fourth above the held lowest note, reached by step, sounding across the next bar line and left by the step down. Larger: fewer consonant fourths. Fitted mode by mode; while this technique writes it replaces the style's own weight for this rule.

### Passing crotchet on weak minim weight
`ByLengthPitchTogether/PassingCrotchetOnWeakMinimWeight`

A share in percent of the weak minims (the bar's middle) at which the descending passing crotchet has no licence: 0 = licensed at every such place, 100 = at none. That crotchet is struck on the bar's middle dissonant with a held note, reached by a step down and left by a step down; no other dissonant crotchet is licensed there. Larger: fewer dissonant crotchets on the bar's middle. Fitted mode by mode; while this technique writes it replaces the style's own weight for this rule.

### Ascending passing minim weight
`ByLengthPitchTogether/AscendingPassingMinimWeight`

A share in percent of the weak minims (the bar's middle) at which a dissonant passing minim that goes up (reached by a step up and left by a step up) is refused; at the other places it is an ordinary passing note. 0 = refused nowhere, 100 = everywhere. Larger: fewer rising dissonant passing minims. Fitted mode by mode; while this technique writes it replaces the style's own weight for this rule.

