# Atom / Attribute

**Kind:** Zylafaun's own term

An attribute is made of six things:

- its **Name**, which is its identity: no two attributes kept in one place have the same name;
- its own **symbol**, called its Sememe (its primary semantic): one symbol of the program's fixed list, the Symbol Search list (Mode, Tempo, Texture Density and the rest). The symbol is required. An attribute may be its name and this symbol alone: the symbol is then its whole meaning;
- its own **value**, which may be absent: one value of a declared value type, of the same types an atom's value may have (below). An attribute whose time shape is carried by both the attribute and its atoms has the range 0.0 to 1.0 as its value, which scales all its atoms' values at once;
- a list of **atoms**, none or many, which modify, parameterize or contextualize that symbol;
- its **Type**: one member of a fixed list (the asset types, Idiomatic for an attribute belonging to an [idiom](glossary:idiom-idiom-context-idiom-resource-idiomorigin), MIDI), or Undefined when it belongs to none;
- its **time shape**, which says how a value runs across the time the attribute is applied to: None, Constant (the value holds the same) or Curve (the value follows a drawn curve). The time shape is carried by the attribute as a whole, by its atoms (each atom with its own), or by both.

The Name, the symbol, the value, the Type and the time shape are fixed properties of the attribute. They are not atoms; only the atoms form the list.

An **atom** is one symbol of that list paired with a value. The value may be absent: an atom with no value means the symbol itself is the message. A value has a declared value type: a whole number, a number with a fractional part, a range of either kind (a low end and a high end), True or False, a symbol, text, or a copied asset. An atom has no name of its own.

An attribute is kept in one of two places, or in both: in the composition it was made for (Local), or in the system attribute library, kept on this computer for every composition (Global).

An attribute added to something is a copy, not a link: changing the copy never changes the attribute it was copied from or other copies, and changing even one value makes it a distinct attribute needing a name of its own.

**In Zylafaun:** Attributes are created and changed in the attribute bar of the Composition Initialization window, of the Sketch tab (its Add Asset button) and of the Palette Creation Studio. They show as buttons on palettes, and in the Sketch they are applied to the composition, a division or a section. The help page "Creating an Attribute" gives the steps.

**Sources:** Zylafaun's own vocabulary
