using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D443 nineteenth amendment: his formula for a cadence's last note — at least
/// ratio x M + z x S over the notes before it, weighted by the time since each sounded.</summary>
public class CadenceFinalLengthTests
{
    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(0.25, 0.84375)]
    [InlineData(0.5, 0.625)]
    [InlineData(0.75, 0.34375)]
    [InlineData(1.0, 0.0)]
    public void The_weight_falls_gently_near_the_cadence_and_steeper_farther_back(double x, double expected)
        => Assert.Equal(expected, CadenceFinalLength.Weight(x, 0.5), 6);

    [Fact]
    public void At_slope_one_the_weight_is_a_straight_line()
    {
        Assert.Equal(0.75, CadenceFinalLength.Weight(0.25, 1.0), 6);
        Assert.Equal(0.25, CadenceFinalLength.Weight(0.75, 1.0), 6);
    }

    [Fact]
    public void The_steps_down_grow_with_distance()
    {
        double[] w = [CadenceFinalLength.Weight(0, 0.5), CadenceFinalLength.Weight(0.25, 0.5),
            CadenceFinalLength.Weight(0.5, 0.5), CadenceFinalLength.Weight(0.75, 0.5), CadenceFinalLength.Weight(1, 0.5)];
        for (int i = 1; i + 1 < w.Length; i++)
            Assert.True(w[i] - w[i + 1] > w[i - 1] - w[i]);
    }

    [Fact]
    public void His_piece_typical_ending_needs_a_semibreve()
    {
        // Written crotchets 1, 1, 2, 2 before a final of 3, a look-back of two 4/4 bars; distances
        // from each note's middle to the final's start: 5.5, 4.5, 3, 1.
        var before = new[] { (2.0, 1.0), (2.0, 3.0), (1.0, 4.5), (1.0, 5.5) };
        double required = CadenceFinalLength.Required(before, 8.0, 2.0, 1.0, 0.5)!.Value;
        Assert.InRange(required, 3.73, 3.76);
        Assert.Equal(4.0, CadenceFinalLength.RaiseTo(required));
    }

    [Fact]
    public void Even_notes_before_it_need_only_the_ratio()
    {
        var before = new[] { (1.0, 0.5), (1.0, 1.5), (1.0, 2.5) };
        Assert.Equal(1.5, CadenceFinalLength.Required(before, 8.0, 1.5, 1.0, 0.5)!.Value, 9);
    }

    [Fact]
    public void A_long_note_near_the_cadence_raises_the_requirement()
    {
        var even = new[] { (1.0, 0.5), (1.0, 1.5), (1.0, 2.5) };
        var longNear = new[] { (2.0, 1.0), (1.0, 2.5), (1.0, 3.5) };
        Assert.True(CadenceFinalLength.Required(longNear, 8.0, 1.5, 1.0, 0.5) > CadenceFinalLength.Required(even, 8.0, 1.5, 1.0, 0.5));
    }

    [Fact]
    public void Notes_past_the_look_back_do_not_count()
    {
        var near = new[] { (1.0, 0.5) };
        var withFar = new[] { (1.0, 0.5), (8.0, 9.0) };
        Assert.Equal(CadenceFinalLength.Required(near, 8.0, 2.0, 1.0, 0.5), CadenceFinalLength.Required(withFar, 8.0, 2.0, 1.0, 0.5));
    }

    [Fact]
    public void No_notes_or_a_zero_ratio_require_nothing()
    {
        Assert.Null(CadenceFinalLength.Required(Array.Empty<(double, double)>(), 8.0, 2.0, 1.0, 0.5));
        Assert.Null(CadenceFinalLength.Required(new[] { (1.0, 0.5) }, 8.0, 0.0, 1.0, 0.5));
    }

    // ── In a generated piece (Pseudo-metric, written lengths) ──

    private const double Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static readonly RhythmRealizationParameters Pseudo = new()
    {
        PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0, UsageWeightSedecuplum = 0.0,
    };

    private static readonly RhythmRealizationParameters RuleOff = Pseudo with
    {
        CadenceFinalMedialRatio = 0, CadenceFinalClosingRatio = 0, CadenceFinalChantEndRatio = 0,
    };

    private sealed record Sung(double Start, double Length, string? Word, MelodicSegmentKind Kind);

    /// <summary>The piece's notes in written crotchets, ties merged; a breath mark (a gap of an
    /// eighth or less, taken out of the note before it) is given back to that note, as the rule
    /// read it before the marks were placed.</summary>
    private static List<Sung> Notes(RhythmRealizationParameters rhythm, int seed)
    {
        var suite = new ChantSuiteNode { ArsisThesisDials = ArsisThesisControls.Starting };
        suite.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
        var recipe = ChantGenerationRecipeService.Build(suite, seed, RhythmApproach.PseudoMetric, "System", "Cadence", null, null);
        recipe.PseudoMetricRhythm = rhythm;
        var asset = HeadlessChantAssetPipeline.Generate(recipe, seed, "Cadence");
        Assert.NotNull(asset);
        var notes = new List<Sung>();
        bool tieOn = false;
        foreach (var n in asset!.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime))
        {
            double start = n.AbsoluteStartTime / Q, len = (n.MetricChronons ?? 0) / Q;
            if (tieOn && notes.Count > 0 && Math.Abs(notes[^1].Start + notes[^1].Length - start) < 1e-9)
                notes[^1] = notes[^1] with { Length = notes[^1].Length + len };
            else
            {
                if (notes.Count > 0)
                {
                    double gap = start - (notes[^1].Start + notes[^1].Length);
                    if (gap > 1e-9 && gap <= 0.5 + 1e-9)
                        notes[^1] = notes[^1] with { Length = notes[^1].Length + gap };
                }
                notes.Add(new Sung(start, len, n.ProgenitorLink?.SourceWordId, n.ProgenitorLink?.SegmentKind ?? MelodicSegmentKind.Body));
            }
            tieOn = n.TiedRight;
        }
        return notes;
    }

    [Fact]
    public void The_chants_last_note_stands_out_by_the_formula()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var notes = Notes(Pseudo, seed);
            var last = notes[^1];
            double lookBack = Pseudo.CadenceFinalLookBackBars * 4;   // 4/4: a written bar is four crotchets
            var before = new List<(double, double)>();
            for (int j = notes.Count - 2; j >= 0; j--)
            {
                if (notes[j].Start + notes[j].Length < notes[j + 1].Start - 1e-9) break;
                double distance = last.Start - (notes[j].Start + notes[j].Length / 2);
                if (distance >= lookBack) break;
                before.Add((notes[j].Length, distance));
            }
            double? required = CadenceFinalLength.Required(before, lookBack, Pseudo.CadenceFinalChantEndRatio,
                Pseudo.CadenceFinalSpreadWeight, Pseudo.CadenceFinalNearSlope);
            Assert.NotNull(required);
            Assert.True(last.Length >= required!.Value - 1e-6, $"seed {seed}: last note {last.Length}, required {required:0.00}");
        }
    }

    [Fact]
    public void Every_cadence_words_last_note_is_at_least_as_long_with_the_rule()
    {
        int longer = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            var on = Notes(Pseudo, seed);
            var off = Notes(RuleOff, seed);
            // The word ids are drawn afresh each run, so the words are matched by their order;
            // the notes are the same, only their lengths differ.
            static List<double> Finals(List<Sung> notes) => notes
                .Select((n, i) => (n, i))
                .Where(t => t.i == notes.Count - 1
                    || (notes[t.i + 1].Word != t.n.Word && t.n.Kind is MelodicSegmentKind.Termination or MelodicSegmentKind.Mediatio))
                .Select(t => t.n.Length).ToList();
            Assert.Equal(on.Count, off.Count);
            var fOn = Finals(on);
            var fOff = Finals(off);
            Assert.Equal(fOff.Count, fOn.Count);
            for (int k = 0; k < fOn.Count; k++)
            {
                Assert.True(fOn[k] >= fOff[k] - 1e-6, $"seed {seed} cadence {k}: {fOn[k]} with the rule, {fOff[k]} without");
                if (fOn[k] > fOff[k] + 1e-6) longer++;
            }
        }
        Assert.True(longer > 0, "the rule lengthened no cadence note");
    }

    [Theory]
    [InlineData(2.5, 3.0)]
    [InlineData(3.0, 3.0)]
    [InlineData(3.01, 4.0)]
    [InlineData(1.2, 1.5)]
    [InlineData(20.0, 20.0)]
    public void A_short_note_is_raised_to_the_next_written_value(double required, double expected)
        => Assert.Equal(expected, CadenceFinalLength.RaiseTo(required));
}
