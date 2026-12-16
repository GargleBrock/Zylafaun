using System;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// The CROTCHET REFERENCE (ruling D479, his order 2026-11-09: "Add a slider that runs from 200
/// to 800 ms as the reference for the crotchet"): how long a crotchet lasts, in milliseconds.
/// Every other note value follows by the binary relationships — quaver half of it, minim twice,
/// semibreve four times, breve eight, long sixteen.
/// <list type="bullet">
///   <item>It sets the tempo written on every chant melody (<see cref="WrittenTempoBpm"/>,
///         crotchets a minute), which is the tempo the melody plays at.</item>
///   <item>The generator's BREATH TIME (D462: the breath marks and the medial cadence rests are
///         placed by the seconds sung) is reckoned at it (<see cref="BreathPlacement"/>).</item>
/// </list>
/// One value for every rhythm: the slider stands at the top of each rhythm tuning page
/// (Semiological's since D479 first amendment). Process-global like the rhythm allocators'
/// parameters; kept in the recipe on Save Asset and restored with it.
/// D519 second amendment (2026-12-07): it is how long a WRITTEN crotchet lasts under every
/// rhythm, Pseudo-metric's included (whose ordinary note is a crotchet, D519); before, Pseudo-metric
/// played at twice it, so there it stated how long a minim lasted.
/// </summary>
public static class ChantTempo
{
    /// <summary>The shortest crotchet the slider offers, in milliseconds.</summary>
    public const double MinimumCrotchetMilliseconds = 200.0;

    /// <summary>
    /// D519 second amendment: the shortest crotchet the Pseudo-metric page's slider offers, in
    /// milliseconds — 290, 207 crotchets a minute, the last step of ten under the Tempo lane's top
    /// (208, a crotchet of 288 ms), which holds every Pseudo-metric chant.
    /// </summary>
    public const double PseudoMetricMinimumCrotchetMilliseconds = 290.0;

    /// <summary>The longest crotchet the slider offers, in milliseconds.</summary>
    public const double MaximumCrotchetMilliseconds = 800.0;

    /// <summary>The crotchet at start: 400 ms, the reference in his table (150 crotchets a
    /// minute). Before D479 every chant melody was written at 72 a minute, 833 ms.</summary>
    public const double DefaultCrotchetMilliseconds = 400.0;

    private static double _crotchetMilliseconds = DefaultCrotchetMilliseconds;

    /// <summary>The crotchet in force, in milliseconds, held within the slider's range.</summary>
    public static double CrotchetMilliseconds
    {
        get => _crotchetMilliseconds;
        set => _crotchetMilliseconds = Clamp(value);
    }

    /// <summary><paramref name="milliseconds"/> held within the slider's range; a value that is
    /// not a number reads as the start value.</summary>
    public static double Clamp(double milliseconds)
        => double.IsFinite(milliseconds)
            ? Math.Clamp(milliseconds, MinimumCrotchetMilliseconds, MaximumCrotchetMilliseconds)
            : DefaultCrotchetMilliseconds;

    /// <summary>Crotchets a minute at the crotchet in force.</summary>
    public static double QuartersPerMinute => 60000.0 / _crotchetMilliseconds;

    /// <summary>The tempo written on a chant melody: crotchets a minute, to the nearest whole
    /// number (the melody's tempo field holds whole numbers; 430 ms is written 140, 429 ms).</summary>
    public static int WrittenTempoBpm => (int)Math.Round(QuartersPerMinute);
}
