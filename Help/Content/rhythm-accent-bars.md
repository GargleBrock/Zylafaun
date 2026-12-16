# Accent Bars

The direct, sculptural way to enter a rhythm. The strip shows one vertical bar
per grid position of the chosen meter; the bar's height is the position's
**accent level** — 0 means *no attack*, levels 1–8 are attacks of increasing
accent strength. When a meter is chosen on this panel's own Meter control, the strip
fills with that meter's accent map, and the rhythm is sculpted from there.

An attack entered here lasts until the next attack (the last one fills to the
end of the strip). The same rhythm is shared with the other input methods:
keypad writing overwrites the grid, and accent-bar edits re-render the
percussion line.

## Gestures

- **Shift + wheel** — raise or lower the targeted position's level (wraps past 8 back to 0).
- **W + wheel** — widen or narrow the lanes (zoom).
- **Q + wheel** — scroll the strip horizontally, a quarter of what is on screen per click.
- **Ctrl + wheel** — raise or lower the minimum displayed level (declutter); clicking a legend swatch sets it directly, swatch 0 shows everything.

The lane that would be edited is highlighted white, and the readout above the
strip names the targeted measure, position, and its offset from the downbeat.

## Reaching the later bars

The strip opens showing **one measure**, whatever the bar count, so with more than
one bar the rest stands off the right-hand edge. The narrow dark **scroll bar
immediately under the strip** is what reaches it: drag its thumb, or click the
track to either side of the thumb to move a screenful at a time. Q + wheel over
the strip does the same. When everything already fits, the thumb fills the whole
bar and there is nowhere to move to; W + wheel widens the lanes, which is what
makes there be.

Pressing the mouse button on the strip does nothing on this panel: the strip is
edited here by the wheel gestures alone. The **Keypad Notation Entry** panel shows
the same strip, and there a press also box-selects events for the Delete key and
drags an event — or a whole selected group — along the strip.
