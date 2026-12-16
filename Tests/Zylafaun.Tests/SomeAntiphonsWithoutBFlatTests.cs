using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D575 (his "1, build it" 2026-12-12): in modes 1, 5 and 6 a share of the antiphons sing no
/// B-flat of their own — a B with neither the E nor the F a tritone away within two notes is
/// natural there; a B with that F near stays flat. The Experimental tab's switch "Some antiphons
/// without B-flat", on at start, saved in the recipe. Degrees are steps above the final: in
/// mode 5 (final F) G = 1, A = 2, B = 3, c = 4, d = 5, e = 6, f = 7; in mode 1 (final D) F = 2,
/// G = 3, A = 4, B = 5, c = 6, d = 7.
/// </summary>
public class SomeAntiphonsWithoutBFlatTests
{
    private static ChantMelodyGenerator.ChantUnitResult Unit(ChantLevelKind genre, int mode, params int[][] words)
        => new(genre, "test", mode,
            words.Select((w, i) => new ChantMelodyGenerator.WordSchematic(
                MelodicSegmentKind.Body, $"w{i}",
                new ChantSchematic { Degrees = ImmutableArray.Create(w), Mode = mode })).ToList(),
            null);

    private static int Adj(ChantMelodyGenerator.ChantUnitResult u, int word, int note)
    {
        var a = u.Words[word].Schematic.SemitoneAdjustments;
        return a.IsDefaultOrEmpty ? 0 : a[note];
    }

    private static ModalColorOptions Every(int mode)
    {
        var share = new double[9];
        share[mode] = 1.0;
        return ModalColorOptions.Default with
        {
            SomeAntiphonsWithoutBFlat = true,
            AntiphonsWithoutBFlatShareByMode = ImmutableArray.Create(share),
        };
    }

    private static ChantMelodyGenerator.ChantUnitResult Run(ChantMelodyGenerator.ChantUnitResult unit, ModalColorOptions options)
    {
        var list = new List<ChantMelodyGenerator.ChantUnitResult> { unit };
        ContextualBColour.Apply(list, options);
        return list[0];
    }

    [Fact]
    public void In_such_an_antiphon_a_B_with_neither_E_nor_F_near_is_natural()
    {
        // Mode 5, "c d c B c d c": no F and no E within two notes of the B.
        var words = new[] { new[] { 4, 5, 4, 3, 4, 5, 4 } };
        var on = Run(Unit(ChantLevelKind.Antiphon, 5, words), Every(5));
        Assert.Equal(1, Adj(on, 0, 3));                    // raised from the mode's B-flat
        var off = Run(Unit(ChantLevelKind.Antiphon, 5, words), ModalColorOptions.Default);
        Assert.Equal(0, Adj(off, 0, 3));                   // the mode's own B-flat
    }

    [Fact]
    public void In_such_an_antiphon_a_B_with_the_F_near_stays_flat()
    {
        // Mode 5, "F A B A | c d c B c d": the first B has the F two notes back, the second none.
        var u = Run(Unit(ChantLevelKind.Antiphon, 5, new[] { 0, 2, 3, 2 }, new[] { 4, 5, 4, 3, 4, 5 }), Every(5));
        Assert.Equal(0, Adj(u, 0, 2));
        Assert.Equal(1, Adj(u, 1, 3));
    }

    [Fact]
    public void Mode_1_too_and_before_the_rule_of_the_line()
    {
        // Mode 1, "A G A B A G A": the B is the top of its line, which the second amendment
        // makes flat; in an antiphon with no B-flat of its own it is natural.
        var words = new[] { new[] { 4, 3, 4, 5, 4, 3, 4 } };
        Assert.Equal(0, Adj(Run(Unit(ChantLevelKind.Antiphon, 1, words), ModalColorOptions.Default), 0, 3));
        Assert.Equal(1, Adj(Run(Unit(ChantLevelKind.Antiphon, 1, words), Every(1)), 0, 3));
    }

    [Fact]
    public void Only_antiphons_and_only_the_modes_that_have_a_share()
    {
        var words = new[] { new[] { 4, 5, 4, 3, 4, 5, 4 } };
        // A hymn in mode 5 keeps the mode's B-flat.
        Assert.Equal(0, Adj(Run(Unit(ChantLevelKind.Hymn, 5, words), Every(5)), 0, 3));
        // The shares as shipped give modes 1, 5 and 6 only.
        var shares = ModalColorOptions.Default.AntiphonsWithoutBFlatShareByMode;
        Assert.Equal(new[] { 0.0, 0.25, 0.0, 0.0, 0.0, 0.30, 0.14, 0.0, 0.0 }, shares.ToArray());
        // Mode 7 (its own B natural): nothing changes with the switch on.
        var seven = new[] { new[] { 1, 2, 1, 0, 1, 2 } };
        Assert.Equal(
            Adj(Run(Unit(ChantLevelKind.Antiphon, 7, seven), ModalColorOptions.Default), 0, 1),
            Adj(Run(Unit(ChantLevelKind.Antiphon, 7, seven), ModalColorOptions.Default with { SomeAntiphonsWithoutBFlat = true }), 0, 1));
    }

    [Fact]
    public void The_share_of_antiphons_is_the_share_asked_for_and_the_same_notes_answer_the_same()
    {
        var rng = new Random(20261212);
        var shares = ModalColorOptions.Default.AntiphonsWithoutBFlatShareByMode;
        foreach (int mode in new[] { 1, 5, 6 })
        {
            int drawn = 0; const int n = 4000;
            for (int k = 0; k < n; k++)
            {
                var notes = Enumerable.Range(0, 20 + rng.Next(40)).Select(i => (W: 0, N: i, Deg: rng.Next(-3, 9))).ToList();
                bool a = ContextualBColour.SingsNoBFlatOfItsOwn(mode, notes, shares);
                Assert.Equal(a, ContextualBColour.SingsNoBFlatOfItsOwn(mode, notes, shares));
                if (a) drawn++;
            }
            Assert.InRange((double)drawn / n, shares[mode] - 0.03, shares[mode] + 0.03);
        }
        var some = new List<(int W, int N, int Deg)> { (0, 0, 1), (0, 1, 2), (0, 2, 3) };
        Assert.False(ContextualBColour.SingsNoBFlatOfItsOwn(3, some, shares));
        Assert.False(ContextualBColour.SingsNoBFlatOfItsOwn(12, some, shares));
    }

    [Fact]
    public void The_pass_alone_has_the_rule_off_the_suite_has_it_on()
    {
        Assert.False(ModalColorOptions.Default.SomeAntiphonsWithoutBFlat);
        Assert.True(new ChantSuiteNode().SomeAntiphonsWithoutBFlat);
    }

    [Fact]
    public void The_switch_is_saved_with_the_melody_and_read_back_and_a_reset_turns_it_on()
    {
        var suite = new ChantSuiteNode();
        var recipe = ChantGenerationRecipeService.Build(suite, 5, RhythmApproach.PseudoMetric, "System", "", null, null);
        Assert.Null(recipe.SomeAntiphonsWithoutBFlat);          // on: nothing written

        suite.SomeAntiphonsWithoutBFlat = false;
        var offRecipe = ChantGenerationRecipeService.Build(suite, 5, RhythmApproach.PseudoMetric, "System", "", null, null);
        Assert.False(offRecipe.SomeAntiphonsWithoutBFlat);
        var back = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(back, offRecipe);
        Assert.False(back.SomeAntiphonsWithoutBFlat);
        ChantGenerationRecipeService.ApplyToSuite(back, recipe);
        Assert.True(back.SomeAntiphonsWithoutBFlat);
    }

    [Fact]
    public void The_Experimental_tabs_box_is_ticked_at_start_and_sets_the_suites_switch()
    {
        TestApplication.RunOnApplicationThread(() =>
        {
            var suite = new ChantSuiteNode();
            var tab = new Zylafaun.Views.Controls.ExperimentalSettingsEditorControl { Target = suite };
            Assert.Equal("Some antiphons without B-flat", tab.WithoutBFlatBox.Content);
            Assert.True(tab.WithoutBFlatBox.IsChecked);
            Assert.False(tab.VaryModeBox.IsChecked);

            tab.WithoutBFlatBox.IsChecked = false;
            Assert.False(suite.SomeAntiphonsWithoutBFlat);
            Assert.False(suite.VaryModeBetweenUnits);          // the other box's switch is untouched

            suite.SomeAntiphonsWithoutBFlat = true;            // a recipe read back, a Reset
            Assert.True(tab.WithoutBFlatBox.IsChecked);
        });
    }

    [Fact]
    public void Generated_antiphons_of_mode_5_with_the_switch_off_differ_only_in_the_colour_of_their_Bs()
    {
        // Same seed, switch on and off: the degrees are the same note for note; with the switch
        // on some antiphons have B's raised that the switch off leaves the mode's B-flat.
        int raisedOn = 0, raisedOff = 0, antiphonsChanged = 0;
        for (int seed = 1; seed <= 30; seed++)
        {
            var on = Antiphon(5, seed, true);
            var off = Antiphon(5, seed, false);
            Assert.Equal(off.Degrees, on.Degrees);
            int a = on.Adjust.Count(x => x > 0), b = off.Adjust.Count(x => x > 0);
            raisedOn += a; raisedOff += b;
            if (!on.Adjust.SequenceEqual(off.Adjust)) antiphonsChanged++;
            Assert.True(a >= b);
        }
        Assert.True(raisedOn > raisedOff);
        Assert.InRange(antiphonsChanged, 3, 18);                // three in ten of thirty, loosely
    }

    private static (int[] Degrees, int[] Adjust) Antiphon(int mode, int seed, bool withoutBFlat)
    {
        var vm = new StructuralTimelineViewModel();
        var root = vm.ChantSuiteRoot;
        root.SomeAntiphonsWithoutBFlat = withoutBFlat;
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        root.Children.Add(unit);
        vm.FinishTree(unit, new Random(seed * 31 + mode));
        root.NodeSeed = seed * 7919 + mode;
        var u = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
            .First(x => x.Genre == ChantLevelKind.Antiphon && !x.IsReprise);
        var degrees = new List<int>(); var adjust = new List<int>();
        foreach (var w in u.Words)
        {
            if (w.IsRest || w.Schematic.Degrees.IsDefaultOrEmpty) continue;
            var d = w.Schematic.Degrees; var a = w.Schematic.SemitoneAdjustments;
            for (int i = 0; i < d.Length; i++)
            {
                degrees.Add(d[i]);
                adjust.Add(!a.IsDefaultOrEmpty && a.Length == d.Length ? a[i] : 0);
            }
        }
        return (degrees.ToArray(), adjust.ToArray());
    }
}
