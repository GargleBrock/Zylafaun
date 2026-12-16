using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// Stage-5 tests for the single type/breath resolver seam (ArsisThesis_DimensionalDials.md
/// §13): the phrase type owns the endpoints, the registral breath modulates the ascent lean
/// and the crest, and the Layered/Merged flag is the one-place reversal. Pure function.
/// </summary>
public class TypeBreathResolverTests
{
    private static ContourSteering Type(
        PitchConstraint entry, PitchConstraint target, double ascentBias) =>
        new(entry, target, ascentBias, ApexDegree: System.Math.Max(entry.MaxPitch, target.MaxPitch), ApexFraction: null);

    [Fact]
    public void NeutralBreath_IsAnExactPassThrough_InBothModes()
    {
        var type = Type(PitchConstraint.Confinalis, PitchConstraint.Tenor, 0.3);

        // Same instance back — the strongest possible byte-identical guarantee.
        Assert.Same(type, TypeBreathResolver.Resolve(type, RegistralBreathDrive.Neutral, TypeBreathMode.Layered));
        Assert.Same(type, TypeBreathResolver.Resolve(type, RegistralBreathDrive.Neutral, TypeBreathMode.Merged));
        Assert.True(RegistralBreathDrive.Neutral.IsNeutral);
    }

    [Fact]
    public void AscentBias_Combines_AndClampsToUnitRange()
    {
        var type = Type(PitchConstraint.Finalis, PitchConstraint.Tenor, 0.6);

        var up = TypeBreathResolver.Resolve(
            type, new RegistralBreathDrive(AscentBiasDelta: 0.6, ApexLift: 0, ApexFraction: null), TypeBreathMode.Layered);
        Assert.Equal(1.0, up.AscentBias); // 0.6 + 0.6 clamped to +1

        var down = TypeBreathResolver.Resolve(
            Type(PitchConstraint.Tenor, PitchConstraint.Finalis, -0.5),
            new RegistralBreathDrive(-0.9, 0, null), TypeBreathMode.Layered);
        Assert.Equal(-1.0, down.AscentBias); // -0.5 - 0.9 clamped to -1
    }

    [Fact]
    public void Endpoints_ArePreserved_InBothModes()
    {
        var type = Type(PitchConstraint.Confinalis, PitchConstraint.Finalis, -0.5);
        var breath = new RegistralBreathDrive(0.4, ApexLift: 5, ApexFraction: 0.7);

        foreach (var mode in new[] { TypeBreathMode.Layered, TypeBreathMode.Merged })
        {
            var r = TypeBreathResolver.Resolve(type, breath, mode);
            Assert.Equal(PitchConstraint.Confinalis, r.Entry);
            Assert.Equal(PitchConstraint.Finalis, r.Target);
        }
    }

    [Fact]
    public void Layered_ClampsCrestToTypeCeiling_MergedExceedsIt()
    {
        // Cadential shape: enter at the confinalis (ceiling degree 3), land on the finalis.
        var type = Type(PitchConstraint.Confinalis, PitchConstraint.Finalis, -0.5);
        var arsis = new RegistralBreathDrive(AscentBiasDelta: 0.4, ApexLift: 3, ApexFraction: 0.7);

        var layered = TypeBreathResolver.Resolve(type, arsis, TypeBreathMode.Layered);
        Assert.Equal(3, layered.ApexDegree);          // clamped to the type's window ceiling (3)
        Assert.Equal(PitchConstraint.Finalis, layered.Target); // still lands low — the endpoint is the type's

        var merged = TypeBreathResolver.Resolve(type, arsis, TypeBreathMode.Merged);
        Assert.Equal(6, merged.ApexDegree);           // 3 + 3 lift, unclamped — carries above the type's range
    }

    [Fact]
    public void ApexFraction_BreathWinsWhenSet_ElseInheritsType()
    {
        var type = Type(PitchConstraint.Finalis, PitchConstraint.Tenor, 0.6) with { ApexFraction = 0.5 };

        var withBreathApex = TypeBreathResolver.Resolve(
            type, new RegistralBreathDrive(0.1, 0, ApexFraction: 0.8), TypeBreathMode.Layered);
        Assert.Equal(0.8, withBreathApex.ApexFraction); // breath places the culmen

        var noBreathApex = TypeBreathResolver.Resolve(
            type, new RegistralBreathDrive(0.1, 0, ApexFraction: null), TypeBreathMode.Layered);
        Assert.Equal(0.5, noBreathApex.ApexFraction);   // inherits the type's
    }

    [Fact]
    public void FromType_CeilingIsTopOfTheWindows()
    {
        var contract = new PhraseRealizationContract(
            PhraseTypeKind.DeepIntonation, PhraseBehavior.Ascent,
            Entry: PitchConstraint.SubFinalis, Target: PitchConstraint.Tenor,
            WordPosition: PhraseWordPosition.Sole);

        var steering = TypeBreathResolver.FromType(contract, ascentBias: 0.6);
        Assert.Equal(PitchConstraint.SubFinalis, steering.Entry);
        Assert.Equal(PitchConstraint.Tenor, steering.Target);
        Assert.Equal(0.6, steering.AscentBias);
        Assert.Equal(5, steering.ApexDegree);   // Tenor maxes at 5; SubFinalis at 0 → ceiling 5
        Assert.Null(steering.ApexFraction);
    }

    [Fact]
    public void FromDial_InertRegistral_IsNeutral()
    {
        Assert.True(RegistralBreathDrive.FromDial(Dial.Neutral).IsNeutral);
        Assert.True(RegistralBreathDrive.FromDial(new Dial(Weight: 0.0, Bias: 1.0)).IsNeutral);  // silent (weight 0)
        Assert.True(RegistralBreathDrive.FromDial(new Dial(Weight: 1.0, Bias: 0.0)).IsNeutral);  // unbiased
    }

    [Fact]
    public void FromDial_AscentLean_IsBiasTimesWeight_CrestDeferred()
    {
        Assert.Equal(1.0, RegistralBreathDrive.FromDial(new Dial(1.0, 1.0)).AscentBiasDelta);   // full arsis
        Assert.Equal(-0.5, RegistralBreathDrive.FromDial(new Dial(0.5, -1.0)).AscentBiasDelta); // half-weight thesis
        // Stage 6 derives only the ascent lean — the crest/apex stay at no-op defaults.
        Assert.Equal(0, RegistralBreathDrive.FromDial(new Dial(0.5, 0.5)).ApexLift);
        Assert.Null(RegistralBreathDrive.FromDial(new Dial(0.5, 0.5)).ApexFraction);
    }
}
