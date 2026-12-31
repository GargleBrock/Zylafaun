# Cadence & Imitation Plans

The two phrase planners' values. Before the multi-voice search composes, two
planners read the chant and write per-phrase plans the search then realizes:
the **cadence planner** plans each phrase's close as a unit — the closing
roles, the raised approach tone, the suspension — and the **imitation
planner** plans each phrase's opening as a point of imitation — the free
voices entering in succession, each stating the chant phrase's opening tones
before continuing freely. This drawer holds the values both planners work
from. Every value is data with a practice-supported default; nothing here is
hardcoded theory.

**Scope of a change:** the values act on every Audit run from this studio,
starting with the next Audit. They are part of the agent (ruling C67): the
**S** button writes the drawer's current values into the agent being saved,
and loading an agent that carries stored values restores the whole drawer
from them. An agent saved before this rule existed stored no plan values, so
loading it leaves the drawer as it stands. Each Audit's Asset Testing record
keeps the deployed agent — including these values — so a stored record says
which plan settings produced it.

## Soggetto source

Where the piece's [soggetti](glossary:soggetto) come from, the short melodies
the voices imitate (ruling C73): the four
approaches of the repertory, as a categorical choice. This drop list
replaced the C.F. Freedom slider on 2026-08-28 — the practice's choice is
between kinds of piece, not degrees on a dial. Two entries are connected
today; two are listed ahead of their machinery.

**Chant paraphrase — the starting value: the FREE-FABRIC mode** (rulings
C41/C42, the C43 default). The chant stops being a cantus firmus at all.
The form planner draws the whole piece as a planned sequence of points of
imitation — the **Form points** box sets how many, each point's own length
is drawn from the measured corpus tables, and the chant serves only as the
source the soggetti are derived from (phrases of five or more chant tones
yield a soggetto; a four-tone phrase is admitted occasionally). The piece's
length no longer follows the chant's, and the cantus voice is an ordinary
free voice among the others. Point boundaries follow the practice (ruling
C72): drawn at the corpus rate, 72% of boundaries ELIDE — the next point's
first voice enters during the previous point's closing semibreve, one
minim after the cadence arrives, so the music never stops — and the rest
carry a breath of one semibreve in the given frame (ruling C46) which the
voices are free to sing across: a voice may carry its closing tone over
the breath, and the next point's leading voice may begin its soggetto
inside it. A chant so short it yields no soggetto at all makes the run fall
back to the chant-clocked frame, with an Inspector line saying so. This is the repertory's paraphrase
family in its present state — the chant's tones are taken as they stand;
the practice's bounded alterations of the borrowed line are a planned
later stage.

**Cantus firmus: the chant as it stands.** The chant sounds exactly as
given as one of the requested voices — a request for four voices yields a
standard four-voice piece with the chant among its voices — and its own
phrases set the form and the cadence goals. Every free voice is judged
against the sounding chant. Where the search cannot progress, the program
never changes the chant by itself (ruling C118): it SUGGESTS one change — a
single chant tone, within a major third, never a phrase's two closing tones,
the tone sounding where the search was stuck — and makes it only at your
word. The Audit stops, the incomplete piece opens in the Notation tab with
the stuck place marked by an amber band, and the advisor pane beside the
score says what refused the notes there and against whose note, and offers
the change ("Change it to E4 and continue"), the next seed, or stopping.
You may also change notes yourself — the chant's or any voice's — in the
Notation or in the piano roll: drag a note up or down; in the Notation
click a rest to select it and double-click it to make it a note; add,
remove or lengthen notes in the piano roll. Then press "Continue with my
change" (ruling C124 and its amendments). Where you changed a voice, it
stands as you left it from then on: the program writes the other voices
around it and never moves it; only you can change it again. Closing the
Notation window does not end the wait; open it again to come back to
the stop.
A change does not start the piece over: the music you saw is kept up to the
bar before the changed note, and the search continues from there with the
chant so altered (ruling C123). If the kept bars cannot be written against
the changed note, it backs up one more bar, up to four. The search then
writes only the changed bar and two more and stops again (ruling C124): the
pane reads "Written to the end of bar N", the band marks that bar, and you
judge the correction before the program spends time past it. "Approve and
continue" fixes everything written so far and lets the search run on to the
end of the piece, or to the next place it gets stuck, where the same
procedure repeats; or change the chant again and continue. Each step is
reported in the Inspector log. Historically this is the exception in the mature
style: roughly seven of Palestrina's 103 masses are cantus-firmus masses
proper.

**Polyphonic model** — soggetti taken from an existing polyphonic work,
the repertory's imitation ("parody") approach and about half of
Palestrina's masses — and **Free invention** — soggetti composed outright
from the measured corpus tables — are **not yet connected**: picking
either changes nothing in the next Audit; the run keeps behaving as the
last connected pick until those approaches are built.

**Agents saved in the slider era.** The old dial stored a degree, 0 to
100. Loading such an agent shows `Chant paraphrase` where it stored
complete freedom and `Cantus firmus` anywhere else, and its stored degree
— including the retired middle band that carried a share of the chant's
tones inside an otherwise composed line — keeps governing its Audits
until you pick an entry yourself. The middle degrees are dormant: no
control reaches them any more (the record of that decision is ISS-151's
resolution).

**The relaxation ladder.** Whatever the entry, when a solve fails the
deployment retries under the same seed: first with the soggetto-pitch
restriction loosened, next with the leadership restriction loosened, next
with both. Each step is one line in the Inspector log. Only after those does
the failure stand (under `Cantus firmus` the suggested tone change takes
that place, put to you as above). Under either entry a failure that stands
opens the incomplete piece in the Notation tab with the advisor pane, which
says where the search was stuck and why.

The Soggetto source acts on florid realizations only; a species realization
(one written note-against-note or two-against-one) always keeps the chant
as given.

The Soggetto source is not read while **Writing technique** stands at
`By length pitch together`: that technique always takes the melody as the source of the
soggetti.

## Writing technique

How the voices of an Audit run are written (rulings C122 and C154). The list
is at the right of **Soggetto source**. Both entries write the voices in the
same order: the top voice whole, then the bottom voice whole, then the inner
voices together.

**By rhythm figure first.** The writing this studio did before
the list existed. The form planner draws the points of imitation, the plan's
line is in whole notes, and each voice takes one rhythm figure at every whole
note of that line.

**By length pitch together — the starting value.** The piece's plan is cut from the melody itself — the chant
commissioned for the Audit, or the melody chosen in the **Cantus firmus**
list at the top of the window:

- The melody keeps its rhythm as written; its shortest note is read as a
  crotchet (every note lengthened by the same whole number), and repeated
  notes with no rest between them are read as one longer note.
- The plan's sections are the melody's own. Each section's soggetto is the
  section's first notes, and each section closes on the melody's note there.
  A section ends only on a note the mode closes on (its final, fifth or
  third) reached by step. While the Style Library's value **Cadence degree
  drawn by mode** (under "Writing technique: By length pitch together") is
  yes, the sections end at the same notes, and a cadence inside the piece may
  stand on the note a third or a fifth below the melody's note instead, drawn
  at Palestrina's shares for the mode.
- In an Audit the melody is NOT heard. It judges no voice and is no voice of
  the finished piece. Over a span of a score it sounds (see below).
- In the freely written bars each note takes its length and its pitch
  together. No note is shorter than a crotchet.
- The note lengths, the moves from note to note, the suspensions and the
  other dissonances stand at the values fitted to Palestrina's movements for
  the piece's mode. Each of the twelve modes has its own values: Dorian,
  Phrygian, Lydian, Mixolydian, Aeolian and Ionian, each authentic and
  plagal (Aeolian and Ionian since ruling C170). They cannot be changed in
  this window; they are shown in the Style Library.

While `By length pitch together` is selected these are not read: **Soggetto source**,
**Form points** and **Voice window reach (semitones)** in this bar, and three
rows of the Weights — `Consonant fourth (share withheld)`, `Passing crotchet,
weak minim (share withheld)` and `Ascending passing minim (share refused)` —
for which the technique carries its own values by mode.

**Applied to a span of a score (ruling C168).** An agent saved with
`By length pitch together` can be applied to a span marked in the piano roll,
where the span holds a melody:

- The melody standing in the span is the agent's melody. It SOUNDS there,
  and it is not changed. With notes on several staves in the span, a box asks
  which staff is the melody; the notes on the other staves stay and are heard
  too.
- The plan's sections and soggetti are cut from that melody, as in an Audit,
  and every generated voice is judged against it.
- The mode is the one given in the Sketch for the section the span is in:
  Dorian, Phrygian, Lydian, Mixolydian, Aeolian or Ionian, or the plagal mode
  of one of them (Hypodorian and so on). The section's key signature gives
  it, or a Mode attribute placed on the section. Where the section has
  neither, the division's is taken, then the composition's, then the idiom's
  Mode attribute. A span holding two modes is refused. A melody chosen in the **Cantus firmus** list is
  not read.
- The melody's note lengths are examined first (ruling C165). Where the
  melody moves in notes shorter than a quarter note, the generated voices
  take notes that much shorter. At a rest of a whole note or longer in the
  melody, a box asks whether the melody still sounds through the rest or has
  left there; the box names the rest's measure and beat in the score.
- Where the melody opens a phrase in long even notes (three or more notes
  of one length, a half note or longer, filling at least two measures from
  the phrase's first measure), a box asks, before the agent runs, for each
  such phrase: **A chordal block with the melody here** (every generated
  voice strikes with the melody's notes, in its rhythm, over those
  measures, and the point of imitation that would open the phrase is not
  written) or **The point of imitation here**. The box names the phrase's
  measure and beat in the score. Untick **Offer me this choice ...** in the
  box, and later such phrases take the point of imitation without asking;
  the same choice is under the menu Settings, item Other, in the section
  Notifications of the Settings window (ruling C169 first amendment).
  The Apply box stays open after Apply; once voices have been generated
  from it, the choices made at these phrases are kept for each later
  Apply from that box and not asked again. To choose again, press Cancel
  in the Apply box and open it again from the span (ruling C172).
- Each generated voice is written into the staff chosen for it in the
  Apply box, from the span's start; no staff is added. The voices end
  where the melody ends.
- Where the agent's texture puts the melody among the voices (how many
  voices above it and how many below) is the agent's own setting.
- When the search finds no way through, the box offers **Work in amanuensis
  mode** and **Try other seeds for** a number of minutes. In amanuensis mode
  the piece as far as it was generated stands in the piano roll and the
  Notation with the melody; change a note of a generated voice, or a tone of
  the melody, and continue: the search backs up a measure, generates the
  changed measure and two more, and stops for your approval; approved music is
  kept note for note. A change to a tone of the melody is carried into your
  score. No change to the melody is suggested to you here (ruling C171).

Known limits of `By length pitch together` as it stands:

- Over a span, the measures are counted from the span's start. Mark the span
  from the start of a measure.
- With `(commission automatically)` in the **Cantus firmus** list the piece
  is always in Dorian on D, because the Audit names no mode. To hear another
  mode, choose in that list a chant made in that mode: the piece takes the
  chant's own mode and that mode's fitted values.
- No note is shorter than a crotchet.
- A dissonant upper neighbour note (a crotchet a step above the note before
  it, returning to it) is not written; Palestrina writes a few (ruling C153).
- A minim on the bar's middle that steps down into a dissonance and back up
  is written two to six times as often as Palestrina writes it.
- A crotchet struck on the bar's start is dissonant with a held note 15% to
  24% of the time; in Palestrina 3% to 5%.
- In a plagal mode only the chant is plagal; the voices lie as in the
  authentic mode.

Saved with the agent: the save button (the disk symbol) writes the current
value into the agent being saved, and loading an agent restores its stored
value. An agent saved before this list existed loads as `By rhythm figure first`.

## Form points

The free-fabric piece's length authority (rulings C37.2/C42): how many
points of imitation the form planner draws when the Soggetto source stands
at Chant paraphrase. Each point's own length, its cadence degree, and its
soggetto choice are drawn from the measured corpus tables — the piece's
total length is whatever those points add up to, plus one semibreve of
breath at each of the boundaries drawn NOT to elide (rulings C46/C72; the
72% that elide add nothing). Under any other Soggetto
source this box changes nothing: the chant's phrases set the form there. The
box takes a typed whole number, 1 or more, with no upper limit, read when you
leave it or press Enter; 6 is the starting value (ruling C112, first
amendment).

Each point holds one cadence, at its end; its length is drawn from the
distances between Palestrina's structural cadences (ruling C112: a median of
seven semibreves, a tenth under three, a tenth over nineteen), so six points
make a piece of about fifty-five semibreves. Points that hold several cadences,
as Palestrina's do (ruling C109), are built but switched off for now: the
search does not yet solve them fast enough. When they are on, a cadence
inside a point whose closing notes would clash with a soggetto note a voice
is stating at its arrival is moved, a semibreve at a time and as far as the
stretches on either side allow, to where the soggetto sounds well with it;
where no such place exists, that voice ends its statement just before the
cadence and sings on freely (ruling C111).

## Voice window reach (semitones)

How wide the florid texture stands (ruling C22). The number is how many
semitones a florid free voice's register window reaches beyond the chant's
lowest and highest tones; each additional voice on the same side sits that
much further out, so smaller numbers make the whole texture narrower. The
starting value is the style's proper width — the old build used a fixed 9,
which let a four-voice soprano stand two octaves over the chant. Applies to
florid realizations only; a note-against-note voice keeps its own window.

It applies only when the Soggetto source stands at **Cantus firmus**. Under
**Chant paraphrase** this box changes nothing: each piece draws every voice's
range from the ranges Palestrina's parts keep against the mode's final —
first the tenor's, then each other voice's against that tenor — so the
ranges differ from piece to piece as his do (ruling C62).

## Cadence plans

**Plan cadences** turns the cadence planner on or off. Off, each voice's
close falls to the search's own rules — the state of things before the
planner existed. The three values below it do nothing while it is off.

**Piece final takes the Full grade**: the piece's last phrase closes at the
Full grade — the complete formula, with the suspension where it can be
staged. Unchecked, the last phrase takes the same Weakened grade as the
interior phrases.

**Suspensions at Full grades**: a Full-grade close stages the cadential
suspension — the closing tone prepared early, held over the barline to
strike against the chant, resolved down to the raised approach tone, then
closing. Unchecked, Full closes take the plain stepwise formula.

**Fill-leap limit (interval)**: the widest interval the completing voice —
the voice that closes on the fifth of the final — may leap onto its planned
closing tone. The entry is a diatonic interval name (third, fourth, fifth…)
measured on the deployed idiom's scale (ruling C68): in a modal idiom it is
a count of scale degrees, not semitones; a future chromatic idiom will read
the same value through its own scale. A fifth is the practice value (ruling
C20.4). When the search reaches a planned close whose approach would exceed
the limit, the arrival is refused and that phrase's cadence plan is
abandoned — the close falls to the search's own rules, exactly as an
unplannable close always has.

## Points of imitation

**Plan points of imitation** turns the imitation planner on or off. Off,
every voice starts each phrase with the chant — the block openings of the
pre-imitation builds.

**Pre-imitation in the phrase breath**: the first entry of a point sounds IN
the silent breath measure before the phrase, so a free voice leads and the
chant answers. Unchecked, the chant leads and the free voices follow inside
the phrase. A phrase without the one-semibreve breath before it always has
the chant lead, whatever this box says. The default is checked.

**Soggetto tones**: how many notes each section's soggetto has. They are taken
from the given melody, and every voice that enters with the soggetto sings them
all.

1. Choose a number from 2 to 12, and every section's soggetto has that many
   notes.
2. Or choose **Set by the program**, the first entry of the list. Each section
   then takes its own number, from 4 to 9, as often as the style's composer has
   it. Half of Palestrina's soggetti have 6 to 9 notes.

A section with a longer soggetto is longer. A new agent begins with "Set by
the program"; an agent saved before 31 December 2026 keeps the number it
holds. Where empty measures stand before a melody in the score, the voices
open with slow statements of the first soggetto; with "Set by the program"
that soggetto is made shorter, to four notes at the fewest, until its slow
statement and two measures more fit in the empty measures. A number you
choose is never changed: without room, no such opening is made. Under the writing technique By rhythm figure first, "Set by the
program" reads the number last chosen.

The delay between one entry and the next has no control any more (ruling
C72; it was the "Entry delay (semibreves)" drop list): it is computed per
soggetto — drawn jointly with the soggetto's head rhythm and its entry
interval, keeping only combinations in which the soggetto sounds well
against its own transposition at that delay, weighted by the corpus's
measured lag mix (1 to 6 semibreves, the median at 3).

With the points of several cadences (switched off for now, see Form
points), each entry takes its own delay instead (ruling C110), drawn from
Palestrina's points by how many voices state the soggetto and which entry it
is: where all four voices state it, the second voice follows after about
two semibreves and the third and fourth after about four each.

While a voice waits for its entry it keeps singing free counterpoint, and
rests only just before it enters (ruling C107). The rest's length is drawn
from the rests before Palestrina's own imitative entries, at least a minim
and never longer than the wait; a rest of a minim, or of a semibreve and a
half, sings one note over the first half of the bar before and rests the
second half. So the voices rest in turn, as
his do, instead of falling silent together while the leader states the
soggetto alone. Not every voice states the soggetto in every point (ruling
C108): how many do is drawn from Palestrina's own points (in four voices,
two of them about half the time, three a quarter, all four a quarter), and
the others sing on freely. No two voices enter together; a voice whose
entry would fall in the point's closing cadence does not enter at all. At a
phrase breath, every voice that closes the cadence holds
its closing note across the breath, except the voice pre-stating the next
soggetto there and a voice planned to rest.

A voice is never planned to rest at a phrase boundary where it is stating
the soggetto.

**Shortest phrase planned (chant tones)**: a phrase with fewer chant tones
than this takes no point of imitation, so a short phrase's opening cannot
collide with its own cadence plan.

**Every phrase**: every long-enough phrase opens as a point of imitation.
Unchecked, every second phrase does — imitative openings alternating with
plain ones.

A planned close or entry the search cannot legally realize is abandoned for
that phrase (that voice's entry, or the phrase's cadence plan) and the music
falls back to free counterpoint there — a plan never dead-ends a piece. The
Inspector log's deployment line counts these under `cadence-plan-abandoned`
and `imitation-entry-abandoned`.
