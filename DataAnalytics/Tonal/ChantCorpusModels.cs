using System.Runtime.InteropServices;

namespace Zylafaun.DataAnalytics.Tonal;

/// <summary>
/// A 4-byte optimized structural representation of a single chant note.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ChantNote
{
    /// <summary>
    /// The absolute diatonic pitch index (0 = a, 1 = b, etc.).
    /// Can be negative for sub-gamma notes (e.g., -2 = gamma ut).
    /// </summary>
    public readonly sbyte Pitch;

    /// <summary>
    /// The scale degree relative to the mode final (1-based, 1..8 range usually).
    /// 0 or negative values might indicate notes below the final.
    /// </summary>
    public readonly sbyte Degree;

    /// <summary>
    /// Attribute flags (Accent, Grouping, Cadence, etc.).
    /// </summary>
    public readonly ChantNoteFlags Flags;

    public ChantNote(sbyte pitch, sbyte degree, ChantNoteFlags flags)
    {
        Pitch = pitch;
        Degree = degree;
        Flags = flags;
    }

    public override string ToString() => $"P:{Pitch} D:{Degree} F:{Flags}";
}

/// <summary>
/// Bit-packed flags for chant analysis attributes.
/// Fits in 2 bytes (ushort).
/// </summary>
[Flags]
public enum ChantNoteFlags : ushort
{
    None = 0,

    // --- Structural Boundaries (4 bits) ---
    StartOfNeume    = 1 << 0,
    StartOfSyllable = 1 << 1,
    StartOfWord     = 1 << 2,
    StartOfPhrase   = 1 << 3,

    // --- Accentuation (3 bits) ---
    AccentWord      = 1 << 4, // Tonic accent of a word
    AccentPhrase    = 1 << 5, // Important phrase accent
    AccentMelodic   = 1 << 6, // Melodic peak/accent

    // --- Cadence Points (3 bits) ---
    CadenceFinal    = 1 << 7, // Final note of the chant
    CadenceConfinal = 1 << 8, // Medial cadence (phrase end)
    CadenceInternal = 1 << 9, // Minor subdivision end

    // --- Neume/Performance Attributes (3 bits) ---
    Liquescent      = 1 << 10, // Liquescent note (upper/lower case distinction)
    Quilisma        = 1 << 11, // Quilisma note (wavy)
    Oriscus         = 1 << 12, // Oriscus

    // --- Analysis Markers (3 bits) ---
    MelodyPeak      = 1 << 13, // Highest pitch in local contour
    MelodyValley    = 1 << 14, // Lowest pitch in local contour
    CadenceTenor    = 1 << 15, // Imperfect cadence: note lands on the modal tenor/dominant
}

/// <summary>
/// A lightweight flyweight view into the monolithic corpus array.
/// Represents a single chant melody.
/// </summary>
public readonly record struct ChantMelodyRef
{
    /// <summary>
    /// Index into the global Corpus.Notes array where this melody starts.
    /// </summary>
    public readonly int Offset;

    /// <summary>
    /// Number of notes in this melody.
    /// </summary>
    public readonly int Length;

    /// <summary>
    /// The unique identifier of the chant (e.g., "001216m1").
    /// </summary>
    public readonly string Id;

    /// <summary>
    /// The mode of the chant (1-8).
    /// </summary>
    public readonly int Mode;

    /// <summary>
    /// The genre of the chant from the Cantus corpus (e.g., "a" for antiphon,
    /// "R" for responsory, "H" for hymn). Empty when unknown.
    /// </summary>
    public readonly string Genre;

    public ChantMelodyRef(int offset, int length, string id, int mode, string genre = "")
    {
        Offset = offset;
        Length = length;
        Id = id;
        Mode = mode;
        Genre = genre ?? "";
    }
}
