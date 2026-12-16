# Mode & Mode Framework

The top drop bar of the Diatonic Modal Monophony Studio. It opens rolled open when
the studio opens. Its top lane holds the mode and rhythm choices the chant is made
with; beneath the lane, the mode-tools menu can show the Mode/Framework pane.

## Top lane

- **Wrench menu** — mode tools: reset the mode defaults, customize the Octoechos,
  select a customized mode, or create a new mode. Customize Octoechos shows the
  Mode/Framework pane below the lane.
- **Mode** — the mode the chant is composed in. Creation cannot begin until a mode
  is chosen. The Mode/Framework pane's Basic Properties mode box and this box stay
  in sync.
- **Profile / Walker** — the two ways the words of the whole piece are made, from the
  next Generate on. **Profile**: each word is made from
  the word profile measured from the real chants — its note count, its shape and, in a
  cadence word, its closing figure. The antiphon's opening word and its closing word, with
  the closing word's cadence figures, are measured from the real antiphons' opening and
  closing words of its mode (the Cantus Database's antiphons, their psalm-tone ending
  removed); the other kinds of word from the program's built-in Cantus Index catalogue. An
  ordinary word just before the closing word ends on a note drawn from the real antiphons'
  ordinary words in that place, as the walker's does, so it seldom ends on the reciting
  tone. An ordinary word takes its first note first, and then how far it goes below and
  above that note from the real antiphons' ordinary words that start on the same note with
  the same number of notes, so a word starting on the final seldom climbs to the reciting
  tone. Its number of notes, too, is drawn from the real antiphons' ordinary words that
  start on the same note, and its last note from those with the same first note, reach and
  number of notes. A word that opens a phrase moves on from the note before it as the
  real antiphons' words move on after the same kind of cadence (a close on the final or a
  medial cadence on the reciting tone) in the same mode. The walker still makes the word kinds the profile
  does not cover (Preparatio, Flexa, Inventio, Transitus, Cadential Extension, Terminal
  Melisma Appendage), the closing kinds (the psalm-tone ending, the tract close, the
  Amen, the gradual-verse close) and any word the profile cannot make. **Walker**:
  the stochastic walker makes every word, as before the profile
  existed. The choice is saved with the melody; a melody saved before the profile
  existed opens on Walker, and Reset/Clear sets it back to Profile.
- **Rhythm** — the rhythm approach: Pseudo-metric, Free Metric, Solesmes, or
  Semiological. Hover the box for a description of each. Disabled until a Mode is
  chosen; choosing one enables it. Creation also waits on this choice. Picking an
  entry, the one already shown included, opens that rhythm's tuning page (Strict
  Pseudo-metric and Free Metric share one; Solesmes and Semiological each have their
  own). The **Crotchet** slider at the top of each page sets how long a crotchet
  lasts, 200 to 800 milliseconds, 400 at start: the tempo for every rhythm. In every
  rhythm, the notes leading into a cadence never get shorter: from eight notes before
  the cadence note up to it, across the join from the word before, each note is at
  least as long as the one before it.
- **Time signature** — click the stacked numbers to pick the bar grid the notes are
  laid onto. The signature carries no metrical intent: it does not impose accents on
  the chant. It exists only so the chant can be combined with metric voices, which
  requires a shared bar grid.

## Mode/Framework pane

Shown when a mode is entered in the lane's Mode box (the remainder of the drawer
rolls open), and by the wrench menu's Customize Octoechos. Edits the working profile of the
**selected mode** — the same mode selection as the Mode box in the lane above (the
two stay in sync). Its tabs:

- **Basic Properties** — the mode itself: preset, final, ambitus. The mode is selected
  here or in the lane above. All degrees are relative to the Final; the Final is
  typically 0. Ambitus is the allowed pitch range of the mode.
- **Degree Preference** — the relative likelihood of each scale degree, as a bar per
  degree: hover a bar to highlight it, turn the scroll wheel over it to raise or lower
  its probability; bar heights are the relative likelihoods.
- **Direction Bias** — the per-mode signed strength of the leap direction bias. The
  corpus-derived table favors ascending leaps in opening zones (Intonation) and
  descending leaps in closing zones (Mediation, Termination); the shape itself is fixed
  in code. The slider scales — and can invert — the magnitude: positive follows the
  corpus convention, zero turns the bias off, negative flips the preference. Authentic
  modes default to +1.0, plagal modes to +0.5.
- **Final Approach Set** — the cadence formulas that may close a unit (termination).
- **Mediation Cadence Set** — the cadence formulas used mid-phrase.
- **Openings** — how a unit's opening is chosen. The Incipit Constraints group holds
  restrictions that apply to phrase openings regardless of opening type.
- **Cells** — the syllable cell editor: melodic cells (small groups of notes carried by
  one syllable) organized in sets, each set tied to a mode and a target offset, with
  variants listed per set. The Cell Sets list shows only the sets whose mode is the
  mode chosen on the Basic Properties tab, and a new set's Mode field defaults to that
  chosen mode. A set saved with a different mode is kept, but appears in the list only
  when its own mode is the chosen one. A tab of this pane since 2026-08-23.
  For the selected cell, two boxes to the right of **Pitch Offsets** say how the cell lies on its text;
  both may stay empty. **Notes per syllable**: how many of the cell's notes lie on each
  syllable, in order (2, 1 puts two notes on one syllable and the last note on the next);
  the numbers must sum to the cell's note count. **Accented syllable**: which of those
  syllables carries the word's accent (1 is the first; 0 puts the accent on the syllable
  before the cell, for a cell of one or two syllables). A closing word made by the Profile
  that ends with the cell is then laid as written, the cell's syllables being the word's
  last. The two boxes are read when **Syllables with the melody** (Profile tab) is on.

The tabs past Basic Properties describe features **of** a mode, so they stay locked
until a Mode is selected.

## Walker

The tab before Profile. Every tunable number of the stochastic walker — the machine that
produces the stochastic notes — in one place, acting on the whole suite: the
conjunct-dominance and repercussion dials (the same values as the Chant Suite
Properties sliders), the leap grammar (thresholds, leap debts, the four conjunct
regimes), the interval-class and bounce weights, recitation mechanics, register
decays and pulls, gravity slopes and floors, the opening register roll, and the
retry cap. The Opening group's four "initium figure" knobs (named "incipit"
before ruling D287) govern the corpus-measured opening formulas a phrase-initial
walk may begin with: whether the corpus table is consulted at all, the figure
length in notes, how many corpus melodies a figure needs to enter its table, and
the melody count below which a mode uses the global table instead of its own. The
Opening group's "Note count from the corpus" (D435 second amendment) at 1, the start,
draws the antiphon's opening word's note count from the real antiphons' opening words of
its mode: one to ten notes, most of four or more (a real opening word longer than ten
notes counts as ten). While "Opening word reaches the reciting tone" (Word endings) is
also 1, a one-note opening word is its drawn last note, and a two-note one ends on its
drawn last note and starts on a first note drawn from the real two-note openings of the
mode that end there; where none of those fits, it is the final, then the reciting tone.
At 0 the opening word has two to four notes ("Budget: max of two draws" chooses how
they are drawn) and a two-note opening is always the final, then the reciting tone.
"Length by the next word" (D435 eighth amendment) at 1, the start, and only while "Note
count from the corpus" is 1, draws the opening word's note count from the real antiphons'
opening words of its mode that stand before the same kind of word as the one after it (a
closing word, a medial cadence word, any other), with no upper limit, as long as the real
ones run; whether an opening word of four notes or more must sound the reciting tone is
then drawn apart for four to ten notes and for eleven or more. At 0 the count is one to
ten notes, a longer real opening counted as ten.
"F and B as in the antiphons" (Interval weights, the last row) at 1, the start, keeps an F
and a B a tritone apart with one note between them (F A B, F G B, B A F, B G F) rare in
modes 3, 4, 7 and 8, as in the real antiphons. At 0 the walker has no rule about them. The
other modes are the same at 0 and at 1.
Every knob starts at the walker's historical default; Reset All returns
to them. All values are captured into the recipe on Save Asset, so a saved melody
reproduces. Hover any knob for what it does.

The Recitation group's six "Ornament" knobs (D279, amended) shape the above-tenor
event of a recitation word as a returning ornament with the corpus-measured
profile: three departure weights govern how far above the tenor the line leaves
(one step, a third, a fourth or more — measured 55%/34%/11%), and three
continuation weights govern what a note above the tenor does next (return exactly
to the tenor, stay above it, or pass below — measured 57%/31%/12%). The knob
defaults are calibrated so the generated shares FIT those corpus numbers — the
knob values are not the shares themselves, because each weight multiplies on top
of the walker's interval grammar. The three departure weights together also set
the departure RATE — how often a tenor note leaves upward at all — calibrated to
the corpus's 15% of tenor notes in recitation-like words, so scaling all three up
or down moves the rate while their ratios set the mix. Recitation words alone are
affected.

A seventh Recitation knob, "Ornament: cycling cap" (D279 second amendment), bounds
how deep a recitation word may cycle two pitches, counted in collapsed soundings —
5 means A-G-A-G-A. The corpus's own ceiling is 5 (depth 6 never occurs), and 5 is
the fresh default. The cap binds both suppliers of a recitation word: the walker's
own candidates, and corpus-derived material at the acceptance gate — a
concatenated corpus supply whose join cycles deeper is rejected and the word falls
through to the walker. 0 removes the cap, and every recipe saved before the knob
existed regenerates uncapped, so stored melodies reproduce exactly.

The Ordinary words group (D524) governs the walker's ordinary (Body) words, the
words between the opening and the cadences. "Note count from the corpus" at 1 draws
each word's note count from the real antiphons' ordinary words of its mode: one to
ten notes, 3.3 on average, one word in five a single note; at 0 the old even draw of
three to six notes returns. "Phrase opening from the corpus" (D525) at 1 starts an
ordinary word that opens a phrase on a note drawn from the real antiphons' phrase
openings of its mode, and the phrase type's opening window does not move it; at 0 the
word starts on the mode's mediant and is moved into that window, which for the inner
phrases of an antiphon is the reciting tone. "Land on the drawn last note" (D526) at 1
makes an ordinary word end on the last note it drew from the real antiphons' ordinary
words: a walk that ends elsewhere is drawn again, and if every try misses, the walk
that ended nearest it is kept; at 0 the drawn note is only aimed at. The two "Repeated note" weights let a note repeat the one
before it, as 12.4% of the real words' notes do: one weight for the word's last note,
which the real words repeat most (27% of words of three notes or more), one for the
notes before it. The defaults are calibrated so the generated words repeat as often as
the real ones; 0 refuses a repeated note. "Repeated note: run cap" is the most
soundings of one pitch in a row (3; four or more are 0.6% of the real runs).

The Closing words group (D529) governs the word that ends a phrase on the final. "Note
count from the corpus" at 1 draws the word's whole note count from the real antiphons'
closing words of its mode, with one table for the melody's last word and one for a
closing word inside the melody: one to ten notes, 4.1 on average, a third of them one
or two notes. The cadence figure is the longest of its set that fits the drawn count,
the walked notes before it take what is left, and a one-note word is the final alone.
At 0 every closing word is three walked notes followed by the cadence figure, five or
six notes in all.

"Drawn by the note before" (D529 first amendment) at 1, the start, draws the closing word
from the real antiphons' closing words of its mode and place that follow the same note
the word before it ends on. A word of one to three notes is written exactly as the real
antiphon wrote it, with no cadence figure and no added ornament: after a word ending a step
above the final it is most often the final alone or the final twice, because in the real
antiphons the step down to the final comes between the two words. A longer word takes the
real word's note count and first note; the walked notes start on that first note and the
cadence figure follows. Where the real antiphons have fewer than twenty closing words after
that note (mostly in mode 3), the word is made as at 0. It acts only while "Note count from
the corpus" is 1. At 0 the closing word is made as the paragraph above describes.

The Medial cadence words group (D530) governs the cadences inside a chant that land on
the reciting tone. "Note count from the corpus" at 1 draws the word's whole note count
from the real antiphons' medial cadence words of its mode: one to ten notes, 4.0 on
average, three in ten of them one or two notes. The cadence figure is the longest of
its set that fits the drawn count, the walked notes before it take what is left, and a
one-note word is the reciting tone alone. At 0 every medial cadence word is three
walked notes followed by the cadence figure, five or six notes in all.

The Word endings group (D532) governs where a walked word ends. "Last note by the next
word" at 1 draws an ordinary word's last note from the real antiphons' ordinary words
that come before the same kind of word: before a closing word they end on the reciting
tone about one time in eighteen, before a medial cadence word about one time in six,
before any other word about one time in nine. At 0 the last note is drawn from every
ordinary word alike. "Steer to the cadence figure" at 1 makes a word that comes before
a cadence word end one step from the cadence figure's first note; at 0 (the start) the
word ends on its own drawn note and the cadence word makes the join. "Pull phrase end
into window" at 1 pulls a phrase's last note into its phrase type's target window; at
0 (the start) the note stays where it was drawn or walked to.

"Opening word reaches the reciting tone" (D435 first amendment) at 1, the start, asks
the antiphon's opening word only to REACH the reciting tone: a word of three notes or
more must sound it at least once, and its last note is drawn from the real antiphons'
opening words that come before the same kind of word (before a closing word they end on
the reciting tone about one time in thirteen, before a medial cadence word about one time
in five). When the walk cannot reach the reciting tone in its tries, the try ending
nearest the drawn note is kept. At 0 the opening word of a rising phrase ends on the
reciting tone every time, as D435 was first built, and a two-note opening is the final,
then the reciting tone. How many notes the opening word has is the Opening group's
"Note count from the corpus".

"Opening word reaches it as often as the corpus" (D435 third amendment) at 1, the start,
and only while "Opening word reaches the reciting tone" is 1, asks an opening word of
three notes or more to sound the reciting tone only as often as the real antiphons'
opening words do, by its mode, its length (three notes, or four or more) and the kind of
word after it: before an ordinary word nearly always, before a medial cadence word about
two times in five, before a closing word about one time in three (in mode 1 about one in
nine). When it need not sound it, it only ends on its drawn last note. At 0 every such
opening word must sound it, as the first amendment was built.

"Opening last note by whether it reaches" (D435 fourth amendment) at 1, the start, and
only while "Opening word reaches it as often as the corpus" is 1: an opening word that
need not sound the reciting tone does not sound it (a walk that does is drawn again, and
so is a drawn last note on the reciting tone or a corpus opening figure that holds it),
and an opening word of four notes or more takes its last note from the real antiphons'
opening words of its mode, before the same kind of word, that sound the reciting tone, or
that never do, as its draw said. At 0 an opening word that need not sound it may still,
and its last note is drawn from every opening word alike. The Opening group's
"Three-note opening from the corpus" at 1, the start, makes a three-note opening word one
of the real antiphons' three-note opening words of its mode, as written, before the same
kind of word; where there are fewer than twenty of those, and at 0, it is walked.

The Opening group's "First note from the corpus" (D435 fifth amendment) at 1, the start,
makes an opening word of four notes or more start on a first note drawn from the real
antiphons' opening words of its mode, before the same kind of word, that sound the
reciting tone, or that never do, as its draw said; the phrase type's entry window no
longer places it, and a corpus opening figure that does not begin there is drawn again
or left out. At 0 the start roll or the entry window places it, as before. The group's
"Repeated note: weight", "Repeated note: last note" and "Repeated note: run cap" let an
opening word of three notes or more repeat a note, as an ordinary word may: the real
antiphons' long opening words repeat a note nearly nine times in ten. Both weights at 0
refuse a repeated note, as before. "Repeated note: second note" (D435 seventh amendment)
is the weight of the word's second note repeating its first, an opening that starts by
reciting on one pitch, as the real antiphons' long opening words do about four times in
ten; the weights are fitted so that the repeats fall where the real ones do, at the
start and the end of the word more than in its middle. Set it equal to "Repeated note:
weight" for the one weight everywhere, as before.

The Opening group's "Highest note from the corpus" (D435 sixth amendment) at 1, the start,
makes an opening word of four notes or more take its first, highest and last notes
together from one real antiphon's opening word of its mode, before the same kind of
word, that sounds the reciting tone, or that never does, as its draw said: the word never
goes above that highest note and must reach it. At 0 its first and last notes are drawn
apart and the word climbs as it likes between them, as before. "Repeated note: long runs"
at 1, the start, lets one pitch sound four times or more in a row inside an opening word,
up to "Repeated note: run cap" (12 at the start), as the real antiphons' opening words do
about one time in eleven (a low opening word reciting on the final); at 0 a run stops at
three, as before.

## Profile

The tab after Walker (D294 hundredth amendment). Switches of the word profile — the Profile side of
the Profile / Walker button in the top lane — acting on the whole suite. All but the last are off at
start; all are saved in the melody's recipe; the Walker does not read them.

- **Range from a real antiphon** — when ticked, each antiphon the Profile makes takes its
  lowest and highest notes from a real antiphon of its mode. Before the antiphon is made,
  one antiphon is chosen from the Cantus Database's antiphons of the same mode that have
  about as many words as this antiphon's plan (within a tenth of its number of words, the
  band widened a word at a time until twenty antiphons are in it). The antiphon is made with
  the register tables counted in the antiphons of that lowest and highest note: how far a
  word goes below and above its first note, the move into each word, each move inside a
  word, and each word's first and last notes. When the made antiphon does not sound exactly
  that lowest note and that highest note (the lowest never above the final, the highest never
  below the reciting tone), it is made again with new notes, keeping its phrases and words, up
  to 16 times; when none sounds them, the last making is kept. A word or phrase given a seed
  of its own keeps its notes in every making. Measured on 720 antiphons a mode, each note's
  share of the antiphon comes closer to the real antiphons' in all eight modes; faults left:
  the highest note is sounded too often in modes 1, 3, 5 and 7, and the lowest note too.
- **Highest note as often as in that antiphon** — enabled only while the box above is
  ticked. When ticked, the antiphon also sounds its highest note exactly as many times as
  the real antiphon its range was taken from: a word that would sound it more often is not
  kept, and the antiphon is made again until the count is exact (16 makings in all at most,
  the last kept). It brings the highest note's soundings close to the real antiphons', at
  the cost of about twice as many makings.
- **Syllables with the melody** — when on, every word of the piece is made with syllables
  and an accented syllable, as the real antiphons' words have them. A word's number of
  syllables and the place of its accent are drawn first; then each note is drawn together
  with what it begins: a syllable, a neume inside a syllable, or nothing. A closing word's
  last notes are chosen and laid on its last syllables by its accent. A word taken whole
  from the real chants keeps the syllables it has there. The accent sounds in the dynamics.
  Under Pseudo-metric and Free Metric the note lengths stay as they are. With
  **Breathing places** on (the rhythm page), a long word can hold a note at a syllable's end.
- **Closing figures from user cells** — a slider, 0 to 100, at 0 at start: how often a
  closing word ends with one of the user's cells of its mode (Cells tab) instead of a
  closing figure of the real chants. At 0 never, at 100 always; where the mode has no user
  cell that fits the word, a figure of the real chants is taken.
- **F and B as in the antiphons** — on at start. In modes 3, 4, 7 and 8, an F and a B a
  tritone apart with one note between them (F A B, F G B, B A F, B G F) are kept rare, as in
  the real antiphons. The Walker has its own setting of the same name.

Hover a switch for its help card.

## Experimental

The last tab.

- **Vary mode between chant units** — off at start. When ticked, Generate All gives each
  chant unit a mode drawn at random from the eight modes: two units in a row are never in
  the same mode, and the last unit is in the first unit's mode. The first unit takes the
  mode chosen in the Mode box. A repeated unit (the antiphon sung again after the psalm,
  say) keeps the mode of the unit it repeats. A suite of two units stays in one mode.
  Saved in the melody's recipe; Reset/Clear turns it off.
- **Some antiphons without B-flat** — on at start. In modes 1, 5 and 6, whose own B is
  B-flat, some antiphons are generated with B natural in its place: a quarter of the
  antiphons in mode 1, three in ten in mode 5, one in seven in mode 6, about as often as
  the manuscripts that mark their flats leave an antiphon without one. In such an antiphon
  a B with an F a tritone away within two notes stays flat. Antiphons only. Saved in the
  melody's recipe; Reset/Clear turns it on.

## Stochastics

The stochastic generator's settings pane is set aside (ISS-184): it is still part of
this drawer's content but nothing shows it, pending a decision in the Chant Studio
rebuild.
