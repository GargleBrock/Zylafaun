# The Experimental and Profile tabs' cards

The cards on the settings of the Experimental tab and the Profile tab of the mode features
editor. The question mark of the drop-down bar that holds the editor shows the same words. The
line under each heading, in a code font, is the name the card finds its words by; leave it as
it is when editing this page.

# The Experimental tab

## Vary mode between chant units
`VaryMode`

When ticked, Generate All gives each chant unit a mode drawn at random: never the same mode in two units in a row, and the last unit in the first unit's mode.

The first unit takes the mode chosen in the Mode box. A repeated unit keeps the mode of the unit it repeats.

Saved in the melody's recipe.

## Some antiphons without B-flat
`WithoutBFlat`

When ticked, some antiphons in modes 1, 5 and 6 are generated with B natural where the mode's own B-flat would stand, about as often as the manuscripts leave an antiphon without a flat. A B with an F close by stays flat.

Saved in the melody's recipe.

# The Profile tab

## Range from a real antiphon
`Range`

When ticked, each antiphon the Profile makes takes its lowest and highest notes from a real antiphon of its mode.

Before the antiphon is made, one antiphon is chosen from the Cantus Database's antiphons of the same mode that have about as many words as this antiphon's plan: within a tenth of its number of words, the band widened a word at a time until twenty antiphons are in it. The antiphon is then made with the register tables counted in the antiphons of that lowest and highest note: how far a word goes below and above its first note, the move into each word, each move inside a word, and each word's first and last notes. When the made antiphon does not sound exactly that lowest note and that highest note (the lowest never above the final, the highest never below the reciting tone), it is made again with new notes, keeping its phrases and words, up to 16 times; when none sounds them, the last making is kept.

Measured on 720 antiphons a mode (2,160 in modes 1, 2, 3 and 8): each note's share of the antiphon comes closer to the real antiphons' than without this switch in all eight modes, in mode 1 only a little; an antiphon is made 2 to 4 times on average, and 93 to 100 in 100 sound the chosen notes. Faults left: the highest note is sounded too often in modes 1, 3, 5 and 7, 20 to 42% more often than in the real antiphons; the lowest note too, most in modes 3 and 7 (3.9 times an antiphon against 2.4, and 4.6 against 3.2).

A word or phrase given a seed of its own keeps its notes in every making. The Walker does not read this switch. Saved in the melody's recipe. Unticked: the antiphons are made as before.

## Highest note as often as in that antiphon
`HighestNote`

Enabled only while "Range from a real antiphon" is ticked, and acts only then.

When ticked, the antiphon also sounds its highest note exactly as many times as the real antiphon its range was taken from: a word that would sound that note more often is not kept and is made again, and the antiphon is made again until the count is exact (up to 16 makings in all; when none is exact, the last is kept).

Measured on 720 antiphons a mode: the highest note's soundings come within 17% below and 4% above the real antiphons' (with the range alone, 11% below to 42% above); each note's share of the antiphon is still closer to the real antiphons' than without the range in six modes of eight (not modes 3 and 5), though less close than with the range alone; an antiphon is made 5 to 7.6 times on average, and 9 to 25 in 100 miss the exact count after 16 makings.

Saved in the melody's recipe. Unticked: as with the range alone.

## Syllables with the melody
`Syllables`

When on, every word of the piece is made with syllables and an accented syllable, as the real antiphons' words have them.

With Breathing places on (the rhythm page), a long word can then hold a note at a syllable's end.

Acts at the next Generate. Saved in the melody's recipe.

## Closing figures from user cells
`ClosingFigures`

How often a closing word ends with one of the user's cells of its mode (Cells tab) instead of a closing figure of the real chants: 0 never, 100 always.

Acts at the next Generate. Saved in the melody's recipe.

## F and B as in the antiphons
`FAndB`

In modes 3, 4, 7 and 8, an F and a B a tritone apart with one note between them (F A B, B G F) are kept rare, as in the real antiphons.

Acts at the next Generate. Saved in the melody's recipe.
