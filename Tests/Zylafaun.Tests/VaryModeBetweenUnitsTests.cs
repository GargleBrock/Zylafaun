using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// D572: the Experimental tab's "Vary mode between chant units" — a drawn mode for each
/// chant unit, never the same twice in a row, the last unit's the first's.
/// </summary>
public class VaryModeBetweenUnitsTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(9)]
    public void Two_units_in_a_row_never_share_a_mode_and_the_last_is_the_first(int units)
    {
        var none = Enumerable.Repeat(-1, units).ToList();
        for (int seed = 0; seed < 500; seed++)
        {
            int first = seed % 8 + 1;
            var modes = UnitModeVariation.Draw(first, none, keep: null, new Random(seed));
            Assert.Equal(first, modes[0]);
            Assert.Equal(first, modes[^1]);
            for (int i = 1; i < units; i++)
                Assert.NotEqual(modes[i - 1], modes[i]);
            Assert.All(modes, m => Assert.InRange(m, 1, 8));
        }
    }

    [Fact]
    public void The_units_between_take_every_mode_and_the_first_only_away_from_the_ends()
    {
        // Five units, the first and last in mode 1: the second and fourth stand beside them and
        // take any other mode; the third stands beside neither and may be in mode 1 again.
        var beside = new HashSet<int>();
        var middle = new HashSet<int>();
        var none = new List<int> { -1, -1, -1, -1, -1 };
        for (int seed = 0; seed < 500; seed++)
        {
            var modes = UnitModeVariation.Draw(1, none, null, new Random(seed));
            beside.Add(modes[1]);
            beside.Add(modes[3]);
            middle.Add(modes[2]);
        }
        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7, 8 }, beside.OrderBy(m => m).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, middle.OrderBy(m => m).ToArray());
    }

    [Fact]
    public void A_repeated_unit_takes_the_mode_of_the_unit_it_repeats()
    {
        // The antiphonal form: antiphon, psalm tone, Gloria Patri, the antiphon again.
        var reprise = new List<int> { -1, -1, -1, 0 };
        // A form with a repeat in its middle: the second unit sung again as the fourth.
        var middle = new List<int> { -1, -1, -1, 1, -1, -1 };
        for (int seed = 0; seed < 300; seed++)
        {
            var a = UnitModeVariation.Draw(7, reprise, null, new Random(seed));
            Assert.Equal(7, a[3]);
            Assert.NotEqual(7, a[2]);
            var b = UnitModeVariation.Draw(3, middle, null, new Random(seed));
            Assert.Equal(b[1], b[3]);
            Assert.NotEqual(b[2], b[1]);
            Assert.NotEqual(b[4], b[3]);
            Assert.Equal(3, b[^1]);
        }
    }

    [Fact]
    public void A_kept_unit_keeps_its_mode_and_its_neighbours_avoid_it()
    {
        var none = new List<int> { -1, -1, -1, -1, -1 };
        var keep = new List<int?> { null, null, 6, null, null };
        for (int seed = 0; seed < 300; seed++)
        {
            var modes = UnitModeVariation.Draw(1, none, keep, new Random(seed));
            Assert.Equal(6, modes[2]);
            Assert.NotEqual(6, modes[1]);
            Assert.NotEqual(6, modes[3]);
        }
    }

    [Fact]
    public void Two_units_stay_in_one_mode_and_one_unit_takes_the_first()
    {
        Assert.Equal(new[] { 5, 5 }, UnitModeVariation.Draw(5, new List<int> { -1, -1 }, null, new Random(1)));
        Assert.Equal(new[] { 2 }, UnitModeVariation.Draw(2, new List<int> { -1 }, null, new Random(1)));
    }

    private static ChantSuiteNode Suite(bool vary, int mode, int seed)
    {
        var vm = new StructuralTimelineViewModel { Seed = seed };
        var suite = vm.ChantSuiteRoot;
        suite.Mode = mode;
        suite.FramingMode = mode;
        suite.Assemblage = Zylafaun.Services.Generators.GregorianChant.Structure.AssemblageKind.MassOrdinary;
        suite.VaryModeBetweenUnits = vary;
        vm.FinishTree(suite, maxDepth: 2);
        return suite;
    }

    [Fact]
    public void On_each_unit_and_everything_inside_it_carries_its_drawn_mode()
    {
        bool anyVaried = false;
        for (int seed = 1; seed <= 20; seed++)
        {
            var suite = Suite(vary: true, mode: 1, seed: seed);
            var units = suite.Children.OfType<ChantUnitNode>().ToList();
            Assert.Equal(5, units.Count);
            Assert.Equal(1, units[0].Mode);
            Assert.Equal(1, units[^1].Mode);
            for (int i = 1; i < units.Count; i++)
                Assert.NotEqual(units[i - 1].Mode, units[i].Mode);
            foreach (var u in units)
                foreach (var p in u.Children)
                    Assert.Equal(u.Mode, p.Mode);
            anyVaried |= units.Skip(1).SkipLast(1).Any(u => u.Mode != 1);
        }
        Assert.True(anyVaried);
    }

    [Fact]
    public void On_the_same_seed_gives_the_same_modes()
    {
        var a = Suite(vary: true, mode: 4, seed: 77).Children.OfType<ChantUnitNode>().Select(u => u.Mode).ToArray();
        var b = Suite(vary: true, mode: 4, seed: 77).Children.OfType<ChantUnitNode>().Select(u => u.Mode).ToArray();
        Assert.Equal(a, b);
    }

    [Fact]
    public void Off_every_unit_is_in_the_suites_mode()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var suite = Suite(vary: false, mode: 3, seed: seed);
            Assert.All(suite.Children.OfType<ChantUnitNode>(), u => Assert.Equal(3, u.Mode));
        }
    }

    [Fact]
    public void On_leaves_the_rest_of_the_tree_as_it_would_be_off()
    {
        // The draw has a stream of its own: the units' phrases are laid out alike, on and off,
        // in the units whose mode the draw did not change (the first and the last).
        var on = Suite(vary: true, mode: 1, seed: 11).Children.OfType<ChantUnitNode>().ToList();
        var off = Suite(vary: false, mode: 1, seed: 11).Children.OfType<ChantUnitNode>().ToList();
        Assert.Equal(off.Count, on.Count);
        foreach (int i in new[] { 0, on.Count - 1 })
            Assert.Equal(
                off[i].Children.OfType<PhraseNode>().Select(p => p.PhraseTypeKind).ToArray(),
                on[i].Children.OfType<PhraseNode>().Select(p => p.PhraseTypeKind).ToArray());
    }

    [Fact]
    public void The_switch_is_saved_with_the_melody_and_read_back()
    {
        var suite = Suite(vary: true, mode: 2, seed: 5);
        var recipe = Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.Build(suite, 5, Zylafaun.Services.Generators.GregorianChant.Structure.RhythmApproach.PseudoMetric, "System", "", null, null);
        Assert.True(recipe.VaryModeBetweenUnits);
        var back = new ChantSuiteNode();
        Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.ApplyToSuite(back, recipe);
        Assert.True(back.VaryModeBetweenUnits);

        suite.VaryModeBetweenUnits = false;
        var offRecipe = Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.Build(suite, 5, Zylafaun.Services.Generators.GregorianChant.Structure.RhythmApproach.PseudoMetric, "System", "", null, null);
        Assert.Null(offRecipe.VaryModeBetweenUnits);
    }
}
