# The cards of the lanes' upright sliders

The cards on the sliders that open beside a function lane and beside the velocity lane. The
line under each heading, in a code font, is the name the card finds its words by; leave it as
it is when editing this page.

## A function lane: Range scale
`LaneRangeScale`

Squeezes or spreads every point of this lane about the average of all its points. A point that was higher than another stays higher.

**Bottom**
  every point at the average.
**Middle**
  every point as it was set.
**Top**
  spread until the first point reaches the top or the bottom of the lane.

The border is green at the middle, red toward the bottom, violet toward the top. The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. Click outside the slider to close it; its whole stay on screen is one undo step.

## A function lane: Level
`LaneLevel`

Moves every point of this lane up or down by the same amount, so the line keeps its shape. It stops when the highest point reaches the top of the lane or the lowest reaches the bottom.

The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. Click outside the slider to close it; its whole stay on screen is one undo step.

## A voice's velocities: Range scale
`VelocityRangeScale`

Squeezes or spreads the velocities of every note of this voice about the voice's average. A note that was louder than another stays louder.

**Bottom**
  every note at the voice's average velocity.
**Middle**
  every note at the velocity it was set to.
**Top**
  spread until the first note reaches 0 or 127.

The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. The setting is saved with the composition or the asset. Click outside the slider to close it; its whole stay on screen is one undo step.

## A voice's velocities: Level
`VelocityLevel`

The ↕ at the top marks the level slider. Acts on every note of the voice whose circle button opened this slider: all their velocities move together, up or down, by the same amount the magenta pointer is moved. The rail runs from MIDI velocity 0 at the bottom to 127 at the top, and the pointer stands at the voice's current mean when the slider opens. Press anywhere on the rail and drag, or roll the mouse wheel while the pointer is over the slider, to move it. Every note moves by the same amount, so the voice's shape never changes: the pointer stops when the loudest note reaches 127 or the softest reaches 0. The white triangle beside the rail marks where the pointer stood when the slider opened; a drag that comes near it settles on it, and there every note has the velocity it had at the opening. The border around the slider is in the voice's color.

Shift+Click on further circle buttons adds their voices' sliders to this row, in channel order, and the row keeps itself centered above the shift-clicked circles; Shift+Click on a circle whose slider is up takes that slider back down. While more than one slider is open, the mouse wheel scales ALL the open voices' velocities by one common proportion, and stops them all as soon as any one note reaches 0 or 127 — wheeling back to the starting point restores the exact values from before the wheeling began. Dragging one slider moves ALL the open voices by the same amount, and stops them all in the same way.

The sliders stay until you click somewhere else in the main window; that click closes them all and keeps the values. Shift may be released while they are open.
