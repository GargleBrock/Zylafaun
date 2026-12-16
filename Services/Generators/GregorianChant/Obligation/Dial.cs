using System;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// One dimension's controllable policy — see ArsisThesis_DimensionalDials.md §4, §11.
/// Three orthogonal controls; immutable, value-equal, deterministically serialised.
///
/// <para>Construction does not auto-clamp (mirroring the value-type convention used
/// elsewhere in this namespace); callers normalise at the UI/VM boundary, or via
/// <see cref="Clamped"/>.</para>
///
/// <para>The dimension's <i>violation</i> control no longer lives here: it moved to the
/// unit-level <see cref="ThesisViolationProfile"/> sculpt (§10), because violation is an
/// among-phrases statistic, not a per-phrase magnitude.</para>
///
/// <para><b>The "Depth" / "Weight" fold (2026-06-22, §11).</b> An interim design step
/// gave each dimension a separate <i>Depth</i> — "how much of the breath this realization
/// stream carries." Once the realization streams were renamed from "channels" to the
/// <i>dimensions</i> they already are, Depth and Weight measured the same thing — the
/// amplitude of the dimension's intensity curve. They are folded: <b><see cref="Weight"/>
/// IS the depth</b> (the curve's amplitude), and no separate Depth control exists. The
/// per-dimension Weight baseline is what "depth defaults are settings" now refers to.</para>
/// </summary>
/// <param name="Weight">
/// <c>[0,1]</c> — the amplitude of this dimension's intensity curve (how strongly it
/// voices the breath), AND its arbitration priority when dimensions conflict. <c>0</c> =
/// inert (flat curve; posts no effective obligations). This is the folded "depth" (§11).
/// </param>
/// <param name="Bias">
/// <c>[-1,+1]</c> — signed resting lean between the dimension's poles (the curve's skew).
/// <c>+1</c> = full arsis (impulse/<i>élan</i>); <c>-1</c> = full thesis
/// (repose/settling); <c>0</c> = neutral (the default).
/// </param>
/// <param name="Phase">
/// <c>[-1,+1]</c>, default <c>0</c> — the segue control (§12): this dimension's apex
/// offset from the breath's shared <i>culmen</i> (<see cref="ArsisThesisControls.ApexPosition"/>).
/// <c>0</c> = aligned (crests with the other dimensions); <c>-1</c> = maximally early,
/// <c>+1</c> = maximally late. The cross-dimension spread of these phases IS the segue;
/// it is meaningful only because the dimensions now share one breath.
/// </param>
public readonly record struct Dial(double Weight, double Bias, double Phase = 0.0)
{
    /// <summary>Inert, unbiased, aligned dial — the blank from which overrides depart.</summary>
    public static readonly Dial Neutral = new(0.0, 0.0, 0.0);

    /// <summary>A copy with every control clamped to its valid range.</summary>
    public Dial Clamped() => new(
        Math.Clamp(Weight, 0.0, 1.0),
        Math.Clamp(Bias, -1.0, 1.0),
        Math.Clamp(Phase, -1.0, 1.0));

    /// <summary>True when the dial leans toward arsis (impulse) at rest.</summary>
    [JsonIgnore]
    public bool IsArsisLeaning => Bias > 0.0;

    /// <summary>True when the dial leans toward thesis (repose) at rest.</summary>
    [JsonIgnore]
    public bool IsThesisLeaning => Bias < 0.0;

    /// <summary>True when this dimension's apex is offset from the shared culmen (a segue).</summary>
    [JsonIgnore]
    public bool IsPhaseOffset => Phase != 0.0;
}
