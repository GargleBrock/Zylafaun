using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>The tests that turn the process-wide switches of 2026-12-02 off and on: run alone.</summary>
[CollectionDefinition("PhraseSwitches", DisableParallelization = true)]
public sealed class PhraseSwitchesCollection { }

/// <summary>
/// D517 third amendment and D512 first amendment (his "1, build it" 2026-12-02): A GENERATED
/// ANTIPHON'S PHRASE ENDS WITH EACH CADENCE WORD INSIDE IT (a closing cadence on the final, a medial
/// cadence on the reciting tone), and a Profile word opening a phrase is joined to the note before
/// it by the word-to-word table, as a word inside a phrase is; D512 second amendment (his "1, build
/// it." 2026-12-03): after a cadence word, by the antiphons' own joins after that kind of cadence.
/// </summary>
[Collection("PhraseSwitches")]
public class PhrasesEndAtCadencesTests
{
    private static List<ChantMelodyGenerator.ChantUnitResult> Antiphons(int mode, int count)
    {
        var results = new List<ChantMelodyGenerator.ChantUnitResult>();
        for (int seed = 1; seed <= count; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            results.AddRange(ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .Where(u => u.Genre == ChantLevelKind.Antiphon));
        }
        return results;
    }

    [Fact]
    public void A_generated_antiphon_has_one_phrase_or_more_each_before_the_last_ending_with_a_cadence_word()
    {
        var antiphons = Antiphons(1, 40);
        Assert.Equal(40, antiphons.Count);
        int onePhrase = 0;
        foreach (var a in antiphons)
        {
            var starts = a.PhraseStartIndices!;
            Assert.InRange(starts.Count, 1, AntiphonPlan.LayoutMaxPhrases);
            if (starts.Count == 1) onePhrase++;
            foreach (int s in starts.Skip(1))
            {
                // the last sounding word before the phrase's start
                var before = a.Words.Take(s).Last(w => !w.IsRest);
                Assert.True(before.Segment is MelodicSegmentKind.Termination or MelodicSegmentKind.Mediatio,
                    $"a phrase ends with {before.Segment}");
            }
        }
        // the antiphons of mode 1: 36% of one phrase
        Assert.InRange(onePhrase, 6, 24);
    }

    [Fact]
    public void With_the_switch_off_the_plan_has_the_staff_line_phrases()
    {
        try
        {
            AntiphonPlanOptions.Current = AntiphonPlanOptions.Default with { PhrasesEndAtCadences = false };
            for (int seed = 1; seed <= 60; seed++)
            {
                var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
                new StructuralTimelineViewModel().FinishTree(unit, new Random(seed), maxDepth: 2);
                Assert.InRange(unit.Children.OfType<PhraseNode>().Count(), 2, 8);
            }
        }
        finally { AntiphonPlanOptions.Current = AntiphonPlanOptions.Default; }
    }

    /// <summary>D517 fourth amendment (his "2, build it." 2026-12-07): the plan reads its switch
    /// — on (the start), the phrases and their numbers of words are one real antiphon's; off,
    /// each is drawn on its own, as the third amendment built it.</summary>
    [Fact]
    public void The_plan_reads_the_switch_for_a_real_antiphons_layout()
    {
        static IEnumerable<int> Layout(IReadOnlyList<AntiphonPlan.PlannedPhrase> plan) => plan.Select(p => p.Words.Length);
        try
        {
            for (int seed = 0; seed < 200; seed++)
                Assert.Equal(Layout(AntiphonPlan.Draw(new Random(seed), 1, layoutFromARealAntiphon: true)), Layout(AntiphonPlan.Draw(new Random(seed), 1)));
            AntiphonPlanOptions.Current = AntiphonPlanOptions.Default with { LayoutFromARealAntiphon = false };
            for (int seed = 0; seed < 200; seed++)
            {
                var plan = AntiphonPlan.Draw(new Random(seed), 1);
                Assert.Equal(Layout(AntiphonPlan.Draw(new Random(seed), 1, layoutFromARealAntiphon: false)), Layout(plan));
                Assert.InRange(plan.Count, 1, AntiphonPlan.CadenceMaxPhrases);
            }
        }
        finally { AntiphonPlanOptions.Current = AntiphonPlanOptions.Default; }
    }

    /// <summary>Of the words opening a phrase after the first, the share (%) whose first note is the
    /// note sounded just before, and how many.</summary>
    private static (double Share, int Words) RepeatsAtPhraseStarts(int mode, int count)
    {
        int words = 0, repeats = 0;
        foreach (var a in Antiphons(mode, count))
            foreach (int s in a.PhraseStartIndices!.Skip(1))
            {
                var before = a.Words.Take(s).LastOrDefault(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty);
                var opening = a.Words.Skip(s).FirstOrDefault(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty);
                if (before is null || opening is null) continue;
                words++;
                if (opening.Schematic.Degrees[0] == before.Schematic.Degrees[^1]) repeats++;
            }
        return (words == 0 ? 0 : 100.0 * repeats / words, words);
    }

    [Fact]
    public void A_profile_word_opening_a_phrase_is_joined_to_the_note_before_it()
    {
        // the trial (720 suites, mode 7): a phrase's first word repeats the note before it 48% with
        // the join, 28% without (the antiphons 29%): the word-to-word table repeats a note more often.
        // Both arms without the second amendment, which weighs that join by its own table.
        (double Share, int Words) on, off;
        try
        {
            WordRegisterOptions.Current = WordRegisterOptions.Default with { JoinAfterCadenceWords = false };
            on = RepeatsAtPhraseStarts(7, 120);
            WordRegisterOptions.Current = WordRegisterOptions.Default with { JoinAfterCadenceWords = false, JoinAcrossPhraseStarts = false };
            off = RepeatsAtPhraseStarts(7, 120);
        }
        finally { WordRegisterOptions.Current = WordRegisterOptions.Default; }
        Assert.True(on.Words >= 60 && off.Words >= 60, $"{on.Words} and {off.Words} phrase openings");
        Assert.True(on.Share > off.Share + 8, $"repeats at a phrase start: join on {on.Share:0.0}%, off {off.Share:0.0}%");
    }

    [Fact]
    public void A_profile_word_opening_a_phrase_after_a_cadence_word_is_joined_as_the_antiphons_join_after_it()
    {
        // D512 second amendment. The trial (720 suites, mode 7): a phrase's first word repeats the
        // note before it 26.3% with the antiphons' joins after a cadence word, 48.0% with the
        // word-to-word table's (the antiphons 29.0%).
        var after = RepeatsAtPhraseStarts(7, 120);
        (double Share, int Words) table;
        try
        {
            WordRegisterOptions.Current = WordRegisterOptions.Default with { JoinAfterCadenceWords = false };
            table = RepeatsAtPhraseStarts(7, 120);
        }
        finally { WordRegisterOptions.Current = WordRegisterOptions.Default; }
        Assert.True(after.Words >= 60 && table.Words >= 60, $"{after.Words} and {table.Words} phrase openings");
        Assert.True(after.Share < table.Share - 8,
            $"repeats at a phrase start: the joins after a cadence word {after.Share:0.0}%, the word-to-word table {table.Share:0.0}%");
        Assert.InRange(after.Share, 15, 40);
    }
}
