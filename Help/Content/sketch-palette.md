# Sketch palette lane

The lane across the top of the Sketch window builds the form's timeline. The timeline holds **sections** (the lower-level units) and **divisions** (the major units — each division is a name over an ordered list of sections). The timeline's top level is the composition itself, shown as one rectangle filling the strip. While the sketch holds nothing it reads the composition's title and "empty sketch"; once divisions or sections stand at the top level it reads the title and how many, "Opus 3: three divisions" or "Opus 3: twelve sections". A form picked from Form Templates onto the top level is named between them, "Opus 3: Sonata, five sections"; Clear clears it. A composition never given a title in the Composition Initialization window takes the name its file was given. The rectangle carries the **Create Score** button at its bottom left, divided or not (see Create Score below). Double-click the rectangle to open the composition and see those members laid out across the strip, inside a frame whose control lane at the bottom carries **Create Score** at its left end and **Close** at its right end. That Close, the trail's **Timeline** entry, or a double-click on the strip background, closes back to the rectangle. **The root level is the composition undivided:** a composition always comes up on its single rectangle, and opening one whose sketch holds anything from a file brings the Sketch tab to the front, with the sketch's tree in the Navigator. The add buttons, the Form Templates list and a palette-button drop act on the top level from either view.

A **section may hold sections of its own**, called its **subsections**, and those may hold sections in turn, down to **twelve levels**. A **division does not** hold a division: it holds sections, and nesting belongs to sections alone.

The sketch is part of the composition and is stored in the composition's saved file. With no composition loaded the Sketch window is covered by a notice and cannot be used; loading or creating a composition opens that composition's own sketch.

## Controls, left to right

- **⊝** — the narrow button at the far left, before the **?**. It turns this tab's pop-up explanation cards off: any card showing goes at once, and no control on this tab raises one until it is clicked again. It is the same switch the ⊝ button in a dialog's title bar is, and its reach is this tab alone — the dialogs, the other tabs and the help window keep their own cards. The choice is remembered, so the tab opens the way it was left.
- **?** — this help.
- **Form Templates / Inventio** — chooses which of the two palettes the lane offers. Its label names the palette in use; clicking it changes to the other. The sketch opens in Form Templates. The **Select template** combo stands directly beside this toggle, and the two hand-building buttons come after the pair.
  - **Form Templates** offers ready-made forms; choosing one adds its sections and divisions to the end of the timeline. While no form is selected the combo's closed box reads **Select template** — a prompt shown in the box, not one of the list's entries; after a pick the selection clears and the prompt returns, ready for the next form. Any number of forms may be added this way — choose again to append another, including the same form more than once. Most forms are flat section sequences; **Sonata** arrives as five sections — Introduction, Exposition, Development, Recapitulation, Coda — with Exposition holding P, TR, S, C and Recapitulation holding P′, TR′, S′, C′ as subsections. **Every stock form is built of sections**, so every one of them can go inside a division. The stock forms come first; below a **— Saved forms —** heading come the forms you have saved yourself (see **Save as Form…**). The heading appears only once you have saved one, and picking a heading loads nothing. Because sections and divisions are mutually exclusive at the top level, and every stock form is built of sections, **the whole list grays while divisions stand on the timeline and nothing is selected** — no form's sections can stand beside a division. That is the signal to click the division you want the form to go inside: with a division or a section selected the pick goes into that member; there a section is offered its four stock forms and your saved forms, and any form is grayed that would nest past the twelve-level limit. An empty timeline takes any form. See *Divisions as movements, and filling one with a form*.
  - **Inventio** shows **New Button…** and **+Section**.
  - **The button palette shows in both.** It is the row of black palette buttons just under this lane, where every asset made by **Add Asset** or **New Button…** with **Local** ticked lands; drag an asset button onto the timeline or onto the drop zone under it. While it holds no buttons it takes no height at all. **It is the composition's own palette**: it is saved with the composition, so its buttons are there when the piece is reopened, and another composition has its own. An asset made with **Global** ticked also goes into the system attribute library, kept for every composition; with Global alone it goes there and gets no button here. A button's right-click **Delete** takes it off this palette only.
  - **+Division** shows in **both** palettes while you are at the top level, so adding divisions and putting forms inside them needs no switching.
- **New Button…** (Inventio only) — shows or hides the definition control below, which builds a palette button from a list of atoms. The control's own **OK** adds the built attribute to the palette and hides the control; its **Cancel** discards the entry and hides the control. A button's glyph comes from its attribute's time shape.
- **+Division** and **+Section** — build the timeline by hand, one member at a time, instead of dropping palette buttons on it. **Both aim at the same target a template pick goes into**: the selected member; with nothing selected, the level being shown.
  - **+Division** adds an empty division at the end of the timeline, named "Division"; rename it in the properties panel. The new division **arrives unselected**, so the button stays available and the next click adds another division beside it (a selected division would make the add buttons aim inside it instead). +Section with nothing selected behaves the same way: the new section arrives unselected, so the next click adds a sibling, not a subsection. It shows in **both palettes**, and **only at the top level** — divisions are entered there and nowhere else, since below the top level there are only sections. It is unavailable while a loose section stands at the top level, and **while any member is selected** — with a selection the add buttons aim inside it, and a division goes inside nothing. Click empty strip background to clear the selection first.
  - **+Section** adds an empty section **into the selected division or section** — it lands at the end of what that member already holds, without opening it, and the member stays selected; a selected division gains a section, a selected section a subsection. With nothing selected it adds at the end of the level being shown: inside whatever is open, or at the top level. It shows in **both palettes at every level**, and is unavailable in exactly two places: at the whole timeline **with divisions present and nothing selected** — sections and divisions cannot share the top level, so click the division the section should go into — and where a new section would nest past the twelve levels a sketch may hold.
- **Save as Form…** — saves the timeline as it now stands as a reusable form, which then appears in the Form Templates list on this machine. It asks for a name and an optional description.
- **Add Asset** — opens the **Attribute Create** bar in the middle of the free area under the timeline, holding the control that defines an asset: the same control the Composition Initialization window opens in its Composition Attributes Create bar (see the attribute creation help page). Give the asset a name, a Type (Meters, Cadences, Melodies, Rhythms, Counterpoint Agents, Tunings, Rhythmic Cells, Motifs, Rows, Idée Fixe, Leitmotifs, Idiomatic, or Undefined), a time shape and its atoms; **Add attribute to Palette** puts it on the palette as a button, ready to drop on the timeline. OK, Cancel, the bar's strip, or the button again rolls the bar shut.
- **Palettes** — saved palette datasets. **Not built yet: the button does nothing.** The palette in use is the row of palette buttons under this lane.

**Assets of the level shown.** Under the timeline stands a row of asset buttons: the assets applied to the **whole** of what the timeline is showing, the whole composition at the top, or the whole of the division or section you have opened. While there are none the row reads *Drop a palette button here to apply its asset to the whole of …*. **Double-click an asset button to open the asset.** If it has a curve, its **function lane** opens below the row, and the asset button is framed in teal. The lane always runs the **full width of the timeline**, and the members the timeline shows are marked on its plot by gray vertical lines standing exactly where the blocks meet; they are only markers. A short section is drawn wider than its share of the time (a block is never narrower than its name box and kind list), so the lane's time scale is stretched to match: each member's part of the curve always lies directly under that member's block. Shape the line with the function lane's own gestures (Ctrl+click adds an anchor, drag moves one, right-click a span for Linear or Curve; see the function lanes help page). **Shift+click an anchor** to send it sideways onto the nearest gray line; bring one anchor there from the left and another from the right and the curve **jumps** at that boundary, one height up to it and another from it on. The jump is kept with the asset and seen from both sides: opening the section before the line shows the curve ending at the first height, opening the one after shows it starting at the second. Each finished change is kept as the asset's time shape, and Ctrl+Z in the sketch takes it back. Each lane has a line naming its asset and the level it belongs to, a **Close** button that puts the lane away (the asset stays applied), and a **Remove** button. Double-clicking the asset button again also puts the lane away. An asset with no curve (time shape None or Constant) has no lane: double-clicking its asset button opens its definition. An asset created with no time shape picked starts as a level line at 50%. **An asset whose time shapes are on its atoms** (Domain(s) reads Atoms in its definition) opens **one lane for each atom whose time shape is Curve**, in the atoms' order: each lane's line names the asset, the atom's symbol and the atom's range, for example *Slowing: Tempo [60, 120]*. The bottom of that lane is the range's low end and its top the high end; the values the curve begins and ends on are set by dragging its first and last points. Each lane keeps its own curve, with that atom. Close on any of them puts all of that asset's lanes away.

**Inside an opened member, the enclosing levels' assets follow you down.** Open a division or a section and, after the member's own asset buttons, the row shows, dimmer, an asset button for each asset applied to the whole of the level holding it, then of the level holding that, out to the composition's. Opened, such an asset's lane shows the **stretch of its curve that falls in the member you opened**, widened to the full width of the timeline, with the member's own sectioning marked on it; its line names the asset, its level, and the member whose stretch it shows. Shape that stretch in place with the same gestures: the change is written into that level's curve over that stretch and the curve outside it stays as it was; Ctrl+Z takes it back. Remove on such a lane takes the asset off the whole of its level. A lane you opened stays open as you move between levels, wherever its asset is shown.

- **Clear** (at the right end of the lane; it was named Reset) — removes every section and division from the timeline, leaving the composition's one rectangle. It asks first: **Save & Clear** saves the piece as it stands and then clears (a save that is cancelled or fails clears nothing); **Clear** clears without saving; **Cancel** leaves everything as it is. On an empty timeline it does nothing. Ctrl+Z in the Sketch brings the timeline back. The change lives on the composition and is written when the composition is saved.

**OK and Cancel at the bottom of the Sketch window.** A black lane runs across the very bottom of the Sketch window, with a light gray line across the window just above it. Its **OK** and **Cancel**, at its right end, act on the whole sketch:

- **OK** keeps everything done in the Sketch and makes this the point Cancel goes back to. A voice entry standing open in the voice drawer is kept and closed as Set Values or Keep Edits would; when its check fails (no name, or the lowest pitch above the highest) a message says so and nothing else is done. OK does not save the piece: File > Save does.
- **Cancel** puts the whole sketch back as it stood at the last OK, or, before any OK, when the piece was opened: divisions and sections, their names, lengths and kinds, attributes, staves, and time, key and tempo. It asks first, naming that moment, with **Put it back** and **Keep it**. Ctrl+Z in the Sketch brings back everything it took away. With nothing changed since then, it asks nothing and only closes a voice entry standing open. What it covers is what Ctrl+Z in the Sketch covers: a staff already made in the score stays in the score.

**The templates control shows at every level.** The **Form Templates / Inventio** toggle and the **Select template** combo stay in the lane however deep you open — a form can always be dropped into the composition or a division, and a section at any depth takes the restricted set (its four stock forms plus your saved forms). Where a pick lands, at any level: into the **selected** member if one is selected; otherwise into the **container you have opened**, its new sections appearing in place without the view moving; at the whole timeline with nothing selected, it appends at the top level. A subsection at any depth can therefore be given a form directly — select it, or open it, and pick.

## The lane above the timeline: the way back out

A thin lane above the strip holds the **trail** from the composition to the level you are looking at — **Timeline** (the composition's own rectangle), then the composition by its title once you have opened it, then one entry for each container you have opened, reading left to right:

`Timeline › Untitled › Division Exposition › Section P`

The **last entry is where you are** and is drawn in white; the entries behind it are the way out, and each one takes a click. Clicking an entry closes back to that level in one movement, however many levels down you are — clicking **Timeline** comes all the way out. What you pass over on the way is closed with it, and the level you arrive at is laid out as you were viewing it.

The lane keeps its height whether the trail is one entry or twelve, so opening and closing a container never moves the strip beneath it.

## The timeline

Drag a palette button onto a section's or a division's block to apply its asset to the whole of that member; dropped elsewhere on the strip it applies to the whole of the level shown. A drop never creates a section (see *Assets on a section or a division*). Select a section to edit its properties below the timeline.

**The two lanes around the blocks.** The lane **above** the blocks carries both percentages, in white: each section's or division's **share of the whole**, centered over its own block, and the **cumulative percent at each juncture**, centered on the boundary between one block and the next — 0% at the very start, 100% at the end. The lane **below** the blocks is empty; it holds its place in the layout and nothing is drawn in it. Member names are not in the top lane: a section carries its name in the name box inside it, and a division carries its name on its face.

## What a weight means, and the allotment of time

**The timeline is always full.** Whatever is on the level being shown occupies the whole strip, end to end. Put one member on an empty timeline and it takes the whole of it; add a second of the same weight and each takes half; add a third and each takes a third. The same holds inside anything you open: a division's sections fill the division, a section's subsections fill the section.

**A weight is a share, not a length.** Each member's width is its own weight as a proportion of what the whole level weighs. A member arrives weighing one unit, which is why equal members come out equal.

**What is inside a member never changes that member's allotment.** Putting sections into one division, or subsections into one section, divides *that member's* span among its contents and takes no time from anything else on the timeline. Every member — plain section, section with subsections, division alike — claims its own weight and nothing but you moves it.

**You move an allotment in three ways:**

- **Drag either edge of a member.** The edge follows the pointer and the members BEYOND that edge — to the right of a right edge, to the left of a left edge — are squeezed or released proportionally, in real time, each in proportion to what it had. The members on the other side of the dragged edge do not move at all, and the level's total does not change. The drag stops where the dragged member, or any squeezed member, reaches its minimum width. An end member's outer edge has nothing beyond it to trade with, so it takes no grab — use its other edge.
- **Hold Ctrl and W and turn the wheel** with a member selected. This changes the selected member's weight alone, so raising its share lowers every other member's — both sides — since the level stays full; the others' own weights are untouched, and what changes is what each weight is a share of.
- **The weight slider** in the properties panel below the timeline — the same behavior as the wheel.

**The one thing that can push the line past the strip** is the minimum width a section needs. A section is never drawn narrower than its name row requires, so enough sections on one level will overrun the strip, and then it scrolls.

**How width behaves inside a section.** Changing a weight changes only the width — nothing inside a section is stretched or squeezed. The one part that follows the width is the **name box**, which widens or narrows so that its lane has no gap; the characters in it stay the same size, so a wider box simply holds more of them.

**Magnifying (hold W and turn the mouse wheel).** This magnifies the line, keeping every proportion; nothing inside a section is stretched. Magnifying is **unlimited** — keep turning and the line keeps growing, with the strip scrolling. Turning the other way stops at the point where the line fills the strip exactly, since going below that would leave a gap at the ends.

**Scaling (hold Shift and W and turn the wheel).** This scales the whole strip — blocks, text, and glyphs together — so that a magnified line can be seen all at once. While the line merely fills the strip there is nothing out of sight and nothing to scale down, and the gesture says so in the Inspector rather than pulling the line in from the ends. It is a change of scale, not of weight: nothing about the form itself changes.

**Stretching one section (hold Ctrl and W and turn the wheel).** This moves the **selected** section's right edge, changing that section's weight. It is an edit of the form, not of the view.

**Scrolling (hold Q and turn the wheel).** Moves the strip sideways when its content is wider than it.

**Delete** removes the selected section or division; a deleted division takes its sections with it, and a deleted section takes its subsections and everything below them. Pressed after a click in the voice drawer under the timeline, the Delete key acts there instead: it takes out the voice highlighted in the drawer's list (the drawer has no − button; the Delete key is the way), and the block selected on the timeline stays.

**The timeline's height.** The strip's bottom edge is a handle: drag it down to make the timeline taller, up to make it shorter. Everything below it — the properties panel — moves with it.

**Nothing is written on the strip itself.** There is no hint line on an empty timeline and no information line beneath it: what they said is on this page. The Sketch window's layout does not shift when you switch palettes either — with no palette buttons built, the button palette takes no height at all, and once it holds buttons it stands in both palettes alike.

## Assets on a section or a division

**An asset is not a section or a division.** It is never a member of the form, and dropping one never adds anything to the timeline. It directs and constrains what is built in the section or division it is applied to, and it applies to the **whole** of that member. What a palette button carries is the whole asset: a name, a time shape, a type, and a list of one or more atoms; the atoms are inside it and are not spread across the surface.

Where a drop lands decides which member the asset governs:

- **On a section's or a division's block** — the asset is applied to the whole of that member. The block lights in teal under the pointer while you drag.
- **Anywhere else on the strip** (the composition's own rectangle, an empty container, the space around the blocks), **or on the row under the timeline** — the asset is applied to the whole of the level shown: the composition, or the division or section you have opened.

**A block shows its assets** as small black asset buttons in the band along its bottom, each name truncated with an ellipsis when it does not fit. **Double-click an asset button on a block to open the asset**: the member opens to fill the timeline, and the asset's function lane opens under it (see *Assets of the level shown*, above). An asset with no curve, time shape None or Constant, has no lane; double-clicking it opens its definition instead.

**Right-click an asset button** for **Edit definition…** and **Remove**. Edit definition opens the attribute definition control, the same control palette buttons are built in, filled with that asset: its name, its time shape, and its atoms listed one per row. **Apply the changes** writes what stands there back into the asset on the sketch; closing the window without that button changes nothing. Remove takes the asset off its member, with its curve. Nothing asks for confirmation; each change is reported in the Inspector log, and Ctrl+Z in the sketch takes it back.

## Saving the timeline as a form

Whether a timeline you have built by hand becomes a reusable form is your decision — nothing is saved on its own. **Save as Form…** is the action; it is inactive while the timeline is empty.

The button asks for:

- **Name** — required. The Save button stays inactive until you have typed one, and pressing Enter in either box does nothing: the labeled button is the only way to save.
- **Description** — optional.

Then:

- A **stock form's name cannot be taken** — those are fixed and cannot be replaced. You are told, and nothing is saved.
- A **saved form's name** can be taken, but you are asked first, with the two outcomes named literally: replace that form, or save under the next free numbered name ("My form 2") and keep both. Dismissing the question saves nothing.

What is saved is the **whole timeline**, never just the division or section that happens to be open: every section and division in order, with their subsections, their weights and their attributes. It is a copy — going on editing the timeline afterwards does not change the saved form, and loading that form later drops a fresh copy into the timeline.

Saved forms live on this machine, in a form library beside the other app-wide libraries, so they are offered in every composition. They are not part of any composition's saved file.

## Divisions

- A division renders as one rectangle: its name, its section count, and a thin inner frame line marking it as holding sections. **It has its own allotment**, like every other member — the sections you put into it divide that allotment and never change it, and only you move it, by dragging its right edge, by Ctrl+W, or with the weight slider. (Before this it took whatever its sections added up to, so putting a section into one division quietly took time from every other member of the timeline.)
- **Double-click a division to open it.** Its rectangle first widens out — without stretching anything inside it — until it fills the strip; then its sections appear, their widths proportionately widened so that they fill the division. The rest of the timeline is hidden while it is open.
  - **The widening goes out from both ends at once.** The left edge travels to the strip's left side while the right edge travels to its right side, and the two arrive together. A division already sitting against one side has nothing to travel on that side, so that edge stays where it is. How long the move takes follows the **greater** of the two distances at a fixed speed, so a short move is not made to crawl and a long one does not race. The movement starts at full speed the moment it begins and slows only as it arrives (closing moves the same way). From the first instant of the move, the whole old strip — the widening block and the blocks beside it — fades out while the opened strip (the member's contents, or its empty outline) fades in beneath it, so the widening and the dissolve into the contents take one interval, not two. All editing works inside: select, resize, reorder, palette drops (a drop inside an opened division puts the new section into the division). Percentages shown inside are relative to the division.
- **An open division is a frame around everything the timeline is showing** — it does not stand beside the strip as a separate block. A division with more sections than fit runs past the strip's right-hand side and the strip scrolls; the frame stays over the part being shown rather than travelling off with the sections.
- **The division's control lane** rides between the bottoms of its sections and the bottom of that frame. It carries the **Create Score** button at its left end and the **Close** button at its right end; what is open is named in the trail above the strip, not in the lane. The lane stays on the visible strip as you scroll, so **both buttons are always in reach**.
- **Create Score** creates the score for the **whole composition**, whichever level the strip is showing. It first checks that the composition has a voice (Add/Edit Channels) and, when it has none, says so and writes nothing. It **adds no bar and takes none away**: every section holding no sections of its own already holds at least one bar of the score (see Sections and their bars below). Bars are added in the piano roll, with a right-click on the bar numbers. When some voices have bars with nothing written in them, it then asks what fills those bars: **Rests** (one rest the length of the bar in each empty bar of each voice) or **Artifacts** (the grey placeholders of unwritten time, kept as they are). A bar already holding a note, a chord or a rest is never touched. The time signature, key and initial tempo set for the composition are written over the whole score, and those a division or a section sets for itself over its own bars, from its first bar; bars that hold music ask Erase, Push or Re-bar before taking a new time signature. Cancel in any window and nothing is written. Undo in the piano roll takes the whole write back.
- **Closing:** that Close button; a double-click on empty strip background also closes. **The division contracts back** — its rectangle travels in from filling the strip to its own place, both edges together, over the same time the widening took, while the rest of the timeline fades up around it. It does not jump. **Closing returns the timeline to exactly how it was being viewed before the division was double-clicked** — the same zoom, the same scale, the same scroll position, every block back at the same place and the same width. (Where the timeline's content itself has changed instead — a form template appended, sections moved out of the division with Remove & place left/right, Clear, or a different composition loaded — there is no earlier view to return to, and the strip is laid out afresh.)
- Selecting a division shows its properties below the timeline: its name, renamed via **Apply**, and its weight. Delete removes a selected division together with its sections.

An older sketch, saved when a division took its sections' sum, opens with each division holding exactly the proportion it was saved with — that sum, settled once as the division's own. From then on it behaves like any other allotment.

## Sections and their bars

The sketch and the Navigator's tree are one tree, the composition at its root. A **leaf** of the sketch is a section holding no sections of its own, or a division holding none; an undivided composition is its own single leaf. **Every leaf holds at least one bar of the score**, a bar of all channels, and its bars stand together, in the order the sketch shows the leaves. A section's length is the bars it holds; it is typed nowhere.

- **A new section brings its bar with it**: one empty bar, at its place in the score, in the time signature of the bar before it.
- **A section given sections of its own** passes its bars, with their music, to the first of them; each of the others gets one new empty bar.
- **A section moved** — carried to another place, placed in a division or a section, taken out of one — takes its bars and their music with it. A note tied over a bar line that no longer joins the same two bars is untied there.
- **A section deleted** — Delete, Clear, or Ctrl+Z taking back its making — takes its bars away. When any of them holds a note or a chord, a caution box first names the sections and the bars: **Delete them**, or **Cancel**, which puts the sketch back as it was. Bars holding only rests or the grey placeholders go without a question. A division or section left with no sections is a leaf again and gets one new empty bar.
- **Ctrl+Z bringing a deleted section back** brings its own bars back, at its place, with everything in them: notes, rests, key and clef markers, time signatures. A bar made meanwhile for the level left empty goes again, unless notes were written in it. A tie into the section from the bar before it, or out of it into the bar after, was undone when the section was deleted and is not brought back; when there was one, a message box says which. The deleted bars are kept until another composition is opened.
- **Bars added in the piano roll** (a right-click on the bar numbers) belong to the section of the bar right-clicked; its "at the beginning" and "at the end" are that section's.
- **In the piano roll each leaf's first bar line is blue**, with a sky-blue triangle over it in the marker band: the **section start**, a context marker in the master channel naming the section and the members enclosing it. It follows every change here: a section renamed, added, moved or deleted, or a bar added or taken away.

## The drawer under the timeline

One bar always stands under the timeline while a composition is loaded:
**Voice / Surface Channel Creation**. Its drawer holds the channel controls on
the left and, to their right, the time signature, key and initial tempo; a
black lane across its foot holds the channel entry's OK and Cancel. Click the
bar to roll the drawer open or shut; the bar itself stays. **Click a block on
the timeline and the drawer loads that block** — the bar's title names it.
With nothing selected it shows the level the strip has opened, and on the
composition's one rectangle, the composition. A click never rolls the drawer
open or shut. The right-click entries Add/Edit Channels and Time, Key and Tempo
do the same aiming and also roll the drawer open.

## Channels at a division or first-level section

**Click a division, or a section at the first level, and roll open the Voice
/ Surface Channel Creation drawer** (or right-click the block and pick
Add/Edit Channels). The drawer is aimed at that member — the bar's title
names it. Channels defined
there are the composition's staves: each is defined once, in the composition's
channel resource pool, and stands in the score where a member instantiates
it, for the portion of the score that member covers. The drawer's own "?"
explains its controls; subsections never carry the menu, since nothing below
the first section level holds or alters a channel instantiation. Channels are
no longer defined in the Composition Initialization window — this is their
one home.

## Sections inside sections

A section may hold sections of its own. They are its **subsections**, and they may hold sections in turn, down to **twelve levels** of the timeline. (The limit is not a preference: it is what keeps a deeply nested sketch safely inside the depth the composition's file format can write and read back.) Divisions do not nest — only sections do.

**What a parent section's weight means.** A section that holds subsections **keeps its own weight**, and its subsections' weights are **shares inside it**. Changing a subsection's weight therefore changes only how the parent's span is divided; the parent's own claim on the level it sits in does not move, and neither does anything else on that level. Divisions work the same way.

**A parent section is still a section.** Everything a section can carry, it still carries: its name and type, its own weight, and its assets. Its block also states how many subsections it holds. **Its assets stay on it** — an asset applied to a parent applies across all of its subsections, which is the point of applying one there rather than on each subsection in turn.

**Opening a section.** Double-click it. It behaves exactly as a division does — the rectangle widens out from both ends until it fills the strip, then its subsections appear inside it, filling it; the control lane appears at the bottom of the frame carrying Create Score and Close. **A section with no subsections opens too**: that is how subsections are begun, with **+Section** or by dropping a palette button.

**The timeline never disappears.** A container holding nothing — every stock-form section is one until you put something in it — shows a **placeholder block** filling the frame, reading *Add section or Close to cancel*. It stands where the first subsection will stand. **+Section** replaces it with that subsection, and it is not seen in that member again; **Close** comes back out with nothing added. The placeholder takes no input of its own: a palette button still drops into the open container, and a double-click on the strip still closes it.

**Which level you are on.** The trail above the strip names every level from the composition down to the one the strip is showing.

**Closing goes up one level, not all the way out.** Close (or a double-click on empty strip background) returns to the level that holds what you closed — the parent section, if you are inside a nest — laid out exactly as it was being viewed when you opened into it. Closing again goes up another level, and so on back to the whole timeline.

## Divisions as movements, and filling one with a form

A division is a **whole independent piece, or one movement of a larger work**. The pieces in one composition need share nothing but idiom and style. A division exists **only at the top level** — the composition holds divisions, a division holds sections, a section holds subsections — and it is made by hand with **+Division**, never by loading a form.

**A division is filled with a form in three steps, without opening it.** Click **+Division** as many times as you want movements. Then **click one division once to select it** — its outline turns teal. Then pick a form from the Form Templates list: that form goes **into the selected division** instead of being appended beside it. Both **+Division** and the form list are in the palette lane together, so none of this needs the palette toggle, and you never open the division to fill it. With nothing selected the pick appends at the top level exactly as it always has.

**A section takes a form the same way — but only four of the stock forms.** Select a section at the whole timeline and pick a form: its sections go in as that section's **subsections**. The section keeps its own weight, as it always does — what goes inside divides that section's span and takes nothing from anything else. Of the stock forms, a section takes **Binary, Rounded Binary, Bar Form and Strophic only** — Ternary, Rondo, Arch and Sonata are grayed while a section is selected, with a tooltip saying so, and remain available at the top level and inside a division. **Every form you have saved yourself goes into a section**, whatever it holds.

**A form ADDS to what is already there; it never replaces it.** A form is a group of sections, so putting one into a division or a section that already holds sections leaves those alone and adds the form's sections **after** them. This is how a division or a section is built up out of more than one form.

**Every form can go into a division, Sonata included.** Every stock form is built of sections, so nothing is refused a division on account of what it is made of. Fill a division with Sonata and that division holds its five sections — Introduction, Exposition, Development, Recapitulation, Coda — with Exposition holding P, TR, S, C and Recapitulation holding P′, TR′, S′, C′ as subsections. A Sonata is therefore either a **whole composition**, its five sections standing at the top level, or **one movement of a larger work**, the same five sitting inside a division — according to where you put it.

Introduction, Development and Coda arrive holding nothing. **That is not a claim that they have no inner parts.** What those parts are depends on the particular piece, so they are added as it is worked out — open the section and use **+Section**. The same is true of every plain section in every stock form.

**A form you saved yourself may be built of divisions** — save a timeline of divisions and it is. Such a form still goes into a division: each of its divisions arrives **re-expressed as a section holding its own sections as subsections**, since there is no division inside a division. Its proportions do not change, because a division's sections are shares within it exactly as a parent section's subsections are shares within the parent.

**Where this can be reached from: everywhere.** The Form Templates list shows at every level, and a pick goes into the selected member — or, with nothing selected, into the container you have opened. A subsection at any depth can be given a form.

**The two refusals.** A **section** takes only four of the stock forms — Binary, Rounded Binary, Bar Form and Strophic — so Ternary, Rondo, Arch and Sonata are grayed while a section is selected; saved forms are not refused this way. And a sketch holds twelve levels of sections, which is what keeps it saveable, so a form that nests so deeply that going inside the selected member would pass that is grayed too. Each refusal's tooltip says which it is. No stock form comes near the depth limit.

A four-movement work is therefore four empty divisions at the top level, each filled with a form.

## The sketch as a tree in the Navigator

The timeline's nested members are a composition tree, and the **3D Navigator** shows them as one. The first time a composition's sketch holds anything, the Navigator opens on it; from then on the tree is rebuilt as you build the sketch, without the camera being re-framed, so the tree grows under your eye.

- **One node per member**, in the order the timeline holds them: the whole sketch is the root, a top-level member is a child of the root, a division's sections are its children, and a section's subsections are its children in turn.
- The nodes are **sheaf nodes** — the same kind of node the composer's own form-tree is built from.
- **Each node's span is the member's share**, exactly as the strip lays it out: a member weighing three against one takes three quarters of what holds it. The span is a proportion and not a duration — the sketch sets no durations, and nothing reads these as time.
- An **unnamed member** is shown by what it is: a section with no name reads *Section*, or its type when one has been chosen, and an unnamed division reads *Division*.

Closing the Navigator, or moving it to another tree, leaves it closed — the sketch's tree is up to date whenever you come back to it.

**The tree follows where you are.** As you move through the sketch, the node standing for the member you are on lights up:

- **Select a member** on the timeline and its node takes the highlight.
- **Open a division or a section** and the node for what you have opened takes it instead, since that is where you now stand. The containers you opened to get there are marked as well, so the way in is shown along with the place.
- At the **whole timeline with nothing selected**, nothing is lit.

**The camera does not move for this.** The highlight reports where you are; it does not turn the view toward it. Where you have aimed the Navigator is yours, and it stays where you put it however much you move about the sketch. The highlight only appears while the Navigator is showing the sketch's own tree — with another tree in front, moving through the sketch disturbs nothing.

### Going the other way: clicking a node moves the timeline

A **single left click on a node** of the sketch's tree sends the timeline to that member, in two movements:

1. The timeline **stands at that member's own level**, however deep it is — every member standing beside it is on the strip, and the one you clicked is highlighted, exactly as though you had clicked it there.
2. As soon as that level has been drawn — there is no pause — that member **opens**: its block widens out from both ends until it fills the strip, and its own contents appear inside it. This is the same movement a double-click on the strip makes.

Some details of it:

- **The Sketch tab comes forward** if you were looking at another tab. The keyboard stays with the Navigator, so you can click one node after another without going back to it each time.
- **A member holding nothing opens too**, onto an empty level with **+Section** available — which is how its contents are begun.
- **The root node** — the whole sketch — puts the timeline back to its top level with nothing highlighted.
- **A member at the twelfth level** cannot be opened, because sections nest twelve deep. Its level is shown and it stays highlighted there.
- **Clicking a second node during the half-second wait** cancels the first: the last click decides where the timeline ends up.
- **Closing back out** of a level reached this way returns, level by level, to the view you were looking at when you clicked.
- Nothing here **edits the sketch**. It changes only which level the strip is showing and what is highlighted on it.
- The click moves the timeline only while the Navigator is showing **the sketch's own tree**. With a chant tree or another tree in front, clicking its nodes leaves the sketch alone.

## Taking an edit back: Ctrl+Z and Ctrl+Shift+Z

**Ctrl+Z** takes the most recent edit back; **Ctrl+Shift+Z** re-applies what was taken back. The keys act while the keyboard is in the Sketch tab, and a click on anything in the tab puts it there. Inside an attribute editor (Add Asset, the Asset Create bar) the keys belong to that editor instead: they take back, and bring forward, the last change to the attribute being entered there.

- **One gesture is one entry.** A drag on a member's edge, a run of weight-wheel ticks, or a typed label counts as one edit however many steps it took, so one Ctrl+Z takes back the whole gesture.
- **Everything the timeline edits is covered**: adding and deleting sections and divisions, weights, labels and kinds, grouping and ungrouping, reordering, carrying a section out, appending a form template, Clear, Cancel at the bottom of the window, and placing, moving, resizing or deleting lane attributes.
- **The channel drawer is covered too**: defining a channel, removing an instantiation (the Delete key), reordering (↑/↓), and the values committed in the initialization bar all undo and redo. One thing stays: a staff already drawn into the score from an undone definition remains there, because nothing in the program removes a score channel yet. Undoing takes back the definition and where it was instantiated; the drawn staff waits for that machinery.
- **An undo drops the selection.** The members come back as fresh objects; nothing is highlighted afterward. The level you were standing at stays open, as far as the restored structure still holds it.
- **The history belongs to this surface.** Ctrl+Z here never takes back a piano-roll note edit, and the piano roll's keys never touch the sketch. Binding a different composition empties the history.
- **The palette buttons are covered**: a button added by Add Asset, and a button deleted, both undo and redo. An attribute that was also added to the Global library stays in that library.
- **In a text box**, Ctrl+Z first takes back the typing in that box. When the box has no typing of its own to take back, Ctrl+Z takes back the most recent sketch edit; Ctrl+Shift+Z follows the same rule. A click on the timeline, or on the lanes under it, moves the keyboard out of the box, so the next Ctrl+Z is the sketch's.
- Navigation — opening a container, closing one, scrolling, zooming — is not an edit and is never what Ctrl+Z takes back.

An undo, a redo, and a press with nothing left to take back each write one line to the Inspector log.

## Taking a section out of what holds it

A section inside a division, or inside a parent section, can be **carried out of it** and put down in the level that holds it.

**Shift-press the section and move the pointer.** A semi-transparent copy of it lifts off and travels with the pointer along the line, and the block it came from stays behind, faded, so the line keeps its shape while you decide. The timeline steps back one level as the carry begins, so what you are putting it into — the level holding its division or its parent section — is what you are looking at.

**Where it may go opens up.** Everywhere along that line where the section may be put down, the two sides slide apart and a bar in the highlight colour marks the place. Let go over one and the section goes there: out of the container it was in, into the level you are looking at. A **division** left with nothing in it is removed by the move; a **section** emptied of its subsections stays, since it is still a section with its own weight and attributes.

**Nothing is moved until you let go.** Letting go anywhere but a landing place, or pressing Escape, puts the timeline back exactly as it stood, with the section still where it was.

Started on a section at the whole timeline's own level, where there is no container to leave, the same gesture moves the section within that level.

**Shift-press without moving still opens the grouping menu** below — the two gestures are told apart by whether the pointer moves.

## Grouping sections (Inventio mode)

- Click a section, then **shift-click** another: the contiguous run of sections between them is selected, and the menu opens when you let go. A division inside the span interrupts it — a selected set holds sections only.
- The menu's five items:
  - **Place in division** — (top level) wraps the selected sections in a new division at their position; it arrives named "Division" — rename it in the properties panel (Apply).
  - **Place in section** — wraps the selected sections in a new **section** at their position, which holds them as its subsections. It works at any level, since sections nest. The new section takes the **combined weight** of what it now holds, so nothing on the strip changes width; the sections put inside it keep their own weights, which now read as shares within it. It arrives named "Section" — rename it in the properties panel (Apply). It is unavailable only when wrapping the selection would push it past the twelve-level limit.
  - **Remove & place right** — (inside an opened division or section) moves the selected sections out, to immediately after that container in the level holding it — the whole timeline, or the parent section's level. A **division** emptied this way is removed; a **section** emptied of its subsections stays, since it is still a section with its own weight and attributes. Out of a **division** the move is allowed only within the top level's exclusivity rule: it must take **all** of the division's sections — the emptied division is removed as they land — and no other division may stand on the timeline, since sections and divisions are mutually exclusive at the top level. Out of a **section** there is no such restriction: the sections land among sections.
  - **Remove & place left** — the same, to immediately before it.
  - **Delete** — deletes the selected sections outright, each with whatever it holds.
