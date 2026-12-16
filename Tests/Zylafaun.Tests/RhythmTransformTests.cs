using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Periodicity;

namespace Zylafaun.Tests;

/// <summary>
/// The closed transform table (plan phase 3a): every operation's effect and its
/// refusal — a step that cannot apply fails, it never silently adjusts.
/// </summary>
public class RhythmTransformTests
{
    /// <summary>A rhythm from bare durations, accents all 0, cyclic.</summary>
    private static Rhythm R(params int[] durations) =>
        new(durations.Select(d => new RhythmEvent(d, 0)), isCyclic: true);

    /// <summary>A rhythm from (duration, accent) pairs, cyclic.</summary>
    private static Rhythm RA(params (int Duration, int Accent)[] events) =>
        new(events.Select(e => new RhythmEvent(e.Duration, e.Accent)), isCyclic: true);

    private static RhythmTransformContext Ctx(ulong seed = 0, params Rhythm[] seeds) =>
        new(seeds.Length > 0 ? seeds : new[] { Rhythm.Empty }, seed);

    private static int[] Durations(Rhythm r) => r.Events.Select(e => e.Duration).ToArray();
    private static int[] Accents(Rhythm r) => r.Events.Select(e => e.Accent).ToArray();

    // ── Rotate ──

    [Fact]
    public void Rotate_ShiftsLeft_EventsWhole()
    {
        // The specification's example: [3,2,1,3] rotated one position → [2,1,3,3].
        var result = new RotateStep(1).Apply(RA((3, 2), (2, 0), (1, 0), (3, 1)), Ctx());

        Assert.Equal(new[] { 2, 1, 3, 3 }, Durations(result));
        Assert.Equal(new[] { 0, 0, 1, 2 }, Accents(result)); // accents traveled with their durations
    }

    [Fact]
    public void Rotate_NegativeOffset_GoesTheOtherWay()
    {
        var result = new RotateStep(-1).Apply(R(3, 2, 1, 3), Ctx());
        Assert.Equal(new[] { 3, 3, 2, 1 }, Durations(result));
    }

    [Fact]
    public void Rotate_WrapsModuloTheEventCount()
    {
        var input = R(3, 2, 1, 3);
        Assert.Equal(
            Durations(new RotateStep(1).Apply(input, Ctx())),
            Durations(new RotateStep(5).Apply(input, Ctx())));
    }

    [Fact]
    public void Rotate_SelectsAmongTheCircularPermutations()
    {
        // §6.3: offset k = the k-th circular permutation of [a,b,c].
        var input = R(1, 2, 3);
        Assert.Equal(new[] { 1, 2, 3 }, Durations(new RotateStep(0).Apply(input, Ctx())));
        Assert.Equal(new[] { 2, 3, 1 }, Durations(new RotateStep(1).Apply(input, Ctx())));
        Assert.Equal(new[] { 3, 1, 2 }, Durations(new RotateStep(2).Apply(input, Ctx())));
    }

    // ── Retrograde ──

    [Fact]
    public void Retrograde_ReversesDurationsAndAccentsTogether()
    {
        var result = new RetrogradeStep().Apply(RA((3, 1), (2, 0), (1, 0), (4, 2)), Ctx());

        Assert.Equal(new[] { 4, 1, 2, 3 }, Durations(result));
        Assert.Equal(new[] { 2, 0, 0, 1 }, Accents(result));
    }

    [Fact]
    public void Retrograde_CanLeaveTheAccentLayerInPlace()
    {
        // §6.2's exception: durations reverse, each POSITION keeps its accent.
        var result = new RetrogradeStep(ReverseAccents: false)
            .Apply(RA((3, 1), (2, 0), (1, 0), (4, 2)), Ctx());

        Assert.Equal(new[] { 4, 1, 2, 3 }, Durations(result));
        Assert.Equal(new[] { 1, 0, 0, 2 }, Accents(result));
    }

    // ── Permute ──

    [Fact]
    public void Permute_ReordersByExplicitOrder()
    {
        // The specification's bossa step: [3,3,3,3,4] → [3,3,4,3,3].
        var result = new PermuteStep(new[] { 0, 1, 4, 2, 3 }).Apply(R(3, 3, 3, 3, 4), Ctx());
        Assert.Equal(new[] { 3, 3, 4, 3, 3 }, Durations(result));
    }

    [Theory]
    [InlineData(new[] { 0, 1 })]          // too short
    [InlineData(new[] { 0, 1, 1, 2 })]    // an index twice
    [InlineData(new[] { 0, 1, 2, 4 })]    // an index out of range
    public void Permute_RejectsAnythingNotAPermutation(int[] order)
    {
        Assert.Throws<RhythmTransformException>(
            () => new PermuteStep(order).Apply(R(3, 2, 1, 3), Ctx()));
    }

    [Fact]
    public void RandomPermute_SameSeed_SameOrder_AndNothingLostOrInvented()
    {
        var input = R(1, 2, 3, 4, 5, 6, 7, 8);
        var a = new RandomPermuteStep().Apply(input, Ctx(seed: 41));
        var b = new RandomPermuteStep().Apply(input, Ctx(seed: 41));

        Assert.Equal(Durations(a), Durations(b));                       // reproducible
        Assert.Equal(
            Durations(input).OrderBy(d => d),
            Durations(a).OrderBy(d => d));                              // a permutation, nothing else
    }

    // ── Split / Merge ──

    [Fact]
    public void Split_ReplacesTheEvent_FirstPartKeepsTheAccent()
    {
        var result = new SplitStep(TargetIndex: 1, Parts: new[] { 1, 3 })
            .Apply(RA((3, 0), (4, 2), (1, 0)), Ctx());

        Assert.Equal(new[] { 3, 1, 3, 1 }, Durations(result));
        Assert.Equal(new[] { 0, 2, 0, 0 }, Accents(result)); // the attack keeps its accent; the new attack is unaccented
        Assert.Equal(8, result.TotalDuration);               // density up, total unchanged
    }

    [Fact]
    public void Split_RejectsPartsThatDoNotSumToTheDuration()
    {
        Assert.Throws<RhythmTransformException>(
            () => new SplitStep(0, new[] { 1, 2 }).Apply(R(4), Ctx()));
    }

    [Fact]
    public void Merge_SumsTheDurations_TheSurvivingAttackKeepsItsAccent()
    {
        // The specification's example: [1,2,1,3] merging the first two → [3,1,3].
        var result = new MergeStep(StartIndex: 0, Count: 2)
            .Apply(RA((1, 2), (2, 1), (1, 0), (3, 0)), Ctx());

        Assert.Equal(new[] { 3, 1, 3 }, Durations(result));
        Assert.Equal(new[] { 2, 0, 0 }, Accents(result)); // the second attack disappeared into the first's duration
        Assert.Equal(7, result.TotalDuration);
    }

    [Fact]
    public void Merge_RejectsARunPastTheEnd()
    {
        Assert.Throws<RhythmTransformException>(
            () => new MergeStep(2, 3).Apply(R(1, 2, 1, 3), Ctx()));
    }

    // ── Scaling ──

    [Fact]
    public void Scale_Augments()
    {
        var result = new ScaleStep(2).Apply(R(1, 2, 1), Ctx());
        Assert.Equal(new[] { 2, 4, 2 }, Durations(result));
    }

    [Fact]
    public void Scale_Diminishes_WhenEveryDurationDivides()
    {
        var result = new ScaleStep(1, 2).Apply(R(4, 2, 2), Ctx());
        Assert.Equal(new[] { 2, 1, 1 }, Durations(result));
    }

    [Fact]
    public void Scale_RejectsAFractionalResult()
    {
        // 1/2 of duration 3 is not a whole count of positions: fail, never round.
        Assert.Throws<RhythmTransformException>(
            () => new ScaleStep(1, 2).Apply(R(4, 3), Ctx()));
    }

    [Fact]
    public void ScaleSelected_ByDurationClass()
    {
        // The specification's example: scale every duration of value 1 by 2.
        var result = new ScaleSelectedStep(Numerator: 2, DurationEquals: 1).Apply(R(1, 2, 1, 3), Ctx());
        Assert.Equal(new[] { 2, 2, 2, 3 }, Durations(result));
    }

    [Fact]
    public void ScaleSelected_ByIndices()
    {
        var result = new ScaleSelectedStep(Numerator: 3, Indices: new[] { 0, 2 }).Apply(R(1, 2, 1, 3), Ctx());
        Assert.Equal(new[] { 3, 2, 3, 3 }, Durations(result));
    }

    [Fact]
    public void ScaleSelected_NeedsASelector()
    {
        Assert.Throws<RhythmTransformException>(
            () => new ScaleSelectedStep(Numerator: 2).Apply(R(1, 2), Ctx()));
    }

    // ── Repeat / Truncate / Selection ──

    [Fact]
    public void Repeat_ConcatenatesWholeCopies()
    {
        var result = new RepeatStep(2).Apply(R(3, 2, 1), Ctx());
        Assert.Equal(new[] { 3, 2, 1, 3, 2, 1 }, Durations(result));
    }

    [Fact]
    public void RepeatToDuration_AppendsWholeCopiesUntilTheTargetIsReached()
    {
        var result = new RepeatToDurationStep(16).Apply(R(3, 2, 1), Ctx());
        Assert.Equal(18, result.TotalDuration); // 3 copies of 6: the first total ≥ 16
        Assert.Equal(9, result.Events.Count);
    }

    [Fact]
    public void Truncate_Reject_FailsWhenAnEventWouldCrossTheLimit()
    {
        Assert.Throws<RhythmTransformException>(
            () => new TruncateStep(MaxDuration: 4).Apply(R(3, 2, 1), Ctx()));
    }

    [Fact]
    public void Truncate_ShortenFinalEvent_LandsExactlyOnTheLimit()
    {
        var result = new TruncateStep(MaxDuration: 4, Policy: TruncationPolicy.ShortenFinalEvent)
            .Apply(R(3, 2, 1), Ctx());

        Assert.Equal(new[] { 3, 1 }, Durations(result));
        Assert.False(result.IsCyclic); // a cut rhythm no longer closes onto its start
    }

    [Fact]
    public void Truncate_AllowOvershoot_KeepsTheCrossingEventWhole()
    {
        var result = new TruncateStep(MaxDuration: 4, Policy: TruncationPolicy.AllowOvershoot)
            .Apply(R(3, 2, 1), Ctx());

        Assert.Equal(new[] { 3, 2 }, Durations(result));
    }

    [Fact]
    public void Truncate_ByEventCount()
    {
        var result = new TruncateStep(MaxEvents: 2).Apply(R(3, 2, 1), Ctx());
        Assert.Equal(new[] { 3, 2 }, Durations(result));
    }

    [Fact]
    public void Truncate_ThatCutsNothing_LeavesTheRhythmUntouched()
    {
        var input = R(3, 2, 1);
        var result = new TruncateStep(MaxDuration: 6).Apply(input, Ctx());
        Assert.Same(input, result); // nothing was cut, cyclic reading kept
    }

    [Fact]
    public void Subsequence_KeepsAContiguousRun()
    {
        var result = new SubsequenceStep(StartIndex: 1, Count: 2).Apply(R(3, 2, 1, 4), Ctx());
        Assert.Equal(new[] { 2, 1 }, Durations(result));
        Assert.False(result.IsCyclic);
    }

    [Fact]
    public void SelectEvents_KeepsAMask_InOrder()
    {
        var result = new SelectEventsStep(new[] { 0, 2, 3 }).Apply(R(3, 2, 1, 4), Ctx());
        Assert.Equal(new[] { 3, 1, 4 }, Durations(result));
    }

    [Fact]
    public void SelectEvents_RejectsAnOutOfOrderMask()
    {
        // Selection does not reorder; a permute step does.
        Assert.Throws<RhythmTransformException>(
            () => new SelectEventsStep(new[] { 2, 0 }).Apply(R(3, 2, 1), Ctx()));
    }

    [Fact]
    public void Concatenate_AppendsAnotherClockSetsSeedResultant()
    {
        var ctx = Ctx(0, R(3, 2), R(1, 1, 1));
        var result = new ConcatenateStep(SourceIndex: 1).Apply(R(3, 2), ctx);
        Assert.Equal(new[] { 3, 2, 1, 1, 1 }, Durations(result));
    }

    [Fact]
    public void Concatenate_RejectsAMissingSourceIndex()
    {
        Assert.Throws<RhythmTransformException>(
            () => new ConcatenateStep(2).Apply(R(3), Ctx(0, R(3), R(2))));
    }

    // ── Accent steps (admitted to the table by D198) ──

    [Fact]
    public void SetAccents_WritesTheWholeLayer()
    {
        // §10.1: durations [3,3,4,3,3] under the explicit vector [1,0,0,1,0].
        var result = new SetAccentsStep(new[] { 1, 0, 0, 1, 0 }).Apply(R(3, 3, 4, 3, 3), Ctx());

        Assert.Equal(new[] { 3, 3, 4, 3, 3 }, Durations(result)); // durations untouched
        Assert.Equal(new[] { 1, 0, 0, 1, 0 }, Accents(result));
    }

    [Fact]
    public void SetAccents_RejectsAVectorOfTheWrongLength()
    {
        Assert.Throws<RhythmTransformException>(
            () => new SetAccentsStep(new[] { 1, 0 }).Apply(R(3, 3, 4), Ctx()));
    }

    [Fact]
    public void AccentEvery_AccentsEveryNthAttack()
    {
        // §10.2: every third attack — attacks 0 and 3 of five.
        var result = new AccentEveryStep(Period: 3).Apply(R(1, 1, 1, 1, 1), Ctx());
        Assert.Equal(new[] { 1, 0, 0, 1, 0 }, Accents(result));
    }

    [Fact]
    public void AccentEvery_PhaseMovesTheAccentedAttacks()
    {
        var result = new AccentEveryStep(Period: 3, Phase: 1, Level: 2).Apply(R(1, 1, 1, 1, 1), Ctx());
        Assert.Equal(new[] { 0, 2, 0, 0, 2 }, Accents(result));
    }

    [Fact]
    public void RotateAccents_MovesTheAccentLayerAlone()
    {
        // §10.4: the same durations under a shifted stress pattern.
        var result = new RotateAccentsStep(1).Apply(RA((3, 1), (2, 0), (1, 0), (4, 2)), Ctx());

        Assert.Equal(new[] { 3, 2, 1, 4 }, Durations(result)); // durations stay put
        Assert.Equal(new[] { 0, 0, 2, 1 }, Accents(result));   // accents rotated
    }

    [Fact]
    public void ClearAccents_ZeroesTheLayer()
    {
        var result = new ClearAccentsStep().Apply(RA((3, 2), (2, 1)), Ctx());
        Assert.Equal(new[] { 0, 0 }, Accents(result));
    }
}

/// <summary>
/// The constraint filter (plan phase 4a): a rhythm that misses a constraint fails
/// generation; nothing is adjusted to fit.
/// </summary>
public class RhythmConstraintTests
{
    private static Rhythm R(params int[] durations) =>
        new(durations.Select(d => new RhythmEvent(d, 0)), isCyclic: true);

    [Fact]
    public void ASatisfiedConstraintSet_ReportsNoViolation()
    {
        var constraints = new RhythmConstraints
        {
            ExactEvents = 3,
            ExactDuration = 6,
            MinimumEventDuration = 1,
            MaximumEventDuration = 3
        };
        Assert.Null(constraints.FirstViolation(R(3, 2, 1)));
    }

    [Theory]
    [InlineData(4, null, null, null)]  // exact events missed
    [InlineData(null, 4, null, null)]  // minimum events missed
    [InlineData(null, null, 2, null)]  // maximum events exceeded
    [InlineData(null, null, null, 7)]  // exact duration missed
    public void EachEventAndDurationConstraint_IsChecked(
        int? exactEvents, int? minEvents, int? maxEvents, int? exactDuration)
    {
        var constraints = new RhythmConstraints
        {
            ExactEvents = exactEvents,
            MinimumEvents = minEvents,
            MaximumEvents = maxEvents,
            ExactDuration = exactDuration
        };
        Assert.NotNull(constraints.FirstViolation(R(3, 2, 1)));
    }

    [Fact]
    public void PerEventDurationBounds_AreChecked()
    {
        Assert.NotNull(new RhythmConstraints { MinimumEventDuration = 2 }.FirstViolation(R(3, 1)));
        Assert.NotNull(new RhythmConstraints { MaximumEventDuration = 2 }.FirstViolation(R(3, 1)));
    }
}

/// <summary>
/// The recipe (plan phase 5a): seed construction with its accent sources, the
/// deterministic run, failure reporting, and the serializable form.
/// </summary>
public class RhythmRecipeTests
{
    private static RhythmSourceSet Set(int[] periods, int? span = null,
        RhythmAccentSource accents = RhythmAccentSource.CoincidenceDepth) =>
        new()
        {
            Clocks = periods.Select(p => new PeriodicSourceSpec(p)).ToArray(),
            SpanPositions = span,
            AccentSource = accents
        };

    private static int[] Durations(Rhythm r) => r.Events.Select(e => e.Duration).ToArray();
    private static int[] Accents(Rhythm r) => r.Events.Select(e => e.Accent).ToArray();

    [Fact]
    public void ANullSpan_TakesTheNaturalCycle()
    {
        // Periods 3 and 5, no span given: one full cycle of lcm(3,5) = 15, the
        // specification's [3,2,1,3,1,2,3].
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 3, 5 }) }
        });

        Assert.True(result.Success);
        Assert.Equal(new[] { 3, 2, 1, 3, 1, 2, 3 }, Durations(result.Rhythm!));
        Assert.Equal(15, result.Rhythm!.TotalDuration);
    }

    [Fact]
    public void ARunawayNaturalCycle_FailsWithAReason()
    {
        // Co-prime periods 101 and 103: natural cycle 10403, past the cap. The
        // failure names the cap and asks for an explicit span; nothing stalls.
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 101, 103 }) }
        });

        Assert.False(result.Success);
        Assert.Contains("explicit span", result.FailureReason);
    }

    [Fact]
    public void AccentSource_CoincidenceDepth_IsTheDefault()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 2, 3 }, span: 12) }
        });

        Assert.Equal(new[] { 2, 1, 1, 1, 2, 1, 1, 1 }, Accents(result.Rhythm!));
    }

    [Fact]
    public void AccentSource_WeightSum_SumsTheStrikingClocksWeights()
    {
        // Clock 2 weighs 1, clock 3 weighs 2: where both strike the accent is 3,
        // where only one strikes it is that clock's weight.
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[]
            {
                new RhythmSourceSet
                {
                    Clocks = new[] { new PeriodicSourceSpec(2, Weight: 1), new PeriodicSourceSpec(3, Weight: 2) },
                    SpanPositions = 12,
                    AccentSource = RhythmAccentSource.WeightSum
                }
            }
        });

        // Onsets 0,2,3,4,6,8,9,10 — clock 2 alone on 2,4,8,10; clock 3 alone on 3,9.
        Assert.Equal(new[] { 3, 1, 2, 1, 3, 1, 2, 1 }, Accents(result.Rhythm!));
    }

    [Fact]
    public void AccentSource_None_LeavesEverySeedEventUnaccented()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 2, 3 }, span: 12, accents: RhythmAccentSource.None) }
        });

        Assert.All(Accents(result.Rhythm!), a => Assert.Equal(0, a));
    }

    [Fact]
    public void ADisabledClock_KeepsItsPlaceButStrikesNothing()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[]
            {
                new RhythmSourceSet
                {
                    Clocks = new[]
                    {
                        new PeriodicSourceSpec(2),
                        new PeriodicSourceSpec(3, Enabled: false)
                    },
                    SpanPositions = 8
                }
            }
        });

        // Only the period-2 clock strikes: onsets 0,2,4,6.
        Assert.Equal(new[] { 2, 2, 2, 2 }, Durations(result.Rhythm!));
    }

    [Fact]
    public void AFailedStep_ReportsItsIndexAndName()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 3, 5 }) },
            Pipeline = new RhythmTransformStep[]
            {
                new RotateStep(1),
                new MergeStep(StartIndex: 90, Count: 2) // out of range on purpose
            }
        });

        Assert.False(result.Success);
        Assert.Equal(1, result.FailedStepIndex);
        Assert.Contains("merge", result.FailureReason);
    }

    [Fact]
    public void AMissedConstraint_FailsAfterThePipeline()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 3, 5 }) },
            Constraints = new RhythmConstraints { ExactEvents = 4 } // the seed has 7
        });

        Assert.False(result.Success);
        Assert.Null(result.FailedStepIndex); // the failure was the filter's, not a step's
        Assert.Contains("exactly 4", result.FailureReason);
    }

    [Fact]
    public void SameRecipeSameSeed_SameRhythm()
    {
        RhythmRecipe Recipe() => new()
        {
            Sources = new[] { Set(new[] { 2, 3, 5 }, span: 30) },
            Pipeline = new RhythmTransformStep[] { new RandomPermuteStep(), new RotateStep(3) },
            Seed = 12345
        };

        var a = RhythmRecipeRunner.Generate(Recipe());
        var b = RhythmRecipeRunner.Generate(Recipe());

        Assert.True(a.Success);
        Assert.Equal(a.Rhythm!.Events, b.Rhythm!.Events);
    }

    [Fact]
    public void ConcatenateStep_JoinsTwoClockSetsResultants()
    {
        var result = RhythmRecipeRunner.Generate(new RhythmRecipe
        {
            Sources = new[] { Set(new[] { 3 }, span: 6), Set(new[] { 2 }, span: 4) },
            Pipeline = new RhythmTransformStep[] { new ConcatenateStep(SourceIndex: 1) }
        });

        Assert.Equal(new[] { 3, 3, 2, 2 }, Durations(result.Rhythm!));
    }

    // ── Serialization (the recipe as data) ──

    [Fact]
    public void ARecipe_SurvivesTheRoundTrip_AndRegeneratesTheSameRhythm()
    {
        var recipe = new RhythmRecipe
        {
            Sources = new[]
            {
                new RhythmSourceSet
                {
                    Clocks = new[] { new PeriodicSourceSpec(3, Phase: 1, Weight: 2), new PeriodicSourceSpec(5) },
                    SpanPositions = 15,
                    AccentSource = RhythmAccentSource.WeightSum
                }
            },
            Pipeline = new RhythmTransformStep[]
            {
                new RotateStep(2),
                new RetrogradeStep(ReverseAccents: false),
                new RandomPermuteStep(),
                new TruncateStep(MaxDuration: 12, Policy: TruncationPolicy.ShortenFinalEvent)
            },
            Constraints = new RhythmConstraints { MaximumDuration = 12 },
            Seed = 777
        };

        var reloaded = RhythmRecipeSerializer.FromJson(RhythmRecipeSerializer.ToJson(recipe));

        var a = RhythmRecipeRunner.Generate(recipe);
        var b = RhythmRecipeRunner.Generate(reloaded!);
        Assert.True(a.Success);
        Assert.Equal(a.Rhythm!.Events, b.Rhythm!.Events);
    }

    [Fact]
    public void AnOperationOutsideTheClosedTable_FailsToLoad()
    {
        // The ratified design: an unknown op is a LOOKUP failure at load. Nothing
        // is skipped or guessed at.
        string json = """
            {
              "Sources": [ { "Clocks": [ { "Period": 3 } ] } ],
              "Pipeline": [ { "op": "transmogrify" } ]
            }
            """;

        Assert.ThrowsAny<Exception>(() => RhythmRecipeSerializer.FromJson(json));
    }

    // ── The named derivation case (plan phase 6a) ──

    [Fact]
    public void BossaNovaTimeline_DerivedByRecipe()
    {
        // The specification's §11 case, done the §19 way: a single period-3 clock
        // truncated at 16 positions gives [3,3,3,3,3,1]; merging the last two events
        // gives [3,3,3,3,4] (the only {3,4} multiset summing to 16 in 5 events);
        // rotation places the 4 → [3,3,4,3,3]; the explicit accent vector finishes
        // it. The constraints CHECK the result, they do not shape it.
        var recipe = new RhythmRecipe
        {
            Sources = new[]
            {
                new RhythmSourceSet
                {
                    Clocks = new[] { new PeriodicSourceSpec(3) },
                    SpanPositions = 16,
                    AccentSource = RhythmAccentSource.None
                }
            },
            Pipeline = new RhythmTransformStep[]
            {
                new MergeStep(StartIndex: 4, Count: 2),
                new RotateStep(2),
                new SetAccentsStep(new[] { 1, 0, 0, 1, 0 })
            },
            Constraints = new RhythmConstraints { ExactEvents = 5, ExactDuration = 16 }
        };

        var result = RhythmRecipeRunner.Generate(recipe);

        Assert.True(result.Success, result.FailureReason);
        Assert.Equal(new[] { 3, 3, 4, 3, 3 }, result.Rhythm!.Events.Select(e => e.Duration));
        Assert.Equal(new[] { 1, 0, 0, 1, 0 }, result.Rhythm!.Events.Select(e => e.Accent));
        Assert.Equal(16, result.Rhythm!.TotalDuration);
    }
}
