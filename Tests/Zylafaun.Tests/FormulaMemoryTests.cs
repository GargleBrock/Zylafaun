using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class FormulaMemoryTests
{
    private static MelodicSegmentRequest BuildRequest(
        MelodicSegmentKind kind,
        FormulaMemory? memory,
        string? roleId,
        int seed,
        int mode = 1)
    {
        return new MelodicSegmentRequest
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = mode,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            TargetDegreeCount = 4,
            Rng = new Random(seed),
            FormulaMemory = memory,
            FormulaRoleId = roleId
        };
    }

    public static TheoryData<MelodicSegmentKind> RecurringKinds()
    {
        var data = new TheoryData<MelodicSegmentKind>();
        foreach (var kind in FormulaMemory.RecurringKinds)
            data.Add(kind);
        return data;
    }

    [Theory]
    [MemberData(nameof(RecurringKinds))]
    public void RecurringKind_SameRoleWithinRun_YieldsIdenticalDegrees(MelodicSegmentKind kind)
    {
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(kind);

        var first = behavior.Generate(BuildRequest(kind, memory, "role-A", seed: 1));
        // Different seed: without memory the stochastic walker would
        // produce different degrees. With memory the cached motive must win.
        var second = behavior.Generate(BuildRequest(kind, memory, "role-A", seed: 9999));
        var third = behavior.Generate(BuildRequest(kind, memory, "role-A", seed: 42));

        Assert.False(first.Degrees.IsDefaultOrEmpty);
        Assert.Equal(first.Degrees.ToArray(), second.Degrees.ToArray());
        Assert.Equal(first.Degrees.ToArray(), third.Degrees.ToArray());
    }

    /// <summary>D518: an ordinary (Body) word is never a replay of the unit's first one.</summary>
    [Fact]
    public void Body_IsNotRecurring_TwoWordsOfOneRoleAreWalkedSeparately()
    {
        Assert.DoesNotContain(MelodicSegmentKind.Body, FormulaMemory.RecurringKinds);
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Body);

        var first = behavior.Generate(BuildRequest(MelodicSegmentKind.Body, memory, "role-A", seed: 1));
        var second = behavior.Generate(BuildRequest(MelodicSegmentKind.Body, memory, "role-A", seed: 9999));

        Assert.False(first.WasFormulaMemoryHit);
        Assert.False(second.WasFormulaMemoryHit);
        Assert.Equal(0, memory.Count);
    }

    [Fact]
    public void RecurringKind_DifferentRoles_AreIndependent()
    {
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Termination);

        var roleA = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memory, "strophe-A", seed: 1));
        var roleB = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memory, "strophe-B", seed: 2));

        Assert.False(roleA.Degrees.IsDefaultOrEmpty);
        Assert.False(roleB.Degrees.IsDefaultOrEmpty);
        // Two distinct stored entries.
        Assert.Equal(2, memory.Count);
    }

    [Fact]
    public void DifferentRuns_DoNotShareMotives()
    {
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Termination);

        var memoryRun1 = new FormulaMemory();
        var run1 = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memoryRun1, "respond-1", seed: 7));

        var memoryRun2 = new FormulaMemory();
        var run2 = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memoryRun2, "respond-1", seed: 8));

        // No leakage: each run independently realizes against its own memory.
        Assert.Equal(1, memoryRun1.Count);
        Assert.Equal(1, memoryRun2.Count);
        Assert.False(run1.Degrees.IsDefaultOrEmpty);
        Assert.False(run2.Degrees.IsDefaultOrEmpty);
    }

    [Fact]
    public void NonRecurringKind_IsUnaffectedByMemory()
    {
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Tenor);

        // With memory present the dispatcher must NOT consult/store for Tenor;
        // both calls must equal the legacy stochastic path with their own seed.
        // Repercussion dial OFF: Tenor is a recitation kind, and the dispatcher now
        // collapses a stochastic recitation's forced repeats into a skeleton + counts
        // (ISS-078 Stream B) — which the raw walk does not — so byte-identity against the
        // walk holds only when the dial emits no repeats (dial 0).
        var priorDial = Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial;
        Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = 0.0;
        try
        {
            var withMemorySeed1 = behavior.Generate(
                BuildRequest(MelodicSegmentKind.Tenor, memory, "tenor-role", seed: 1));
            var withMemorySeed2 = behavior.Generate(
                BuildRequest(MelodicSegmentKind.Tenor, memory, "tenor-role", seed: 2));

            var legacySeed1 = Zylafaun.Services.Generators.GregorianChant.Stochastic.StochasticWordGenerator.Generate(
                mode: 1, segmentKind: MelodicSegmentKind.Tenor,
                texture: TextureState.SemiOrnate, obligationState: null,
                targetDegreeCount: 4, rng: new Random(1));
            var legacySeed2 = Zylafaun.Services.Generators.GregorianChant.Stochastic.StochasticWordGenerator.Generate(
                mode: 1, segmentKind: MelodicSegmentKind.Tenor,
                texture: TextureState.SemiOrnate, obligationState: null,
                targetDegreeCount: 4, rng: new Random(2));

            Assert.Equal(legacySeed1.ToArray(), withMemorySeed1.Degrees.ToArray());
            Assert.Equal(legacySeed2.ToArray(), withMemorySeed2.Degrees.ToArray());
            Assert.Equal(0, memory.Count);
        }
        finally
        {
            Zylafaun.Services.Generators.GregorianChant.Stochastic.RepercussionParameters.Dial = priorDial;
        }
    }

    [Fact]
    public void RecurringKind_NullRoleId_BypassesMemory()
    {
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Termination);

        var a = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memory, roleId: null, seed: 1));
        var b = behavior.Generate(
            BuildRequest(MelodicSegmentKind.Termination, memory, roleId: null, seed: 2));

        Assert.False(a.Degrees.IsDefaultOrEmpty);
        Assert.False(b.Degrees.IsDefaultOrEmpty);
        Assert.Equal(0, memory.Count);
    }

    [Fact]
    public void DifferentiaMemory_KeyedById_ShareSameMotiveAcrossUnits()
    {
        // Two unit projectors (antiphon + psalm-tone) participating in the
        // same conjunction share the differentia id stamped by
        // DifferentiaLibrary.SelectForConjunction. The memory key derived
        // from that id must collapse both occurrences onto a single motive.
        var memory = new FormulaMemory();
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.ConjunctiveClosure);
        const string differentiaRoleId = "differentia:I.D";

        var antiphonOccurrence = behavior.Generate(
            BuildRequest(MelodicSegmentKind.ConjunctiveClosure, memory, differentiaRoleId, seed: 11));
        var psalmToneOccurrence = behavior.Generate(
            BuildRequest(MelodicSegmentKind.ConjunctiveClosure, memory, differentiaRoleId, seed: 99));

        Assert.False(antiphonOccurrence.Degrees.IsDefaultOrEmpty);
        Assert.Equal(antiphonOccurrence.Degrees.ToArray(), psalmToneOccurrence.Degrees.ToArray());

        var snapshot = memory.Snapshot();
        Assert.Single(snapshot);
        var entry = snapshot.Values.Single();
        Assert.Equal(MelodicSegmentKind.ConjunctiveClosure, entry.Kind);
        Assert.Equal(FormulaMotiveProvenance.Differentia, entry.Provenance);
    }
}
