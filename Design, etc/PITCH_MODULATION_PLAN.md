# Modulations of pitch: plan

Written 2026-12-15 for his order: "To model the modulations of pitch, I think we will need one of our time-domain function controls. Look into that and come up with a plan, or determine that it's not necessary."

Nothing in this plan is built yet.

## 1. The answer

A time-domain control is needed, for one of the three kinds of pitch modulation. It is the kind the Velocity / Aftertouch lane already is, where the shape belongs to each note. It is not the kind the Tempo lane is, where one line runs over the whole piece.

| Kind | What it is | Needs a curve? |
|---|---|---|
| Change of scale (phthora) | From a given note on, the degrees take their places from another scale. | No. It happens at one moment, and each note after it has one fixed pitch. |
| Attraction (elxis) | A note is sung higher or lower than its place in the scale because of the notes around it. | No. It is one amount for the whole note. |
| Movement inside a note | Gliding from one pitch to the next, a wavering ornament, a note that begins low and rises to its pitch. | Yes. The pitch changes while the note sounds. |

All three can be held by one thing: **a pitch shape on the note**. It says how far the note sounds from its place in the composition's tuning, and how that distance changes while the note lasts. Most notes have none. An attracted note has one flat amount. A gliding note has a curve.

## 2. Why the shape belongs to the note

This follows his ruling on velocity (D104, 2026-08-05): "It should belong to the note and only the note. That's where it lives."

- When a note is moved, copied, transposed or deleted, its pitch shape goes with it.
- With one line over the whole piece, moving a note would leave its shape behind, under another note.
- Two voices sounding together can have different shapes: the chant can glide while the ison holds still.

## 3. What the program already has

- **The lane.** The Velocity / Aftertouch lane draws shapes that belong to notes: points added, dragged and deleted on one note, straight or curved between them, with undo. A Pitch lane is that lane with another scale up its side.
- **The store.** A note already holds aftertouch points, each a distance from the note's beginning and a value. Pitch points have the same form.
- **The playback.** While a note sounds, the note player already walks its aftertouch shape and sends each new value. Pitch values go the same way, as MIDI pitch bend.

## 4. What was measured (2026-12-15)

One note was bent by 14 amounts, from 100 cents down to 200 cents up, on the 8-foot organ stop, and the pitch that came out was measured.

| Case | Largest error up to 100 cents | Error at 200 cents |
|---|---|---|
| Equal temperament | 1.0 cent | 2.0 cents |
| On top of the Byzantine soft chromatic tuning | 1.0 cent | 2.0 cents |

- One morion is 16.7 cents, so the error is far smaller than the smallest step of the scale.
- A note already sounding follows the bend: asked for 16.7 cents, it moved 16.0.

## 5. The stages

1. **The note and its sound.** Notes can hold a pitch shape; it is saved, undone and copied with the note; playback sounds it through the soundfont and MIDI Out, and it is written into exported MIDI files.
2. **The Pitch lane** in the piano roll, under the Velocity / Aftertouch lane. The line in its middle is the note's place in the tuning. It reads in moria where the tuning is Byzantine, and in cents elsewhere.
3. **Changes of scale** in the Byzantine generator. Each note after the sign takes the amount that brings it to the new scale.
4. **Attraction** in the Byzantine studio, on a switch that is off at start.
5. **Glides and ornaments** made by the generator.

Stages 1 and 2 serve every kind of music in the program. The Pitch lane stands in the piano roll, so that thread must know of it before it is built.

## 6. Limitations

1. **One bend for a whole channel.** MIDI bends a channel, not a note. A voice that sings one note at a time is exact. In a channel holding chords, all the notes of a chord bend together.
2. **How much attraction is not known.** The research package gives no amounts and warns against inventing them ("Do not infer arbitrary attraction offsets"). The amounts would be his to set, or be taken from a published measurement we have not yet got.
3. **Few scale changes are worked out.** The library has 53 formulas in its scale-change sections, and the package works out the new scale for only seven trial cases, which it calls conditional.
4. **Fast glides may be heard as steps.** The sound is computed 11.6 thousandths of a second at a time, and the pitch can change only between those blocks. Whether that is audible has not been measured; the blocks can be made shorter if it is.
5. **Other synthesizers** must be set to the same bend range, two semitones up and down, to sound the shapes rightly. They still do not receive the tuning itself (ISS-224).
6. **Notation** would not show the shapes.
