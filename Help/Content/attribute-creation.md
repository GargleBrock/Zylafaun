# Creating an Attribute

This bar creates or changes one [attribute](glossary:atom-attribute-zyattribute).
The Glossary entry says what an attribute and its atoms are: click the teal word
to open it. What each control does is on the control's own help card: rest the
pointer on the control.

## To open this bar

- In the Composition Initialization window, for an attribute of the whole composition: press **+** on the caption "Global Composition Attributes", top right of the window.
- In the Composition Initialization window, for an attribute of an [idiom](glossary:idiom-idiom-context-idiom-resource-idiomorigin): press **Add** in the Attributes column of the Idiom/Style Definition bar. This bar's title then reads "Idiom Attribute Create".
- In the Sketch tab: press **Add Asset**, in the lane at the top of the tab.
- In the Palette Creation Studio: pick **New Attribute** in the drop list above the Available list.

## To create an attribute

**1.** Click the attribute's symbol in the symbol list, the second column from
the left of the bar, under "Symbol Search". The symbol shows in the **𝑝 Sememe**
box, in the Attribute column at the left of the bar, under the Name box. To
shorten the list, click the **𝑝 Sememe** box and type the symbol's first
letters there. A symbol is required.

**2.** Type the attribute's name in the **Name** box, top left of the bar. A
name is required, and it should differ from the Sememe.

**3.** Pick **None**, **Attribute**, **Atoms** or **Both** in the **𝜏Δ
Domain(s)** list, at the top of the Attribute column, right of the caption
"Attribute". You may skip this step: the list then stays on None. If you pick
Attribute, pick **Constant** or **Curve** in the **𝜏Δ Shape** list under the
Sememe box. Both gives the atoms their own shapes and the attribute a curve
from 0.0 to 1.0 that scales all their values at once; you draw it in the
Sketch.

**4.** If the attribute has a value of its own: tick **Carries a value**, under
the 𝜏Δ Shape list in the Attribute column. Pick the kind of value in the
**Value type** list under it, and enter the value in the **Value** lane under
that list. A Curve takes a range: int64Range or doubleRange. Under Both the
value is the range 0.0 to 1.0 and cannot be changed. You may skip this step.

**5.** Add the attribute's atoms, one at a time, as "To add an atom" below says.
You may skip this step: an attribute may be its name and its symbol alone.

**6.** Tick **Local**, **Global** or both, at the foot of the Attribute column,
at the left of the bar. Local,
ticked when the bar opens, puts the attribute in this composition. Global puts
it in the system attribute library, kept on this computer for every
composition. The Palette Creation Studio does not show these two boxes: its
**System / Local** button decides there.

**7.** Press **Add attribute to …**, at the foot of the bar, at the right. The
button names the place the attribute goes: Composition, Idiom, Palette or
Library. In the Composition Initialization window the attribute then shows in
the Global Composition Attributes list, or in the idiom's attribute list; in
the Sketch tab and the Palette Creation Studio its button shows on the palette.
The bar is emptied for the next attribute. To add the attribute and close the
bar, press **OK** instead.

## To add an atom

**1.** Click the **Symbol** box under "Atom", the third column from the left of
the bar. The box and the symbol list are framed in blue.

**2.** Click the atom's symbol in the symbol list. The symbol shows in the box.

**3.** If the 𝜏Δ Domain(s) list, at the top of the Attribute column, reads
Atoms or Both: pick **None**, **Constant** or **Curve** in the **𝜏Δ Shape**
list, under the Symbol box.

**4.** If the atom has a value: tick **Carries a value**, under the 𝜏Δ Shape
list. Pick the kind of value in the **Value type** list, and enter the value in
the **Value** lane under that list.

**5.** Press **Add Atom to Attribute**, at the foot of the Atom section. The
atom shows in the list at the right, under "Atoms in this attribute", and the
Atom section is emptied for the next atom.

## To change an atom in the list

**1.** Double-click the atom in the list at the right of the bar. It opens in
the Atom section, whose heading then reads "Edit Atom:" and the atom's symbol.

**2.** Change its value or its time shape. Its symbol cannot be changed.

**3.** Press **Apply Edits** to put the changed atom in its place in the list.
Press **Discard Edits**, beside it, to leave the atom as it was.

## To remove or reorder atoms

**1.** Select the atom, or several atoms, in the list at the right of the bar.

**2.** To remove the selected atoms, press **−** above the list. Nothing is
asked. Ctrl+Z brings them back.

**3.** To move one atom, press **↑** or **↓** above the list. With several
atoms selected the arrows do nothing.

## To change an attribute that already exists

In the Composition Initialization window:

**1.** Click the attribute in the Global Composition Attributes list, top right
of the window. This bar opens holding it, its title reading "Composition
Attributes Edit". If the bar holds work not yet added or applied, a box asks
first what to do with it.

**2.** Change anything in the bar.

**3.** Press **Apply the changes**, at the foot of the bar, at the right. To
apply the changes and close the bar, press **OK** instead. Press **Cancel** to
leave the attribute as it was and close the bar.

While the bar is open for an idiom's attribute, a click in that list opens
nothing.

In the Palette Creation Studio: double-click the attribute's button on the
palette. This bar opens holding the attribute, its title reading "Change
Attribute". Go on from step 2. The name cannot be changed there.

## If the attribute is not added

A message says why, and what was entered stays in the bar:

- No name: type one in the **Name** box.
- No symbol: do step 1 of "To create an attribute".
- A name already in use where the attribute goes: change the name.
- Neither Local nor Global ticked: tick one of them.
- Carries a value ticked in the Attribute column with no value type, no asset picked, or a value not of its type: correct it, or untick the box.
- Domain(s) reads Atoms or Both and no atom has a time shape: double-click an atom in the list and give it one, or set Domain(s) to None.

## To start over, or to leave without adding

- To empty the bar and keep it open, press **Clear**, at the foot of the bar, left of the other buttons there.
- To empty the bar and close it, press **Cancel**, at the foot of the bar, at the right.

When something entered would be lost, both ask first: add the attribute and go
on, discard it and go on, or **Keep It**.

Ctrl+Z takes back the last change to the attribute being entered, and
Ctrl+Shift+Z makes the change again. In a text box the two keys act on the
typing in that box only.

## On a composition already initialized

In the Composition Initialization window this bar cannot be opened: its chevron
is greyed. The composition's attributes show in the Global Composition
Attributes list, to be read.
