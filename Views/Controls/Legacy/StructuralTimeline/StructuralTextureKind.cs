namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Represents a chant texture class for structural composition.
/// These define formal structure only (ordering, proportional duration, adjacency),
/// not pitch, mode, text, neumes, rhythm, or performance interpretation.
/// </summary>
public enum StructuralTextureKind
{
    /// <summary>
    /// Melismatic texture: extended melodic ornamentation on a single syllable.
    /// </summary>
    Melismatic,

    /// <summary>
    /// Neumatic texture: small groups of notes per syllable (typically 2-4).
    /// </summary>
    Neumatic,

    /// <summary>
    /// Syllabic texture: one note per syllable.
    /// </summary>
    Syllabic,

    /// <summary>
    /// Recitative texture: sustained recitation on a single pitch (psalm-tone style).
    /// </summary>
    Recitative,

    /// <summary>
    /// Phrase marker: indicates a single phrase boundary or form section.
    /// </summary>
    Phrase
}
