using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D574 (2026-12-11, his "1."): in modes 3, 4, 7 and 8 an F and a B a tritone apart with one note
/// between them are weighed by <see cref="FAndBFigures"/> in both word makers, on a switch in each,
/// on at start.
/// </summary>
[Collection("WalkerGolden")]
public class FAndBFiguresTests
{
    // Steps from the final. Modes 3 and 4 (final E): F = 1, G = 2, A = 3, B = 4, C = 5, F above = 8.
    // Modes 7 and 8 (final G): F = -1, G = 0, A = 1, B = 2, C = 3, F above = 6.

    [Theory]
    [InlineData(3, 1, 3, 4, 0.0295)]   // F A B
    [InlineData(3, 1, 2, 4, 0.0653)]   // F G B
    [InlineData(3, 4, 3, 1, 0.0139)]   // B A F
    [InlineData(3, 4, 2, 1, 0.0064)]   // B G F
    [InlineData(4, 1, 3, 4, 0.0585)]
    [InlineData(4, 4, 3, 1, 0.0050)]
    [InlineData(7, -1, 1, 2, 0.0187)]  // F A B, the final G
    [InlineData(7, 2, 0, -1, 0.3133)]  // B G F
    [InlineData(8, -1, 0, 2, 0.0050)]  // F G B
    [InlineData(8, 2, 1, -1, 0.3501)]  // B A F
    [InlineData(3, -6, -4, -3, 0.0295)] // F A B an octave lower
    [InlineData(7, 2, 4, 6, 0.187)]    // B D F, the F a fifth above
    [InlineData(4, 8, 5, 4, 1.338)]    // F C B, the F a fifth above
    public void AFigure_HasItsModesWeight(int mode, int before, int middle, int last, double weight)
        => Assert.Equal(weight, FAndBFigures.Weight(mode, before, middle, last));

    [Fact]
    public void AnyOtherThreeNotes_Weigh1()
    {
        Assert.Equal(1, FAndBFigures.Weight(3, 1, 3, 5));      // F A C
        Assert.Equal(1, FAndBFigures.Weight(3, 2, 3, 4));      // G A B
        Assert.Equal(1, FAndBFigures.Weight(3, 4, 5, 4));      // B C B
        Assert.Equal(1, FAndBFigures.Weight(3, -6, -3, 4));    // a low F and a B an octave and a fourth above
        Assert.Equal(1, FAndBFigures.Weight(3, 1, 4, 4));      // F B B: a figure the table does not name
        Assert.Equal(1, FAndBFigures.Weight(3, null, 3, 4));   // no note known before
    }

    [Fact]
    public void Modes1_2_5_6And9_AreNotWeighed()
    {
        foreach (int mode in new[] { 0, 1, 2, 5, 6, 9 })
            for (int a = -8; a <= 12; a++)
                for (int b = -8; b <= 12; b++)
                    for (int c = -8; c <= 12; c++)
                        Assert.Equal(1, FAndBFigures.Weight(mode, a, b, c));
        Assert.Equal([3, 4, 7, 8], FAndBFigures.Weights.Select(w => w.Mode).Distinct().OrderBy(m => m));
    }

    [Fact]
    public void EveryLineOfTheTable_IsAnFAndABWithOneNoteBetween_NamedOnce()
    {
        Assert.All(FAndBFigures.Weights, w =>
        {
            Assert.Equal(3, w.Figure.Length);
            Assert.True((w.Figure[0] == 'F' && w.Figure[2] == 'B') || (w.Figure[0] == 'B' && w.Figure[2] == 'F'), w.Figure);
            Assert.InRange(w.Weight, 0.005, 5);
        });
        Assert.Equal(FAndBFigures.Weights.Length,
            FAndBFigures.Weights.Select(w => (w.Mode, w.FBelow, w.Figure)).Distinct().Count());
        // the four figures the antiphons avoid are weighed below 1 in each of the four modes
        foreach (int mode in new[] { 3, 4, 7, 8 })
            foreach (string figure in new[] { "FAB", "FGB", "BAF", "BGF" })
                Assert.Contains(FAndBFigures.Weights, w => w.Mode == mode && w.FBelow && w.Figure == figure && w.Weight < 1);
    }

    private sealed class CountingRandom(int seed) : Random(seed)
    {
        public int Drawn;
        public override double NextDouble() { Drawn++; return base.NextDouble(); }
    }

    [Fact]
    public void AWordWithoutAFigure_IsKept_AndNothingIsDrawn()
    {
        var rng = new CountingRandom(1);
        Assert.True(FAndBFigures.Keeps(7, 0, [0, 1, 2, 3, 2, 1], rng));       // G A B C B A
        Assert.True(FAndBFigures.Keeps(1, -1, [2, 4, 5], rng));
        Assert.Equal(0, rng.Drawn);
    }

    [Fact]
    public void AWordWithAFigure_IsKeptByItsWeight_TheNoteBeforeCounted()
    {
        double Share(int? before, params int[] word)
        {
            var rng = new Random(5);
            int kept = 0;
            for (int i = 0; i < 20000; i++) if (FAndBFigures.Keeps(7, before, word, rng)) kept++;
            return kept / 20000.0;
        }
        Assert.InRange(Share(null, 2, 0, -1), 0.29, 0.34);            // B G F inside the word: 0.3133
        Assert.InRange(Share(2, 0, -1), 0.29, 0.34);                  // the B the word before's last note
        Assert.InRange(Share(null, 2, 0, -1, 1, 0, 2, 0, -1), 0.08, 0.12); // B G F twice: 0.098
    }

    // ── the two word makers ──

    private static int Figures(IReadOnlyList<int> notes, int mode)
    {
        int final = mode is 3 or 4 ? 4 : 6, n = 0;
        int Letter(int d) => (((d + final) % 7) + 7) % 7;
        for (int i = 2; i < notes.Count; i++)
        {
            int a = notes[i - 2], c = notes[i];
            if ((Letter(a) == 5 && Letter(c) == 1 && c - a == 3) || (Letter(a) == 1 && Letter(c) == 5 && a - c == 3)) n++;
        }
        return n;
    }

    private static List<int> Antiphon(ChantWordMaker maker, int mode, int seed, bool on)
    {
        var vm = new StructuralTimelineViewModel();
        var root = vm.ChantSuiteRoot;
        root.WordMaker = maker;
        if (!on)
        {
            root.WalkerParameters = root.WalkerParameters with
            {
                IntervalWeights = root.WalkerParameters.IntervalWeights with { FAndBAsInTheAntiphons = false }
            };
            root.WordMorphology = (root.WordMorphology ?? new WordMorphologySettings()) with { FAndBAsInTheAntiphons = false };
        }
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        root.Children.Add(unit);
        vm.FinishTree(unit, new Random(seed * 31 + mode));
        root.NodeSeed = seed * 7919 + mode;
        var made = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
            .First(x => x.Genre == ChantLevelKind.Antiphon && !x.IsReprise);
        return made.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty)
            .SelectMany(w => w.Schematic.Degrees).ToList();
    }

    [Theory]
    [InlineData(ChantWordMaker.Walker)]
    [InlineData(ChantWordMaker.Profile)]
    public void GeneratedAntiphons_OfTheFourModes_SingFewerThanHalfAsMany_WithTheSwitchOn(ChantWordMaker maker)
    {
        // the Profile sings few of them in one mode, so the four modes are counted together
        int on = 0, off = 0;
        foreach (int mode in new[] { 3, 4, 7, 8 })
            for (int seed = 1; seed <= 60; seed++)
            {
                on += Figures(Antiphon(maker, mode, seed, on: true), mode);
                off += Figures(Antiphon(maker, mode, seed, on: false), mode);
            }
        Assert.True(off >= 20, $"{maker}: only {off} figures without the weights");
        Assert.True(2 * on < off, $"{maker}: {on} figures with the weights, {off} without");
    }

    [Theory]
    [InlineData(ChantWordMaker.Walker)]
    [InlineData(ChantWordMaker.Profile)]
    public void InModes1_2_5And6_TheSwitchChangesNoNote(ChantWordMaker maker)
    {
        foreach (int mode in new[] { 1, 2, 5, 6 })
            for (int seed = 1; seed <= 4; seed++)
                Assert.Equal(Antiphon(maker, mode, seed, on: false), Antiphon(maker, mode, seed, on: true));
    }

    // ── the switches ──

    [Fact]
    public void BothSwitches_AreOnAtStart_AndSavedInTheRecipeWhenOff()
    {
        var root = new ChantSuiteNode();
        Assert.True(root.WalkerParameters.IntervalWeights.FAndBAsInTheAntiphons);
        Assert.True(root.WordMorphology?.FAndBAsInTheAntiphons != false);
        Assert.False(new WordMorphologySettings { FAndBAsInTheAntiphons = false }.IsEmpty);

        root.WalkerParameters = root.WalkerParameters with
        {
            IntervalWeights = root.WalkerParameters.IntervalWeights with { FAndBAsInTheAntiphons = false }
        };
        root.WordMorphology = new WordMorphologySettings { FAndBAsInTheAntiphons = false };
        var recipe = ChantGenerationRecipeService.Build(root, 7, default, "test", "test", null, null);
        var back = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe))!;
        var opened = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(opened, back);
        Assert.False(opened.WalkerParameters.IntervalWeights.FAndBAsInTheAntiphons);
        Assert.False(opened.WordMorphology.FAndBAsInTheAntiphons);

        // a Walker record saved before the switch existed opens with it on
        Assert.True(JsonSerializer.Deserialize<WalkerParameters>("{\"IntervalWeights\":{\"Step\":3}}")!
            .IntervalWeights.FAndBAsInTheAntiphons);
    }

    [Fact]
    public void AUnitsOrPhrasesOverride_CarriesTheWalkersSwitch()
    {
        var off = new WalkerParameterOverrides { FAndBAsInTheAntiphons = false };
        Assert.False(off.IsEmpty);
        var applied = off.Apply(WalkerParameters.Default);
        Assert.False(applied.IntervalWeights.FAndBAsInTheAntiphons);
        Assert.Equal(WalkerParameters.Default.IntervalWeights.Step, applied.IntervalWeights.Step);
        Assert.True(new WalkerParameterOverrides { MaxLeap = 3 }.Apply(WalkerParameters.Default).IntervalWeights.FAndBAsInTheAntiphons);
    }

    [Fact]
    public void TheProfileTab_HasTheBox_TickedAtStart()
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                var suite = new ChantSuiteNode();
                var tab = new ProfileSettingsEditorControl { Target = suite };
                Assert.True(tab.FAndBBox.IsChecked);
                Assert.True(tab.FAndBBox.IsEnabled);

                tab.FAndBBox.IsChecked = false;
                Assert.False(suite.WordMorphology.FAndBAsInTheAntiphons);

                // another setting of the tab leaves it off
                tab.RangeBox.IsChecked = true;
                Assert.False(suite.WordMorphology.FAndBAsInTheAntiphons);

                tab.FAndBBox.IsChecked = true;
                Assert.Null(suite.WordMorphology.FAndBAsInTheAntiphons);

                // a recipe opened into the suite shows in the tab
                suite.WordMorphology = new WordMorphologySettings { FAndBAsInTheAntiphons = false };
                Assert.False(tab.FAndBBox.IsChecked);
                Assert.Equal(ProfileSettingsEditorControl.FAndBTitle, Views.Help.HelpCard.GetTitle(tab.FAndBBox));
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        Assert.Null(error);
    }
}
