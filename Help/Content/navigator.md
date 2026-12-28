# Navigator Help

## Navigator

- **Left Mouse Drag:** Rotate the camera around the selected node (or the root when nothing is selected)
- **Right Mouse Drag:** Move the camera in the X/Y view plane
- **Middle Mouse Drag:** Dolly forward/backward along the view axis (not in the edge-on view, until you rotate it)
- **Mouse Wheel:** Dolly forward/backward along the view axis (not in the edge-on view, until you rotate it)
- **Click on Node:** Select a node (turns bright blue), and send the surface the tree came from to that node — see *Clicking a node moves its surface* below
- **Double-Click on Node:** Select the node and bring it near, in the middle of the view and facing you. The ends of a very long one, such as the Cantus, are out of view. Click empty space to go back. In the edge-on view the node only moves to the middle
- **Right-Click on Node:** Open its menu — see *Right-clicking a node* below
- **Alt+Click on Node:** Select the node and isolate it — see *Isolating a node and what grows from it* below
- **Click on a note's sphere:** Show that note in the Notation window — see *Notes are not shown* below

## Notes are not shown

The Navigator never shows the notes themselves: a note belongs to the surface, which
the tree reaches but does not draw as a node — it has no box and no label. Where an
edge reaches a note of the score, it ends in a small sphere. In a counterpoint tree the
spheres stand above each phrase of a composed voice, one for each of its notes. The
Cantus has none: it is the source of the voices, not a staff of the score.

The spheres are all one size, small enough that no two neighbours touch. On a long piece
seen whole they are very small; move the camera closer to click one.

**Click a note's sphere** to see that note in the score. The Notation window opens if
no Notation is open (one already open, as a window or docked, is brought forward where
it stands); it shows the score being worked on, the one in the Piano Roll; the note is
selected and marked there, the score scrolls to show it with every staff of its line, and
the Notation's cursor moves to it. The Piano Roll's
cursor moves to the note with it, since the Notation's cursor follows the roll's; the
Piano Roll's tab is not brought forward. If the score no longer holds that note — it
was moved or deleted, or another piece is loaded — nothing changes and the Inspector
log says so.

## The Cantus and the voices made from it

In a piece the Counterpoint agent generated, the **Cantus**, in violet, stands directly
on the root. It is the melody the voices were made from. It is shown whether or not it
sounds in the score.

The **sections** the piece was made in stand on the Cantus, numbered from the beginning.
On each section stand the phrases made from it, one for each voice: on Section 4 stand
Soprano 4, Alto 4, Tenor 4 and Bass 4. A voice that is silent through the whole section
has no phrase there. If the Cantus sounds, its staff has phrases there too.

1. **Click a section.** The phrase each voice made from it turns teal.
2. **Click a phrase.** The section it was made from turns teal, and the other voices turn
   faint, so that this voice can be followed through the piece.
3. **Double-click a section.** Its face shows, in notation, the phrase of the Cantus its
   [soggetto](glossary:soggetto) was taken from. The notes of the soggetto are blue. Where
   the soggetto runs on into the next phrase, both phrases are shown.
4. **Double-click a phrase of a voice.** Its face shows, in notation, the notes that voice has
   there in your score. The notes of the soggetto are blue. That voice's other phrases show
   theirs as you move the view to them.
5. **Rest the pointer on the blue notes** to read what they are.
6. **Click the notes** on a face to hear that phrase. Click them again, or click anywhere
   else in the Navigator, to stop it. The ground behind the note that is sounding is teal.
7. **Click empty space** to go back to the whole tree.

The phrase is played in the note values shown, on the sound outputs the piece is played on. A
voice's phrase sounds with that voice, at the piece's tempo where the phrase begins. A phrase
of the Cantus sounds with the voice whose notes lie nearest to it in pitch, at the tempo where
the section begins. If the piece is playing, it stops. While you are recording from a MIDI
keyboard, the phrase is not played.

A voice can state the soggetto more than once in a phrase, and a statement can begin in one
phrase and end in the next. A note that was not written at its planned pitch is black, and so
is every note of a voice that is free, or whose entry was given up. If you change the notes in
your score, the phrase shows them as they are now.

A phrase of the Cantus ends at a rest of a crotchet or longer. A piece composed before 25
December 2026 has no phrases recorded, and its sections show their names only; the phrases of
its voices show their notes. If such a piece was made by applying an agent to a passage that
begins after the first bar, the voices' phrases show their names only.

A staff that already stood in your score, and that the agent worked around, has a node of
its own on the root beside the Cantus, since it was not made from the Cantus.

A piece saved before 23 December 2026 keeps the tree it was saved with, with a long bar
for each voice.

## Isolating a node and what grows from it

Hold **Alt** and click a node: it is selected, and it and every node above it — its
children, their children, on up to the surface — stay as they are, while the rest of
the tree turns faint: boxes, connectors and labels alike. The faint nodes take no
clicks. A click, right-click or double-click on one reaches whatever stands behind it,
or nothing; the pointer does not light them, and the arrow keys pass over them.

- **Alt+Click another solid node:** that node is isolated instead.
- **Alt+Click the isolated node again, empty space, or a faint node:** the whole tree
  comes back. The selection stays as it was.
- **Escape**, while the Navigator has the keyboard, brings the whole tree back with every
  voice at full strength and labelled: it ends the isolation and clears the selection,
  since a selected node also fades the other voices (see the Transp slider).
- **The Perspective button (⌖)**, which turns the view to face the tree, does the same
  before it turns the view. **Recenter & Face View** on a node's menu turns the view
  without it, keeping that node's focus.
- Opening another tree in the Navigator also brings the whole tree back.

## W+Click Feature

- **Hold W + Click Node:** Camera flies to face the node directly and expands the tree width so the node's label is readable
- **Animation:** Smooth camera movement (600ms) followed by tree expansion (300ms)
- **Performance Optimized:** Labels only render on final frame for maximum speed

## View Modes

- **Orthographic:** Parallel-projection view from the side showing all trees in a row
- **Perspective:** Perspective view centered on the tree, fit to screen

Clicks, double-clicks and right-clicks do the same in both views. Both views can be rotated around the selected node and moved in the X/Y view plane. The edge-on view (the Orthographic button) has no view-axis dollying. Rotating it changes it to perspective, and the wheel and the middle button then dolly as in any other view; the Orthographic button brings the edge-on view back. There is no zooming — camera moves are always real movements, never a lens change. Dollying forward travels THROUGH the trees and out the far side; the camera does not stop at the selected node.

## Visual Elements

- Normal nodes (gray boxes with labels)
- Notes are not drawn as nodes; the edges that reach them end in small spheres, which can be clicked
- The Cantus and its sections (violet)
- Selected nodes, and the path from a chosen note to the root (bright blue)
- The phrases made from a selected section of the Cantus, or the section a selected phrase was made from (teal)
- Normal edges (gray cylinders connecting parent to child)
- Lateral transform edges (orange - branch changes)
- **The root and its branches:** the root stands two levels below all its branches, with the level between them left empty, so its edges are long enough to see. The Sketch's divisions and sections stand so. In a generated piece the Cantus stands one level above the root, its sections above it, and the voices' phrases above those, each voice at its own depth and each phrase joined to its section by an orange edge. The root, the Cantus and its sections stand under the middle of the voices: of four voices, two are in front of them and two behind. The phrases stand so far above the sections that the lines from a section to its two outermost voices always meet at a right angle, whatever the number of voices; voices set farther apart with the Depth slider also stand higher. Every other lateral branch stands on its parent's level, straight behind or in front of it
- **Opacity:** Nodes from different trees (branch indices) appear semi-transparent when another tree is selected; with Alt+Click, every node outside the isolated node and what grows from it appears faint
- **Labels through faint boxes:** A label behind a faint or semi-transparent box shows through it
- **Edge Thickness:** Scales based on depth, child duration, AND projected node size (edges get smaller when nodes are far from the camera)
- **Labels:** Show node names when available, otherwise hierarchical path (e.g., "0.1.2")
- **Sharp labels:** After the camera moves, the labels are drawn again for its new distance once it has stood still for a quarter of a second
- **Root Node:** Always displays "Composition: [title]"
- **Selection Display:** Selected node name appears in bright blue in the lower-left status bar

## Toolbar Buttons

- **Run Generator:** Executes DeepStructureGenerator on the current composition
- **Reset & Regenerate:** Clears existing structure and generates fresh
- **Transp / Height / Depth Sliders:** Transparency of unfocused trees, vertical distance between levels (not between the sections and the voices' phrases of a generated piece, see above), horizontal distance between trees
- **Orthographic / Perspective:** Switch view projection; each view recalls its own Height/Depth settings
- **Help (?):** Opens this help window

## Clicking a node moves its surface

A single left click both selects the node and sends the surface the tree was built
from to that node. Which surface that is comes from the tree in front:

- The **sketch's tree** moves the Sketch window's timeline: it stands at the clicked
  member's own level, with that member highlighted among the members beside it, and
  then opens that member so it fills the strip. The Sketch tab comes forward if you
  were looking at another one, and the keyboard stays here so you can go on clicking
  nodes. The Sketch window's own help page says what each part of that does.
- A **chant tree** reveals and selects the matching node in the Diatonic Modal
  Monophony Studio's structural timeline, drilling it to that node's level.
- A **Byzantine chant's tree** chooses the clicked formula in the Byzantine Chant Studio,
  or scrolls to the clicked phrase. When the Piano Roll shows that saved chant, its
  cursor goes to the node's first note.
- Any **other tree** moves nothing in the window it was made in.

When the tree belongs to the piece or chant in the Piano Roll, the Notation tints the
part of the score the node covers — see *The part of the score a tree node covers* on the
Notation's help page.

Nothing about this edits anything. It moves a surface to a place and highlights it.

## Right-clicking a node

**Contents** is the first entry on every node's menu. Point at it and its list shows
what the node holds: its name and role, the voice it belongs to, how many levels above
the root it stands, and the number of branches that grow from it. On a composed piece:

- The **root** also shows the piece's mode and its final.
- The **Cantus** shows the voices made from it, each with its range and its place among
  them; the order they were composed in; the preferences for the top voice, the inner
  voices and the bottom voice; and the plan. A planned note of a close can lie outside its
  voice's range. A note length at 3 has three times its usual weight in those voices, one
  at 0.5 half. A move is the interval from one note to the next: the lowest price is the
  most preferred.
- A **section** of the Cantus shows which phrase of the Cantus its soggetto comes from,
  which of that phrase's notes the soggetto is, and the tone the section closes on.
- A **phrase** of a voice shows which section it was made from, where the voice enters with
  the soggetto, and its part in the close. A voice that began the soggetto in its phrase
  before goes on with it here, and the line names that phrase. A phrase with none of the
  soggetto in its notes is free. Where a planned entry was given up, or some of its planned
  notes are not at their planned pitch, the line says so; where not all of the close's
  planned notes were written at their planned pitch, its line says how many were.

None of this changes anything.

On a composition's own generative tree, composed or opened from its file, the
Generate/Regenerate entries are not offered, since no generator stands behind it. On a
Byzantine chant's tree neither they nor the Delete entries are offered: change the chant
in the Byzantine Chant Studio.

**Following the cursor on a composed piece.** On a composition's own generative tree
the highlighted leaf is found by time and voice. Selecting a note in the Piano Roll —
by a click, or by letting the cursor go on it — highlights the leaf that holds the
note's start, in the branch of that note's voice. During playback, with the piano
roll's tree-link button on, the highlight moves leaf to leaf in the voice last chosen.
The view is not moved.

The leaf and every node from it to the root, with the lines joining them, stand in
bright blue. A click in the Navigator ends the path.

**Each voice is named after its staff** (Soprano, Alto, Tenor, Bass, or the staff's own
name in your score), and each of its phrases has that name and its section's number. The
Cantus's Contents say what each voice is: a free voice, or the Cantus where it sounds.

Right-clicking any node opens its menu: the three **Generate/Regenerate** entries
(entire subtree, missing branches only, or the immediate children), **Recenter &
Face View**, the two branch-focus entries when the structure has lateral branches,
and **Delete** / **Delete All Children**. The root node cannot be deleted.

**The two Delete entries act on the surface the tree came from.** On the **sketch's
tree**, Delete removes that member — division, section, subsection — with everything
under it, and Delete All Children empties it but keeps it; on the root node, Delete All
Children clears the whole timeline, the same result as the sketch's Reset button. The
deletion is an ordinary sketch edit: one Ctrl+Z in the Sketch tab brings the structure
back, and the Sketch tab comes forward so you see the result. On a **chant tree** the
entries run in the Diatonic Modal Monophony Studio as before, and ask for it to be open.
The Generate/Regenerate entries belong to the chant machinery only — on the sketch's
tree they do nothing, since the sketch has no generator behind it.

**Initializing Values** sits at the top of the menu on the **root node only**, and
opens the Composition Initialization window on the composition being shown, loaded
with what it currently holds. The root is the composition itself, which is why the
entry is there and nowhere else; the nodes above it are the structure built on it.
This is the way back into that window once it has been closed.

The window opens **fixed**: it shows what the composition was initialized with and
takes no edits, because so much of what has been built since stands on those values
that changing one would be close to starting over. The composition's approximate
length is the one exception and stays editable, being a target with a tolerance
rather than a settled fact. Nothing here works out what changing a value would cost,
so until something can, the change is disallowed rather than risked.
