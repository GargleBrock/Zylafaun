using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-070 Stage 3a — the computed gestalt breath in
/// <see cref="VelocityEnvelopeComposer.ComputeVelocityWrites"/>. Drives the pure
/// compute directly (no tree) to verify: the seeded-default breath (Bias 0, length
/// pool 0) is the legacy symmetric arch; the Dynamic-dial Bias leaves an endpoint
/// debt (arsis-lean lifts the phrase ending); and the additive length pool deepens
/// the swing.
/// </summary>
public class VelocityEnvelopeBreathTests
{
    // A five-note phrase spanning chronons [0,100], flat pitch (so only the arch
    // drives the breath: PitchPercent 0 ⇒ pure phrase arch), full headroom.
    private static VelocityEnvelopeComposer.UnitDynamicsJob MakeJob(
        double arsisStrength, double dynamicBias, double lengthPool)
    {
        var notes = new List<(ulong, int, ulong, ulong, int, double, double, double)>();
        foreach (ulong s in new ulong[] { 0, 25, 50, 75, 100 })
            notes.Add((s, 60, 0UL, 100UL, 0, 1.0, dynamicBias, lengthPool));

        return new VelocityEnvelopeComposer.UnitDynamicsJob
        {
            Notes = notes,
            BaseV = 64,
            MinV = 0,
            MaxV = 127,
            ArsisStrength = arsisStrength,
            SemiologicalStrength = 0,
            PitchPercent = 0,   // pure arch, no pitch-contour blend
            MaxDelta = 0,
        };
    }

    private static Dictionary<ulong, double> Run(VelocityEnvelopeComposer.UnitDynamicsJob job)
    {
        var (writes, _) = VelocityEnvelopeComposer.ComputeVelocityWrites(
            new List<VelocityEnvelopeComposer.UnitDynamicsJob> { job });
        return writes.ToDictionary(w => w.Start, w => w.Velocity01);
    }

    [Fact]
    public void Neutral_breath_is_the_symmetric_legacy_arch()
    {
        var v = Run(MakeJob(arsisStrength: 100, dynamicBias: 0.0, lengthPool: 0.0));

        // Symmetric arch peaking at the middle, returning to baseline at both ends.
        Assert.Equal(v[0], v[100], 6);          // endpoints repaid equally
        Assert.True(v[50] > v[25]);             // rises to the apex
        Assert.True(v[50] > v[75]);             // and falls away
        Assert.Equal(v[25], v[75], 6);          // mirror image about t=0.5
    }

    [Fact]
    public void Positive_dynamic_bias_lifts_the_phrase_ending_above_its_start()
    {
        var v = Run(MakeJob(arsisStrength: 100, dynamicBias: 0.5, lengthPool: 0.0));

        // Arsis-lean: an unrepaid debt left at the boundary — the ending sits
        // higher than the start instead of returning to baseline.
        Assert.True(v[100] > v[0]);
    }

    [Fact]
    public void Negative_dynamic_bias_settles_the_phrase_ending_below_its_start()
    {
        var v = Run(MakeJob(arsisStrength: 100, dynamicBias: -0.5, lengthPool: 0.0));

        // Thesis-lean: over-resolution, the ending settles below the start.
        Assert.True(v[100] < v[0]);
    }

    [Fact]
    public void Length_pool_deepens_the_swing_at_the_apex()
    {
        var shallow = Run(MakeJob(arsisStrength: 50, dynamicBias: 0.0, lengthPool: 0.0));
        var deep = Run(MakeJob(arsisStrength: 50, dynamicBias: 0.0, lengthPool: 0.3));

        // Pooling the durational channel onto the intensity channel raises the
        // arsis magnitude, so the apex breathes louder.
        Assert.True(deep[50] > shallow[50]);
    }
}
