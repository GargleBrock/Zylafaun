using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>One unit kept by <see cref="SourceBalancing.Balance{T}"/>: the unit, how many
/// units of its manuscript it stands for (itself and the repeats folded into it), and
/// its weight in the measurement.</summary>
public sealed record BalancedUnit<T>(T Unit, int Repeats, double Weight);

/// <summary>
/// The two remedies of ISS-247 for a kind whose measured units come mostly from one
/// manuscript (D294 sixty-ninth amendment, his order 2026-10-28), applied in this order:
/// (1) REPEATS COLLAPSED — within one manuscript, units of the same shape count once (a
/// house figure written under many texts is one melody); the first in corpus order is
/// kept and carries the repeat count; (2) WEIGHTED BY MANUSCRIPT — each manuscript's kept
/// units share one equal total weight, 1 divided by its number of kept units, so that no
/// manuscript outweighs another. Either switch may be off. Records with an empty source
/// (the catalogue's) form one manuscript.
/// </summary>
public static class SourceBalancing
{
    public static ImmutableArray<BalancedUnit<T>> Balance<T>(
        IReadOnlyList<T> units,
        Func<T, string> sourceOf,
        Func<T, string> shapeOf,
        bool collapseRepeatsWithinSource,
        bool weightBySource)
    {
        if (units is null) throw new ArgumentNullException(nameof(units));
        if (sourceOf is null) throw new ArgumentNullException(nameof(sourceOf));
        if (shapeOf is null) throw new ArgumentNullException(nameof(shapeOf));

        var kept = new List<(T Unit, string Source, int Repeats)>();
        var firstOfShape = new Dictionary<(string Source, string Shape), int>();
        foreach (var unit in units)
        {
            string source = sourceOf(unit) ?? "";
            if (collapseRepeatsWithinSource)
            {
                var key = (source, shapeOf(unit) ?? "");
                if (firstOfShape.TryGetValue(key, out int at))
                {
                    kept[at] = (kept[at].Unit, kept[at].Source, kept[at].Repeats + 1);
                    continue;
                }
                firstOfShape[key] = kept.Count;
            }
            kept.Add((unit, source, 1));
        }

        var keptPerSource = kept.GroupBy(k => k.Source, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return [.. kept.Select(k => new BalancedUnit<T>(
            k.Unit, k.Repeats, weightBySource ? 1.0 / keptPerSource[k.Source] : 1.0))];
    }
}
