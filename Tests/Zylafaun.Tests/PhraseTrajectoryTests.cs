using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-071 Stage 3a — the fine phrase type's BEHAVIOR drives the walker's directional
/// bias. <see cref="StochasticProfile.WithContourContract"/> maps each trajectory
/// behavior to an <see cref="StochasticProfile.AscentBias"/>; the non-trajectory manners
/// (texture/source — Stage 3b/3c) leave the profile untouched. An end-to-end walk
/// confirms an Ascent contract climbs higher than a Descent contract from the same start.
/// </summary>
public class PhraseTrajectoryTests
{
    private static readonly ModalContract Mode1 = ModalContract.Get(1);

    private static PhraseRealizationContract WithBehavior(PhraseBehavior behavior)
        => new(PhraseTypeKind.Intonation, behavior,
               PitchConstraint.Finalis, PitchConstraint.Tenor, PhraseWordPosition.Sole);

    private static StochasticProfile BaseProfile()
        => StochasticProfile.ForSegment(
            MelodicSegmentCategory.Body, TextureState.SemiOrnate, Mode1);

    [Theory]
    [InlineData(PhraseBehavior.Ascent)]
    [InlineData(PhraseBehavior.Progressive)]
    public void Upward_behaviors_get_a_positive_bias(PhraseBehavior behavior)
        => Assert.True(BaseProfile().WithContourContract(WithBehavior(behavior)).AscentBias > 0);

    [Theory]
    [InlineData(PhraseBehavior.Descent)]
    [InlineData(PhraseBehavior.Cadential)]
    [InlineData(PhraseBehavior.HalfCadence)]
    public void Downward_behaviors_get_a_negative_bias(PhraseBehavior behavior)
        => Assert.True(BaseProfile().WithContourContract(WithBehavior(behavior)).AscentBias < 0);

    [Fact]
    public void Recitation_is_flat()
        => Assert.Equal(0.0, BaseProfile().WithContourContract(WithBehavior(PhraseBehavior.Recitation)).AscentBias);

    [Theory]
    [InlineData(PhraseBehavior.Melismatic)]
    [InlineData(PhraseBehavior.Formulaic)]
    [InlineData(PhraseBehavior.Iterative)]
    [InlineData(PhraseBehavior.Metric)]
    [InlineData(PhraseBehavior.Virtuosic)]
    public void Non_trajectory_manners_leave_the_profile_unchanged(PhraseBehavior behavior)
    {
        var basep = BaseProfile();
        var after = basep.WithContourContract(WithBehavior(behavior));
        Assert.Equal(basep.AscentBias, after.AscentBias); // texture/source manner — Stage 3b/3c
    }

    [Fact]
    public void An_ascent_contract_climbs_higher_than_a_descent_contract()
    {
        // Same pinned start (the mediant, via previousTailDegree) and same target gravity
        // (Body → tenor); only the behavior-driven AscentBias differs. Averaged over many
        // seeds the upward-biased walk sits higher than the downward-biased one.
        double Mean(PhraseBehavior behavior)
        {
            double sum = 0; int n = 0;
            for (int seed = 0; seed < 60; seed++)
            {
                var degrees = StochasticWordGenerator.Generate(
                    mode: 1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    obligationState: null, targetDegreeCount: 6, new Random(seed),
                    endAnchorDegree: null, previousTailDegree: 2,
                    previousTailLeapDebt: 0, registerCeilingDegree: null,
                    previousContourLowDegree: null, phraseContract: WithBehavior(behavior));
                sum += degrees.Average(); n++;
            }
            return sum / n;
        }

        Assert.True(Mean(PhraseBehavior.Ascent) > Mean(PhraseBehavior.Descent));
    }

    // ── Stage 3a-2: the entry window drives where the opening opens ──

    // D435 fifth amendment: with "First note from the corpus" on (the start), the antiphon's long
    // opening word starts on a note drawn from the corpus, not by the entry window; these tests
    // hold the entry window's own rule, so they run with that knob at 0.
    private static readonly WalkerParameters EntryWindowStart = WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { FirstNoteFromCorpus = false }
    };

    private static int[] OpeningFirstNotes(PhraseTypeKind type, int seeds)
    {
        var contract = PhraseRealizationContract.For(type, Mode1, PhraseWordPosition.First)!;
        var firsts = new int[seeds];
        for (int seed = 0; seed < seeds; seed++)
        {
            var degrees = StochasticWordGenerator.Generate(
                mode: 1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                obligationState: null, targetDegreeCount: 4, new Random(seed),
                phraseContract: contract, parameters: EntryWindowStart);   // 4 notes ⇒ the 3+ note opening plan
            firsts[seed] = degrees[0];
        }
        return firsts;
    }

    [Fact]
    public void Deep_intonation_opens_below_the_final()
    {
        // Entry window −1..1, behavior Ascent → opens at the low edge (sub-final C = −1)
        // most of the time, then climbs. This is the reported-bug fix: the deep intonation
        // now genuinely enters deep instead of leaping the bare fifth from the final.
        var firsts = OpeningFirstNotes(PhraseTypeKind.DeepIntonation, 40);
        Assert.True(firsts.Count(f => f < 0) > firsts.Length / 2,
            "a majority of deep-intonation openings should start below the final");
    }

    [Fact]
    public void Finalis_intonation_opens_on_the_final()
    {
        // Entry window 0..0 → the opening note is pinned to the final.
        var firsts = OpeningFirstNotes(PhraseTypeKind.FinalisIntonation, 40);
        Assert.All(firsts, f => Assert.Equal(0, f));
    }

    [Fact]
    public void Deep_intonation_opens_lower_than_finalis_intonation()
    {
        var deep = OpeningFirstNotes(PhraseTypeKind.DeepIntonation, 40).Average();
        var fin = OpeningFirstNotes(PhraseTypeKind.FinalisIntonation, 40).Average();
        Assert.True(deep < fin);
    }

    [Fact]
    public void Deep_intonation_climbs_from_its_deep_start_to_the_tenor_region()
    {
        // The whole gesture: opens deep, ends up near the tenor (degree 4) — an actual
        // ascent, not a held low note.
        var contract = PhraseRealizationContract.For(
            PhraseTypeKind.DeepIntonation, Mode1, PhraseWordPosition.First)!;
        int rises = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var d = StochasticWordGenerator.Generate(
                mode: 1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 4, new Random(seed), phraseContract: contract);
            if (d[^1] > d[0]) rises++;   // ends higher than it began
        }
        Assert.True(rises > 30, "deep intonations should ascend across the figure");
    }

    // ── Stage 3a-3: the target window drives where the phrase converges ──

    private static double LastNoteMean(PitchConstraint target, WalkerParameters? parameters = null)
    {
        // Behavior Recitation (zero directional bias) so ONLY the target window differs —
        // isolating the convergence effect from the 3a-1 directional lean. Last word of
        // the phrase, so BindsTarget holds.
        var contract = new PhraseRealizationContract(
            PhraseTypeKind.Intonation, PhraseBehavior.Recitation,
            PitchConstraint.Finalis, target, PhraseWordPosition.Last);
        double sum = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var d = StochasticWordGenerator.Generate(
                mode: 1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                obligationState: null, targetDegreeCount: 5, new Random(seed),
                phraseContract: contract, parameters: parameters);
            sum += d[^1];
        }
        return sum / 40;
    }

    [Fact]
    public void Target_window_drives_where_the_phrase_converges_when_the_pull_is_on()
    {
        // An upper-ambitus target converges higher than a finalis target, all else equal —
        // with the Walker's "Pull phrase end into window" on. D532: off at start, an ordinary
        // word ending a phrase keeps the last note it drew from the corpus.
        var pull = WalkerParameters.Default with { WordEndings = new WalkerWordEndingParameters { PullPhraseEndIntoWindow = true } };
        Assert.True(LastNoteMean(new PitchConstraint(6, 8), pull) > LastNoteMean(PitchConstraint.Finalis, pull));
    }

    [Fact]
    public void A_finalis_target_lands_near_the_final()
    {
        // The cadential convergence ends at/near the finalis (low), not up at the tenor.
        Assert.True(LastNoteMean(PitchConstraint.Finalis) < 2.0);
    }

    // ── D435: a rising opening arrives ──

    // D435 first amendment (2026-11-20): the opening word (Initium) now only has to REACH the
    // tenor (Walker knob "Opening word reaches the reciting tone", on at start). The tests below
    // hold D435 as first built, with that knob off.
    private static readonly WalkerParameters FirstBuilt = WalkerParameters.Default with
    {
        WordEndings = WalkerParameters.Default.WordEndings with { OpeningWordReachesRecitingTone = false }
    };

    public static IEnumerable<object[]> RisingOpenings()
    {
        foreach (int mode in Enumerable.Range(1, 8))
            foreach (var kind in new[] { PhraseTypeKind.Intonation, PhraseTypeKind.DeepIntonation, PhraseTypeKind.FinalisIntonation })
                yield return new object[] { mode, kind };
    }

    [Theory]
    [MemberData(nameof(RisingOpenings))]
    public void A_rising_opening_ends_on_the_tenor(int mode, PhraseTypeKind kind)
    {
        // The first word of a phrase whose type declares Ascent ends ON the tenor, in every
        // mode, at every note count from three to eight, whatever the seed — as a cadence
        // word ends on the final.
        var modal = ModalContract.Get(mode);
        var contract = PhraseRealizationContract.For(kind, modal, PhraseWordPosition.First)!;
        for (int notes = 3; notes <= 8; notes++)
            for (int seed = 0; seed < 25; seed++)
            {
                var d = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, notes, new Random(seed), phraseContract: contract, parameters: FirstBuilt);
                Assert.True(d[^1] == modal.TenorDegree,
                    $"mode {mode} {kind} notes {notes} seed {seed}: [{string.Join(",", d)}] (tenor {modal.TenorDegree})");
            }
    }

    [Fact]
    public void A_rising_opening_still_opens_in_its_entry_window()
    {
        // Arrival does not cost the entry: a Deep Intonation of five notes opens at or
        // below one above the final and ends on the tenor.
        var contract = PhraseRealizationContract.For(PhraseTypeKind.DeepIntonation, Mode1, PhraseWordPosition.First)!;
        for (int seed = 0; seed < 40; seed++)
        {
            var d = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate, null, 5, new Random(seed), phraseContract: contract,
                parameters: FirstBuilt);
            Assert.InRange(d[0], -1, 1);
            Assert.Equal(Mode1.TenorDegree, d[^1]);
        }
    }

    [Fact]
    public void Without_the_contract_an_opening_is_not_held_to_the_tenor()
    {
        // The gate off (no contract): the walk is as it was, and some openings end elsewhere.
        int elsewhere = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var d = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate, null, 5, new Random(seed), parameters: FirstBuilt);
            if (d[^1] != Mode1.TenorDegree) elsewhere++;
        }
        Assert.True(elsewhere > 0);
    }

    [Fact]
    public void ArriveOn_sets_the_shortest_legal_tail()
    {
        var pool = DiatonicPitchPool.Build(1);
        const int tenor = 4, maxLeap = 4;

        // The last note alone: a fourth up from E onto A.
        Assert.Equal(new[] { 0, 2, 3, 2, 4 },
            StochasticWordGenerator.ArriveOn([0, 2, 3, 2, 1], tenor, pool, Mode1, maxLeap, null).ToArray());

        // A repeat at the join is refused, so the last two notes step up: G A.
        Assert.Equal(new[] { 0, 1, 2, 3, 4 },
            StochasticWordGenerator.ArriveOn([0, 1, 2, 4, 3], tenor, pool, Mode1, maxLeap, null).ToArray());

        // From D the last note alone reaches A by the marked fifth.
        Assert.Equal(new[] { -1, 0, -1, 0, 4 },
            StochasticWordGenerator.ArriveOn([-1, 0, -1, 0, -1], tenor, pool, Mode1, maxLeap, null).ToArray());

        // From C a sixth is too wide for the last note alone; the last two become F A — two
        // thirds, the smoothest tail (D F A).
        Assert.Equal(new[] { 0, 1, 0, 2, 4 },
            StochasticWordGenerator.ArriveOn([0, 1, 0, -1, 0], tenor, pool, Mode1, maxLeap, null).ToArray());

        // An overshoot: the last note alone would repeat the A before it, so the last two
        // become B A (degrees 5, 4) — of the equally smooth tails, the closest to the notes
        // it replaces.
        Assert.Equal(new[] { 0, 1, 2, 3, 5, 4 },
            StochasticWordGenerator.ArriveOn([0, 1, 2, 3, 4, 5], tenor, pool, Mode1, maxLeap, null).ToArray());

        // Mode 8, F E F with the tenor C a fifth above the final: F B C would be a tritone,
        // so the tail is A C.
        var mode8 = ModalContract.Get(8);
        Assert.Equal(new[] { -1, 1, 3 },
            StochasticWordGenerator.ArriveOn([-1, -2, -1], mode8.TenorDegree, DiatonicPitchPool.Build(8), mode8, maxLeap, null).ToArray());

        // Already on the tenor: unchanged.
        Assert.Equal(new[] { 0, 2, 4 },
            StochasticWordGenerator.ArriveOn([0, 2, 4], tenor, pool, Mode1, maxLeap, null).ToArray());

        // A seam to the next word wider than a fifth refuses the change.
        Assert.Equal(new[] { 0, 2, 3, 2, 1 },
            StochasticWordGenerator.ArriveOn([0, 2, 3, 2, 1], tenor, pool, Mode1, maxLeap, seamAnchor: -2).ToArray());
    }
}
