using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Windows;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D294 hundredth amendment (his "1, build it" 2026-11-27): EACH ANTIPHON'S RANGE FROM A REAL
/// ANTIPHON — the library's version 7 holds each mode's antiphons by range, words and soundings
/// of the highest note, and the register tables counted by range; with the suite's switch on, a
/// Profile antiphon draws a real antiphon with about as many words as its plan and is made again,
/// the plan kept, until it sounds that antiphon's lowest and highest notes; with the second
/// switch, its highest note as often too. Both switches are off at start, and off changes nothing.
/// </summary>
public class AntiphonRangeTests
{
    private static WordMorphologyLibrary Newest()
        => WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value).Library!;

    [Fact]
    public void Version7_HoldsEachModesAntiphonsAndRangeTables_Version6None()
    {
        var lib = Newest();
        Assert.True(lib.Version >= 7);
        foreach (var t in lib.Register)
        {
            Assert.False(t.Antiphons.IsDefaultOrEmpty, $"mode {t.Mode}: no antiphons");
            Assert.False(t.ByRange.IsDefaultOrEmpty, $"mode {t.Mode}: no range tables");
            Assert.False(t.FirstNote.IsDefaultOrEmpty, $"mode {t.Mode}: no first notes");
            Assert.False(t.LastNote.IsDefaultOrEmpty, $"mode {t.Mode}: no last notes");
            // every range an antiphon has carries its tables, and no other
            var ranges = t.Antiphons.Select(a => (a.Low, a.High)).Distinct().OrderBy(r => r).ToList();
            Assert.Equal(ranges, t.ByRange.Select(r => (r.Low, r.High)).OrderBy(r => r).ToList());
            Assert.All(t.Antiphons, a =>
            {
                Assert.True(a.Low <= 0 && a.High >= 0 && a.Words >= 1 && a.TopSoundings >= 1 && a.Count >= 1);
            });
        }
        var v6 = WordMorphologyLibraryStore.Read(6).Library!;
        var v7 = WordMorphologyLibraryStore.Read(7).Library!;
        Assert.Equal(v6.Fingerprint, v7.Fingerprint); // version 7's word tables are version 6's
        // versions 8 and 9 (the hundred-and-first and -second amendments) change word rows only:
        // the range tables stand
        if (lib.Version is 8 or 9) Assert.Equal(v7.RegisterFingerprint, lib.RegisterFingerprint);
        Assert.All(v6.Register, t =>
        {
            Assert.True(t.Antiphons.IsDefaultOrEmpty);
            Assert.True(t.ByRange.IsDefaultOrEmpty);
        });
    }

    [Theory]
    [InlineData(1, 14)]
    [InlineData(6, 12)]
    [InlineData(8, 40)] // more words than nearly any antiphon: the band widens until twenty are in it
    public void TheRange_IsDrawnFromAnAntiphonWithAboutThePlansWords(int mode, int planned)
    {
        var tables = Newest().Register.Single(t => t.Mode == mode);
        var contract = ModalContract.Get(mode);
        var rng = new Random(mode * 1000 + planned);
        int band = Math.Max(1, (int)Math.Round(0.1 * planned));
        while (tables.Antiphons.Where(a => Math.Abs(a.Words - planned) <= band).Sum(a => a.Count) < 20) band++;
        for (int i = 0; i < 200; i++)
        {
            var draw = AntiphonRange.Draw(tables, planned, topAsInThatAntiphon: false, rng)!;
            Assert.InRange(draw.Drawn.Words, planned - band, planned + band);
            Assert.True(draw.TargetLow <= 0 && draw.TargetLow >= contract.AmbitusFloor);
            Assert.True(draw.TargetHigh >= contract.TenorDegree && draw.TargetHigh <= WordRegisterOptions.Default.HighestNote(mode));
            Assert.Null(draw.TopBudget);
        }
        var withTop = AntiphonRange.Draw(tables, planned, topAsInThatAntiphon: true, rng)!;
        Assert.Equal(withTop.Drawn.TopSoundings, withTop.TopBudget);
    }

    [Fact]
    public void OutsideADrawnAntiphon_TheRegisterIsAsBefore_InsideItTheRangesNotesWeigh()
    {
        var lib = Newest();
        var reg = WordRegister.For(lib, 6, WordRegisterOptions.Default)!;
        Assert.Equal(1.0, reg.EndsFactor(4, 4));
        double joinBefore = reg.JoinFactor(2, 1), moveBefore = reg.MoveFactor(2, 1);
        double keepBefore = reg.KeepChance([2, 3, 4, 3]);

        // a low-lying mode 6 antiphon: its highest note the reciting tone a (two steps above F)
        var tables = lib.Register.Single(t => t.Mode == 6);
        var low = tables.Antiphons.Where(a => a.High == 2).OrderByDescending(a => a.Count).First();
        var draw = new AntiphonRangeDraw
        {
            Mode = 6, Drawn = low, TargetLow = Math.Min(low.Low, 0), TargetHigh = 2, PlannedWords = low.Words,
        };
        using (AntiphonRangeScope.Begin(draw))
        {
            // a word starting and ending on the c, above that antiphon's top, weighs little
            Assert.True(reg.EndsFactor(4, 4) < 0.2, $"c to c {reg.EndsFactor(4, 4):0.000}");
            // a word on F weighs more than in the mode at large
            Assert.True(reg.EndsFactor(0, 0) > 1, $"F to F {reg.EndsFactor(0, 0):0.000}");
            // a word from a climbing to the c is kept less often than in the mode at large
            Assert.True(reg.KeepChance([2, 3, 4, 3]) < keepBefore, "a word above the top kept as often");
            // from the a, a step up into the next word weighs less
            Assert.True(reg.JoinFactor(2, 1) < joinBefore);
        }
        // the scope ends with the antiphon: as before again
        Assert.Equal(1.0, reg.EndsFactor(4, 4));
        Assert.Equal(joinBefore, reg.JoinFactor(2, 1));
        Assert.Equal(moveBefore, reg.MoveFactor(2, 1));
    }

    [Fact]
    public void WithTheSecondSwitch_AWordThatWouldSoundTheTopTooOften_IsNotKept()
    {
        var lib = Newest();
        var reg = WordRegister.For(lib, 1, WordRegisterOptions.Default)!;
        var entry = lib.Register.Single(t => t.Mode == 1).Antiphons.First(a => a.High == 5 && a.TopSoundings == 2);
        var draw = new AntiphonRangeDraw
        {
            Mode = 1, Drawn = entry, TargetLow = Math.Min(entry.Low, 0), TargetHigh = 5, TopBudget = 2, PlannedWords = entry.Words,
        };
        using (AntiphonRangeScope.Begin(draw))
        {
            draw.StartMaking();
            draw.Count([3, 4, 5, 4]); // one sounding of the top so far
            Assert.Equal(0, reg.KeepChance([4, 5, 4, 5])); // two more: three in all
            Assert.True(reg.KeepChance([4, 5, 4, 3]) > 0); // one more: two in all
            // the drawn range and the top twice: matched; the top once: not
            Assert.True(draw.Matches([[0, 3, 4, 5, 4], [3, 5, 4, draw.TargetLow, 0]]));
            Assert.False(draw.Matches([[0, 3, 4, 5, 4], [3, 4, draw.TargetLow, 0]]));
        }
    }

    private static ChantSuiteNode Suite(int mode, int seed, bool range, bool top, bool seedTree)
    {
        var root = new ChantSuiteNode
        {
            WordMaker = ChantWordMaker.Profile,
            WordMorphology = new WordMorphologySettings
            {
                RangeFromARealAntiphon = range ? true : null,
                HighestNoteAsOftenAsThatAntiphon = top ? true : null,
            },
        };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        root.Children.Add(unit);
        new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
        if (seedTree) root.NodeSeed = seed * 7919 + mode;
        return root;
    }

    private static List<int[]> Notes(ChantSuiteNode root, int seed)
        => [.. ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
            .SelectMany(u => u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
            .Select(w => w.Schematic.Degrees.ToArray())];

    [Fact]
    public void BothSwitchesOff_OrTheSecondAlone_TheAntiphonIsAsBefore()
    {
        for (int seed = 1; seed <= 6; seed++)
            foreach (bool seedTree in new[] { false, true })
            {
                var before = Notes(Suite(1, seed, range: false, top: false, seedTree), seed);
                var asDefault = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
                var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
                asDefault.Children.Add(unit);
                new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + 1));
                if (seedTree) asDefault.NodeSeed = seed * 7919 + 1;
                Assert.Equal(before, Notes(asDefault, seed));
                Assert.Equal(before, Notes(Suite(1, seed, range: false, top: true, seedTree), seed));
            }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(7)]
    public void SwitchOn_NearlyEveryAntiphonSoundsItsDrawnRange_ItsPlanKept_AndTheSameSeedGivesTheSameAntiphon(int mode)
    {
        AntiphonRange.AntiphonsDrawn = 0;
        AntiphonRange.AntiphonsSounded = 0;
        bool anyDiffers = false;
        const int seeds = 20;
        for (int seed = 1; seed <= seeds; seed++)
        {
            var root = Suite(mode, seed, range: true, top: false, seedTree: true);
            var unit = root.Children.OfType<ChantUnitNode>().Single();
            int planned = 0;
            void Count(ChantTimelineNode n) { if (n is WordNode) planned++; foreach (var c in n.Children) Count(c); }
            Count(unit);
            var made = Notes(root, seed);
            Assert.Equal(planned, made.Count); // the plan's words, one made word each
            Assert.Equal(made, Notes(Suite(mode, seed, range: true, top: false, seedTree: true), seed));
            if (!made.SequenceEqual(Notes(Suite(mode, seed, range: false, top: false, seedTree: true), seed),
                    EqualityComparer<int[]>.Create((a, b) => a!.SequenceEqual(b!), a => a.Length)))
                anyDiffers = true;
        }
        // each antiphon is drawn a range twice above (the second run checks the seed): count once
        Assert.Equal(2 * seeds, AntiphonRange.AntiphonsDrawn);
        // the trial: 95-99 in 100 sound it in modes 1, 6 and 7
        Assert.True(AntiphonRange.AntiphonsSounded >= 0.85 * 2 * seeds, $"mode {mode}: {AntiphonRange.AntiphonsSounded} of {2 * seeds} sounded the drawn range");
        Assert.True(anyDiffers, $"mode {mode}: the switch changed no antiphon");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void SecondSwitch_MostAntiphonsSoundTheirTopAsOftenAsTheDrawnAntiphon(int mode)
    {
        AntiphonRange.AntiphonsDrawn = 0;
        AntiphonRange.AntiphonsSounded = 0;
        const int seeds = 20;
        for (int seed = 1; seed <= seeds; seed++)
            Notes(Suite(mode, seed, range: true, top: true, seedTree: true), seed);
        Assert.Equal(seeds, AntiphonRange.AntiphonsDrawn);
        // the trial: 88 in 100 (mode 1) and 91 in 100 (mode 7) sound range and count exactly
        Assert.True(AntiphonRange.AntiphonsSounded >= 0.7 * seeds, $"mode {mode}: {AntiphonRange.AntiphonsSounded} of {seeds}");
    }

    [Fact]
    public void TheWalkerSuite_IsNotDrawnARange()
    {
        AntiphonRange.AntiphonsDrawn = 0;
        var root = Suite(1, 3, range: true, top: true, seedTree: true);
        root.WordMaker = ChantWordMaker.Walker;
        Notes(root, 3);
        Assert.Equal(0, AntiphonRange.AntiphonsDrawn);
    }

    [Fact]
    public void TheSwitches_AreSavedInTheRecipe()
    {
        var root = Suite(1, 1, range: true, top: true, seedTree: true);
        var recipe = ChantGenerationRecipeService.Build(root, 7, default, "test", "test", null, null);
        var back = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe))!;
        var opened = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(opened, back);
        Assert.True(opened.WordMorphology.RangeFromARealAntiphon);
        Assert.True(opened.WordMorphology.HighestNoteAsOftenAsThatAntiphon);

        var fresh = ChantGenerationRecipeService.Build(new ChantSuiteNode(), 7, default, "test", "test", null, null);
        var freshOpened = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshOpened, JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(fresh))!);
        Assert.Null(freshOpened.WordMorphology.RangeFromARealAntiphon);
        Assert.Null(freshOpened.WordMorphology.HighestNoteAsOftenAsThatAntiphon);
    }

    [Fact]
    public void TheFormulaMemory_GoesBackToASnapshot()
    {
        var memory = new FormulaMemory();
        var snapshot = memory.Snapshot();
        Assert.Equal(0, memory.Count);
        memory.RestoreTo(snapshot);
        Assert.Equal(0, memory.Count);
    }

    [Fact]
    public void TheProfileTab_SetsTheSuitesSwitches_TheSecondEnabledOnlyWithTheFirst()
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var suite = new ChantSuiteNode();
                var tab = new ProfileSettingsEditorControl { Target = suite };
                Assert.False(tab.RangeBox.IsChecked);
                Assert.False(tab.TopBox.IsEnabled);

                tab.RangeBox.IsChecked = true;
                Assert.True(suite.WordMorphology.RangeFromARealAntiphon);
                Assert.True(tab.TopBox.IsEnabled);

                tab.TopBox.IsChecked = true;
                Assert.True(suite.WordMorphology.HighestNoteAsOftenAsThatAntiphon);

                tab.RangeBox.IsChecked = false;
                Assert.Null(suite.WordMorphology.RangeFromARealAntiphon);
                Assert.False(tab.TopBox.IsEnabled);

                // a recipe opened into the suite shows in the tab
                suite.WordMorphology = new WordMorphologySettings { RangeFromARealAntiphon = true };
                Assert.True(tab.RangeBox.IsChecked);
                Assert.False(tab.TopBox.IsChecked);
                Assert.Equal(ProfileSettingsEditorControl.RangeTitle, Views.Help.HelpCard.GetTitle(tab.RangeBox));
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }
}
