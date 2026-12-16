using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D229: the walker parameter record. Contract under test: (1) the default record
/// IS the walker's historical behavior (explicit Default == no argument, same
/// seed); (2) a moved knob changes the walk; (3) sparse overrides apply only the
/// named fields; (4) the record survives a JSON round trip (the recipe's
/// serializer); (5) scopes set and restore the ambient record, nesting through
/// PhraseContourScope.
/// </summary>
[Collection("WalkerGolden")]
public class WalkerParametersTests
{
    private static ImmutableArray<int> Walk(int seed, WalkerParameters? p) =>
        StochasticWordGenerator.Generate(
            mode: 1,
            segmentKind: MelodicSegmentKind.InternalMelisma,
            texture: TextureState.SemiOrnate,
            obligationState: null,
            targetDegreeCount: 16,
            rng: new Random(seed),
            parameters: p);

    [Fact]
    public void DefaultRecord_IsByteIdentical_ToNoArgument()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var implicitDefault = Walk(seed, null);
            var explicitDefault = Walk(seed, WalkerParameters.Default);
            // SequenceEqual, not Assert.Equal: ImmutableArray's IEquatable is
            // reference equality on the backing array, which xunit 2.9 prefers.
            Assert.True(implicitDefault.SequenceEqual(explicitDefault),
                "seed " + seed + ": [" + string.Join(",", implicitDefault) + "] vs ["
                + string.Join(",", explicitDefault) + "]");
        }
    }

    [Fact]
    public void MovedKnob_ChangesTheWalk_ForSomeSeed()
    {
        // Inverted interval weights: steps rare, fifths favored. At least one of
        // several seeds must walk differently; determinism per seed still holds.
        var skewed = WalkerParameters.Default with
        {
            IntervalWeights = WalkerParameters.Default.IntervalWeights with
            {
                Step = 0.05,
                Fifth = 6.0,
                Fourth = 6.0
            }
        };
        bool anyDifferent = Enumerable.Range(1, 10)
            .Any(seed => !Walk(seed, null).SequenceEqual(Walk(seed, skewed)));
        Assert.True(anyDifferent);

        var once = Walk(3, skewed);
        var again = Walk(3, skewed);
        Assert.True(once.SequenceEqual(again),
            "once=[" + string.Join(",", once) + "] again=[" + string.Join(",", again) + "]");
    }

    [Fact]
    public void Overrides_ApplyOnlyNamedFields()
    {
        var ov = new WalkerParameterOverrides { MaxLeap = 2, StepWeight = 4.5 };
        Assert.False(ov.IsEmpty);

        var applied = ov.Apply(WalkerParameters.Default);
        Assert.Equal(2, applied.Motion.MaxLeap);
        Assert.Equal(4.5, applied.IntervalWeights.Step);
        // Everything unnamed inherits.
        Assert.Equal(WalkerParameters.Default.Motion.LeapThreshold, applied.Motion.LeapThreshold);
        Assert.Equal(WalkerParameters.Default.IntervalWeights.Fifth, applied.IntervalWeights.Fifth);
        Assert.Equal(WalkerParameters.Default.Recitation.RunMax, applied.Recitation.RunMax);

        Assert.True(new WalkerParameterOverrides().IsEmpty);
        Assert.Same(WalkerParameters.Default, new WalkerParameterOverrides().Apply(WalkerParameters.Default));
    }

    [Fact]
    public void Record_SurvivesJsonRoundTrip()
    {
        var edited = WalkerParameters.Default with
        {
            Motion = WalkerParameters.Default.Motion with
            {
                MaxLeap = 5,
                ConjunctRegimes = [new ConjunctRegime(0, -1), new ConjunctRegime(5, 1)]
            },
            Gravity = WalkerParameters.Default.Gravity with { TargetGravitySlope = 0.25 }
        };

        string json = JsonSerializer.Serialize(edited);
        var back = JsonSerializer.Deserialize<WalkerParameters>(json);

        Assert.NotNull(back);
        Assert.Equal(edited.Motion.MaxLeap, back!.Motion.MaxLeap);
        Assert.Equal(edited.Gravity.TargetGravitySlope, back.Gravity.TargetGravitySlope);
        Assert.Equal(2, back.Motion.ConjunctRegimes.Length);
        Assert.Equal(new ConjunctRegime(5, 1), back.Motion.ConjunctRegimes[1]);
        // Untouched groups keep their defaults through the trip.
        Assert.Equal(WalkerParameters.Default.IntervalWeights, back.IntervalWeights);
    }

    [Fact]
    public void Scopes_SetAndRestore_TheAmbientRecord()
    {
        Assert.Same(WalkerParameters.Default, WalkerParameters.Current);

        var unitRecord = WalkerParameters.Default with
        {
            Engine = WalkerParameters.Default.Engine with { MaxRetries = 3 }
        };
        using (WalkerParameters.BeginScope(unitRecord))
        {
            Assert.Same(unitRecord, WalkerParameters.Current);

            // A phrase-level sparse override nests via the contour scope...
            var phraseOverrides = new PhraseContourOverrides
            {
                Walker = new WalkerParameterOverrides { MaxLeap = 3 }
            };
            using (PhraseContourScope.Begin(phraseOverrides))
            {
                Assert.Equal(3, WalkerParameters.Current.Motion.MaxLeap);
                Assert.Equal(3, WalkerParameters.Current.Engine.MaxRetries); // unit layer kept
            }
            // ...and restores the unit record on exit.
            Assert.Same(unitRecord, WalkerParameters.Current);
        }
        Assert.Same(WalkerParameters.Default, WalkerParameters.Current);
    }
}
