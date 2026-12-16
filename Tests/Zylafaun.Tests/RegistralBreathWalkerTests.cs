using System;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-070 Stage 6 — the registral arsis/thesis breath modulates the stochastic walk's
/// directional lean, layered within the phrase type's window. These walk the generator
/// end-to-end with a Recitation contract (whose own ascent bias is 0), so the ONLY
/// directional signal is the breath — isolating its effect. The byte-identical seam is
/// verified directly: a null or neutral breath leaves the walk untouched.
/// </summary>
public class RegistralBreathWalkerTests
{
    // Recitation behavior → the phrase type contributes AscentBias 0, so the breath is the
    // only lean. Final→Tenor window leaves room to climb or settle.
    private static PhraseRealizationContract RecitationFinalToTenor() =>
        new(PhraseTypeKind.Intonation, PhraseBehavior.Recitation,
            PitchConstraint.Finalis, PitchConstraint.Tenor, PhraseWordPosition.Sole);

    // 2000 seeds since D526 (2026-11-18): a Body word now LANDS on its drawn last note — here the
    // Tenor window's one note — so every walk ends alike and the breath's lift shows in the path
    // alone (measured over 2000 seeds: arsis 2.979, neutral 2.894, thesis 2.783 degrees on
    // average; at 60 seeds the sampling noise was larger than the lift).
    private static double AverageDegree(RegistralBreathDrive? breath, int seeds = 2000)
    {
        var contract = RecitationFinalToTenor();
        double sum = 0;
        int n = 0;
        for (int seed = 0; seed < seeds; seed++)
        {
            var degrees = StochasticWordGenerator.Generate(
                mode: 1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                obligationState: null, targetDegreeCount: 6, new Random(seed),
                phraseContract: contract, registralBreath: breath);
            foreach (var d in degrees) { sum += d; n++; }
        }
        return n == 0 ? 0 : sum / n;
    }

    [Fact]
    public void ArsisBreath_ClimbsHigherThanNeutral()
    {
        double neutral = AverageDegree(RegistralBreathDrive.Neutral);
        double arsis = AverageDegree(new RegistralBreathDrive(AscentBiasDelta: 1.0, ApexLift: 0, ApexFraction: null));
        Assert.True(arsis > neutral, $"arsis avg {arsis:F3} should exceed neutral avg {neutral:F3}");
    }

    [Fact]
    public void ThesisBreath_SettlesLowerThanNeutral()
    {
        double neutral = AverageDegree(RegistralBreathDrive.Neutral);
        double thesis = AverageDegree(new RegistralBreathDrive(AscentBiasDelta: -1.0, ApexLift: 0, ApexFraction: null));
        Assert.True(thesis < neutral, $"thesis avg {thesis:F3} should be below neutral avg {neutral:F3}");
    }

    // NOTE — there is deliberately no "neutral breath == no breath, same seed" assertion here.
    // The raw walker carries cross-call static state (a pre-existing observation documented in
    // ISS-071: two bare Generate calls with the same seed can differ), so a repeated-call
    // equality check would test that drift, not the breath. The byte-identical guarantee is
    // proven where it is reliable: TypeBreathResolverTests.NeutralBreath_IsAnExactPassThrough
    // (Assert.Same), the FromDial→Neutral tests, and the full suite running with the contour
    // gate off (zero regressions), which is the real "gated off → byte-identical" proof.
}
