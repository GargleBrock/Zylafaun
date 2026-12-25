using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint;

/// <summary>
/// The kinds of chromatic succession of two triads, each with its weight (ruling C204 ninth amendment,
/// 2026-12-25): two major or minor triads one after the other whose tones no one diatonic scale holds.
/// Counted in the 44 five-voice madrigals of Gesualdo's Books V and VI, 5,216 successions of triads,
/// 784 of them chromatic. How a name is read: <see cref="Figures.ChromaticSuccession"/>. The measurement:
/// "Gesualdo's harmony beside Palestrina's and Lassus's.md", in the research folder.
/// </summary>
public static class ChromaticSuccessions
{
    /// <summary>Gesualdo's kinds, each with its weight and, beside it, the number counted in Books V and VI. The
    /// weights were fitted: drawn by the counts alone the program made too many of the kinds for which its
    /// composed pieces offer many places (D minor, D major) and too few of the others (C major, E major).
    /// With these its pieces hold nearly every kind as often as Books V and VI do.</summary>
    public static IReadOnlyDictionary<string, double> Gesualdos { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["major, then minor a fourth up"] = 69.4,   // 110
        ["minor, then major a fourth down"] = 128.4,   // 103
        ["minor, then major on the same root"] = 56.7,   // 90
        ["major, then major a major third up"] = 132.6,   // 75
        ["major, then minor on the same root"] = 24.4,   // 60
        ["major, then major a major third down"] = 20.6,   // 59
        ["minor, then major a whole tone up"] = 124.1,   // 47
        ["major, then major a minor third down"] = 13,   // 30
        ["minor, then minor a minor third down"] = 9.6,   // 26
        ["major, then major a minor third up"] = 18.7,   // 20
        ["major, then major a semitone up"] = 9.9,   // 17
        ["minor, then major a minor third down"] = 62.2,   // 17
        ["minor, then minor a minor third up"] = 2.9,   // 16
        ["minor, then major a major third up"] = 27.3,   // 15
        ["major, then major a semitone down"] = 18.5,   // 14
        ["minor, then minor a major third down"] = 7.9,   // 13
        ["minor, then minor a semitone up"] = 9.9,   // 11
        ["major, then minor a major third down"] = 11,   // 10
        ["major, then minor a whole tone down"] = 15.1,   // 10
        ["major, then minor a semitone up"] = 1.3,   // 7
        ["major, then minor a tritone away"] = 1.3,   // 7
        ["minor, then major a semitone down"] = 1.3,   // 7
        ["minor, then minor a semitone down"] = 1.1,   // 6
        ["minor, then major a tritone away"] = 0.9,   // 5
        ["minor, then minor a major third up"] = 1.3,   // 5
        ["major, then major a tritone away"] = 11,   // 3
        ["minor, then minor a tritone away"] = 3.7,   // 1
    };

    /// <summary>The same kinds at weight 0: a style for which none was counted.</summary>
    public static IReadOnlyDictionary<string, double> NoneCounted { get; } = Gesualdos.Keys.ToDictionary(s => s, _ => 0.0, StringComparer.Ordinal);
}
