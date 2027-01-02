# Style Library

The Style Library holds the values of every style the program has values for. A
style belongs to one idiom and one kind: **monophony** (one line) or
**polyphony** (several independent voices). Two further kinds, **homophony** (a
leading voice with accompaniment) and **chordal** (all the voices moving
together in one rhythm), have no styles yet.

Nothing here is locked. The values shipped with the program are the defaults.
A value you change is kept beside its shipped value, and **Restore Defaults**
brings the shipped values back.

**Where it opens from:** the **Style Library** button in the Counterpoint Agent
Studio (menu Asset Creation, Counterpoint Agents), in the drawer of the second
bar, "Idiom/Style", under the style wheel at the right. It opens on the style
picked in that drawer's Style list.

## The Styles list (left side)

Every style that has values, under its idiom and kind.

- **Late Renaissance polyphony** holds four styles, listed under it:
  **Palestrina** (Roman school), **Byrd** (English school), **Lassus**
  (Franco-Flemish school) and **Gesualdo** (Neapolitan school). Palestrina's
  values are the ones fitted to his
  music. Byrd is grey and cannot be chosen: it has no values yet. Late
  Renaissance polyphony itself has no values.
- **Palestrina** is one style for every number of voices. Some of its values
  hold a figure of their own for five voices and for six: see "A value's figure
  for five or six voices", below.
- **Lassus** has a set of values of its own. Some are fitted to Lassus's music,
  provisionally, from thirty movements of six Masses; they are listed below,
  under "The values fitted to Lassus".
- **Gesualdo** has a set of values of its own. Some are fitted to Gesualdo's
  music, provisionally, from 107 of his five-voice madrigals; they are listed
  below, under "The values fitted to Gesualdo".
- **A change you make in one style changes no other style.** To have it in two
  styles, make it in both.
- **Roman school** reads Palestrina's values. A change made under either name
  is one and the same change.
- **Diatonic Modality · Monophony** has no style yet. The chant styles will be
  listed there.
- A number in square brackets after a name, such as "[3 changed]", says how
  many of that style's values you have changed.

Click a style to show its values on the Parameters tab.

## The Parameters tab (right side)

At the top: the style's name, its idiom and kind, how many values it holds and
how many of them you have changed.

Below that, the style's values.

**In Gesualdo's style** three bars stand at the top of the list, above everything
else. They open and close as a category's bar does:

- **Slow and quick sections**: the tempo, how much of a piece is slow, how much
  goes in crotchets and how much has quavers, how often the pace changes, how a
  piece begins and ends, and how long the chord and the rest of a full stop last.
- **Chromatic writing**: how often triads are altered, which triads, how long
  they last, whether in slow or quick music, and how often two voices slide a
  half step together.
- **Leaps into dissonance**: how often a voice leaps into a dissonance or enters
  on one after a rest, by which leap, how it goes on, how long the dissonance
  lasts, and in which chord.

To hear a change:

1. Click the bar.
2. Type the new number in its box.
3. Press **Apply**.
4. Compose a piece in Gesualdo's style.

Then the values that stand by themselves:

- **Dissonance method id** and **Interval table id**: drop lists.
- **Free voices above**, **Free voices below**: whole numbers.
- **Refused devices** (Palestrina only): the names of the dissonance devices
  the style never uses, separated by commas. Rest the pointer on its name for
  how to fill it in and which names have an effect.

**Entered figures**, the bar below these values, holds the ornaments and flourishes
you write yourself. There is one list of them for all styles. Each style has two
weights for every figure, and both are 0 until you raise them.

To add a figure:

1. Click the bar **Entered figures**.
2. Press **New Figure**, and write it. See [The figure window](figure-window.md).

To hear it:

1. Raise its **Ornament weight**: one voice sings it here and there. Or raise its
   **Voice to voice weight**: one voice sings it and the others take it up.
2. See that the number above the list that goes with it is not 0. The first says how
   many ornaments stand in 100 crotchets, the second how many passages from voice to
   voice. In Palestrina and Lassus both are 0 until you raise them.
3. Press **Apply**.
4. Compose a piece in that style, with the technique By length pitch together.

A weight you raise in one style is not raised in the others.

**Delete** takes a figure out of the list, and its weights out of every style. A
piece composed with it keeps its own copy.

In Gesualdo's style your figures stand in the sections with quavers, and take some of
the places of his own quick notes.

The rest are in categories. Each category is under a bar.

- Click a bar to show that category's values. Every other open category
  closes, and the bar you clicked moves to the top of the list.
- Hold **Shift** while you click a bar to keep the other open categories open.
- Click an open category's bar to hide its values.
- The bar says how many values the category holds and how many you changed.

**Sections.** A large category does not show its values at once. Under its bar
it shows a short list of darker bars, one for each section: the values that
belong together, for instance "Rests before entries" or "Full cadences inside
a piece".

1. Click the category's bar.
2. Click the bar of the section you want. Its values show under it, and the
   category's other open sections close.
3. Hold **Shift** while you click a section's bar to keep the other open
   sections open.
4. Click an open section's bar to hide its values.

A section's bar says how many values it holds and how many you changed. The
categories with sections are Rule weight settings, Melodic profile, Cadence
profile, Sonority profile, Texture profile, Imitation profile, Voice range
profile, Form profile, Run profile and the writing technique. The small
categories show their values directly.

**The category in view.** Just above the scrolling list, under the style's
name, one line in the highlight colour names the category of the values now at
the top of the list. It stays there while you scroll, so you can tell which
category you are in after its bar has scrolled out of sight. While the list
stands at its top it says "The style's own values".

The categories:

- **Rule weight settings**: one number for each rule of the style's dissonance
  grammar, from 0 to 100.
- **Melodic profile**, **Rhythm profile**, **Cadence profile**, **Sonority
  profile**, **Texture profile**, **Imitation profile**, **Voice range
  profile**, **Form profile**, **Run profile**: Palestrina, Lassus and Gesualdo.
  These are the figures measured in their music and the prices and shares fitted
  to them. Each of the three styles has its own values. Where a value of Lassus
  has not been measured in his music yet, it holds Palestrina's figure.
- **Florid profile**: Aquitanian polyphony and Notre Dame polyphony only.
- **Writing technique: By length pitch together**: Palestrina, Lassus and Gesualdo. The values
  of that writing technique. Where a value differs from mode to mode it is
  shown as eight boxes, one for each mode, each with the mode's name at its
  left.

The names are the names the program's code uses, written as words.

### What a value means

Rest the pointer on a value's **name**, at the left of its row, and a card
says what the value means: what in the music it counts, prices or decides, what
kind of number it is, and what a larger number does to the music written. The
card on the value's **box** says the same first, then the value in force and
the shipped value. The card on a group's **bar** says what the group holds.

For a rule's weight (the group Rule weight settings) the card gives the rule's own
name, what the rule means, and what its number measures, which is not the same
for every rule.

All the meanings are written in one help page, [The Style Library's values](style-library-values.md),
which can be read through from start to end. The cards read that page, so the
page and the cards always say the same.

### Changing a value

1. Type a number in a box, tick or untick a tick box, or pick an entry from a
   drop list. The box gets an **amber** border and the words "typed, not
   applied" appear at its right. Nothing has changed yet.
2. Press **Apply**, at the bottom right of the tab. The button says how many
   values it will apply. No key applies a value.

After Apply, the value is the style's value. It is read by the next piece
composed in that style. A value in force that is not the shipped value has a
**teal** border, and its shipped value is shown at its right.

A value that cannot be read, such as a word where a number belongs, is not
applied. A box names it and says why, and its border turns **red**.

**Discard typed values**, left of Apply, gives up everything typed and not
applied. It asks first.

If you choose another style or close the window while values are typed and not
applied, a box asks whether to apply them, discard them, or stay.

### Restore Defaults

The button at the top right of the tab. It acts on the style shown: every value
of it that you changed takes its shipped value again. A box asks first and says
how many of your values will be replaced. Other styles are not touched.

Restoring Palestrina restores Roman school with it, since they are one set of
values.

### Restoring only some of the values

1. Open the bar that holds them.
2. Press **Restore These Defaults**, at the top right of the values it shows.

The values under that bar take their shipped values again. Your other changes in
the style stay.

### A value's figure for five or six voices

Most of Palestrina's values hold one figure. It is read for every number of
voices.

Some values hold further figures. Each has a row of its own, directly under the
row of the value, with the same name and **five voices** or **six voices** after
it. In a passage of five voices the row marked **five voices** is read; in a
passage of six, the row marked **six voices**. For every other number of voices
the first row is read.

To change a value for five voices only:

1. Click **Palestrina** in the Styles list.
2. Open the bar that holds the value.
3. Find the row with the value's name and **five voices** after it.
4. Change the figure there and press **Apply**.

A value with no such row cannot be changed for one number of voices: its one
figure holds for all.

## What a change reaches

- **Every agent of that style** that has not changed that value itself. A saved
  agent keeps only its own changes from its style, so it follows the style in
  everything else.
- **The Counterpoint Agent Studio, if it is open:** its Configure Style
  Refinement bar shows the new method, interval table and rule weights, except
  where you had moved a value there yourself.
- **The writing technique's values** are read by every style written by that
  technique, though they stand under Palestrina.

## Where the changes are kept

In one file on this computer; the line at the bottom left of the tab names it.
The file holds only the values you changed. Every other value is read from the
program, so when a style is fitted again to its music, the new values reach
every value you left alone, and your own changes stay.

## The values fitted to Lassus

These differ from Palestrina's as the program ships them. The first group is in
the writing technique "By length pitch together" and acts in agents that write by
that technique; the second group acts in both techniques. They are provisional:
they were fitted to all of Lassus's pieces together, not mode by mode. Only the
degrees of the cadences have a table for each mode.

In the writing technique:

- **Move prices by voice:** the same note again is preferred more in every
  voice; the larger leap is preferred more in the lowest voice and less in the
  inner voices. Every mode is shifted by the same amount.
- **Weak crotchet move prices, Same:** a note may be repeated on the second or
  the fourth crotchet of the bar. Palestrina's value forbids it.
- **Passing only share, Passing crotchet preference, Held under passing crotchet
  preference:** fewer passing crotchets.
- **Suspender only share, Suspender only minim share, Held suspension
  preference:** fewer suspensions.
- **Note length weights by place:** fewer crotchets and more minims on the first
  and the third crotchet of the bar.
- **Complete triad strength:** the voices generated last look ahead for complete
  triads. For Palestrina it is 0.
- **Voice crossing price:** the voices cross less often.
- **Minor triad price:** more of the triads are major.
- **Root move prices:** the harmony falls by a fifth more often, and moves by a
  third less often.
- **Seam rest rate:** the voices rest less often, so that all of them sound
  together for longer.
- **Cadence degree drawn by mode:** yes. A cadence inside the piece may stand on
  the fifth, the fourth or another degree, at Lassus's own shares for the mode.

In both techniques:

- **Third in lowest voice price:** the root of a triad is in the lowest voice
  more often.
- **Root position triads by step as heard refused:** no. Three voices may move in
  parallel triads by step where a crossing hides it.
- **Suspension cadences on other degrees, Suspension at the Phrygian close, Rising
  voice closes in its own range:** yes. More of the cadences have a suspension.
- **Full cadence share on the final, Full cadence share on other degrees, Evasion
  rate, Lowest voice steps down under the suspension share:** how often a cadence
  is full on the final and on other degrees, how often it is evaded, and how often
  the lowest voice comes to it by step.
- **Inner voice steps down under the suspension share:** at about half of the
  suspension cadences a voice steps down onto the goal note, mostly the tenor under
  the soprano's suspension.
- **Quavers at the resolution share:** two eighth notes before the resolution at
  about a third of the suspension cadences.
- **Closing repetition share:** the closing passage is sung again in about three
  pieces of ten.
- **Paired opening share:** about four pieces of ten open in two pairs. The two upper
  voices sing a duo to a cadence, and the two lower voices repeat it an octave lower.
- **Supplementum share:** about four pieces of ten go on after the last cadence. One
  voice keeps the final and the others move to the fourth degree and back.

## The values fitted to Gesualdo

These are Gesualdo's own: counted in 107 of his madrigals for five voices, or
fitted until the program's pieces came near what was counted there. They are
provisional, for the program writes four voices.

In the writing technique:

- **Section length aimed at**, **Shortest section**, **Longest section**: 6, 5
  and 9 measures. His voices sing shorter runs between rests.
- **Full stop at section end share**: 0.8. Every voice holds one triad for two
  measures, all rest for one measure, and the next section begins.
- **Chromatic turn at full stop share**: 0.6. At that share of the full stops
  the voices sing two triads of one measure each in place of the one held: the
  triad the cadence arrives on, then the major triad a major third below it
  (A major, then F major). One voice falls a chromatic semitone.
- **Section pace weights**: slow 35, in crotchets 29, with quavers 36, as in his
  Books V and VI. A section in crotchets or with quavers goes twice as fast as
  it was composed. **Pace change share** 0.6, **Piece begins slow share** 0.8,
  **Slow measures at the end** 4.
- **Tempo** 90. **Full stop length weights**: a semibreve. **Rest after full stop
  weights**: a minim. In Books V and VI the chord before a rest of all voices is a
  minim in 76 of 100, a semibreve in 10 and never a breve. The last chord of the
  piece is held to the end of its measure.
- **One quaver share** 1, **Two quavers share** 0.3, **Repeated quaver share**
  0.3, **Dissonant quaver share** 0.15, **Semiquaver share** 0.3: the smaller
  groups of quick notes in the sections with quavers.
- **Quaver runs per hundred crotchets**: 10. In the sections with quavers
  three or more quick notes in a row are written, in the shapes of
  Gesualdo's own runs (**Quaver run shape weights**). They take the place of the
  notes composed there. **Answered run share** 0.51: about half of them are
  answered by another voice with the same shape. **Back and forth beside run weight**
  0.2: a run seldom makes G A G A with the note beside it. With all of these, 36 in 100 of
  the notes are crotchets (his 38), 18 quavers (his 22) and 6 shorter (his 4).
- **Chromatic successions per hundred crotchets**: 16. Triads such as C major and
  E major, or D minor and D major, stand one after the other as often as in
  Gesualdo's Books V and VI, each kind by its weight (**Chromatic succession
  weights**).
- **Half step slides per hundred crotchets**: 0.8. Two voices move a half step in
  the same direction at the same moment, and one of the two leaves the mode (A minor to B
  major), into the chords of his Books V and VI (**Half step slide weights**).
- **Altered triad weights**, **First triad length weights**, **Second triad length
  weights**, **Chromatic writing by pace weights**: which triads outside the mode
  are made, how long they last, and in what music, as in Books V and VI.
- **Chromatic writing near cadence shares**: 0.7 in the second measure before a
  cadence's chord, 0.2 in the measure before it, 0.15 at the chord, 0.2 in the
  measure after it. Fewer chords are altered there, but not none, as in Books V
  and VI.
- **Leaps into dissonance per hundred notes**: 0.77. **Dissonances after a rest
  per hundred notes**: 0.34. Voices leap into a dissonance, or enter on one, as
  often as in Books V and VI, by the same leaps (**Leap into dissonance
  weights**), left in the same ways, as long, and in the same chords (**Leapt
  dissonance way out weights**, **length weights**, **chord weights**).
- **Move prices by voice**: the voices repeat a note at one move in five.
- **Note length factors by voice**: more dotted half notes.
- **Length over bar line factor lowest** 8, **upper** 20: more notes held over a
  bar line.
- **Held step down only share**: 0.5. A held note may go on by another move than a
  step down.
- **Incomplete triad price** 4000, **Complete triad strength** 6000, **Minor triad
  price** 2500: complete triads, and more major than minor.
- **Strict cadence test**: no. A section may end on any degree.
- **Seam rest rate**: 0.6. **Voice crossing price**: 300.
- **Inflected return refused**: no.

In both techniques:

- **Cadence profile**: cadences on every degree of the mode, a quarter of them on
  the final; many evaded; the last chord reached as in his madrigals, with the
  major third.
- **Melodic profile**: a phrase often begins on its highest note.
- **Sonority profile**: the third in the lowest voice at 30 in 100 of the triads;
  the other form of a note straight after it is not refused.
- **Imitation profile**: the opening in two pairs at 0.03.
- **Voice range profile**: the ranges of his singers.
- **Rule weight settings**: the cross relation at 25.

## Not yet in this window

- Limits on a value. A share is meant to lie between 0 and 1 and a rule weight
  between 0 and 100; the window does not check this.
- Adding a style, or adding a rule to a style's rule weight settings.
- The chant styles, Byrd's values, and the rest of the values fitted to
  Lassus's music.
- Mixing Palestrina, Byrd and Lassus with the three-point control.
- Five voices for Gesualdo.
