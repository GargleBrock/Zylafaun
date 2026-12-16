using System;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The SHAPE of the arsis read from the notes (D443 sixth amendment, his words 2026-11-06: "we
/// need to be able to make the rate changes greater and over fewer notes so they are felt more
/// distinctly. We're going to want all these adjustments on knobs"): every amount and reach the
/// fifth amendment fixed as a constant, each now a setting of the suite, shown in the Arsis
/// Shape drawer of Chant Suite Properties. The defaults are the fifth amendment's values, so a
/// breath that sets none plays as it did.
///
/// <para>The amounts are SHARES of the quickening a note would take at full speed (the Top
/// Speed); a share above 1 is past drawn length, the note slower than drawn.</para>
/// </summary>
/// <param name="TopSpeed">How fast the quickest notes run at full Arsis Urgency, as a multiple
/// of drawn speed, 1 to <see cref="MaxTopSpeed"/>: 2 = twice as fast (half the length, the
/// fourth amendment's top).</param>
/// <param name="OpeningHold">How much longer than drawn the notes before an opening recitation
/// are at full urgency, 0 to 1 (a quarter, the first amendment's slow start).</param>
/// <param name="RecitationOnset">How many notes a recitation takes to reach full speed, 1 to
/// <see cref="MaxReach"/>: its first note half (all of it at 1), the rest in even steps.</param>
/// <param name="NeighbourSlowing">How much of the quickening a note a step away from the
/// reciting pitch, and back, gives up, 0 to 1.5 (half): at 1 it is at drawn length, above 1
/// slower than drawn.</param>
/// <param name="NeighbourRecovery">In how many reciting notes after it the recitation is back at
/// full speed, 1 to <see cref="MaxReach"/> (two).</param>
/// <param name="RecitationEaseOut">How much of the quickening a recitation's last free note
/// gives up, 0 to 1.5 (half — the "consequent slowing"); above 1 it is slower than drawn.</param>
/// <param name="RiseOnset">How many notes a rise takes to reach full speed from its first note,
/// 0 to <see cref="MaxReach"/>; 0 = spread over the whole rise up to its top.</param>
/// <param name="TopEase">How much of the quickening the top of a rise of three steps or more
/// gives up, 0 to 1.5 (half); above 1 it is slower than drawn.</param>
/// <param name="DescentReach">How many notes the descent after a top takes to slow back, 0 to
/// <see cref="MaxReach"/>; 0 = spread over the whole descent down to its foot.</param>
/// <param name="DescentSlowing">How much slower than drawn the descent ends, 0 to 1, as a share
/// of the quickening (none: the descent slows back to drawn length).</param>
public sealed record ArsisShapeSettings(
    double TopSpeed = 2.0,
    double OpeningHold = 0.25,
    int RecitationOnset = 3,
    double NeighbourSlowing = 0.5,
    int NeighbourRecovery = 2,
    double RecitationEaseOut = 0.5,
    int RiseOnset = 0,
    double TopEase = 0.5,
    int DescentReach = 0,
    double DescentSlowing = 0.0)
{
    /// <summary>The fastest the Top Speed may be set: four times drawn speed.</summary>
    public const double MaxTopSpeed = 4.0;

    /// <summary>The most notes an onset, a recovery or a reach may be set to.</summary>
    public const int MaxReach = 6;

    /// <summary>The fifth amendment's shape.</summary>
    public static readonly ArsisShapeSettings Default = new();

    /// <summary>How much shorter the quickest notes are at full urgency: 1 − 1 / Top Speed.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double Quickening => 1.0 - 1.0 / Math.Clamp(Finite(TopSpeed, 2.0), 1.0, MaxTopSpeed);

    /// <summary>A copy with every value held to its range.</summary>
    public ArsisShapeSettings Clamped() => new(
        Math.Clamp(Finite(TopSpeed, 2.0), 1.0, MaxTopSpeed),
        Math.Clamp(Finite(OpeningHold, 0.25), 0.0, 1.0),
        Math.Clamp(RecitationOnset, 1, MaxReach),
        Math.Clamp(Finite(NeighbourSlowing, 0.5), 0.0, 1.5),
        Math.Clamp(NeighbourRecovery, 1, MaxReach),
        Math.Clamp(Finite(RecitationEaseOut, 0.5), 0.0, 1.5),
        Math.Clamp(RiseOnset, 0, MaxReach),
        Math.Clamp(Finite(TopEase, 0.5), 0.0, 1.5),
        Math.Clamp(DescentReach, 0, MaxReach),
        Math.Clamp(Finite(DescentSlowing, 0.0), 0.0, 1.0));

    private static double Finite(double value, double fallback) => double.IsFinite(value) ? value : fallback;
}
