using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;
using static Zylafaun.Services.Generators.GregorianChant.Structure.FreeMetricRestAlignment;

namespace Zylafaun.Tests;

/// <summary>
/// D441 (his order 2026-11-04): in Free Metric "whenever it gets to a rest, the rest should
/// try to end on a beat line and if ever possible, the bar line, as long as it doesn't
/// extend the rest too long for where it is in the phrase."
/// </summary>
public class FreeMetricRestAlignmentTests
{
    private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private const ulong T32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
    private const ulong Bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;   // 4/4
    private const ulong Beat = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    // D486 (his order 2026-11-10, at measure 16 of a generated piece): every rest ends on a
    // crotchet line (a bar line counts as one), lengthened to the nearest one ahead, or moved
    // back onto one a sixteenth or less behind when the note before is a crotchet or longer
    // ("(b)": the rest keeps its length, the note ends sooner); a crotchet rest ending less than
    // a quaver before the bar line runs to it (his correction of the same morning).
    private const ulong S = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private const ulong Q = Beat;

    [Fact]
    public void A_rest_is_lengthened_to_the_next_crotchet_line_or_left_on_one()
    {
        Assert.Equal(new RestPlacement(0, 2 * E), Place(6 * E, E, Q, Bar, Beat));            // to the bar line
        Assert.Equal(new RestPlacement(0, E), Place(E, E, Q, Bar, Beat));                    // already on beat 2
        Assert.Equal(new RestPlacement(0, 3 * E - T32), Place(E + T32, E, 0, Bar, Beat));    // to beat 3
        Assert.Equal(new RestPlacement(0, 3 * E), Place(3 * E, 3 * E, Q, Bar, Beat));        // a dotted crotchet to beat 4
        // A rest ending exactly on beat 4 stays there: D441's rule took it a whole beat on.
        Assert.Equal(new RestPlacement(0, E), Place(5 * E, E, Q, Bar, Beat));
    }

    [Fact]
    public void Measure_16_a_crotchet_rest_a_sixteenth_past_beat_4_moves_back_onto_beat_4()
    {
        // The D4 ended a sixteenth after beat 3 (2 quarters + S into the bar): the crotchet
        // rest would end a sixteenth after beat 4. Beat 4 is a sixteenth behind and the note is
        // far longer than a crotchet, so the rest moves back a sixteenth: the note ends on beat
        // 3, the rest fills beat 3, and the next phrase begins on beat 4.
        var p = Place(Bar + 2 * Q + S, Q, 3 * Q + 3 * S, Bar, Beat);
        Assert.Equal(new RestPlacement(S, Q), p);
        Assert.Equal(Bar + 3 * Q, Bar + 2 * Q + S - p.PullBack + p.Length);
    }

    [Fact]
    public void A_rest_moves_back_only_after_a_crotchet_or_longer_and_only_a_sixteenth()
    {
        // A quaver rest ending a sixteenth past beat 2, after a crotchet: back onto beat 2.
        Assert.Equal(new RestPlacement(S, E), Place(Q + S - E, E, Q, Bar, Beat));
        // The same after a quaver note: lengthened to beat 3 instead.
        Assert.Equal(new RestPlacement(0, E + Q - S), Place(Q + S - E, E, E, Bar, Beat));
        // A thirty-second past the line moves back a thirty-second.
        Assert.Equal(new RestPlacement(T32, E), Place(Q + T32 - E, E, Q, Bar, Beat));
        // More than a sixteenth past: lengthened, never moved back.
        Assert.Equal(new RestPlacement(0, E + Q - S - T32), Place(Q + S + T32 - E, E, 2 * Q, Bar, Beat));
    }

    [Fact]
    public void A_crotchet_rest_less_than_a_quaver_before_the_bar_line_runs_to_it()
    {
        // 4/4: ending a sixteenth or a thirty-second before the bar line, it runs to it.
        Assert.Equal(new RestPlacement(0, Q + S), Place(3 * Q - S, Q, 2 * Q, Bar, Beat));
        Assert.Equal(new RestPlacement(0, Q + T32), Place(3 * Q - T32, Q, 2 * Q, Bar, Beat));
        // A crotchet rest ending on beat 3 or 4 stays there: a crotchet or more is to go.
        Assert.Equal(new RestPlacement(0, Q), Place(Q, Q, Q, Bar, Beat));
        Assert.Equal(new RestPlacement(0, Q), Place(2 * Q, Q, Q, Bar, Beat));
        // 5/8, a quaver beat: a crotchet rest ending a sixteenth before the bar line runs to
        // it rather than moving back onto the quaver line behind it.
        ulong bar58 = 5 * E;
        Assert.Equal(new RestPlacement(0, Q + S), Place(bar58 - S - Q, Q, 2 * Q, bar58, E));
        // A quaver rest there does move back.
        Assert.Equal(new RestPlacement(S, E), Place(bar58 - S - E, E, 2 * Q, bar58, E));
    }

    [Fact]
    public void Every_rest_ends_on_a_crotchet_line_keeps_at_least_its_length_and_moves_back_at_most_a_sixteenth()
    {
        for (ulong start = Q; start < 2 * Bar; start += T32)
            for (ulong length = E / 2; length <= 3 * E; length += E / 2)
                foreach (ulong before in new[] { 0UL, E, Q, 2 * Q })
                {
                    var p = Place(start, length, before, Bar, Beat);
                    Assert.True(p.Length >= length);
                    Assert.True(p.PullBack <= S);
                    if (p.PullBack > 0) Assert.True(before >= Q);
                    Assert.Equal(0UL, (start - p.PullBack + p.Length) % Beat);
                }
    }

    [Fact]
    public void The_distance_to_the_next_bar_line()
    {
        Assert.Equal(0UL, ToBarLine(2 * Bar, Bar));
        Assert.Equal(Bar - T32, ToBarLine(Bar + T32, Bar));
        Assert.Equal(0UL, ToBarLine(5 * E, 0));
    }

    [Theory]
    [InlineData(4, 4, 2)]
    [InlineData(3, 4, 2)]
    [InlineData(5, 8, 1)]
    [InlineData(6, 8, 3)]
    [InlineData(9, 8, 3)]
    [InlineData(12, 8, 3)]
    [InlineData(3, 8, 1)]
    public void The_beat_follows_the_time_signature(int numerator, int denominator, int eighths)
        => Assert.Equal((ulong)eighths * E, SchematicSurfaceEmitter.BeatForSignature(numerator, denominator));

    // ── In the generator: every phrase and every unit after a rest begins on a beat ──

    private static ChantSuiteNode TwoUnitSuite()
    {
        var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = 2026 };
        for (int u = 0; u < 2; u++)
        {
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
            var first = new PhraseNode(PhraseComponentKind.Intonation);
            foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio })
                first.Children.Add(new WordNode(k));
            var second = new PhraseNode(PhraseComponentKind.Intonation);
            foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda, MelodicSegmentKind.Termination })
                second.Children.Add(new WordNode(k));
            unit.Children.Add(first);
            unit.Children.Add(second);
            root.Children.Add(unit);
        }
        return root;
    }

    /// <summary>Each unit's notes on the piece's timeline, placed as the merge places them.</summary>
    private static List<List<(ulong Start, ZyNote Note)>> Merge(List<SurfaceEmission> emissions, ulong bar, out List<ulong> origins)
    {
        var all = new List<List<(ulong, ZyNote)>>();
        origins = new List<ulong>();
        ulong cursor = 0;
        foreach (var e in emissions)
        {
            origins.Add(cursor);
            var notes = new List<(ulong, ZyNote)>();
            for (int b = 0; b < e.Bars.Length; b++)
                foreach (var n in e.Bars[b].Events.OfType<ZyNote>())
                    notes.Add((cursor + (ulong)b * bar + n.StartTime, n));
            all.Add(notes);
            cursor += ChantMelodyGenerator.ContentEndChronons(e, bar) + e.InterUnitRestChronons;
        }
        return all;
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(3, 4)]
    [InlineData(6, 8)]
    public void In_Free_Metric_every_phrase_and_unit_after_a_rest_begins_on_a_beat(int numerator, int denominator)
    {
        var prior = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 1.0,
        };
        try
        {
            ulong bar = SchematicSurfaceEmitter.BarWidthForSignature(numerator, denominator);
            ulong beat = SchematicSurfaceEmitter.BeatForSignature(numerator, denominator);
            int phraseStartsChecked = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var units = ChantMelodyGenerator.GenerateMelodies(TwoUnitSuite(), rng: new Random(seed));
                List<SurfaceEmission> emissions;
                using (SchematicSurfaceEmitter.WithBarWidth(bar, beat))
                    emissions = ChantMelodyGenerator.ProcessAndEmitAll(units, RhythmApproach.PseudoMetric, "test", new Random(seed));
                Assert.Equal(units.Count, emissions.Count);
                var placed = Merge(emissions, bar, out var origins);

                for (int u = 1; u < origins.Count; u++)
                    Assert.True(origins[u] % beat == 0, $"seed {seed}: unit {u} begins at {origins[u]}, off the beat");

                for (int u = 0; u < units.Count; u++)
                {
                    var unit = units[u];
                    foreach (int ws in unit.PhraseStartIndices!.Skip(1))
                    {
                        if (unit.Words[ws].IsRest) continue;
                        var id = unit.Words[ws].Schematic.SchematicId;
                        var first = placed[u].Where(p => p.Note.ProgenitorLink?.SchematicId == id)
                            .OrderBy(p => p.Start).FirstOrDefault();
                        if (first.Note is null) continue;
                        phraseStartsChecked++;
                        Assert.True(first.Start % beat == 0,
                            $"seed {seed} unit {u}: the phrase at word {ws} begins at {first.Start / T32} thirty-seconds, off the beat");
                    }
                }
            }
            Assert.True(phraseStartsChecked >= 8, $"only {phraseStartsChecked} phrase starts checked");
        }
        finally { PseudoMetricRhythmAllocator.Parameters = prior; }
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(3, 4)]
    [InlineData(6, 8)]
    public void In_Free_Metric_the_last_note_runs_to_the_end_of_its_bar(int numerator, int denominator)
    {
        var prior = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 1.0,
        };
        try
        {
            ulong bar = SchematicSurfaceEmitter.BarWidthForSignature(numerator, denominator);
            ulong beat = SchematicSurfaceEmitter.BeatForSignature(numerator, denominator);
            for (int seed = 1; seed <= 8; seed++)
            {
                var units = ChantMelodyGenerator.GenerateMelodies(TwoUnitSuite(), rng: new Random(seed));
                List<SurfaceEmission> emissions;
                using (SchematicSurfaceEmitter.WithBarWidth(bar, beat))
                    emissions = ChantMelodyGenerator.ProcessAndEmitAll(units, RhythmApproach.PseudoMetric, "test", new Random(seed));
                var placed = Merge(emissions, bar, out _);
                var last = placed[^1].OrderBy(p => p.Start + p.Note.MetricChronons!.Value).Last();
                ulong end = last.Start + last.Note.MetricChronons!.Value;
                Assert.True(end % bar == 0, $"seed {seed}: the piece ends at {end / T32} thirty-seconds, inside a bar");
                // The merge makes no empty bar after the last note — even when the last unit
                // begins mid-bar, so that its own last bar overhangs the merged grid (found
                // 2026-11-11: seed 1 in 3/4, the last unit two-thirds into a bar, made 40 bars
                // for a last note ending at bar 39). The real merge, the headless pipeline's.
                var suite = TwoUnitSuite();
                var asset = Zylafaun.Services.ChantStudio.HeadlessChantAssetPipeline.AssembleAsset(
                    suite, units, emissions, RhythmApproach.PseudoMetric, "test", bar, numerator, denominator, seed,
                    Zylafaun.Services.ChantStudio.ChantGenerationRecipeService.Build(
                        suite, seed, RhythmApproach.PseudoMetric, "System", "test", null, null));
                Assert.True((ulong)asset.Bars.Length * bar == end,
                    $"seed {seed} {numerator}/{denominator}: the merge made {asset.Bars.Length} bars, the last note ends at bar {end / bar}");
            }
        }
        finally { PseudoMetricRhythmAllocator.Parameters = prior; }
    }

    [Fact]
    public void Pseudo_metric_keeps_every_rest_as_set()
    {
        var prior = PseudoMetricRhythmAllocator.Parameters;
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = true, EnableMeteredGradient = true, GradientRealization = 0.0,
        };
        try
        {
            var units = ChantMelodyGenerator.GenerateMelodies(TwoUnitSuite(), rng: new Random(3));
            var emissions = ChantMelodyGenerator.ProcessAndEmitAll(units, RhythmApproach.PseudoMetric, "test", new Random(3));
            var defaults = TwoUnitSuite().RestLengths;
            // D519: written at twice its set length, as every Pseudo-metric note and rest is.
            Assert.All(emissions, e => Assert.Equal(2 * defaults.ChantUnit, e.InterUnitRestChronons));
        }
        finally { PseudoMetricRhythmAllocator.Parameters = prior; }
    }
}
