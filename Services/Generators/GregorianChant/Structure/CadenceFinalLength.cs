using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// D443 NINETEENTH AMENDMENT (2026-11-20, his formula, shaped with him and measured before it
/// was built). UNDER PSEUDO-METRIC THE LAST NOTE OF A CADENCE WORD MUST STAND OUT FROM THE NOTES
/// BEFORE IT: its written length must be at least
/// <c>ratio × M + z × S</c>, where M and S are the WEIGHTED MEAN and the WEIGHTED STANDARD
/// DEVIATION of the written lengths of the notes before it, read back to the previous rest and at
/// most a look-back span. Each note is weighted by <see cref="Weight"/>,
/// <c>w = 1 − a·x − (1 − a)·x²</c>, x being the ELAPSED TIME from the middle of that note to the
/// start of the cadence's last note as a share of the look-back (distance in time, not in notes —
/// his words: "a linear slope that then steepens"). A last note short of it is lengthened to the
/// next written value (<see cref="RaiseTo"/>); the notes before it are never shortened.
/// <para>Before it, his piece "asdfg" ended in the typical way 1, 1, 2, 2 | 3 crotchets: the
/// approach as long as the final nearly. In practice (the Solesmes rules) the last note of a piece
/// is twice the ordinary note, and the lengthening grows with the size of the break.</para>
/// </summary>
public static class CadenceFinalLength
{
    /// <summary>The written values a lengthened last note is raised to, in written crotchets:
    /// crotchet, dotted crotchet, minim, dotted minim, semibreve, dotted semibreve, breve,
    /// dotted breve, long.</summary>
    public static readonly double[] WrittenValues = [1, 1.5, 2, 3, 4, 6, 8, 12, 16];

    /// <summary>The weight of a note lying <paramref name="x"/> of the look-back before the
    /// cadence's last note: 1 at 0, falling to 0 at 1; <paramref name="a"/> is the opening slope
    /// (1 = a straight line). 0 outside [0, 1).</summary>
    public static double Weight(double x, double a)
    {
        if (x < 0 || x >= 1) return 0;
        a = Math.Clamp(a, 0, 1);
        return Math.Max(0, 1 - a * x - (1 - a) * x * x);
    }

    /// <summary>The least length the cadence's last note must have, in the unit of
    /// <paramref name="before"/>'s lengths, or null when no note before it lies in the window.
    /// <paramref name="before"/> holds each earlier note's length and the elapsed time from its
    /// middle to the last note's start, in any one unit, with <paramref name="lookBack"/> in the
    /// same unit of time.</summary>
    public static double? Required(IEnumerable<(double Length, double Distance)> before,
        double lookBack, double ratio, double spreadWeight, double nearSlope)
    {
        if (!(lookBack > 0) || !(ratio > 0)) return null;
        double sw = 0, swl = 0;
        var kept = new List<(double L, double W)>();
        foreach (var (length, distance) in before)
        {
            double w = Weight(distance / lookBack, nearSlope);
            if (w <= 0) continue;
            kept.Add((length, w));
            sw += w;
            swl += w * length;
        }
        if (sw <= 0) return null;
        double mean = swl / sw;
        double variance = 0;
        foreach (var (l, w) in kept) variance += w * (l - mean) * (l - mean);
        double spread = Math.Sqrt(variance / sw);
        return ratio * mean + Math.Max(0, spreadWeight) * spread;
    }

    /// <summary>The written value a last note needing <paramref name="requiredWritten"/>
    /// written crotchets is raised to: the shortest of <see cref="WrittenValues"/> at least as
    /// long (a hair's tolerance), or the requirement rounded up to a whole crotchet past the
    /// longest.</summary>
    public static double RaiseTo(double requiredWritten)
    {
        foreach (double v in WrittenValues)
            if (v >= requiredWritten - 1e-6) return v;
        return Math.Ceiling(requiredWritten);
    }
}
