using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint;

/// <summary>
/// The triads outside the signature that the chromatic writing makes, how long they last, and in
/// what music they stand (ruling C204 fifteenth amendment, 2026-12-27, at his "put those three into
/// the Style Library"). Until then these figures stood in <see cref="Figures.ChromaticTriadWriting"/>.
/// Counted in the 44 five-voice madrigals of Gesualdo's Books V and VI; the lengths were fitted
/// (twelfth and thirteenth amendments).
/// </summary>
public static class AlteredTriads
{
    /// <summary>The triads of Books V and VI that hold a tone outside the signature, in 100 crotchets,
    /// named as they are where nothing is in the signature. A triad not named here is not made: what
    /// stands under 0.18. C sharp major, whose third is an E sharp, since the seventeenth amendment.</summary>
    public static IReadOnlyDictionary<string, double> Gesualdos { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["D major"] = 2.35, ["A major"] = 2.08, ["E major"] = 1.85, ["B minor"] = 1.59, ["G minor"] = 1.38, ["B flat major"] = 1.30, ["B major"] = 0.92,
        ["F sharp minor"] = 0.55, ["F sharp major"] = 0.43, ["C minor"] = 0.35, ["C sharp minor"] = 0.32, ["C sharp major"] = 0.32, ["E flat major"] = 0.32, ["F minor"] = 0.18,
    };

    /// <summary>The same triads at weight 0: a style for which none was counted.</summary>
    public static IReadOnlyDictionary<string, double> NoneCounted { get; } = Gesualdos.Keys.ToDictionary(k => k, _ => 0.0, StringComparer.Ordinal);

    /// <summary>The triads two voices slide into together by a semitone in Books V and VI (ruling C204 seventeenth
    /// amendment), one voice staying in the mode, the other reaching a tone outside it, each with its weight and, beside
    /// it, how many 1,000 crotchets hold. Into B major there are 13 such places in the 44 madrigals, into C sharp major 5,
    /// into each of the last three 3. The weights were fitted until the program's pieces held about as many.</summary>
    public static IReadOnlyDictionary<string, double> GesualdosSlides { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["E major"] = 3,   // 3.59
        ["A major"] = 5,   // 1.93
        ["B major"] = 3.3,   // 1.14
        ["C sharp major"] = 2.2,   // 0.44
        ["C minor"] = 0.1,   // 0.26
        ["F minor"] = 0.1,   // 0.26
        ["B flat major"] = 1.6,   // 0.26
    };

    /// <summary>The same triads at weight 0.</summary>
    public static IReadOnlyDictionary<string, double> NoSlides { get; } = GesualdosSlides.Keys.ToDictionary(k => k, _ => 0.0, StringComparer.Ordinal);

    private static readonly Dictionary<string, int> Roots = new(StringComparer.Ordinal)
    {
        ["C"] = 0, ["C sharp"] = 1, ["D"] = 2, ["E flat"] = 3, ["E"] = 4, ["F"] = 5, ["F sharp"] = 6, ["G"] = 7, ["A"] = 9, ["B flat"] = 10, ["B"] = 11,
    };

    /// <summary>A name read: the root in semitones above C, and whether the triad is major. Throws
    /// <see cref="ArgumentException"/> where it is not the name of a triad.</summary>
    public static (int Root, bool Major) Read(string name)
    {
        int cut = name.LastIndexOf(' ');
        string kind = cut < 0 ? "" : name[(cut + 1)..];
        if (kind is not ("major" or "minor") || !Roots.TryGetValue(name[..cut], out int root))
            throw new ArgumentException($"\"{name}\" is not the name of a triad.");
        return (root, kind == "major");
    }

    /// <summary>The lengths a triad can have, in the order the writing reads their weights.</summary>
    public static IReadOnlyList<string> Lengths { get; } = new[] { "Under a minim", "A minim", "A dotted minim", "A semibreve", "Longer" };

    /// <summary>Gesualdo's: the weights of the length of the first triad of a chromatic succession, and of the second.</summary>
    public static IReadOnlyDictionary<string, double> GesualdosFirstLengths { get; } = ByLength(100, 0.01, 30, 150, 100);
    public static IReadOnlyDictionary<string, double> GesualdosSecondLengths { get; } = ByLength(0.03, 0.1, 0.005, 600, 1.5);
    /// <summary>Every length alike.</summary>
    public static IReadOnlyDictionary<string, double> LengthsAlike { get; } = ByLength(1, 1, 1, 1, 1);

    /// <summary>The music a triad stands in, by the notes all voices together strike in a crotchet: under
    /// 1.5, 1.5 to 3, more.</summary>
    public static IReadOnlyList<string> Paces { get; } = new[] { "Slow music", "Moderate music", "Quick music" };

    /// <summary>Gesualdo's: in 100 successions of triads of Books V and VI, how many are chromatic by another
    /// movement than the fifth.</summary>
    public static IReadOnlyDictionary<string, double> GesualdosByPace { get; } = ByPace(27.5, 18.5, 4.7);
    /// <summary>Every music alike.</summary>
    public static IReadOnlyDictionary<string, double> PacesAlike { get; } = ByPace(1, 1, 1);

    /// <summary>The music near a cadence, by where a triad begins: in the second measure before the cadence's chord,
    /// in the measure before it, with it, or in the measure after it. A measure is four crotchets as they sound.</summary>
    public static IReadOnlyList<string> NearCadences { get; } = new[] { "Second measure before", "Measure before", "Cadence chord", "Measure after" };

    /// <summary>Gesualdo's (ruling C204 eighteenth amendment): the shares of the cadences at which triads may be altered
    /// there. Fitted: in Books V and VI the triads outside the mode, the cadence's own two chords left out, fill 27 of
    /// 100 crotchets away from cadences, then 19 and 13, then 6 and 4 in the last measure, 6.5 at the chord, 21 after it.</summary>
    public static IReadOnlyDictionary<string, double> GesualdosNearCadences { get; } = NearCadence(0.7, 0.2, 0.15, 0.2);
    /// <summary>At every cadence, as elsewhere.</summary>
    public static IReadOnlyDictionary<string, double> NearCadencesAsElsewhere { get; } = NearCadence(1, 1, 1, 1);

    private static IReadOnlyDictionary<string, double> NearCadence(params double[] shares) => Table(NearCadences, shares);
    private static IReadOnlyDictionary<string, double> ByLength(params double[] weights) => Table(Lengths, weights);
    private static IReadOnlyDictionary<string, double> ByPace(params double[] weights) => Table(Paces, weights);
    private static IReadOnlyDictionary<string, double> Table(IReadOnlyList<string> names, double[] weights)
        => names.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => weights[x.i], StringComparer.Ordinal);
}
