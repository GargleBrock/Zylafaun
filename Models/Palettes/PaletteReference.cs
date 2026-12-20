using System;

namespace Zylafaun.Models.Palettes
{
    /// <summary>
    /// Which of the two asset trees an object lives in (ruling D252 points 4 and 5).
    /// A palette itself carries a scope, and so does every reference on it.
    /// </summary>
    public enum PaletteScope
    {
        /// <summary>The System Assets tree — outlives any one composition.</summary>
        System,

        /// <summary>The Composition Assets tree — belongs to the open composition.</summary>
        Local
    }

    /// <summary>
    /// The whole content of ONE palette button: a reference to the ATTRIBUTE it stands
    /// for, and nothing else (ruling D252 point 3, as the sixteenth amendment changed it,
    /// his words 2026-12-13: "palettes hold attributes only, assets added to palettes are
    /// first converted into attributes"). There is no way to write an asset here: an asset
    /// put on a palette is first made into an attribute that holds a copy of it
    /// (<c>AssetAttributes</c>), and the button refers to that attribute. No copy of the
    /// attribute is kept here; putting a System attribute on a local palette copies the
    /// LINK (D252 point 5).
    /// <para>
    /// The button's look is not here either (D252 point 10): it is made from the
    /// attribute — its name on a plate, or, for an attribute that holds a rhythm or a
    /// rhythmic cell, the notation of what it holds. The palette demands only the
    /// physical specification (one height for all its buttons, any width).
    /// </para>
    /// </summary>
    public sealed class PaletteReference : IEquatable<PaletteReference>
    {
        /// <summary>
        /// Where the attribute lives: System, the system attribute library; Local, the
        /// open composition.
        /// </summary>
        public PaletteScope Scope { get; set; } = PaletteScope.System;

        /// <summary>
        /// The attribute's Name, which is its identity. Resolution happens when the
        /// palette is shown; nothing here caches what was found.
        /// </summary>
        public string TargetId { get; set; } = "";

        /// <summary>True when the attribute is named.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsComplete => TargetId.Length > 0;

        /// <summary>
        /// Whether the user added this button to a User Extensible System palette,
        /// rather than its being one of the palette's own entries (D252 fourteenth
        /// amendment, his words 2026-12-03: "The remove button should be disabled when
        /// a system palette is loaded and a system palette button is selected. It
        /// should be enabled for user system extension palette buttons that have been
        /// added by the user."). False — the default, and what every button saved
        /// before that day reads — means one of the palette's own entries, which can
        /// never be removed from a saved System palette; true means the user may
        /// remove it again. Stored with the palette, written only when true. A Local
        /// palette does not read it: any of its buttons can be removed. Not part of
        /// the button's identity (<see cref="Equals(PaletteReference?)"/>).
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore(
            Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool AddedByUser { get; set; }

        public PaletteReference Clone() => new()
        {
            Scope = Scope,
            TargetId = TargetId,
            AddedByUser = AddedByUser,
        };

        /// <summary>
        /// Value equality over the two fields that name the attribute — two buttons
        /// referring to the same attribute in the same tree are the same button, which
        /// is what keeps a palette from taking a duplicate. Who added the button
        /// (<see cref="AddedByUser"/>) is not part of it.
        /// </summary>
        public bool Equals(PaletteReference? other) =>
            other is not null
            && Scope == other.Scope
            && string.Equals(TargetId, other.TargetId, StringComparison.Ordinal);

        /// <summary>
        /// Whether both name one attribute of one tree, the letter case of the name left
        /// aside, as the trees themselves look a name up.
        /// </summary>
        public bool NamesSameAttributeAs(PaletteReference other)
        {
            ArgumentNullException.ThrowIfNull(other);
            return Scope == other.Scope && string.Equals(TargetId, other.TargetId, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object? obj) => Equals(obj as PaletteReference);

        public override int GetHashCode() => HashCode.Combine(Scope, TargetId);

        public override string ToString() => $"{Scope} attribute: {TargetId}";
    }
}
