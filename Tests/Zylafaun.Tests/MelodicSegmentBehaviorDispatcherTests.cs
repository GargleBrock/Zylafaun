using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class MelodicSegmentBehaviorDispatcherTests
{
    [Fact]
    public void Resolve_EveryKind_ReturnsBehaviorForThatKind()
    {
        foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
        {
            var behavior = MelodicSegmentBehaviorDispatcher.Resolve(kind);

            Assert.NotNull(behavior);
            Assert.Equal(kind, behavior.Kind);
        }
    }

    [Fact]
    public void All_ContainsExactlyOneEntryPerKind()
    {
        var all = MelodicSegmentBehaviorDispatcher.All;
        var kinds = Enum.GetValues<MelodicSegmentKind>();

        Assert.Equal(kinds.Length, all.Count);
        foreach (var kind in kinds)
            Assert.True(all.ContainsKey(kind), $"Missing dispatch entry for {kind}.");
    }

    [Fact]
    public void Default_DispatchedDegrees_MatchLegacyChainForStochasticHint()
    {
        // For RealizationHint.Stochastic the legacy projector path was a thin
        // wrapper over StochasticWordGenerator.Generate(...). Because the
        // dispatcher now executes that exact path with the same RNG seed,
        // dispatched output must equal a freshly-driven legacy invocation
        // for every MelodicSegmentKind.
        //
        // Repercussion dial OFF: the dispatcher additionally collapses a stochastic
        // recitation's forced reciting-tone REPEATS into a skeleton + counts (ISS-078
        // Stream B), which the raw walk does not do — so byte-identity holds only when the
        // walk emits no repeats (dial 0). The collapse itself is covered by
        // RepercussionArticulationTests.
        var priorDial = Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial;
        Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = 0.0;
        try
        {
            foreach (var kind in Enum.GetValues<MelodicSegmentKind>())
            {
                var dispatched = GenerateThroughDispatcher(kind, RealizationHint.Stochastic, seed: 1234);
                var legacy = GenerateThroughLegacyProjector(kind, RealizationHint.Stochastic, seed: 1234);

                Assert.Equal(legacy.ToArray(), dispatched.ToArray());
            }
        }
        finally
        {
            Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = priorDial;
        }
    }

    [Fact]
    public void Override_ReplacesBehaviorAndResetRestoresDefault()
    {
        var original = MelodicSegmentBehaviorDispatcher.Resolve(MelodicSegmentKind.Tenor);
        try
        {
            var stub = new StubBehavior(MelodicSegmentKind.Tenor);
            MelodicSegmentBehaviorDispatcher.Override(MelodicSegmentKind.Tenor, stub);

            Assert.Same(stub, MelodicSegmentBehaviorDispatcher.Resolve(MelodicSegmentKind.Tenor));
        }
        finally
        {
            MelodicSegmentBehaviorDispatcher.ResetToDefaults();
        }

        Assert.NotSame(original, MelodicSegmentBehaviorDispatcher.Resolve(MelodicSegmentKind.Tenor));
        Assert.Equal(MelodicSegmentKind.Tenor, MelodicSegmentBehaviorDispatcher.Resolve(MelodicSegmentKind.Tenor).Kind);
    }

    [Fact]
    public void Override_KindMismatch_Throws()
    {
        var stub = new StubBehavior(MelodicSegmentKind.Tenor);
        Assert.Throws<ArgumentException>(() =>
            MelodicSegmentBehaviorDispatcher.Override(MelodicSegmentKind.Initium, stub));
    }

    // ─────────────────── helpers ───────────────────

    private static ImmutableArray<int> GenerateThroughDispatcher(
        MelodicSegmentKind kind, RealizationHint hint, int seed)
    {
        var behavior = MelodicSegmentBehaviorRegistry.ForKind(kind);
        var request = new MelodicSegmentRequest
        {
            SegmentKind = kind,
            Behavior = behavior,
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            Hint = hint,
            TargetDegreeCount = 4,
            Rng = new Random(seed)
        };

        return MelodicSegmentBehaviorDispatcher.Resolve(kind).Generate(request).Degrees;
    }

    private static ImmutableArray<int> GenerateThroughLegacyProjector(
        MelodicSegmentKind kind, RealizationHint hint, int seed)
    {
        // Legacy stochastic path = StochasticWordGenerator.Generate(...) with
        // the same arguments the projector previously assembled.
        return Zylafaun.Services.Generators.GregorianChant.Stochastic.StochasticWordGenerator.Generate(
            mode: 1,
            segmentKind: kind,
            texture: TextureState.SemiOrnate,
            obligationState: null,
            targetDegreeCount: 4,
            rng: new Random(seed));
    }

    private sealed class StubBehavior : IMelodicSegmentBehavior
    {
        public StubBehavior(MelodicSegmentKind kind) { Kind = kind; }
        public MelodicSegmentKind Kind { get; }
        public MelodicSegmentResult Generate(MelodicSegmentRequest request) => MelodicSegmentResult.Empty;
    }
}
