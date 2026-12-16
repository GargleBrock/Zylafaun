using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D435 eighth amendment (2026-12-09): the Walker's opening word takes its note count from
/// the corpus's opening words of its mode before the same kind of word as the one after it, with no
/// upper limit; the unit strategy no longer holds it to ten notes; whether one of four notes or more
/// must sound the reciting tone is drawn apart for four to ten notes and eleven or more. Switch
/// <c>WalkerOpeningParameters.LengthByNextWord</c>, on at start.</summary>
[Collection("WalkerGolden")] // the studio path sets the ambient Walker record: run apart from parallel tests
public class OpeningWordLengthByNextWordTests
{
    private static WalkerParameters With(bool on) => WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { LengthByNextWord = on }
    };

    [Fact]
    public void The_switch_is_on_at_start()
        => Assert.True(WalkerParameters.Default.Opening.LengthByNextWord);

    [Fact]
    public void A_drawn_count_follows_the_line_of_the_next_kind_with_no_upper_limit()
    {
        // Mode 1 before any other word: a third of the corpus's openings are longer than ten notes.
        var line = OpeningWordNoteCounts.ByModeAndNextKind[0][2];
        double corpusLong = (double)line.Skip(10).Sum() / line.Sum();
        var rng = new Random(5);
        int n = 4000, longer = 0, max = 0;
        for (int i = 0; i < n; i++)
        {
            int c = OpeningWordNoteCounts.Draw(1, MelodicSegmentKind.Body, rng)!.Value;
            Assert.InRange(c, 1, line.Length);
            if (c > 10) longer++;
            max = Math.Max(max, c);
        }
        Assert.True(Math.Abs((double)longer / n - corpusLong) < 0.03, $"longer than ten {(double)longer / n:P1}, corpus {corpusLong:P1}");
        Assert.True(max > 20, $"longest drawn {max}");
        Assert.Null(OpeningWordNoteCounts.Draw(9, MelodicSegmentKind.Body, rng));
    }

    [Fact]
    public void Before_a_medial_cadence_word_mode_6_seldom_opens_long()
    {
        // The corpus's mode-6 opening words before a medial cadence word are mostly four to seven
        // notes; before any other word one in four is longer than ten.
        var rng = new Random(11);
        int medialLong = 0, otherLong = 0, n = 3000;
        for (int i = 0; i < n; i++)
        {
            if (OpeningWordNoteCounts.Draw(6, MelodicSegmentKind.Mediatio, rng) > 10) medialLong++;
            if (OpeningWordNoteCounts.Draw(6, MelodicSegmentKind.Body, rng) > 10) otherLong++;
        }
        Assert.True(medialLong < otherLong / 3, $"medial {medialLong}, other {otherLong}");
    }

    [Fact]
    public void A_thin_line_takes_the_modes_three_lines_together()
    {
        // Mode 3 before a closing word: four opening words in the corpus.
        var lines = OpeningWordNoteCounts.ByModeAndNextKind[2];
        Assert.True(lines[0].Sum() < OpeningWordNoteCounts.ThinLine);
        var rng = new Random(2);
        int shortOnes = 0;
        for (int i = 0; i < 2000; i++)
            if (OpeningWordNoteCounts.Draw(3, MelodicSegmentKind.Termination, rng) <= 3) shortOnes++;
        // The thin line holds no opening of one to three notes; the mode's lines together hold many.
        Assert.True(shortOnes > 200, $"one to three notes {shortOnes} of 2000");
    }

    [Fact]
    public void The_reach_share_is_drawn_apart_at_ten_notes()
    {
        // Mode 1 before a closing word: 32 of 85 openings of eleven notes or more sound the reciting
        // tone, 12 of 258 of four to ten.
        Assert.Equal(32.0 / 85, OpeningWordReach.Share(1, 14, MelodicSegmentKind.Termination, splitAtTen: true), 6);
        Assert.Equal(12.0 / 258, OpeningWordReach.Share(1, 6, MelodicSegmentKind.Termination, splitAtTen: true), 6);
        // Unsplit, both are the pooled four-or-more share, as before.
        Assert.Equal(44.0 / 343, OpeningWordReach.Share(1, 14, MelodicSegmentKind.Termination), 6);
        // Three notes are not split.
        Assert.Equal(OpeningWordReach.Share(1, 3, MelodicSegmentKind.Body),
            OpeningWordReach.Share(1, 3, MelodicSegmentKind.Body, splitAtTen: true), 9);
        // A thin band of the mode (mode 5, long, before a closing word: one word) takes every mode's.
        long r = OpeningWordReach.LongByMode.Sum(m => m[0].Reach), a = OpeningWordReach.LongByMode.Sum(m => m[0].All);
        Assert.Equal((double)r / a, OpeningWordReach.Share(5, 12, MelodicSegmentKind.Termination, splitAtTen: true), 6);
        foreach (int mode in Enumerable.Range(1, 8))
            foreach (int notes in new[] { 4, 10, 11, 30 })
                foreach (MelodicSegmentKind? next in new MelodicSegmentKind?[] { null, MelodicSegmentKind.Termination, MelodicSegmentKind.Mediatio, MelodicSegmentKind.Body })
                    Assert.InRange(OpeningWordReach.Share(mode, notes, next, splitAtTen: true), 0.0, 1.0);
    }

    [Fact]
    public void The_walker_makes_opening_words_longer_than_ten_only_with_the_switch_on()
    {
        int longerOn = 0, longerOff = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var on = StochasticWordGenerator.Generate(4, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(seed), parameters: With(true), nextWordKind: MelodicSegmentKind.Body);
            var off = StochasticWordGenerator.Generate(4, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(seed), parameters: With(false), nextWordKind: MelodicSegmentKind.Body);
            if (on.Length > 10) longerOn++;
            Assert.True(off.Length <= 10, $"seed {seed}: {off.Length} notes with the switch off");
            if (off.Length > 10) longerOff++;
        }
        // Mode 4's corpus opening words before any other word: about four in ten longer than ten notes.
        Assert.True(longerOn > 100, $"longer than ten with the switch on: {longerOn} of 400");
    }

    /// <summary>Through the studio's path: the tree's draft draws the count, generation obeys it.
    /// The suite's switch (the Walker tab) reaches both: off, no opening word passes ten notes.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void In_a_generated_antiphon_the_suites_switch_decides(bool on)
    {
        int longer = 0, made = 0;
        for (int seed = 1; seed <= 60; seed++)
        {
            var vm = new StructuralTimelineViewModel();
            var root = vm.ChantSuiteRoot;
            root.WordMaker = ChantWordMaker.Walker;
            root.WalkerParameters = With(on);
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            root.Children.Add(unit);
            vm.FinishTree(unit, new Random(seed * 31 + 1));
            root.NodeSeed = seed * 7919 + 1;
            var result = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .First(u => u.Genre == ChantLevelKind.Antiphon && !u.IsReprise);
            var first = result.Words.First(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty);
            if (first.Segment != MelodicSegmentKind.Initium) continue;
            made++;
            if (first.Schematic.Degrees.Length > 10) longer++;
        }
        Assert.True(made > 40, $"antiphons opening with an opening word: {made}");
        if (on)
            Assert.True(longer > 5, $"opening words longer than ten notes: {longer} of {made}");
        else
            Assert.Equal(0, longer);
    }
}
