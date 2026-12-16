# Rhythm Generator

Builds a rhythm from **impulse clocks** instead of hand entry. Each clock has a
rate N and strikes every N grid steps of the chosen meter; running several
clocks at once, their strikes interleave, and the combined pattern — the
resultant — is what the **resultant lane** is built around. That lane stands in
the permanent box at the top of the window, which holds it and nothing else,
rather than inside this panel, so it stays on screen with the panel
closed. Positions where several
clocks coincide are the loudest; the coincidences carry the accents. The
generator runs on the studio's meter and bar count chosen at the top of the
window.

## The clocks

There are **five** clocks, side by side across the top of the panel. Each one
shows its rate as a large digit with a knurled thumb wheel beside it; turning
the wheel steps the rate, and the resultant lane at the top of the window
redraws at once.

The panel opens with every wheel at **zero** — every clock silent and the lane
blank. Turning any wheel off zero is what starts the generating: from that
first move the lane draws the rhythm and follows every further change. A meter
must be chosen for there to be a grid to strike on; with a wheel off zero and
no meter picked, the status line says a meter is needed. Once used, the wheels
keep their rates for the rest of the session — Clear empties the output, not
the dials.

A rate is counted in grid steps, and the grid is an **eighth-note** grid taken
from the meter — so a clock at rate 3 strikes every third eighth. The largest
rate a wheel will accept is the whole span (the grid steps in one bar times the
bar count); a rate above that is held down to the span, because such a clock
would strike only the opening position.

**Rate 0 silences a clock.** Its digit dims, it strikes nothing, and it takes no
part in the accents — the remaining clocks sound exactly as they would if it had
never been there, and a position they all share still reaches the top of the
accent scale. What a silent clock keeps is its place: its control stays where it
was and its row stays in the lane, holding its pitch, so a clock can be dropped
out and brought back without disturbing any of the others.

Clocks whose rates share no common factor keep displacing one another and give
the busiest resultant. A clock whose rate is a multiple of another's adds no new
attack position — it only deepens the accent where the two already agree.

## Two ways to read the channel

The button at the top left of the resultant lane — in the header at the top of
the window — switches between two readings of the same
rhythm. It carries the reading it is showing, and one lit edge of its outline
says which of the two states that is.

### Drum Map

Each clock draws on its own row, carrying only its own strikes, and the row
beneath them all is the resultant: every strike of every clock. Every attack is
a single strike, on all rows alike — the generator emits no rolls.

Above the rows, each row's key is a **chromatic pitch** drop list joined to an
**octave** drop list — the two sit in one black rectangle under a single
outline, the pitch on the left and the octave on the right, and each opens its
own list when you click it. The two together name a MIDI note number, and that note is
what the row is: a drum map reads a note number as an instrument, so a rhythm
written as pitches becomes a rhythm played by instruments once a map is applied.
The octave list offers only the octaves that pitch can reach without leaving the
MIDI note range. The row's tooltip names the instrument the note stands for in
the General MIDI drum map, when it stands for one.

Giving a row a pitch another row already holds makes the two rows **trade**
pitches, so every row keeps a note of its own and nothing you set is discarded.

### Indefinite Percussion Line

The resultant alone, written on a percussion staff of **one single line**, with a
vertical line at each barline. No instrument is named and no pitch is meant: the
line carries rhythm only, which is what indefinite-pitch percussion is written
on. The per-row pitch keys belong to the Drum Map reading and are not shown here.

The line is straight and **uncolored**, and every mark on it is the same ink. The
accent coloring belongs to the Drum Map; here the notation alone speaks.

Each event is written as a real note. An **X notehead** sits on the line at the
attack, and its **stem runs up** from the head's right side, carrying the flags
its length calls for — one flag for an eighth, two for a sixteenth, three for a
thirty-second and four for a **sixty-fourth**, which is the shortest value the
line writes. A plain stem
with no flag is a quarter. Longer values take the hollow X the standard gives
them: a half note is a hollow X with a stem, and a **whole note is a slightly
larger X carrying no stem at all**. A dotted value takes its augmentation dot in
the space above the line.

Flagged values that fall in the same beat are **beamed** together across their
stem tops instead of carrying separate flags; a flagged note alone in its beat
keeps its own flag. A meter whose beat divides in three — 6/8, 9/8 and the like —
beams in threes rather than by its written beats, as the standard has it. Because
every notehead sits on the one line, the beams are level.

Bare onsets carry no length of their own, so each event has to be given one to be
written. The length comes from the count of grid steps between one attack and the
next consecutive attack, rounded down to a length that can be written as a single
note — a plain or single-dotted value. An event shorter than a sixty-fourth has no
written form and nothing is drawn where it stands; on the Keypad Notation Entry
panel a drag on the rhythm map is bounded so that one cannot be made.

A measure is drawn as **wide as its own notes need**. An ordinary bar takes a
quarter of the staff's width, four to a line; a bar holding short values close
together is widened until every note's head, dots and flag clear the note after
it, up to the whole width of one line. The measures then wrap onto as many
stacked lines as they need, and the display scrolls up and down, never sideways.
Spacing stays proportional to time inside a measure — a note twice as long stands
twice as far along — so a bar mixing one long value with a run of short ones is
both wide and mostly empty after the long note.

## The transform pipeline

Below the accent rule sits the **Transforms** section: a list of
operations applied to the clocks' resultant, in order from the top, each one
taking the rhythm the one before it produced. The clocks supply the raw
material; the pipeline reshapes it. With no steps added, the resultant passes
through unchanged.

Picking an operation in the drop list adds it at the bottom of the list. Each
added step is a row carrying its own parameter boxes and three buttons: **▲**
and **▼** move it earlier or later in the pipeline, **✕** removes it. Every
row's card (rest the pointer on it) says exactly what that operation does.

The operations, by what they act on:

- **Order** — *Rotate* shifts the events circularly; *Displace* moves the whole
  rhythm later against the meter, silence opening before its first attack
  (metric displacement — where Rotate reorders events and opens no silence);
  *Retrograde* reverses the events; *Mirror* appends the rhythm's own
  retrograde so the result reads the same forward and backward (a rhythmic
  palindrome — a non-retrogradable rhythm); *Permute by order* reorders the
  events by an explicit list; *Permute by seed* reorders them reproducibly from
  the recipe's stored seed.
- **Density** — *Split an event* replaces one event with parts summing to its
  length; *Merge events* replaces a run of events with one event of their
  combined length; *Syncopate* merges, at each listed grid position, the event
  starting there into the event before it — the earlier attack held through
  the beat, which is the tie-across-the-beat syncopation. None of the three
  changes the total length.
- **Scale** — *Scale all* and *Scale selected* multiply durations by a
  fraction (augmentation above 1, diminution below it); every result must come
  out a whole count of grid steps.
- **Length** — *Repeat* and *Repeat to length* concatenate copies; *Phase
  copies* concatenates copies each shifted further round its own cycle (a
  phase rhythm, written out); *Truncate* cuts to an event or step limit; *Keep
  a run* and *Keep listed events* keep a chosen part; *Append the seed* joins
  the untransformed resultant onto the end.
- **Accents** — *Set accents*, *Accent every Nth*, *Rotate accents* and *Clear
  accents* rewrite the accent layer while leaving the timing untouched;
  *Regroup accents* accents every attack falling on a multiple of a group
  length, counting grid positions where *Accent every Nth* counts attacks —
  the hemiola's 3+3 against 2+2+2, the meter itself untouched.

A step that cannot apply — an index past the rhythm's events, split parts that
do not sum to the event they replace, a scale that leaves a fractional step —
makes the whole run **fail**, and the line under the pipeline says which step
and why. Nothing is silently adjusted to make a step fit; fixing the parameter
brings the rhythm back at once.

## Constraints

Below the steps sit the **Constraints** boxes, checked after the pipeline has
run: the finished rhythm must have exactly, at least or at most this many
events; a total length in grid steps equal to, at least or at most this; and no
event shorter or longer than these. An empty box is no constraint. The
constraints are a **filter, not a shaper**: a rhythm that misses one fails,
with the reason on the line below, rather than being altered to fit.

A rhythm the pipeline has grown past the shown bars — a Repeat step does this —
is drawn only as far as the bars reach; the line below says how far it runs on,
and Play and Save carry all of it.

## The accent rule

A rhythm is two things: the **timing** of its events and the **accent** given to
them. The second does not follow from the first — the clocks settle when the
strikes fall, and this settles how hard. So it is chosen, between the clocks and
the lane, rather than derived from either.

Each entry is named for what its rule does and claims nothing about which music
uses it. Which idioms accent which way, and over what span of history, is a real
question and an open one; it is not settled by a label on a drop list.

Under **Metric**, the accents are the assigned meter's own: the downbeat of every
measure is the strongest, and the other positions fall away by a fixed number of
decibels for each level the meter's accent map puts them below it. The accents
repeat with the barline, whatever the clocks are doing.

Under **A-metric**, no metrical hierarchy governs and the barline carries no
stress of its own, so no position is accented above another and every strike
sounds alike. What accent a-metric music does carry comes from length, from
melodic height, or from a text; none of those is a metric accent, and none is
decided here.

Under **Coincidence depth**, an instant sounds in proportion to how many clocks
land together there. The strongest strikes line up in columns wherever the clocks
agree, and those columns, not the notated barline, are where the pattern's weight
falls. This one is a fact about how this generator builds its rhythm rather than
an accent practice of any music, and is offered as a mechanism in its own right;
it has nothing to say about a rhythm that arrived some other way, where nothing
coincides.

More rules will be added beside these. When a second metric rule arrives that
differs from this one, both will be renamed to say how they differ.

Accent levels set by hand on the accent bars are your own and are left alone.

The difference is plain in the Drum Map, where the strike colors follow the
accents. It is not visible on the Indefinite Percussion Line, which is written in
plain ink by design — but it is audible there, and under **Play**, either way.

The panel needs a meter: with none chosen on its own **Meter** control the lane
stays empty. Meter and Bars stand inside this panel, and **Cycle** beside them
is a readout of how long the clocks take to come back into line.

The generated rhythm can be heard: **Play** in the studio's bottom lane sounds
the finished rhythm — the resultant after the pipeline — on the General MIDI
snare, at the tempo the slider beside it stands at.

It can also be kept: **Save Asset**, with this panel open, stores the
finished rhythm to the Rhythms assets under the name in the Name box, together
with its full **recipe** — the clock rates, the transform steps, the
constraints and the stored seed. The recipe travels with the asset so the
rhythm can later be regenerated exactly. If the last run failed, there is no
finished rhythm and Save does nothing; the line under the pipeline says what to
fix.
