using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// D443 tenth amendment (his words 2026-11-12: "the pseudometric rhythm doesn't get this
/// treatment. Instead, it should modulate the tempo to achieve the same ends"): under
/// Pseudo-metric the arsis and the thesis leave the written lengths as drawn and go to the
/// asset's tempo curve; Free Metric keeps shaping the lengths.
/// </summary>
public class PseudoMetricTempoTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static double BpmAt(MelodyFunctionCurve curve, ulong chronons)
        => Composition.TempoBpmFromCurveY(curve.Curve.Evaluate(ChantTempoCurve.PositionOf(chronons)));

    /// <summary>How long a crotchet lasts on average through the curve, in minutes: the curve's
    /// time over its length in crotchets, read at every thirty-second as the playback reads it.</summary>
    private static double AverageCrotchetMinutes(MelodyFunctionCurve curve, ulong total)
    {
        double minutes = 0;
        for (ulong t = 0; t < total; t += Q / 8) minutes += 1.0 / 8 / BpmAt(curve, t);
        return minutes / (total / (double)Q);
    }

    [Fact]
    public void TheCurve_HoldsEachNotesTempo_AndTheCrotchetKeepsTheWrittenTempoOnAverage()
    {
        // D519 second amendment: a crotchet at speed 1, a crotchet a fifth faster, a minim at 0.8
        // speed, then two bars' worth of nothing shaped. Every tempo is its speed x the written
        // tempo x one factor, 25/24, which makes the crotchets last 600 ms (100 a minute) on average.
        var curve = ChantTempoCurve.Build(new[]
        {
            (0UL, Q, 1.0), (Q, Q, 1.2), (2 * Q, 2 * Q, 0.8),
        }, 8 * Q, writtenBpm: 100)!;

        double k = 25.0 / 24.0;
        Assert.Equal(Composition.TempoCurveName, curve.CurveName);
        Assert.Equal(100.0 * k, BpmAt(curve, 0), 6);
        Assert.Equal(120.0 * k, BpmAt(curve, Q), 6);
        Assert.Equal(120.0 * k, BpmAt(curve, Q + Q / 2), 6);
        Assert.Equal(80.0 * k, BpmAt(curve, 2 * Q), 6);
        Assert.Equal(80.0 * k, BpmAt(curve, 3 * Q), 6);
        Assert.Equal(100.0 * k, BpmAt(curve, 4 * Q), 6);
        Assert.Equal(100.0 * k, BpmAt(curve, 7 * Q), 6);
        // The tempos as runs (the curve also steps over each note's last thirty-second).
        var tempos = ChantTempoCurve.TemposOf(new[] { (0UL, Q, 1.0), (Q, 2 * Q, 1.2), (2 * Q, 4 * Q, 0.8), (4 * Q, 8 * Q, 1.0) },
            100, ChantTempoCurve.SlowestBpm, ChantTempoCurve.TempoLaneTopBpm);
        Assert.Equal(8.0 / 100, 1 / tempos[0] + 1 / tempos[1] + 2 / tempos[2] + 4 / tempos[3], 9);
        // Two whole-note bars: the curve's domain runs to the start of bar 3.
        Assert.Equal(StartPositionEx.Create(3, 1).ToString(), curve.Curve.Domain.End.ToString());
    }

    [Theory]
    [InlineData(400)]
    [InlineData(330)]
    [InlineData(600)]
    public void TheChantsCrotchets_LastTheSlidersLengthOnAverage(double milliseconds)
    {
        // A shaped chant of forty notes, quicker and slower, crotchets and minims, then a rest;
        // written at a crotchet of the slider's length.
        var notes = new System.Collections.Generic.List<(ulong Start, ulong Length, double Speed)>();
        ulong at = 0;
        for (int i = 0; i < 40; i++)
        {
            ulong length = (i % 5 == 4 ? 2UL : 1UL) * Q;
            notes.Add((at, length, 0.7 + 0.15 * (i % 6)));
            at += length;
        }
        ulong total = at + 2 * Q;
        var curve = ChantTempoCurve.Build(notes, total, 60000.0 / milliseconds)!;
        Assert.Equal(milliseconds / 60000.0, AverageCrotchetMinutes(curve, total), 2e-3 * milliseconds / 60000.0);
        var bpms = curve.Curve.Anchors.Select(a => Composition.TempoBpmFromCurveY(a.Y)).ToList();
        Assert.True(bpms.Min() >= ChantTempoCurve.SlowestBpm - 1e-6);
        Assert.True(bpms.Max() <= ChantTempoCurve.TempoLaneTopBpm + 1e-6);
        Assert.True(bpms.Distinct().Count() > 3);
    }

    [Fact]
    public void ACrotchet_ReadsInTheChosenTempoUnit()
    {
        // D501: the Settings window's "Tempo shown as" column.
        Assert.Equal("150 BPM", Zylafaun.Services.Settings.TempoUnitSetting.FormatCrotchet(400, Zylafaun.Services.Settings.TempoUnit.BeatsPerMinute));
        Assert.Equal("400 ms", Zylafaun.Services.Settings.TempoUnitSetting.FormatCrotchet(400, Zylafaun.Services.Settings.TempoUnit.MillisecondsPerCrotchet));
        Assert.Equal(Zylafaun.Services.Settings.TempoUnit.BeatsPerMinute,
            Zylafaun.Services.Settings.TempoUnitSetting.Read(new Zylafaun.Services.Settings.SharedSettings()));
        Assert.Equal(Zylafaun.Services.Settings.TempoUnit.MillisecondsPerCrotchet,
            Zylafaun.Services.Settings.TempoUnitSetting.Read(new Zylafaun.Services.Settings.SharedSettings { TempoUnit = "MillisecondsPerCrotchet" }));
    }

    [Fact]
    public void NothingShaped_GivesNoCurve()
        => Assert.Null(ChantTempoCurve.Build(new[] { (0UL, Q, 1.0), (Q, Q, 1.0) }, 4 * Q, 150));

    [Fact]
    public void ANoteThatWouldBeSlowerThan800Ms_IsHeldThere_AndTheRestQuickensToKeepTheAverage()
    {
        // D519 second amendment, the thirteenth amendment's floor kept: written 100, two
        // crotchets at speeds 1 and 0.4. Unheld they would be 175 and 70 (857 ms); the slow one is
        // held at 75 (800 ms) and the other found again so the two still last 1,200 ms: 150.
        var tempos = ChantTempoCurve.TemposOf(new[] { (0UL, Q, 1.0), (Q, 2 * Q, 0.4) },
            100, ChantTempoCurve.SlowestBpm, ChantTempoCurve.TempoLaneTopBpm);
        Assert.Equal(150.0, tempos[0], 6);
        Assert.Equal(75.0, tempos[1], 9);
    }

    [Fact]
    public void ANoteThatWouldPassTheLanesTop_IsHeldThere_AndTheRestSlowsToKeepTheAverage()
    {
        // Written 180 (a 333 ms crotchet), two crotchets at speeds 1.4 and 1: unheld they would
        // be 216 and 154; the quick one is held at the Tempo lane's 208 and the other is found
        // again (159) so the two still last two crotchets at 180.
        var tempos = ChantTempoCurve.TemposOf(new[] { (0UL, Q, 1.4), (Q, 2 * Q, 1.0) },
            180, ChantTempoCurve.SlowestBpm, ChantTempoCurve.TempoLaneTopBpm);
        Assert.Equal(208.0, tempos[0], 9);
        Assert.Equal(2.0 / 180, 1 / tempos[0] + 1 / tempos[1], 9);
    }

    [Fact]
    public void AtTheSlidersLongestCrotchet_TheCurveIsFlat()
    {
        // At 800 ms the average is the floor itself: no crotchet may be slower, so none is quicker.
        var curve = ChantTempoCurve.Build(new[] { (0UL, Q, 1.0), (Q, Q, 0.6), (2 * Q, Q, 1.3) }, 4 * Q, 75)!;
        foreach (ulong t in new[] { 0UL, Q, 2 * Q, 3 * Q })
            Assert.Equal(75.0, BpmAt(curve, t), 6);
        // At the shortest the Pseudo-metric page offers, 290 ms (207 a minute), the curve has
        // only the step to the lane's top, 208, to move in.
        var top = ChantTempoCurve.Build(new[] { (0UL, Q, 1.0), (Q, Q, 0.6), (2 * Q, Q, 1.3) }, 4 * Q, 60000.0 / 290)!;
        foreach (ulong t in new[] { 0UL, Q, 2 * Q, 3 * Q })
            Assert.InRange(BpmAt(top, t), 200.0, 208.0 + 1e-6);
    }

    [Fact]
    public void OnlyPseudoMetric_ShapesByTempo()
    {
        var pseudo = new RhythmRealizationParameters { PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0 };
        var free = pseudo with { GradientRealization = 1.0 };
        Assert.True(ChantTempoCurve.ShapesByTempo(RhythmApproach.PseudoMetric, pseudo));
        Assert.False(ChantTempoCurve.ShapesByTempo(RhythmApproach.PseudoMetric, free));
        Assert.False(ChantTempoCurve.ShapesByTempo(RhythmApproach.Solesmes, pseudo));
    }

    private static MelodyAsset Generate(ArsisThesisControls breath, RhythmRealizationParameters rhythm)
    {
        var suite = new ChantSuiteNode { ArsisThesisDials = breath };
        suite.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 11, RhythmApproach.PseudoMetric, "System", "Tempo", null, null);
        recipe.PseudoMetricRhythm = rhythm;
        var asset = HeadlessChantAssetPipeline.Generate(recipe, 11, "Tempo");
        Assert.NotNull(asset);
        return asset!;
    }

    private static string Written(MelodyAsset asset) => string.Join(",",
        asset.Bars.SelectMany(b => b.Events).OfType<ZyNote>()
            .OrderBy(n => n.AbsoluteStartTime).Select(n => $"{n.AbsoluteStartTime}:{n.MetricChronons}:{n.MidiNoteNum}"));

    [Fact]
    public void UnderPseudoMetric_TheWrittenLengthsStay_AndTheTempoCarriesTheBreath()
    {
        var pseudo = new RhythmRealizationParameters { PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0 };
        var flat = Generate(ArsisThesisControls.Neutral, pseudo);
        var shaped = Generate(ArsisThesisControls.Starting, pseudo);

        Assert.Equal(Written(flat), Written(shaped));
        Assert.True(flat.FunctionCurves.IsDefaultOrEmpty);
        var curve = Assert.Single(shaped.FunctionCurves);
        double written = shaped.DefaultTempoBpm!.Value;
        var bpms = curve.Curve.Anchors.Select(a => Composition.TempoBpmFromCurveY(a.Y)).ToList();
        // D519 second amendment: within the Crotchet slider's own range, 800 ms to the lane's top.
        Assert.True(bpms.Max() <= 208.0 + 0.001);
        Assert.True(written > 0);
        Assert.True(bpms.Min() >= 75.0 - 0.001);
        Assert.True(bpms.Distinct().Count() > 2);      // the breath still moves the tempo
    }

    [Fact]
    public void WithTheTempoSwitchOff_ThereIsNoTempoCurve_AndTheNotesAreWrittenTheSame()
    {
        // D443 sixteenth amendment: the Pseudo-metric page's Arsis / Thesis tempo switch.
        var on = new RhythmRealizationParameters { PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0 };
        var off = on with { ArsisThesisShapesTempo = false };
        var shaped = Generate(ArsisThesisControls.Starting, on);
        var flat = Generate(ArsisThesisControls.Starting, off);

        Assert.Single(shaped.FunctionCurves);
        Assert.True(flat.FunctionCurves.IsDefaultOrEmpty);
        Assert.Equal(Written(shaped), Written(flat));
    }

    [Fact]
    public void UnderPseudoMetric_ACadenceNote_KeepsTheLengthTheRhythmDrew()
    {
        // D443 seventeenth amendment (his "yes, remove the cap" 2026-11-15): the tempo slows into
        // the cadence, so the note ending a phrase or the chant is not lengthened in writing as
        // well — no mora vocis doubling, no finalis sustain. With the Duration Rates' whole-note
        // final at 0, the rhythm draws a dotted crotchet at most there (before: minims and whole
        // notes from the doubling, then the fifteenth amendment's cap hid them).
        // D443 nineteenth amendment: the cadence's last note is lengthened by his formula again;
        // with its three ratios at 0 the seventeenth amendment's lengths come back, as here.
        var pseudo = new RhythmRealizationParameters
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0, UsageWeightSedecuplum = 0.0,
            CadenceFinalMedialRatio = 0, CadenceFinalClosingRatio = 0, CadenceFinalChantEndRatio = 0,
        };
        var asset = Generate(ArsisThesisControls.Starting, pseudo);
        var notes = asset.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        // Tied pieces merged into one note: (start, end).
        var merged = new System.Collections.Generic.List<(ulong Start, ulong End)>();
        bool tieOn = false;
        foreach (var n in notes)
        {
            ulong end = n.AbsoluteStartTime + (n.MetricChronons ?? 0);
            if (tieOn && merged.Count > 0 && merged[^1].End == n.AbsoluteStartTime) merged[^1] = (merged[^1].Start, end);
            else merged.Add((n.AbsoluteStartTime, end));
            tieOn = n.TiedRight;
        }
        var beforeARest = merged.Where((m, i) => i == merged.Count - 1 || merged[i + 1].Start > m.End).ToList();
        Assert.True(beforeARest.Count >= 2);
        Assert.All(beforeARest, m => Assert.True(m.End - m.Start <= 3 * Q,   // D519: written at twice the drawn dotted crotchet
             $"a cadence note of {(m.End - m.Start) / (double)Q} crotchets"));
    }

    [Fact]
    public void TheWholeNoteFinal_FallsOnlyOnTheChantsLastNote()
    {
        // D443 eighteenth amendment (his "yes, final only" 2026-11-15): with the "Whole (final
        // only)" slider full, the chant's last note is a whole note and no note ending a phrase
        // inside the chant is longer than a dotted crotchet. (The nineteenth amendment's cadence
        // rule is set off here — its three ratios at 0 — so the slider is seen alone.)
        var pseudo = new RhythmRealizationParameters
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0, UsageWeightSedecuplum = 1.0,
            CadenceFinalMedialRatio = 0, CadenceFinalClosingRatio = 0, CadenceFinalChantEndRatio = 0,
        };
        var asset = Generate(ArsisThesisControls.Starting, pseudo);
        var notes = asset.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
        var merged = new System.Collections.Generic.List<(ulong Start, ulong End)>();
        bool tieOn = false;
        foreach (var n in notes)
        {
            ulong end = n.AbsoluteStartTime + (n.MetricChronons ?? 0);
            if (tieOn && merged.Count > 0 && merged[^1].End == n.AbsoluteStartTime) merged[^1] = (merged[^1].Start, end);
            else merged.Add((n.AbsoluteStartTime, end));
            tieOn = n.TiedRight;
        }
        var innerPhraseEnds = merged.Where((m, i) => i < merged.Count - 1 && merged[i + 1].Start > m.End).ToList();
        Assert.NotEmpty(innerPhraseEnds);
        Assert.All(innerPhraseEnds, m => Assert.True(m.End - m.Start <= 3 * Q, $"a phrase end of {(m.End - m.Start) / (double)Q} crotchets"));
        Assert.Equal(8 * Q,   // D519: the drawn whole note, written at twice its length
             merged[^1].End - merged[^1].Start);
    }

    [Fact]
    public void UnderFreeMetric_TheLengthsAreShaped_AndThereIsNoTempoCurve()
    {
        var free = new RhythmRealizationParameters
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 1.0, FreeMetricGranularity = 64,
        };
        var flat = Generate(ArsisThesisControls.Neutral, free);
        var shaped = Generate(ArsisThesisControls.Starting, free);

        Assert.NotEqual(Written(flat), Written(shaped));
        Assert.True(shaped.FunctionCurves.IsDefaultOrEmpty);
    }
}
