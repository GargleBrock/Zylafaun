using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Built-in (system, <c>M*</c>-prefixed) <see cref="FunctionalCellSet"/> seed data.
/// Each set carries the slot metadata; the two original 3-note and 2-note ridges
/// from the legacy data are preserved here as two variants per set.
/// </summary>
public static class BuiltInFunctionalCellSets
{
    public static ImmutableArray<FunctionalCellSet> FinalResolutionCellSets { get; } = ImmutableArray.Create(
        Set("M1_Mediatio_Final_Cells",        1, "D", CellFunction.Mediatio,    CellTargetRole.Tenor,     "A", 4, [4, 3, 4], ["A", "G", "A"], [3, 4], ["G", "A"]),
        Set("M2_Mediatio_Final_Cells",        2, "D", CellFunction.Mediatio,    CellTargetRole.Tenor,     "F", 2, [2, 3, 2], ["F", "G", "F"], [3, 2], ["G", "F"]),
        Set("M3_Mediatio_Final_Cells",        3, "E", CellFunction.Mediatio,    CellTargetRole.Tenor,     "C", 5, [5, 4, 5], ["C", "B", "C"], [4, 5], ["B", "C"]),
        Set("M4_Mediatio_Final_Cells",        4, "E", CellFunction.Mediatio,    CellTargetRole.Tenor,     "A", 3, [3, 4, 3], ["A", "B", "A"], [4, 3], ["B", "A"]),
        Set("M5_Mediatio_Final_Cells",        5, "F", CellFunction.Mediatio,    CellTargetRole.Tenor,     "C", 4, [4, 5, 4], ["C", "D", "C"], [5, 4], ["D", "C"]),
        Set("M6_Mediatio_Final_Cells",        6, "F", CellFunction.Mediatio,    CellTargetRole.Tenor,     "A", 2, [2, 1, 2], ["A", "G", "A"], [1, 2], ["G", "A"]),
        Set("M7_Mediatio_Final_Cells",        7, "G", CellFunction.Mediatio,    CellTargetRole.Tenor,     "D", 4, [4, 3, 4], ["D", "C", "D"], [3, 4], ["C", "D"]),
        Set("M8_Mediatio_Final_Cells",        8, "G", CellFunction.Mediatio,    CellTargetRole.Tenor,     "C", 3, [3, 4, 3], ["C", "D", "C"], [4, 3], ["D", "C"]),
        // Mode 9 (Aeolian) inherits the octoechos cadential-cell patterns verbatim
        // (user decision 2026-07-07); degrees follow the authentic tenor-at-4 shape
        // of mode 1, spelled from final A.
        Set("M9_Mediatio_Final_Cells",        9, "A", CellFunction.Mediatio,    CellTargetRole.Tenor,     "E", 4, [4, 3, 4], ["E", "D", "E"], [3, 4], ["D", "E"]),
        Set("M1_Phrase_Final_Final_Cells",    1, "D", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "D", 0, [2, 1, 0], ["F", "E", "D"], [1, 0], ["E", "D"]),
        Set("M2_Phrase_Final_Final_Cells",    2, "D", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "D", 0, [2, 1, 0], ["F", "E", "D"], [1, 0], ["E", "D"]),
        Set("M3_Phrase_Final_Final_Cells",    3, "E", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "E", 0, [2, 1, 0], ["G", "F", "E"], [1, 0], ["F", "E"]),
        Set("M4_Phrase_Final_Final_Cells",    4, "E", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "E", 0, [2, 1, 0], ["G", "F", "E"], [1, 0], ["F", "E"]),
        Set("M5_Phrase_Final_Final_Cells",    5, "F", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "F", 0, [2, 1, 0], ["A", "G", "F"], [1, 0], ["G", "F"]),
        Set("M6_Phrase_Final_Final_Cells",    6, "F", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "F", 0, [2, 1, 0], ["A", "G", "F"], [1, 0], ["G", "F"]),
        Set("M7_Phrase_Final_Final_Cells",    7, "G", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "G", 0, [2, 1, 0], ["B", "A", "G"], [1, 0], ["A", "G"]),
        Set("M8_Phrase_Final_Final_Cells",    8, "G", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "G", 0, [2, 1, 0], ["B", "A", "G"], [1, 0], ["A", "G"]),
        Set("M9_Phrase_Final_Final_Cells",    9, "A", CellFunction.PhraseFinal, CellTargetRole.ModeFinal, "A", 0, [2, 1, 0], ["C", "B", "A"], [1, 0], ["B", "A"]));

    public static ImmutableArray<FunctionalCellSet> All { get; } = FinalResolutionCellSets;

    /// <summary>
    /// Build a system cell set seeded with the two legacy ridges as variants:
    /// the longer (3-note) variant first, then the shorter (2-note) variant.
    /// Both variants use a default <c>Weight = 1.0</c> so realizers see them as equally likely.
    /// </summary>
    private static FunctionalCellSet Set(
        string id,
        int mode,
        string modeFinal,
        CellFunction function,
        CellTargetRole targetRole,
        string targetPitch,
        int targetOffsetFromFinal,
        int[] variantAFinalRelative,
        string[] variantAPitchSequence,
        int[] variantBFinalRelative,
        string[] variantBPitchSequence,
        int[]? variantARepercussions = null,
        int[]? variantBRepercussions = null)
        => new()
        {
            Id = id,
            CellKind = CellKind.FinalResolutionCell,
            Mode = mode,
            ModeFinal = modeFinal,
            Function = function,
            TargetRole = targetRole,
            TargetPitch = targetPitch,
            TargetOffsetFromFinal = targetOffsetFromFinal,
            Provenance = "system",
            Weight = 1.0,
            Cells = ImmutableArray.Create(
                new SyllableCell
                {
                    FinalRelative = variantAFinalRelative.ToImmutableArray(),
                    PitchSequence = variantAPitchSequence.ToImmutableArray(),
                    RepercussionCounts = variantARepercussions?.ToImmutableArray() ?? ImmutableArray<int>.Empty,
                    Weight = 1.0
                },
                new SyllableCell
                {
                    FinalRelative = variantBFinalRelative.ToImmutableArray(),
                    PitchSequence = variantBPitchSequence.ToImmutableArray(),
                    RepercussionCounts = variantBRepercussions?.ToImmutableArray() ?? ImmutableArray<int>.Empty,
                    Weight = 1.0
                })
        };
}
