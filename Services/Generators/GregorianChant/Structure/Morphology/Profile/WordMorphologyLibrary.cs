using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// The measured LIBRARY of the word-morphology profile (D294 eighty-eighth amendment): one
/// row per word kind and scope, holding the tables Phase 2 ruled — the counted fields
/// (note count, entry, exit), the register band (a calibration target, seventy-sixth),
/// the shape tables (<see cref="WordShapeTables"/>) and the kind's stored figures. Shipped
/// with the app as a generated data file under <c>Resources\WordMorphology</c>, one file
/// per VERSION; every shipped version is kept, so a recipe that names its version
/// regenerates exactly. <see cref="Fingerprint"/> is checked whenever a version is read
/// (<see cref="WordMorphologyLibraryStore"/>).
/// </summary>
public sealed record WordMorphologyLibrary
{
    public required int Version { get; init; }

    /// <summary>The SHA-256 of the rows' canonical form (<see cref="WordMorphologyLibraryBuilder.FingerprintOf"/>).</summary>
    public required string Fingerprint { get; init; }

    /// <summary>What the rows were counted from, in plain words.</summary>
    public required string CountedFrom { get; init; }

    public required ImmutableArray<WordMorphologyLibraryRow> Rows { get; init; }

    /// <summary>D294 ninety-seventh amendment (version 5 on): each mode's register tables
    /// (<see cref="WordRegisterTables"/>); empty in the versions before.</summary>
    public ImmutableArray<WordRegisterTables> Register { get; init; } = [];

    /// <summary>What <see cref="Register"/> was counted from, in plain words; null when empty.</summary>
    public string? RegisterCountedFrom { get; init; }

    /// <summary>The SHA-256 of <see cref="Register"/>'s canonical form, checked like
    /// <see cref="Fingerprint"/> (<see cref="WordMorphologyLibraryBuilder.RegisterFingerprintOf"/>);
    /// null when <see cref="Register"/> is empty.</summary>
    public string? RegisterFingerprint { get; init; }

    /// <summary>D462 fourth amendment (version 14 on): the syllable tables (<see cref="WordSyllableTables"/>);
    /// null in the versions before, and when the measurement had no Cantus Database folder.</summary>
    public WordSyllableTables? Syllables { get; init; }

    /// <summary>What <see cref="Syllables"/> was counted from, in plain words; null when absent.</summary>
    public string? SyllablesCountedFrom { get; init; }

    /// <summary>The SHA-256 of <see cref="Syllables"/>' canonical form, checked like <see cref="Fingerprint"/>
    /// (<see cref="WordMorphologyLibraryBuilder.SyllablesFingerprintOf"/>); null when absent.</summary>
    public string? SyllablesFingerprint { get; init; }
}

/// <summary>
/// One row of the library: a word kind in one scope — a mode 1–8, or 0 for all modes
/// pooled (the measurement's "global" row). Every table holds weights: counts of words,
/// notes or moves, except the Amen's, which carry the ISS-247 balancing (sixty-ninth
/// amendment), rescaled so the row's weights sum to its kept units.
/// </summary>
public sealed record WordMorphologyLibraryRow
{
    public required string Kind { get; init; }

    /// <summary>1–8 for one mode; 0 for all modes pooled.</summary>
    public required int Mode { get; init; }

    /// <summary>The row's words — its weight in the blend with a coarser row (thirty words,
    /// seventy-second amendment).</summary>
    public required double Units { get; init; }

    /// <summary>The note the ENTRY table is counted from: "final", "tenor axis", "own landing",
    /// "psalm-tone tenor".</summary>
    public required string EntryAnchor { get; init; }

    /// <summary>The note the EXIT table is counted from: "final", "tenor axis", "antiphon's
    /// opening note".</summary>
    public required string ExitAnchor { get; init; }

    public required ImmutableArray<WeightedCount> NoteCount { get; init; }
    public required ImmutableArray<WeightedCount> Entry { get; init; }
    public required ImmutableArray<WeightedCount> Exit { get; init; }

    /// <summary>Low, middle and upper register band (seventy-sixth amendment: shown and held
    /// by calibration as a target, never drawn).</summary>
    public required ImmutableArray<double> RegisterBand { get; init; }

    public required WordShapeTables Shapes { get; init; }

    /// <summary>The kind's stored figures in this scope, as its measurement lists them;
    /// empty for the kinds that have none. Each 12 notes or fewer (D328).</summary>
    public ImmutableArray<WordMorphologyFigure> Figures { get; init; } = [];

    /// <summary>The note the <see cref="Figures"/> are counted from: "own landing" for the
    /// closing figures, "final" for the differentia endings and the opening figures.</summary>
    public string? FiguresCountedFrom { get; init; }
}

/// <summary>A stored figure: its degrees and its weight.</summary>
public sealed record WordMorphologyFigure(ImmutableArray<int> Degrees, double Weight)
{
    /// <summary>For a user's cell that says its syllables (D462 fifth amendment): what its notes
    /// begin and which syllable carries the accent. Null for every stored figure and for a cell
    /// that does not say; never written to the library's file nor counted in its fingerprint.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public CellSyllables? Syllables { get; init; }
}

/// <summary>
/// A USER'S CELL'S SYLLABLES AS ITS AUTHOR WROTE THEM (D462 fifth amendment, his "yes, 3F"), over
/// the cell's notes as they sound (a repeated note's soundings stay on its syllable):
/// <see cref="Begins"/> holds, for each note, <see cref="NeumeContext.BeginsSyllable"/> for a
/// syllable's first note and <see cref="NeumeContext.InsideSyllable"/> for every other;
/// <see cref="Groups"/> is the number of syllables; <see cref="AccentedGroup"/> is the syllable
/// that carries the word's accent counted from 1, 0 for an accent on a syllable before the cell,
/// null where the cell does not say. The cell's syllables are the last syllables of the word it
/// closes, and its first note begins a syllable.
/// </summary>
public sealed record CellSyllables(ImmutableArray<int> Begins, int Groups, int? AccentedGroup)
{
    /// <summary>The cell's syllables; null for a cell that does not say them, or says them in a
    /// form that cannot be laid (<see cref="Centonization.Syllabic.SyllableCell.SaysItsSyllables"/>).</summary>
    public static CellSyllables? Of(Centonization.Syllabic.SyllableCell cell)
    {
        if (cell is null || !cell.SaysItsSyllables) return null;
        bool repeats = !cell.RepercussionCounts.IsDefaultOrEmpty && cell.RepercussionCounts.Length == cell.FinalRelative.Length;
        var begins = ImmutableArray.CreateBuilder<int>();
        int entry = 0;
        foreach (int size in cell.SyllableGroups)
        {
            for (int k = 0; k < size; k++, entry++)
            {
                int soundings = repeats ? System.Math.Max(1, cell.RepercussionCounts[entry]) : 1;
                for (int r = 0; r < soundings; r++)
                    begins.Add(k == 0 && r == 0 ? NeumeContext.BeginsSyllable : NeumeContext.InsideSyllable);
            }
        }
        return new CellSyllables(begins.ToImmutable(), cell.SyllableGroups.Length, cell.AccentedGroup);
    }
}
