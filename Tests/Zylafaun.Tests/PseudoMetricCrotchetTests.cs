using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
/// D519 (his order 2026-11-16: "use crochets for our metric forms and quavers for the other
/// two", then "keep the sound as it is now"): Pseudo-metric writes its ordinary note as a
/// crotchet — the piece at twice its drawn length, played at twice the tempo.
/// </summary>
public class PseudoMetricCrotchetTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static readonly RhythmRealizationParameters Pseudo =
        new() { PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0 };

    private static MelodyAsset Generate(ArsisThesisControls breath, RhythmRealizationParameters rhythm,
        RhythmApproach approach = RhythmApproach.PseudoMetric, bool drawn = false, double crotchet = 800)
    {
        var suite = new ChantSuiteNode { ArsisThesisDials = breath };
        suite.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
        suite.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
        var recipe = ChantGenerationRecipeService.Build(suite, seed: 11, approach, "System", "Crotchet", null, null);
        recipe.PseudoMetricRhythm = rhythm;
        recipe.CrotchetMilliseconds = crotchet;   // 75 a minute at the start value here
        ChantMelodyGenerator.KeepDrawnLengthsForTest = drawn;
        try
        {
            var asset = HeadlessChantAssetPipeline.Generate(recipe, 11, "Crotchet");
            Assert.NotNull(asset);
            return asset!;
        }
        finally { ChantMelodyGenerator.KeepDrawnLengthsForTest = false; }
    }

    /// <summary>The piece's notes, tie chains as one note: start, length, seconds sounded, pitch.</summary>
    private static List<(ulong Start, ulong Length, double Seconds, int Pitch)> Notes(MelodyAsset asset)
    {
        var tempo = asset.FunctionCurves.IsDefaultOrEmpty ? null : asset.FunctionCurves[0].Curve;
        double written = asset.DefaultTempoBpm ?? 120;
        double Bpm(ZyNote n) => tempo is null ? written
            : Composition.TempoBpmFromCurveY(tempo.Evaluate(ChantTempoCurve.PositionOf(n.AbsoluteStartTime)));
        var list = new List<(ulong Start, ulong Length, double Seconds, int Pitch)>();
        bool tieOn = false;
        foreach (var n in asset.Bars.SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime))
        {
            ulong len = n.MetricChronons ?? 0;
            double sec = len / (double)Q * 60.0 / Bpm(n);
            if (tieOn && list.Count > 0 && list[^1].Pitch == n.MidiNoteNum && list[^1].Start + list[^1].Length == n.AbsoluteStartTime)
                list[^1] = (list[^1].Start, list[^1].Length + len, list[^1].Seconds + sec, n.MidiNoteNum);
            else list.Add((n.AbsoluteStartTime, len, sec, n.MidiNoteNum));
            tieOn = n.TiedRight;
        }
        return list;
    }

    [Fact]
    public void EveryNoteAndRest_IsWrittenAtTwiceItsDrawnLength()
    {
        var drawn = Notes(Generate(ArsisThesisControls.Neutral, Pseudo, drawn: true));
        var written = Notes(Generate(ArsisThesisControls.Neutral, Pseudo));
        Assert.Equal(drawn.Count, written.Count);
        Assert.True(drawn.Count > 10);
        for (int i = 0; i < drawn.Count; i++)
        {
            Assert.Equal(drawn[i].Pitch, written[i].Pitch);
            Assert.Equal(2 * drawn[i].Start, written[i].Start);      // the rests between double too
            Assert.Equal(2 * drawn[i].Length, written[i].Length);
        }
        // The ordinary note is a crotchet: it is the commonest length, and none is shorter than a quaver.
        Assert.Equal(Q, written.GroupBy(n => n.Length).OrderByDescending(g => g.Count()).First().Key);
        Assert.True(written.Min(n => n.Length) >= Q / 2);
    }

    [Fact]
    public void TheWrittenCrotchet_LastsTheSlidersLength()
    {
        // D519 second amendment (his order 2026-12-07): the Crotchet slider is how long a WRITTEN
        // crotchet lasts. With no tempo curve, each written note sounds its written length at the
        // slider's tempo — so twice as long as the drawn note did at the same slider value (before
        // this amendment the written piece played at twice the tempo and sounded as drawn).
        var drawnAsset = Generate(ArsisThesisControls.Neutral, Pseudo, drawn: true);
        var writtenAsset = Generate(ArsisThesisControls.Neutral, Pseudo);
        Assert.Equal(75, drawnAsset.DefaultTempoBpm);
        Assert.Equal(75, writtenAsset.DefaultTempoBpm);
        var drawn = Notes(drawnAsset);
        var written = Notes(writtenAsset);
        for (int i = 0; i < drawn.Count; i++)
        {
            Assert.Equal(2 * drawn[i].Seconds, written[i].Seconds, 9);
            Assert.Equal(0.8 * written[i].Length / (double)Q, written[i].Seconds, 9);
        }
    }

    [Theory]
    [InlineData(400)]
    [InlineData(300)]
    [InlineData(700)]
    public void WithTheBreathOnTheTempo_TheCrotchetsKeepTheSlidersLengthOnAverage(double crotchet)
    {
        // The tempo moves with the arsis and the thesis, within 75 to 208 a minute, and the
        // chant's crotchets (notes and rests) last the slider's length on average.
        var asset = Generate(ArsisThesisControls.Starting, Pseudo, crotchet: crotchet);
        var curve = Assert.Single(asset.FunctionCurves);
        var bpms = curve.Curve.Anchors.Select(a => Composition.TempoBpmFromCurveY(a.Y)).ToList();
        Assert.True(bpms.Max() <= ChantTempoCurve.TempoLaneTopBpm + 0.001);
        Assert.True(bpms.Min() >= ChantTempoCurve.SlowestBpm - 0.001);
        Assert.True(bpms.Distinct().Count() > 2);
        Assert.Equal((int)Math.Round(60000.0 / crotchet), asset.DefaultTempoBpm);
        double minutes = 0;
        for (ulong t = 0; t < asset.TotalChronons; t += Q / 8)
            minutes += 1.0 / 8 / Composition.TempoBpmFromCurveY(curve.Curve.Evaluate(ChantTempoCurve.PositionOf(t)));
        double averageMs = 60000.0 * minutes / (asset.TotalChronons / (double)Q);
        Assert.InRange(averageMs, 0.99 * 60000.0 / Math.Round(60000.0 / crotchet), 1.01 * 60000.0 / Math.Round(60000.0 / crotchet));
    }

    [Fact]
    public void TheWrittenTempo_IsTheSliders_HeldAtTheLanesTop()
    {
        double saved = ChantTempo.CrotchetMilliseconds;
        try
        {
            ChantTempo.CrotchetMilliseconds = 800;
            Assert.Equal(75, ChantTempoCurve.WrittenTempoBpm(1));
            Assert.Equal(75, ChantTempoCurve.WrittenTempoBpm(2));
            ChantTempo.CrotchetMilliseconds = 400;
            Assert.Equal(150, ChantTempoCurve.WrittenTempoBpm(1));
            Assert.Equal(150, ChantTempoCurve.WrittenTempoBpm(2));
            ChantTempo.CrotchetMilliseconds = 250;
            Assert.Equal(240, ChantTempoCurve.WrittenTempoBpm(1));
            Assert.Equal(208, ChantTempoCurve.WrittenTempoBpm(2));
        }
        finally { ChantTempo.CrotchetMilliseconds = saved; }
    }

    [Fact]
    public void TheTempoCurve_FollowsTheProportions_NotTheWrittenLengths()
    {
        // The same notes written twice as long give the same tempos at twice the positions.
        var one = ChantTempoCurve.Build(new[] { (0UL, Q, 1.0), (Q, Q, 1.2), (2 * Q, 2 * Q, 0.9) }, 8 * Q, 120)!;
        var two = ChantTempoCurve.Build(new[] { (0UL, 2 * Q, 1.0), (2 * Q, 2 * Q, 1.2), (4 * Q, 4 * Q, 0.9) }, 16 * Q, 120)!;
        double At(MelodyFunctionCurve c, ulong t) => Composition.TempoBpmFromCurveY(c.Curve.Evaluate(ChantTempoCurve.PositionOf(t)));
        foreach (ulong t in new[] { 0UL, Q, 2 * Q, 3 * Q, 5 * Q })
            Assert.Equal(At(one, t), At(two, 2 * t), 6);
    }

    [Fact]
    public void FreeMetricAndSolesmes_AreWrittenAsDrawn()
    {
        var free = Pseudo with { GradientRealization = 1.0, FreeMetricGranularity = 64 };
        Assert.Equal(75, Generate(ArsisThesisControls.Neutral, free).DefaultTempoBpm);
        Assert.Equal(75, Generate(ArsisThesisControls.Neutral, Pseudo, RhythmApproach.Solesmes).DefaultTempoBpm);
    }

    [Fact]
    public void ATiedNoteAndARest_AreDoubled_AndSplitAgainAtTheBarLines()
    {
        ulong bar = 4 * Q;
        var bars = new ChannelBar[] { new ChannelBar_Voice(0, 1), new ChannelBar_Voice(0, 2) };
        var a = new ZyNote(startTime: 0, duration: Q / 2, pitch: 62, velocity: 80, channel: 0, sourceKind: EventSourceKind.Generated);
        // a dotted minim tied over the bar line to a quaver, then nothing to the end of bar 2
        var b = new ZyNote(startTime: Q, duration: 3 * Q, pitch: 64, velocity: 80, channel: 0, sourceKind: EventSourceKind.Generated);
        var c = new ZyNote(startTime: 0, duration: Q / 2, pitch: 64, velocity: 80, channel: 0, sourceKind: EventSourceKind.Generated);
        SchematicSurfaceEmitter.ApplyTie(b, TieFlags.Right);
        SchematicSurfaceEmitter.ApplyTie(c, TieFlags.Left);
        foreach (var n in new[] { a, b }) { n.MetricChronons = n.MetricChronons ?? 0; bars[0].AddEventDirect(n); }
        bars[1].AddEventDirect(c);
        var emission = new SurfaceEmission
        {
            Bars = [.. bars], Events = [a, b, c], BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric, TotalChronons = 2 * bar,
            HoleSpans = [new ChrononSpan(Q / 2, Q / 2)], InterUnitRestChronons = 0,
        };

        var doubled = ChantMelodyGenerator.DoubleWrittenLengths(emission, bar, fallbackVerseEndRest: 2 * Q);

        Assert.Equal(2, doubled.LengthFactor);
        Assert.Equal(4, doubled.Bars.Length);
        Assert.Equal(4 * bar, doubled.TotalChronons);
        Assert.Equal(4 * Q, doubled.InterUnitRestChronons);
        Assert.Equal(new ChrononSpan(Q, Q), doubled.HoleSpans[0]);
        var notes = doubled.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
        Assert.Equal((0UL, Q), (notes[0].AbsoluteStartTime, notes[0].MetricChronons!.Value));
        // the tied note: 3.5 crotchets drawn from crotchet 1 -> 7 crotchets from crotchet 2, split at the bar lines
        Assert.Equal(2 * Q, notes[1].AbsoluteStartTime);
        Assert.Equal(9 * Q, notes[^1].AbsoluteStartTime + notes[^1].MetricChronons!.Value);
        Assert.Equal(7 * Q, notes.Skip(1).Aggregate(0UL, (s, n) => s + n.MetricChronons!.Value));
        Assert.All(notes.Skip(1), n => Assert.Equal(64, n.MidiNoteNum));
        Assert.True(notes.Count >= 3);                               // it crosses the bar line at crotchet 4
        // the gap between the first note and the tied one is a rest of a crotchet
        var rest = doubled.Events.OfType<ZyRest>().First();
        Assert.Equal((Q, Q), (rest.AbsoluteStartTime, rest.MetricChronons!.Value));
        // doubling a second time does nothing
        Assert.Same(doubled, ChantMelodyGenerator.DoubleWrittenLengths(doubled, bar, 0));
    }
}
