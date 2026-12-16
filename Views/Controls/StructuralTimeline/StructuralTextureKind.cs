namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Represents a chant texture class for structural chant design.
/// These define formal structure only (ordering, proportional duration, adjacency),
/// not pitch, mode, text, neumes, rhythm, or performance interpretation.
/// </summary>
/// <remarks>
/// OBSOLETE: This enum is deprecated in favor of the phrase-architecture model.
/// Use <see cref="PhraseComponentKind"/> for structural positions (Initium, Tuba, Flexa, Mediatio, Differentia)
/// and <see cref="TextureState"/> for information density (Recitative, SemiOrnate, Ornate).
/// This enum is retained for backward compatibility with existing timeline data.
/// </remarks>
[Obsolete("Use PhraseComponentKind for structural positions and TextureState for texture density. This enum is retained for backward compatibility.")]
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
