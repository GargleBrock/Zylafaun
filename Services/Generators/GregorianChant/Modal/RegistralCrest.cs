using System;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// D443 twenty-first amendment (his "1, build it" 2026-12-12): the registral breath's second
/// half — the height of each phrase's highest note. The first half (ISS-070 Stage 6) only leans
/// the walker's moves, which with every word's first and last notes fixed moved the line's
/// height by less than a tenth of a scale step at the full Bias. Here the breath sets a height:
/// <list type="bullet">
///   <item>a RISING breath (lean above 0) makes one ordinary word of the phrase its apex word,
///         which climbs to the crest — lean × <see cref="SpanFor"/> steps above the reciting
///         tone — and does not pass it (<see cref="RegistralBreathDrive.CrestDegree"/>);</item>
///   <item>a SETTLING breath (lean below 0) holds the phrase's walked words under the reciting
///         tone + (1 + lean) × <see cref="SpanFor"/> steps
///         (<see cref="RegistralBreathDrive.CrestCeiling"/>).</item>
/// </list>
/// The span is the antiphons' own: in the antiphons of the Cantus Database folder, phrases
/// divided by the manuscripts' division marks, a phrase's highest note stands at the reciting
/// tone in the lowest tenth of the phrases of every mode and two steps above it in the highest
/// tenth (three in mode 2, four in mode 5). A lean of 0 sets nothing, so the walk is as before.
/// </summary>
public static class RegistralCrest
{
    /// <summary>Where in the phrase the apex word is looked for when the breath names no apex
    /// position: a third of the way in (the antiphons' phrases sound their highest note 0.15 to
    /// 0.43 of the way in, by mode).</summary>
    public const double DefaultApexPosition = 1.0 / 3.0;

    /// <summary>Scale steps above the reciting tone a phrase's highest note stands in the
    /// highest tenth of the antiphons' phrases of <paramref name="mode"/>.</summary>
    public static int SpanFor(int mode) => mode switch { 2 => 3, 5 => 4, _ => 2 };

    /// <summary>
    /// A number of whole steps for <paramref name="steps"/>: its whole part, and one more with
    /// the chance its fraction gives, so that a slider's small moves change how OFTEN a step is
    /// taken rather than nothing.
    /// </summary>
    public static int WholeSteps(double steps, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (!(steps > 0)) return 0;
        int whole = (int)Math.Floor(steps);
        double fraction = steps - whole;
        return whole + (fraction > 0 && rng.NextDouble() < fraction ? 1 : 0);
    }
}
