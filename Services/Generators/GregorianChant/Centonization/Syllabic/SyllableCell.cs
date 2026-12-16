using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// A single arbitrary-length pitch-offset variant belonging to a
/// <see cref="FunctionalCellSet"/>. The set carries the slot metadata
/// (mode, function, target role, etc.); a variant only carries the
/// melodic content and a selection weight.
/// </summary>
public sealed class SyllableCell
{
    /// <summary>
    /// Scale-degree offsets, relative to the modal final, that make up this variant.
    /// Length is arbitrary.
    /// </summary>
    public ImmutableArray<int> FinalRelative { get; set; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// Optional pitch names paralleling <see cref="FinalRelative"/>. Either empty
    /// (degrees only) or the same length as <see cref="FinalRelative"/>.
    /// </summary>
    public ImmutableArray<string> PitchSequence { get; set; } = ImmutableArray<string>.Empty;

    /// <summary>
    /// Optional per-note repercussion (strophic) counts paralleling <see cref="FinalRelative"/>.
    /// Either empty (every note sounds once) or the same length as <see cref="FinalRelative"/>;
    /// each value (≥ 1) is how many times that single degree is sounded in succession
    /// (bistropha = 2, tristropha = 3). Lets a cell author an authentic strophicus — e.g. a
    /// Mediatio tenor cell <c>[4,3,4]</c> with counts <c>[2,1,1]</c> realizes <c>A-A-G-A</c> —
    /// without distorting the cell's melodic skeleton.
    /// </summary>
    public ImmutableArray<int> RepercussionCounts { get; set; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// D462 fifth amendment (his "yes, 3F"): the cell's syllables as its author wrote them — how
    /// many of the cell's notes (entries of <see cref="FinalRelative"/>, in order) lie on each
    /// syllable. Empty: the cell says nothing of its syllables and the program lays them. When
    /// given the counts are each 1 or more and sum to the cell's note count, the cell's first note
    /// begins a syllable, and the cell's syllables are the last syllables of the word it closes.
    /// </summary>
    public ImmutableArray<int> SyllableGroups { get; set; } = ImmutableArray<int>.Empty;

    /// <summary>
    /// Which of <see cref="SyllableGroups"/> carries the word's accent, counted from 1; 0 when the
    /// accent lies on a syllable of the word before the cell's first (a cell of one or two
    /// syllables only, a Latin accent lying no farther back than the third-to-last syllable); null
    /// when the cell does not say, and the program draws the accent. Read only with
    /// <see cref="SyllableGroups"/> given.
    /// </summary>
    public int? AccentedGroup { get; set; }

    /// <summary>Whether the cell says its syllables in a form the program can lay
    /// (<see cref="SyllablesFault"/> finds none).</summary>
    public bool SaysItsSyllables
        => !SyllableGroups.IsDefaultOrEmpty && SyllablesFault(FinalRelative, SyllableGroups, AccentedGroup) is null;

    /// <summary>
    /// What is wrong with a cell's syllables as written, in words for its author; null when they
    /// can be laid (no groups given is no fault: the accent is then not read).
    /// </summary>
    public static string? SyllablesFault(ImmutableArray<int> notes, ImmutableArray<int> groups, int? accentedGroup)
    {
        if (groups.IsDefaultOrEmpty)
            return accentedGroup is null ? null : "an accented syllable needs the notes on each syllable.";
        int count = notes.IsDefault ? 0 : notes.Length;
        if (groups.Any(g => g < 1)) return "each syllable holds at least one note.";
        if (groups.Sum() != count)
            return $"the notes on each syllable sum to {groups.Sum()}, and the cell has {count} notes.";
        if (accentedGroup is int a)
        {
            if (a < 0 || a > groups.Length)
                return $"the accented syllable is a number from 0 to {groups.Length}.";
            if (a == 0 && groups.Length > 2)
                return "an accent before the cell (0) needs a cell of one or two syllables.";
        }
        return null;
    }

    /// <summary>
    /// Per-variant selection weight used by the realizer when choosing among the
    /// variants inside a <see cref="FunctionalCellSet"/>. Default <c>1.0</c>; a
    /// value of <c>0.0</c> excludes this variant from random selection. Negative
    /// weights are invalid.
    /// </summary>
    public double Weight { get; set; } = 1.0;

    public SyllableCell Clone()
        => new()
        {
            FinalRelative = FinalRelative,
            PitchSequence = PitchSequence,
            RepercussionCounts = RepercussionCounts,
            SyllableGroups = SyllableGroups,
            AccentedGroup = AccentedGroup,
            Weight = Weight
        };

    /// <summary>
    /// Compact human-readable form, e.g. <c>"[4, 3, 4] w=1"</c>. Used by the editor's
    /// variant list and is also handy in the debugger.
    /// </summary>
    public override string ToString()
    {
        string degrees = FinalRelative.IsDefaultOrEmpty
            ? "[]"
            : $"[{string.Join(", ", FinalRelative)}]";
        string syllables = SyllableGroups.IsDefaultOrEmpty
            ? string.Empty
            : $" syl={string.Join("+", SyllableGroups)}" + (AccentedGroup is int a ? $" acc={a}" : string.Empty);
        return $"{degrees} w={Weight.ToString(System.Globalization.CultureInfo.InvariantCulture)}{syllables}";
    }
}
