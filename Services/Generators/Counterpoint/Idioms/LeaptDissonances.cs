using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint;

/// <summary>
/// Ruling C204 twenty-eighth amendment (2026-12-31): the kinds of dissonance a voice enters by a leap, or after a rest,
/// each with its weight. Counted in the 44 madrigals of Gesualdo's Books V and VI: 231 entered by a leap and 101 after a rest,
/// not counting a note that clashes only with another voice's suspension. The numbers are those counts.
/// </summary>
public static class LeaptDissonances
{
    /// <summary>The leap into the note.</summary>
    public static IReadOnlyList<string> Leaps { get; } = new[]
    {
        "Down a third", "Down a fourth", "Down a fifth", "Down a sixth", "Down an octave",
        "Up a third", "Up a fourth", "Up a fifth", "Up a sixth", "Up an octave",
    };

    public static IReadOnlyDictionary<string, double> GesualdosLeaps { get; } = Table(Leaps, 78, 16, 32, 3, 3, 49, 31, 9, 5, 3);

    /// <summary>How the note is left.</summary>
    public static IReadOnlyList<string> WaysOut { get; } = new[] { "Step down", "Step up", "Same note again", "Leap down", "Leap up", "Rest" };

    public static IReadOnlyDictionary<string, double> GesualdosWaysOut { get; } = Table(WaysOut, 114, 72, 59, 31, 35, 21);

    /// <summary>How long the note lasts, as it sounds.</summary>
    public static IReadOnlyList<string> Lengths { get; } = new[] { "A quaver", "A crotchet", "A dotted crotchet", "A minim", "A dotted minim", "A semibreve" };

    public static IReadOnlyDictionary<string, double> GesualdosLengths { get; } = Table(Lengths, 92, 106, 8, 74, 9, 43);

    /// <summary>The chord that sounds as the note is struck.</summary>
    public static IReadOnlyList<string> Chords { get; } = new[] { "Six-four chord", "Seventh chord", "Another chord" };

    public static IReadOnlyDictionary<string, double> GesualdosChords { get; } = Table(Chords, 92, 99, 141);

    /// <summary>A list with every weight at 0, for a style that does not write them.</summary>
    public static IReadOnlyDictionary<string, double> None(IReadOnlyList<string> names) => names.ToDictionary(n => n, _ => 0.0, StringComparer.Ordinal);

    internal static IReadOnlyDictionary<string, double> Table(IReadOnlyList<string> names, params double[] weights)
        => names.Select((n, i) => (n, weights[i])).ToDictionary(p => p.n, p => p.Item2, StringComparer.Ordinal);
}
