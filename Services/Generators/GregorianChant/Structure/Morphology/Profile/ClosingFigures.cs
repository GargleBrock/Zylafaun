using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// Where a cadence word's CLOSING FIGURE comes from (D294 ninety-third amendment, his "1b"
/// with the switch made a slider): the GREGORIAN figures — the three-note closing figures of
/// the real chants, shipped in the library rows of the three cadence kinds, each weighted by
/// its corpus count (twenty-eighth amendment, D393 second clarification) — or the USER'S
/// CELLS, of any length (twenty-ninth amendment), filed under the cell function the studio
/// already maps the kind to (<c>MelodicSegmentToCellSlot</c>: Mediatio to Mediatio, a
/// Termination to Phrase Final). The slider <see cref="WordKindKnobs.UserCellProbability"/>
/// is the chance that one cadence word draws from the user's cells instead.
/// </summary>
public static class ClosingFigures
{
    /// <summary>The library rows whose words take a closing figure first.</summary>
    public static readonly ImmutableHashSet<string> CadenceRows =
    [
        nameof(MelodicSegmentKind.Mediatio),
        nameof(MelodicSegmentKind.Termination),
        WordProfileRow.InteriorCloseRow,
    ];

    public static bool IsCadenceRow(string rowKind) => CadenceRows.Contains(rowKind);

    /// <summary>The cell function a cadence row's user cells are filed under; null for a row
    /// that takes no closing figure.</summary>
    public static CellFunction? UserCellFunctionOf(string rowKind) => rowKind switch
    {
        nameof(MelodicSegmentKind.Mediatio) => CellFunction.Mediatio,
        nameof(MelodicSegmentKind.Termination) or WordProfileRow.InteriorCloseRow => CellFunction.PhraseFinal,
        _ => null,
    };

    /// <summary>
    /// The user's cells for a cadence row in <paramref name="mode"/>, as figures: the sets of
    /// the user's own (not the built-in system sets, which the Gregorian figures replace on
    /// this path), of the row's cell function and the mode; each cell as it sounds (its
    /// repeat counts expanded), weighted by its set's weight times its own.
    /// </summary>
    public static ImmutableArray<WordMorphologyFigure> UserCellsFor(
        string rowKind, int mode, IEnumerable<FunctionalCellSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        if (UserCellFunctionOf(rowKind) is not CellFunction function) return [];
        return [.. sets
            .Where(s => s is not null && s.Mode == mode && s.Function == function
                && !string.Equals(s.Provenance, "system", StringComparison.OrdinalIgnoreCase))
            .SelectMany(s => s.Cells.Select(c => new WordMorphologyFigure(
                CadenceCellIndexService.SoundingDegreesOf(c), Math.Max(0, s.Weight) * Math.Max(0, c.Weight))
                {
                    // D462 fifth amendment: a cell that says its syllables carries them
                    Syllables = CellSyllables.Of(c),
                }))
            .Where(f => f.Degrees.Length > 0 && f.Weight > 0)];
    }
}
