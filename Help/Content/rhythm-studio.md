# Rhythm Studio

Creates **rhythm assets** by hand — no generator. A rhythm asset is a percussion
channel in the abstract: attacks with accent levels, spanning a chosen number of
bars of a chosen meter. Saved rhythms appear in the Asset Explorer under
**Rhythms** and are stored system-wide.

## Workflow

1. **The rhythm display** — the permanent box at the top of the window holds one
   thing and only one: the lane on which the rhythm now standing is drawn, with
   the button at its top left switching between the Indefinite Percussion Line
   and Drum Map readings. It stays on screen whichever panel is open. Today the
   Rhythm Generator is the one input method that draws on it.
2. **Pick an input method** — the lane of buttons under that box holds one button
   per input method: Accent Bars, Keypad Notation Entry, Rhythm
   Generator, Traditional Rhythms, Rhythm Templates. Clicking one opens its
   panel below the lane and closes whichever panel was open — one panel shows at
   a time — and that button's label stands in the highlight color while its own
   panel is the open one. Clicking the lit button again closes the panel and
   leaves none open. The window fits its height to the panel now open, so the
   bottom lane always stands directly under it. The **?** at the right end of the
   lane opens the help page of whichever panel is open, with that panel's own
   control list under it.

   **While a rhythm stands unsaved the lane refuses.** As soon as the open panel
   has made a rhythm — a raised accent bar, a written keypad symbol, a moved
   generator control, a picked traditional rhythm, a drawn template realization —
   no other method can be reached and that panel cannot be closed. The rhythm
   must be **saved** with Save Asset or **thrown away** with Clear (∅) first.
   Either way the panel that held it is emptied and closed and every button in
   the lane becomes available again.
3. **Meter, Bars and Cycle stand inside the open panel.** They are not a fixed
   line at the top of the window; each panel shows the ones that mean something
   to it, and shows each either as a control to set or as a readout to read.

   - *Accent Bars* and *Keypad Notation Entry* — **Meter** and **Bars** are both
     yours to set. Click the time-signature display and pick a meter asset; the
     strip fills with that meter's accent map. Choose how many bars the rhythm
     covers (default 1); added bars fill from the meter map and existing edits
     are kept. To start from a blank strip instead, use **Empty Bars** in the
     Keypad panel. Cycle is not shown on these two panels: it would always be
     the bar count.
   - *Rhythm Generator* — **Meter** and **Bars** are yours to set, and **Cycle**
     is a readout: how long the impulse clocks take to come back into line.
   - *Traditional Rhythms* — all three are readouts. Every traditional rhythm
     carries the meter it is written in and the number of bars it runs to, so
     nothing here is yours to choose. A sequence holding rhythms in different
     meters shows the succession, separated by commas.
   - *Rhythm Templates* — all three are readouts. The template owns its meter
     and its bar count, and a realization is in the template's meter whatever
     else the window says.

   A panel that takes a meter opens with an empty strip when none has been
   picked, and fills the moment one is. Nothing refuses to open for want of a
   meter.
4. **Enter the rhythm** — two ways, freely mixed:
   - *Accent bars*: point at a lane and roll **Shift + mouse wheel** to raise
     or lower its level (wraps past 8 back to 0). Level 0 means *no attack*;
     levels 1–8 are attacks of increasing accent strength.
   - *Percussion line + keypad*: see below.
5. **Save Asset** — stores a rhythm under the name in the box. Only the
   button saves; pressing Enter in the name box does nothing. What it stores
   depends on which panel is open: with the **Rhythm Generator** panel open it
   stores the generator's finished rhythm together with its full recipe (clocks,
   transform steps, constraints and stored seed), so the asset can later be
   regenerated from the recipe; with the **Traditional Rhythms** panel open the
   sequence joined end to end; with the **Rhythm Templates** panel open the
   standing realization's rows merged onto one channel, together with its
   template recipe — the template's name, the slider settings and the stored
   seed, everything a re-realization needs; with either hand-editing
   panel open, or none, the accent-bar strip exactly as drawn, with no recipe.
   Saving under a name that already exists opens a message box with the two
   choices: **Try a Different Name** (nothing is saved; enter another name in
   the Name box) or **Overwrite** (the saved rhythm under that name is
   replaced). A save that lands also empties and closes the panel that held
   the rhythm and opens the tab lane again; a save with nothing to store
   changes nothing.

## Cycle

**Cycle** appears on the three panels where it says something the bar count does
not. On the Rhythm Generator it is how long the impulse clocks take to come back
into line and repeat, in measures and beats of the chosen meter — not the bar
count, since a cycle can be shorter than the bars shown or run far past them,
and clocks whose rates share no common factor take a long time to agree again.
On Traditional Rhythms it is the length of the sequence joined end to end. On
Rhythm Templates it is the template's own declared cycle. It reads **—** while
the panel has produced nothing.
## Clear

The **∅** button at the left end of the bottom lane returns the studio to its
opening state: no meter, one bar, an empty strip, an empty name, an emptied
Traditional Rhythms sequence and no standing template realization. It is also
how a rhythm is thrown away rather than saved: the open panel closes, the lane
opens again, and the unsaved rhythm goes with it. It removes nothing already
saved to the Rhythms assets — only the work in the window.

## Play

**Play**, next to Clear, sounds the rhythm drawn on the display lane at the top
of the window on the General MIDI snare, through the synth Windows itself
provides — whichever panel drew it: the accent-bar strip as the strip shows it,
the Rhythm Generator's resultant, the Traditional Rhythms sequence, the Cellular
Rhythms line, or the Rhythm Templates realization. The strikes carry the same
accents the lane draws, so coincidences land harder, and as each strike sounds its
note on the display lane lights in its accent-level color — the same nine-level
palette the accent bars use — for a moment. The button reads **Stop** while it
sounds; clicking it again stops at once, and it returns to **Play** by itself when
the rhythm reaches its end. With the lane empty the button is disabled.

**Loop** (⟳), to the right of Play, is an on/off toggle: lit (teal), the rhythm
starts again from its first bar the moment it reaches the end of its bars and
keeps repeating until Stop is clicked; off (white), it plays once through its
bars. Switching it while a rhythm sounds takes effect at the end of the pass
under way — switched off, that pass completes and the rhythm stops; switched on,
the next pass follows.

**Tempo**, to the right of Play, sets how fast it sounds, from 100 to 180 beats
per minute counted on the meter's own beat, with the rate shown immediately
above the slider. The tempo is read when Play is clicked, so a change made while
a rhythm is sounding reaches the next playing, not the one under way; nothing
else follows from it — the rhythm itself, its accents and its notation are
untouched.

## Read-only display

Right-clicking a rhythm button on a palette opens this studio **displaying that
rhythm read-only**: the rhythm stands on the display lane and only playing works —
Play, Loop and Tempo. The pseudo-tab lane, Clear, the meter, the bar count, the
Name box, Export MIDI and Save Asset all refuse while the display stands. Nothing
is changed or saved by it. The display ends when this window is closed, or the
moment the studio is opened again for work — from the menu, or from an asset's
Edit. If an unsaved rhythm is standing in the window when a palette button asks
for the display, the display is refused with a message instead, so the unsaved
work is never thrown away.

## Export MIDI

**Export MIDI**, between the Name box and Save Asset, writes the rhythm on the
display lane — the same strikes Play sounds, on the General MIDI snare — to a
Standard MIDI File (.mid). It opens the Export MIDI dialog, where the
destination file and the tempo are chosen; the tempo offered first is the Tempo
slider's value. It writes a file only: nothing is saved to the Rhythms assets,
nothing already saved there is touched, and the Name box plays no part — the
file's name is chosen in the dialog. With the display lane empty the button is
disabled.

## Percussion line (keypad writing)

The line below the strip shows the same rhythm as percussion notation: one
horizontal line, barlines crossing it, note glyphs colored by accent level,
rests in gray. The teal caret is the write position.

The keypad writes onto the line from the caret, overwriting what is there:
**1** whole, **2** half, **4** quarter, **8** eighth, **9** sixteenth,
**6** thirty-second, **3** sixty-fourth; **·** arms a dot for the next value
and **0** a double dot; **⌫** (or the Undo
Note button) removes the last symbol. **N** / **R** switch between writing
notes and rests. A written note keeps its written length — anything left
before the next attack shows as rests.

Notes written this way take their accent level from the meter map at their
position (never below 1); adjust levels afterward in the accent bars. Values
the meter's grid cannot represent (and tuplets, for now) are refused with a
message. Spacing on the line is engraving-style, not time-proportional: each
symbol's width grows with the square root of its duration, so runs of short
notes stay compact and long notes grow only gently.

## Pointer targeting

The lane that would be edited is highlighted **white**. When lanes are
compressed, the target snaps to the nearest non-zero bar near the pointer;
zero lanes are targeted by pointing inside them (zoom in for precision work).
The readout above the strip shows the targeted measure, position, and its
offset from the downbeat as a note value.

## Wheel gestures

| Gesture | Action |
| --- | --- |
| Shift + wheel | Edit the targeted bar's level |
| W + wheel | Widen / narrow the lanes (zoom) |
| Q + wheel | Scroll the strip horizontally, a quarter of the view per click |
| Ctrl + wheel | Raise / lower the minimum displayed level (declutter) |

Clicking a legend swatch sets the minimum displayed level directly; swatch 0
shows everything again.

The strip opens showing one measure, whatever the bar count. The narrow dark
scroll bar immediately under it reaches the later bars — drag its thumb, or click
the track to either side of it to move a screenful — and Q + wheel does the same.

On the **Keypad Notation Entry** panel the strip also takes the mouse button: a
press away from any bar box-selects events for the **Delete** key, and a press on
an event's own bar drags it — or, if that event is selected, the whole selection —
between the events either side. See that panel's page. On the **Accent Bars** panel
a press does nothing.

## Reading the strip as a rhythm

Each non-zero position is an attack. An attack entered from the keypad keeps
its written length, with the rest of the gap silent; an attack entered on the
accent bars lasts until the next attack (the last one fills to the end of the
strip). This is what the saved asset stores, along with the meter and bar
count, so it can later be brought into a composition as a percussion channel.
