using System.Collections.Generic;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The definition behind ONE sketch palette button: the <see cref="ZyAttribute"/>
    /// it carries (a list of atoms plus its fixed properties — name, category
    /// membership, and time shape), built in the AttributeDefinitionControl one atom
    /// at a time. The attribute's fixed time shape supplies the button's glyph; the
    /// button face shows the first atom's name, the atom count, and that glyph.
    /// Dropped on a member's block, a button applies a copy of its whole attribute to
    /// the whole of that member; it never creates a section (D461).
    /// </summary>
    public class PaletteButtonDefinition
    {
        /// <summary>The attribute this button carries.</summary>
        public ZyAttribute Attribute { get; set; } = new();

        /// <summary>Read-only convenience over the carried attribute's atoms.</summary>
        public List<Atom> Atoms => Attribute.Atoms;

        /// <summary>The attribute's own symbol when it has one (D533 first amendment),
        /// otherwise its first atom's, as before.</summary>
        public string FirstAtomName =>
            Attribute.PrimarySymbol != ZySymbol.Undefined ? Attribute.PrimarySymbol.ToString()
            : Atoms.Count > 0 ? Atoms[0].SymbolName : "";

        public int AtomCount => Atoms.Count;

        /// <summary>
        /// The attribute's fixed time shape (a property of the attribute itself,
        /// never an atom), or null when still unset (button creation enforces a
        /// picked shape).
        /// </summary>
        public BasicCurveShape? TimeShape => Attribute.TimeShape;

        /// <summary>
        /// Tooltip text: the carried attribute's own description — its name, its
        /// time shape, then one line per carried atom.
        /// </summary>
        public string Description => Attribute.Description;
    }
}
