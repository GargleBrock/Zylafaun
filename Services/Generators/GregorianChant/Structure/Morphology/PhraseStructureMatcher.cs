using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

/// <summary>
/// Selects the <see cref="TemplateRow"/> whose baseline morphology is nearest a
/// unit's dimensions, using a weighted hybrid distance:
/// <list type="bullet">
/// <item>ordinal dimensions (Density, Ornament, Formula, Recitation, Boundary, Ambitus)
/// contribute graded distance from their enum-declaration order;</item>
/// <item>categorical dimensions (Repetition, Cadence, Mode, Contour) contribute a fixed
/// mismatch penalty.</item>
/// </list>
/// Structural dimensions are weighted above realization dimensions. Deterministic: among rows
/// at equal distance, ties break toward the row whose baseline shares the unit's
/// preset, then by registry order. A unit whose dimensions equal a row's baseline scores
/// distance 0 against that row, preserving the Δ=0 identity guarantee.
/// </summary>
public static class PhraseStructureMatcher
{
    /// <summary>Distance charged when two categorical dimension values differ.</summary>
    private const double CategoricalPenalty = 2.0;

    /// <summary>Returns the nearest template row to <paramref name="unit"/>'s dimensions.</summary>
    public static TemplateRow Match(MelodicMorphologyProfile unit, IReadOnlyList<TemplateRow> rows)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (rows is null || rows.Count == 0)
            throw new ArgumentException("Template library is empty.", nameof(rows));

        TemplateRow best = rows[0];
        double bestDistance = Distance(unit, best.Baseline);

        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            double d = Distance(unit, row.Baseline);

            bool closer = d < bestDistance;
            // Tie-break: prefer the row whose baseline shares the unit's preset
            // (its "home" row), so an unmodified preset maps back to itself.
            bool tiePreferHome = d == bestDistance
                && row.Baseline.Preset == unit.Preset
                && best.Baseline.Preset != unit.Preset;

            if (closer || tiePreferHome)
            {
                best = row;
                bestDistance = d;
            }
        }

        return best;
    }

    /// <summary>Convenience overload matching against the default library.</summary>
    public static TemplateRow Match(MelodicMorphologyProfile unit) =>
        Match(unit, PhraseStructureLibrary.Rows);

    /// <summary>
    /// Weighted hybrid distance between two morphology dimension vectors. Zero iff every
    /// dimension is equal. Symmetric.
    /// </summary>
    public static double Distance(MelodicMorphologyProfile a, MelodicMorphologyProfile b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        double d = 0;

        // Ordinal dimensions — enum declaration order is the intended scale.
        d += 2.0 * Ordinal(a.Density, b.Density);
        d += 2.0 * Ordinal(a.Ornament, b.Ornament);
        d += 2.0 * Ordinal(a.Formula, b.Formula);
        d += 2.0 * Ordinal(a.Recitation, b.Recitation);
        d += 1.5 * Ordinal(a.Boundary, b.Boundary);
        d += 1.0 * Ordinal(a.Ambitus, b.Ambitus);

        // Categorical dimensions — no meaningful linear ordering.
        d += 3.0 * Categorical(a.Repetition, b.Repetition);
        d += 1.5 * Categorical(a.Cadence, b.Cadence);
        d += 0.5 * Categorical(a.Mode, b.Mode);
        d += 0.5 * Categorical(a.Contour, b.Contour);

        return d;
    }

    private static int Ordinal<T>(T a, T b) where T : struct, Enum =>
        Math.Abs(Convert.ToInt32(a) - Convert.ToInt32(b));

    private static double Categorical<T>(T a, T b) where T : struct, Enum =>
        EqualityComparer<T>.Default.Equals(a, b) ? 0.0 : CategoricalPenalty;
}
