# Voice Staff window

This window shows ONE voice channel of whatever the piano roll is currently showing, drawn as
standard music notation on a single staff — ONE measure at a time. Within the measure, every
note sits at a position strictly proportional to its time: halfway through the measure is
halfway across the staff.

It is drawn by the app's own notation control (`VoiceStaffControl`, using the shipped Bravura
music font) — not by the alphaTab library that powers the full Notation tab (View ▸
Notation). This control is the first stage of an editable single-voice score display: right now
it is display-only, and it is built so that editing can be added later without rewriting it.

## What you see

- **Staff and clef.** The clef comes, in order of preference, from: a clef marker placed on the
  channel, the channel's stored clef setting, or — when neither exists — treble or bass chosen
  from the channel's average register.
- **Notes.** Notehead shape shows the base value (whole, half, filled); stems and augmentation
  dots show the rest of the duration. Because there is no beaming yet, eighth notes and shorter
  do NOT use font flags: each flag level is drawn as a small filled bar projecting from the stem
  end toward the side a flag would fly — one bar for an eighth, two for a sixteenth, and so on.
  Ties are drawn as arcs; a tie whose partner lies in another measure runs off toward the
  display edge. A tuplet's divisor is shown as a small digit above the note.
- **Beat-level lines.** Colored vertical lines inside the measure mark the metric levels below
  the barline, in the same accent-level colors as the Meter Accent editor: the barline is the
  downbeat level (red-pink, level 8), so the second level is orange (7), the third yellow (6),
  and the fourth yellow-green (5). In 4/4 that is the half-measure, the quarter beats, and the
  eighth subdivisions. Rule for other meters: compound meters (6/8, 9/8, 12/8) divide into
  dotted beats, then eighths, then sixteenths; other meters divide into their beat count first,
  then by halves.
- **Rests** appear as their standard glyphs; an empty measure shows a centered whole rest.
- **Accidentals.** A flat or sharp is written before every inflected note (there is no key
  signature yet, so accidentals are always explicit).
- **The barline** closes the measure at the right edge.

## The controls

- **Window size** — the staff scales proportionally with the window: drag the corner resize
  grip and the clef, staff, and notes all grow or shrink together to fill the space.
- **Mouse wheel** — pages measure by measure: roll toward you for the next measure, away for
  the previous one. The title bar shows which measure of how many is displayed.
- **Voice** — chooses which voice channel of the current content is displayed. In asset mode
  there is a single entry for the asset's channel. Switching voices keeps the measure position
  when possible.
- **Close** — closes the window (same as the corner close button).
- The window title doubles as a status line: the voice shown, the measure number, and the clef.

## Not included (by design, in this first stage)

Beams, slurs, key signatures, time-signature display, multiple voices on one staff, editing,
and a-metric material (Solesmes / free rhythm stays on the piano roll).
