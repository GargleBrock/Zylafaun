using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D435 ninth amendment (2026-12-10): the tree's draft makes each word under the suite's
/// Walker record (the Walker tab's settings, with the unit's overrides). The draft's note count is
/// the count generation obeys for the opening word and the ordinary words, so "Note count from the
/// corpus" at 0 acts only when it reaches the draft: an ordinary word then has three to six notes,
/// the opening word two to six, as before those counts were drawn from the corpus.</summary>
[Collection("WalkerGolden")] // the studio path sets the ambient Walker record: run apart from parallel tests
public class DraftUnderTheSuitesWalkerRecordTests
{
    private static readonly WalkerParameters CountsNotFromCorpus = WalkerParameters.Default with
    {
        Opening = WalkerParameters.Default.Opening with { NoteCountFromCorpus = false },
        OrdinaryWords = WalkerParameters.Default.OrdinaryWords with { NoteCountFromCorpus = false }
    };

    /// <summary>The sounding words of 40 generated Walker antiphons of a mode: the antiphon's
    /// opening word's note counts, and the ordinary words'.</summary>
    private static (List<int> Opening, List<int> Ordinary) Counts(
        int mode, WalkerParameters? suiteRecord = null, WalkerParameterOverrides? unitOverrides = null)
    {
        var opening = new List<int>();
        var ordinary = new List<int>();
        for (int seed = 1; seed <= 40; seed++)
        {
            var vm = new StructuralTimelineViewModel();
            var root = vm.ChantSuiteRoot;
            root.WordMaker = ChantWordMaker.Walker;
            if (suiteRecord is not null) root.WalkerParameters = suiteRecord;
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode, WalkerOverrides = unitOverrides };
            root.Children.Add(unit);
            vm.FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            var result = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .First(u => u.Genre == ChantLevelKind.Antiphon && !u.IsReprise);
            var sounding = result.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty).ToList();
            if (sounding.Count == 0) continue;
            if (sounding[0].Segment == MelodicSegmentKind.Initium)
                opening.Add(sounding[0].Schematic.Degrees.Length);
            ordinary.AddRange(sounding.Where(w => w.Segment == MelodicSegmentKind.Body)
                .Select(w => w.Schematic.Degrees.Length));
        }
        return (opening, ordinary);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void At_the_start_values_ordinary_words_of_one_note_are_made(int mode)
    {
        var (_, ordinary) = Counts(mode);
        Assert.True(ordinary.Count > 200, $"ordinary words: {ordinary.Count}");
        Assert.Contains(1, ordinary);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    public void The_suites_count_switches_reach_the_draft(int mode)
    {
        var (opening, ordinary) = Counts(mode, CountsNotFromCorpus);
        Assert.True(ordinary.Count > 200, $"ordinary words: {ordinary.Count}");
        Assert.True(opening.Count > 30, $"opening words: {opening.Count}");
        Assert.All(ordinary, c => Assert.InRange(c, 3, 6));
        Assert.All(opening, c => Assert.InRange(c, 2, 6));
    }

    [Fact]
    public void A_units_override_reaches_the_draft()
    {
        var (_, ordinary) = Counts(1, unitOverrides: new WalkerParameterOverrides { OrdinaryNoteCountFromCorpus = false });
        Assert.True(ordinary.Count > 200, $"ordinary words: {ordinary.Count}");
        Assert.All(ordinary, c => Assert.InRange(c, 3, 6));
    }
}
