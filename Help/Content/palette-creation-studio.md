# Palette Creation Studio

Makes palettes. A **palette** is a set of buttons that some other window hosts; each
button stands for one attribute, and dragging a button carries a reference to that
attribute wherever the drop is accepted. A palette holds attributes only: an asset (a
rhythm, a meter, a melody ...) put on one is first made into an attribute that holds a
copy of it.

Opened from **Asset Creation ▸ Palettes**.

## What a palette is

- Its **height and width belong to whatever hosts it**, not to the palette, and are
  given once, when the host puts the palette up. The same palette is narrow in a
  narrow panel and wide in a wide one.
- Every button on one palette has the **same height**, set here. Widths are free:
  each button is as wide as the visual of the thing it stands for.
- The buttons **flow in order**. Each lane takes the buttons that fit in it, and the
  buttons of a lane are **centered** in that lane. Content taller than the host allows
  scrolls behind a dark vertical scroll bar.
- The buttons are **selectable**, on every palette: click, Ctrl+click, Shift+click
  for a run, a click on empty space to clear. A selected button carries a lit
  outline. What a selection is for is the hosting window's business; here it is
  what Remove and the arrows act on.
- The buttons of one kind **stand together**: a new button joins the end of the
  buttons of its kind, and the arrows move a button among the buttons of its kind
  only. A button's kind is read from its attribute's **Sememe**: the symbol group the
  Sememe belongs to (Modes, Meters, Tempo Markings and the rest), or, for a Sememe in
  no group, the Sememe itself, so the Cadence attributes stand together, and so do the
  rhythms (Sememe Rhythm) and the rhythmic cells (Sememe RhythmicCells). Each button's
  **outline is the color of its kind**, the colors picked to
  stand as far apart as they can from one another and from the palette's own
  colors; an attribute with no Sememe has a plain gray outline. The
  outline is two pixels wide; a selected button's white line runs along its outer
  edge, and the kind's color still shows inside it. White is never a kind's color.
- A button holds a **reference** to its attribute, never a copy. Changing the attribute
  changes what the button stands for, on every palette that holds it.
- The **look of a button belongs to its attribute**, not to the palette: an attribute
  shows its name, and one that holds a rhythm or a rhythmic cell shows the notation.

## Rhythms and cells on a palette

A rhythm put on a palette becomes an attribute. Habanera, for example, becomes the
attribute **Habanera**: its Sememe is Rhythm, its one atom is Rhythm with Habanera as
its value, and its Domain(s) is None. A rhythmic cell becomes one whose Sememe is
RhythmicCells. The attribute goes where the **System / Local** button points: the system
attribute library, or the open composition.

- The attribute holds a **copy**. Changing or deleting the rhythm in the Assets panel
  afterwards does not change the attribute or its buttons.
- Put the same rhythm on a palette again, and the attribute it has already is used. If
  the rhythm has been changed since, a message asks: **Update** puts it into the
  attribute as it is now, and every palette holding the attribute shows it so; **Leave
  It As It Was** keeps the older copy.
- If another attribute already has the rhythm's name, the new one takes a number:
  Habanera 2.
- Taking the button off the palette, or Ctrl+Z, leaves the attribute in its library.

## The two trees

A palette is saved either to the **System** assets, where it outlives every
composition, or **Local** to the open composition, where it travels in that
composition's file.

- A **System** palette may hold attributes of the system attribute library only.
- A **Local** palette may hold the composition's own attributes as well as those of the
  system attribute library.

The **System / Local** button chooses which. Local needs a composition open. Switching
a palette that already holds a Local attribute back to System is refused, and the message
names the button in the way.

## Building one

1. Type a **name**. It is the palette's identity in the tree it is saved to.
2. Set the **button height** every button on it will take.
3. Pick an entry in the **Available** drop list, at the right of the window's top
   lane. The window opens on **Library Attribute**, the first entry: the library of
   attributes. It holds the attributes already existing (the system attribute
   library's, and the open composition's when one is open), and every asset — each
   meter, melody, rhythm, rhythmic cell, counterpoint agent, motif, row, idée fixe,
   leitmotif, tuning and idiom — as an attribute whose Sememe is its class (Meter,
   Melody, Rhythm ...). Pick a Sememe in the **Sememes** list to see one class.
   **New Attribute**, under it, opens the attribute editor (next step).
   **Rhythmic Cell** and **Rhythm** list those assets alone. Passing the pointer
   over an Available entry draws that entry's **button visual** in the area to the
   right of the Available list — the button often says more than the row's text — and when the
   pointer leaves the list the area returns to the entry last clicked in either
   list. The preview is drawn enlarged so it can be read; the palette box at the
   bottom of the window is where buttons show at their true size. Either way it is
   a preview only, changing nothing.
   **Library Attribute** lists the attributes by each one's own symbol and that
   symbol's group in the symbol vocabulary (Barlines, Clefs, Meters, Modes and the
   rest, in alphabetic order), then those whose symbol belongs to no symbol group,
   then by name; attributes
   saved before they had a symbol of their own come last. While it is the type
   picked, three lists stand side by side: **Names** (the attributes), **Sememes**
   and **Atoms**, and a **Search** box stands at their right. To find an attribute:
   1. Type part of its name. The Names list shows the names nearest to it; the
      Sememes and Atoms lists show the Sememes and the atom tags nearest to it.
   2. To search by Sememe, type a space and then part of the Sememe. The second
      entry is read against the Sememes only (and their symbol groups: "modes"
      finds Dorian).
   3. To search by atom, type another space and a third entry. It is read against
      the atom tags only: the symbols the atoms hold, and for a rhythm its meter
      (3/4) and its number of bars (2bars). A rhythmic cell has no meter and no
      bars.
   4. Type a question mark in a place that should match anything: "? cadence"
      lists every attribute whose Sememe is Cadence; "? ? 3/4" every rhythm in 3/4;
      "? rhythm 2bars" every rhythm two bars long.
   5. Or click instead of typing on: click a Sememe in the Sememes list, and Names
      lists only the attributes of that Sememe and Atoms only their atom tags. Click
      an atom tag in the Atoms list, and Names lists only the attributes that hold
      it. Click a highlighted tag again to list all once more.
   6. Click a name in the Names list to see what that attribute holds: Sememes shows
      its Sememe, and Atoms its atom tags.
   7. Double-click the name to put the attribute on the palette, or click Add.

   To open an attribute in the attribute editor:
   1. Right-click its name in the Names list.
   2. Click **Open in the Attribute Editor**. The editor opens below the palette with
      the attribute in it.
   3. To change the attribute, make the changes and click **Apply the changes**. To
      leave it as it is, click **Cancel**.

   An asset (a meter, a melody, a rhythm ...) opens the same way, as the attribute it
   would become. Its button reads **Add attribute to Palette**, since no library holds
   it yet.

   To delete an attribute:
   1. Right-click its name in the Names list.
   2. Click **Delete from the System**, or **Delete from the Composition** for one of
      the open composition's own.
   3. A warning box names the attribute and the palettes that lose its button. Click
      **Delete** to delete it, or **Cancel** to keep it. A deletion cannot be undone.

   An asset cannot be deleted here, and its **Delete** is greyed out. An attribute that
   was made from an asset can be: the asset stays, and so does its name in the list.

   To have one of the three lists show only what matches a click:
   1. Click the green check mark above the right end of that list. It becomes a
      white X, and the list is empty.
   2. Click an entry in a list that still has its check mark. The list with the X
      then shows what matches that entry: with the X on Names, click Rhythm in the
      Sememes list, and Names lists the rhythms. Typing in the Search box changes
      nothing in the list with the X.
   3. Click the X to have the list follow the Search box again.

   An entry holds no space, so a tag is typed as the lists write it
   (PhrygianHalfCadence). The nearest come first: what begins with the letters typed
   before what only contains them. More than three entries, or three question
   marks, cannot be searched. An empty box shows every attribute and every tag.
4. **New Attribute** unrolls the attribute editor from the bar just below the
   palette box, above Start a New Palette and Save; the bar has no title until then,
   and carries that name while it is open. The editor's
   submit reads **"Add attribute to Palette"**: the new attribute's button goes on
   the palette above at once, at the end of the buttons of its kind, selected. A
   palette button holds a reference, never a copy, so the attribute itself is
   entered where the **System / Local** button says: on System into the **system
   attribute library**, on Local into the open composition. A name already used
   there is refused, and nothing goes on the palette. OK does the same and rolls
   the bar shut; Cancel discards the entry and rolls it shut, and the bar returns to
   its resting, unlabeled state. An attribute entered either way also appears under
   Library Attribute at once.
5. Highlight entries in the **Available** list — Shift+click picks a run, Ctrl+click
   adds or removes one — and click **Add**. Each joins the palette below at the end
   of the buttons of its kind, or at the end of the palette when its kind is new
   there, in list order, and the last of them is selected there. A rhythm or a rhythmic
   cell is made into an attribute first (see above).
6. Select buttons **in the palette itself**: click one to select it alone, Ctrl+click
   adds or removes one, Shift+click selects the run from the button last clicked to
   this one, and a click on empty space clears the selection. A selected button
   carries a lit outline, and the button last selected draws enlarged in the preview
   area. **Remove** and the two arrow buttons **⭠** (move earlier) and **⭢** (move
   later), in the lane directly above the palette, act on that selection: Remove
   takes off every selected button; the arrows move exactly one, one place in the
   flow order, and it stays selected. On a saved **System** palette opened here,
   the buttons it was saved with are its own entries and can never be removed:
   while one of them is selected, Remove and Remove from Palette are greyed out.
   Buttons put on since it was opened can be removed, and so can buttons the user
   added to it as a User Extensible palette (see below). Pressing on a button and moving drags it
   instead of selecting.
   **Right-click** a button to select it and open its menu: **Remove from Palette**
   takes the selected buttons off, as Remove does; **Open in the Attribute Editor**
   opens its attribute; and a rhythm's button also offers **Show in the Rhythm
   Studio** (the read-only display a right-click opens on any other palette).
   **Double-click** a button to open its attribute in the editor, to be
   changed. The bar then reads
   **Change Attribute** and the submit **Apply the changes**: the changes are written
   into the attribute where it lives, the system attribute library or the open
   composition, and its button is drawn again at once. The
   name cannot be changed there: a palette finds each of its buttons by the
   attribute's name, so a renamed attribute's buttons would vanish from every palette
   holding it. Work already in the editor is asked about before the attribute opens.
   **Ctrl+Z** takes back the last change to the palette being built, one change at
   each press, and **Ctrl+Shift+Z** brings it forward again. They work anywhere in the
   window except in a text box, which takes back its own typing, and in the attribute
   editor, where they take back the last change to the attribute being entered there:
   its Sememe, Domain(s) or Shape, an atom added, an atom's edits applied, atoms
   removed or moved, or Clear. Adding the attribute to the palette ends the editor's
   history. A click on the palette takes the keyboard out of a text box and out of the
   editor. The
   changes taken back: buttons put on, by Add, a double-click or New Attribute;
   buttons taken off, by Remove or Remove from Palette; a button moved by the arrows;
   System / Local; System Fixed / User Extensible; and **Start a New Palette**, which
   comes back whole: name, tree, button height and every button. The button height
   and the name are not taken back (the name box takes back its own typing), nor an
   attribute changed in the editor, which lives in its own tree, nor a saved palette
   deleted in the Palette Selector. Saving the palette, or opening another one
   here, ends the history.
   A button showing a name is as wide as the name, in 12-point text, with six pixels
   between the name and the outline at either side; only a name wider than the
   palette is cut short.
7. **Save** writes the palette to its tree. A name already in use raises a message
   offering **Overwrite** or a return here to type a different name; nothing is
   replaced without that click. Once the palette is written, the window empties for
   the next one, as **Start a New Palette** does; the saved palette reopens from the
   Assets panel.
8. **Start a New Palette** empties the window for a fresh palette. When the window
   holds a palette that is not saved, a warning box asks first: **Discard and Start
   New** empties it, **Keep It** leaves everything as it is. A palette just opened
   and not changed, or one just saved, empties without the question.

The box below the lists is the palette itself, drawn by the same control that would
host it elsewhere, at the size that box gives it.

**Closing the window asks first** when it holds work that closing would lose — a
palette not saved, or an attribute in the editor not yet added or applied:
**Discard and Close**, or **Keep It**. The X, Escape, and the OK and Cancel of the
window's own right-click menu all ask.

**System Fixed / User Extensible** is a two-state button like System / Local beside
it. **A Local palette is always extensible:** while System / Local reads Local, this
button reads User Extensible, is greyed out, and takes no click. **A System palette is
given the choice.** **System Fixed** (the starting state, top edge lit) means the
palette changes only here. **User Extensible** (bottom edge lit) means the user may
add buttons to the palette where it is used — buttons of a kind the palette already
holds, and of no other kind. What the user may remove: from a saved System palette,
only the buttons the user added, never its own entries — here in the studio as well;
from a Local palette, any button. Each button of a System palette is saved with a mark
saying which it is. A palette begun here and saved holds only its own entries. Opened
here again, a User Extensible System palette takes new buttons as buttons the user
added, and they can be removed again after it is saved; on a System Fixed palette,
buttons put on and saved become its own entries. The choice is saved; the way a button
is added to a palette where it is used is not designed yet, so today an extensible
palette behaves like a fixed one outside this window.

## Where saved palettes show, and reopening one

To open a saved palette in the studio:

1. Click **Open a Saved Palette**, at the bottom of the studio. The **Palette
   Selector** opens.
2. Choose the palettes to see with the button at the top of the selector:
   **System Palettes**, or the open composition's palettes (the button then reads the
   composition's title followed by **: Palettes**). After a palette is saved or
   opened, the selector opens on that palette's side.
3. Find the palette under the heading of its kind: Rhythm, Rhythmic Cells, Cadence
   and so on. A palette holding buttons of more than one kind is under **Mixed**.
4. Double-click the palette, or click it once and click **Open**. If the studio
   holds a palette that is not saved, a message asks first.

The palette open in the studio is drawn in teal in the selector and marked **open in
the studio**. **Cancel** closes the selector and opens nothing.

**Deleting a palette.** In the Palette Selector, click the palette once, then
press the **Delete** key on the keyboard. A warning box names the palette and its tree
and says plainly that this cannot be undone; nothing is deleted unless **Delete** is
clicked there. A **System** palette goes from the system palette store at once, for
every composition. A **Local** palette goes from the open composition at once, and
from its file the next time the composition is saved; until then, closing the
composition without saving would bring it back. The attributes its buttons
stood for are not touched. A palette deleted while it is open in the studio stays
there as a palette not saved, so Save would write it again.

A saved palette is also listed in the **Assets** panel under **Palettes**: a System palette
in the **System Assets** pane, a Local palette in the **Composition Assets** pane while
its composition is open. The line under the name says how many buttons the palette
holds, the button height, and whether it is user extensible.

A palette also opens here from either pane of the Assets panel: double-click it, or
highlight it in a pane and click that pane's **Edit** button. The studio opens holding the palette — its name, its tree, its
button height, its extensibility mark and every button — and the saved palette is not
touched until **Save** writes it back. If the studio is already open with a palette
that is not saved, a message asks whether to discard that work or keep it.

**Save** under the opened palette's own name asks before overwriting it, like any
same-name save; a different name makes a second palette and leaves the opened one as
it was. Either way, once the save is written the window empties. A Local palette can
be reopened only while its composition is open.

**Delete** in the System Assets pane removes a System palette from the store after
asking. Deleting a palette touches none of the attributes its buttons stood
for, because a button holds a reference and never a copy.

## What the rhythm and cell buttons show

- A rhythmic cell's button shows its notation with the name under it; a cell with a
  tuplet shows the tuplet's bracket in the name's place.
- A rhythm's button draws the rhythm's time signature and its
  event line, each note in its accent level's color, holding as many of the events as
  fit on the button — a longer rhythm is cut off at the button's edge, the exact
  notation living in the Rhythm Studio. A rhythm that begins on the upbeat (the
  Charleston) opens with its rest, and its last note carries a tie extending right
  and attaching to nothing: the note continues into the next cycle's opening rest. Right-clicking a rhythm's button (on a palette,
  not in the preview area; in this window, through the button's menu) opens the Rhythm Studio displaying that rhythm read-only:
  Play, its loop button and its tempo slider work; every entering and saving control
  is off until that window is closed or opened again for work.

## What is not built yet

- **Nothing composes yet from the rhythm inside an attribute.**
- **The system attribute library is interim.** It is one flat list, ordered and
  searched by symbol and symbol group, as above, not divided into categories. The considered
  library is still to be designed; attributes entered now carry over into it.
- **The Available list itself is provisional.** The drop list segments it, but
  the considered way of choosing what goes on a palette is still to be designed.
