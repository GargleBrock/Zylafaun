using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C194 (2026-12-20): an agent applied over a span that runs on after the given melody
/// fills the measures after it too: the plan's line goes on with the melody's own notes from its
/// beginning and a close on the final, in a section of its own.
/// </summary>
public class MeasuresAfterTheMelodyTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    // (length in quarter notes, MIDI pitch): eight measures in D Dorian, closing on D by step.
    private static readonly (int Length, int Pitch)[] Melody =
    {
        (2, 62), (2, 65), (2, 67), (2, 69), (4, 69), (2, 67), (2, 65), (2, 64), (2, 65), (4, 67), (2, 65), (2, 64), (4, 62),
    };

    private static List<VoiceEvent> MelodyFrom(long start)
    {
        var notes = new List<VoiceEvent>();
        long at = start;
        foreach (var (length, pitch) in Melody) { notes.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        return notes;
    }

    [Fact]
    public void ThePlansLineGoesOnWithTheMelodysNotes_AndClosesOnTheFinal()
    {
        var melody = MelodyFrom(2 * W);                      // measures 3 to 10
        var line = ByLengthPitchTogetherWriting.WithTheMeasuresAfter(melody, 16 * W, finalis: 62);
        Assert.True(line.Count > melody.Count);
        Assert.Equal(melody, line.Take(melody.Count));
        var after = line.Skip(melody.Count).ToList();
        // From the first bar line after the melody, its own first notes at their places in the bar.
        Assert.Equal(10 * W, after[0].StartChronons);
        Assert.Equal(new[] { 62, 65, 67, 69 }, after.Take(4).Select(e => e.Pitch));
        // One note on the final to the span's last bar line, a bar long at the least.
        Assert.Equal(62, after[^1].Pitch);
        Assert.Equal(16 * W, after[^1].StartChronons + after[^1].LengthChronons);
        Assert.True(after[^1].LengthChronons >= W);
        // Fewer than three whole bars after the melody: the line is the melody's own.
        Assert.Same(melody, ByLengthPitchTogetherWriting.WithTheMeasuresAfter(melody, 12 * W, finalis: 62));
    }

    [Fact]
    public void NoSectionOfThePlanRunsFromTheMelodyIntoWhatFollows()
    {
        var melody = MelodyFrom(0);
        var line = ByLengthPitchTogetherWriting.WithTheMeasuresAfter(melody, 14 * W, finalis: 62);
        var mode = new ModeContext(Finalis: 62, PitchClasses: System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        try
        {
            ChantLedPlanBuilder.SecondPartFrom = line[melody.Count].StartChronons;
            var plan = ChantLedPlanBuilder.BuildBars(line, mode, strict: true);
            Assert.Contains(plan.Phrases, p => (long)p.Start == 8 * W);
            Assert.Equal(14UL * (ulong)W, plan.Phrases[^1].End);
        }
        finally { ChantLedPlanBuilder.SecondPartFrom = null; }
    }

    private static int LastMeasureWritten(bool leftEmpty)
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Measures after the melody test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        const int bars = 14;                                  // the melody fills measures 1 to 8
        var score = SpanTechniqueTrial.ScoreWith(bars + 2, "Dorian", 62, 1, MelodyFrom(0), null, "Melody", emptyAbove: 2, emptyBelow: 1);
        var span = new ChrononSpan(0, (ulong)(bars * W));
        var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
        var offers = CounterpointAgentApplication.StavesOf(score, span);
        var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
        int melodyOn = offers.Single(o => o.HoldsNotesInSpan).Channel;
        ByLengthPitchTogetherWriting.ProbeMeasuresAfterTheMelodyLeftEmpty = leftEmpty;
        try
        {
            var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed: 3, melodyChannel: melodyOn,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
                voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
            Assert.True(outcome.Success, outcome.Message);
        }
        finally { ByLengthPitchTogetherWriting.ProbeMeasuresAfterTheMelodyLeftEmpty = false; }
        return offers.Where(o => o.Channel != melodyOn)
            .SelectMany(o => CounterpointAgentApplication.EventsIn(score, o.Channel, span))
            .Max(e => (int)((e.StartChronons + e.LengthChronons - 1) / W) + 1);
    }

    [Fact]
    public void TheVoicesGoOnToTheSpansEnd_AndStoppedWithTheMelodyBefore()
    {
        Assert.Equal(14, LastMeasureWritten(leftEmpty: false));
        Assert.True(LastMeasureWritten(leftEmpty: true) <= 9);
    }

    // ── second part: the subject in the melody's own rhythm ──

    // (length in quarter notes, MIDI pitch): seven measures opening D, C, D, F in quarter and half notes.
    private static readonly (int Length, int Pitch)[] MelodyInQuarters =
    {
        (1, 62), (1, 60), (2, 62), (2, 65), (1, 67), (1, 65), (2, 67), (2, 69), (1, 72), (1, 71), (2, 72),
        (2, 69), (2, 67), (1, 65), (1, 64), (2, 65), (2, 64), (2, 65), (4, 64), (4, 62),
    };

    /// <summary>The statements of the melody's opening in its own rhythm in the generated voices
    /// (quarter, quarter, half, then a half note or longer; a step down, back, a third up), the
    /// agent applied over four empty measures, the melody and five empty measures; seeds 1 to 4.</summary>
    private static int StatementsInTheMelodysRhythm(bool fromTheTable)
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Own rhythm test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var melody = new List<VoiceEvent>();
        long at = 4 * W;
        foreach (var (length, pitch) in MelodyInQuarters) { melody.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        int bars = (int)(at / W) + 5;
        int found = 0;
        ByLengthPitchTogetherWriting.ProbeSubjectsNotInTheMelodysRhythm = fromTheTable;
        try
        {
            for (long seed = 1; seed <= 4; seed++)
            {
                var score = SpanTechniqueTrial.ScoreWith(bars + 2, "Dorian", 62, 1, melody, null, "Melody", emptyAbove: 2, emptyBelow: 1);
                var span = new ChrononSpan(0, (ulong)(bars * W));
                var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
                var offers = CounterpointAgentApplication.StavesOf(score, span);
                var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
                int melodyOn = offers.Single(o => o.HoldsNotesInSpan).Channel;
                var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: melodyOn,
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
                    voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
                if (!outcome.Success) continue;
                foreach (var o in offers.Where(o => o.Channel != melodyOn))
                {
                    var n = CounterpointAgentApplication.EventsIn(score, o.Channel, span);
                    for (int i = 0; i + 3 < n.Count; i++)
                        if (n[i].LengthChronons == Q && n[i + 1].LengthChronons == Q && n[i + 2].LengthChronons == 2 * Q && n[i + 3].LengthChronons >= 2 * Q
                            && n[i].StartChronons + Q == n[i + 1].StartChronons && n[i + 1].StartChronons + Q == n[i + 2].StartChronons
                            && n[i + 2].StartChronons + 2 * Q == n[i + 3].StartChronons
                            && n[i].Pitch - n[i + 1].Pitch is 1 or 2 && n[i + 2].Pitch == n[i].Pitch && n[i + 3].Pitch - n[i + 2].Pitch is 3 or 4)
                            found++;
                }
            }
        }
        finally { ByLengthPitchTogetherWriting.ProbeSubjectsNotInTheMelodysRhythm = false; }
        return found;
    }

    [Fact]
    public void TheEntriesStateTheSubjectInTheMelodysOwnRhythm()
    {
        int own = StatementsInTheMelodysRhythm(fromTheTable: false);
        int table = StatementsInTheMelodysRhythm(fromTheTable: true);
        Assert.True(own >= 4, $"{own} statements in the melody's own rhythm in four pieces");
        Assert.True(table < own, $"{table} with the table's rhythms, {own} with the melody's own");
    }
}
