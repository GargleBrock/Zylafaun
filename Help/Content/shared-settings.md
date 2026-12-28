# Settings

Application-wide settings, grouped by what they affect. Every control carries
its own description on hover.

## Tempo shown as

A column of two radio buttons under *Composition Defaults*, below the *Playback
frames / second* list. It picks the unit a tempo is shown in and never changes
the tempo itself.

- **Beats per minute**: crotchets a minute, as 150 BPM. This is the choice at
  start.
- **Milliseconds per crotchet**: how long one crotchet lasts, as 400 ms.

Today it sets the reading at the right of the *Crotchet* slider at the top of the
Solesmes and Semiological rhythm tuning pages. The Pseudo-metric and Free Metric
page shows both: the milliseconds, and the beats per minute under them. The choice
takes effect on OK and is kept between sessions.

## Display

Opacity of the beat lines and of the accent level lines drawn across the accent
bar chart, one line per level in that level's colour.

The piano roll's note lanes carry exactly two horizontal boundary lines: one
between each B lane and the C lane above it, and one between each E lane and
the F lane above it — the two places where lighter lanes are adjacent and the
lane colours alone cannot separate them. *B/C line brightness* and *E/F line
brightness* set each line's brightness from 0 (black) to 100 (white); they
start at the same value. *Line dimming, short lanes* sets how much of that
brightness both lines lose as the lanes get shorter: 0 keeps full brightness at
every lane height, 100 fades the lines to invisible at the minimum lane
height. All three take effect on OK.

## Notation

*Bar numbers* picks how often a bar number is written over the white span lane above
each line of the Notation: every bar; bar 1 and then every 2nd, 4th, 5th or 10th bar
(the bars whose numbers are multiples of 2, 4, 5 or 10); or only the first bar of each
line. *Also in the piano roll*, ticked, makes the piano roll's bar-number lane follow
the same choice; unticked, the default, the roll numbers every bar. Under "First bar of
each line" the roll, which has no lines, numbers every bar, and zoomed out to its map
the roll keeps its own numbering (bar 1 and every 10th bar) either way. Both take
effect on OK (ruling D568).

*Highlight clicked tree node*, ticked, the default, tints the part of the score covered by
the node clicked in the Navigator's tree.

## Editing

Whether moving notes onto other notes on a monophonic channel asks first. When
the prompt is off, dropped notes silently overwrite whatever they land on. Pure
rests and artifacts in the drop span never trigger a prompt either way.

## Chant generation

The **Ductus pipeline** switch, and the elaboration's leap behavior.

*Expose thirds* and *expose fourths* give the percentage chance that an
otherwise permitted leap of that size stays audibly exposed instead of being
smoothed into stepwise motion. Higher values give a more disjunct, leap-driven
line; lower values a smoother, conjunct one.

*Post-leap opposite steps* suppresses a further leap until the line has moved
that many steps in the opposite direction. Melismatic passages stay stepwise
regardless.

## Sketch

The smallest width in pixels a section on the sketch timeline may shrink to,
whatever its weight or the current zoom.

## Maintenance and notifications

Deleting the saved System Meter resources on this machine cannot be undone.

**Ask before a system process changes your events** governs the notification
guard (ruling D141). Your events are the ones you created by hand and the
generated ones you have since altered; before a system process modifies or
removes any of them, the guard raises a confirmation naming the process, what
it intends, and how many of your events are affected — Proceed lets it go
ahead, Cancel leaves everything of yours unchanged. Unchecking the box turns
the asking off, and such changes proceed without it; the Inspector log line is
written either way, so the record stays visible there.

**Ask whether to keep a counterpoint piece whose last chord could only be closed
by breaking the style's rule, or to reject its seed** (ruling C147) acts on the
counterpoint agents in a style that rules the piece's last chord (Late Renaissance
polyphony, Roman school): the chord holds the final, its fifth and its major
third only, and the major third only in the voice the cadence plan gave it.
Where a seed cannot close the piece under those rules, the close is written once
more with the rule lifted, so the seed is not lost; the last chord then holds a
major third in a voice the plan did not give it, or, rarer, a minor third or
another tone. In Phrygian those styles close every piece with the major third
(ruling C150); a Phrygian piece that could not be closed with one is asked about
in the same way. Checked, the default, you are asked for such a piece: **Keep this
piece** (the default button) or **Reject this seed**. Rejected, nothing is
written from that seed: the Audit goes on to the next seed, and Apply to Span
offers to try other seeds. Unchecked, such a piece is kept without asking. The
question is not asked while you continue a piece in amanuensis mode, where a
rejection would throw away the bars you approved. The Inspector log line is
written either way.

**Offer a chordal block where the melody of a span opens a phrase in long even
notes** (ruling C169 first amendment) acts on Apply to Span with an agent whose
Writing technique is By length pitch together, where the melody standing in the
span opens a phrase in long even notes: three or more notes of one length, a
half note or longer, filling at least two measures. Checked, the default, a box
asks before the agent runs, for each such phrase: **A chordal block with the
melody here** (every generated voice strikes with the melody's notes, in its
rhythm; no point of imitation and no soggetto at that opening) or **The point of
imitation here**. The box carries a checkbox that turns this off. Unchecked,
every such phrase takes the point of imitation without asking. The Inspector
log line is written either way.

Reactivating suppressed notices re-enables every informational dialog dismissed
with "Don't show this message again"; they reappear until suppressed
individually again.

## Note annotations

**Record full note annotations when composing counterpoint** (ruling C50)
governs whether the Counterpoint Agent Studio's Audit writes each composed
note's full generation record: what bound its pitch (a cadence-plan pin, an
imitation-plan pin, or the search's free choice), the rhythm shape drawn for
its slot, the given note it is written against, the sonority tension at its
admission, and every treatment-grammar charge. The record appears in the
Event Data dialog's annotations tab (double-click a note) and is saved with
the composition, which makes the file larger.

The setting never changes the music: the same seed composes the identical
piece checked or unchecked. Unchecked, new audits carry no generation
records — the annotations tab then shows only the role and provenance
lines — and records already on saved notes are not touched.
