using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>
/// The two reference degrees the D232 measurement reads off a corpus melody —
/// the final (degree 0) and the recitation axis — including the two [DESIGNER]
/// assumptions for mode-0 entries documented on
/// <see cref="CorpusMeasurementOptions"/>: final = last note, and the empirical
/// recitation axis (most frequent degree above the final) standing in for the
/// modal tenor.
/// </summary>
public static class MeasurementReferenceDegrees
{
    /// <summary>
    /// Returns the melody with degrees usable as degrees-from-final. A
    /// known-mode melody is returned unchanged. A mode-0 melody has every
    /// degree re-based by its own last degree (final = last note): the stored
    /// degrees of a mode-0 entry were computed against a default final and do
    /// not read as degrees-from-final, but the re-basing is a constant shift,
    /// so no re-parse is needed.
    /// </summary>
    public static CantusChantRecord RebasedToFinal(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (melody.Mode is >= 1 and <= 8) return melody;
        if (melody.DegreesFromFinal.IsDefaultOrEmpty) return melody;

        int last = melody.DegreesFromFinal[^1];
        if (last == 0) return melody;
        var rebased = ImmutableArray.CreateBuilder<int>(melody.DegreesFromFinal.Length);
        foreach (int d in melody.DegreesFromFinal) rebased.Add(d - last);
        return melody with { DegreesFromFinal = rebased.MoveToImmutable() };
    }

    /// <summary>
    /// The recitation axis consulted wherever the modal tenor would be: the
    /// mode's tenor degree for a known-mode melody; for a mode-0 melody
    /// (degrees already re-based to its final) the most frequent degree above
    /// the final, ties resolved upward — 0 when the melody never rises above
    /// its final.
    /// </summary>
    public static int RecitationAxisOf(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (melody.Mode is >= 1 and <= 8)
            return ModalContract.Get(melody.Mode).TenorDegree;

        var counts = new Dictionary<int, int>();
        foreach (int d in melody.DegreesFromFinal)
        {
            if (d <= 0) continue;
            counts[d] = counts.TryGetValue(d, out int c) ? c + 1 : 1;
        }
        int best = 0, bestCount = 0;
        foreach (var (degree, count) in counts)
        {
            if (count > bestCount || (count == bestCount && degree > best))
            {
                best = degree;
                bestCount = count;
            }
        }
        return best;
    }
}
