using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Pitch;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-281: the same seed gives the same piece, whatever was composed before it in the same run of
/// the program. The search judges a dissonance by the crotchet place of the note before it
/// (<see cref="GrammarParser.JudgedStrikePlace"/>), one value kept for each thread; a piece that
/// did not begin by clearing it read what the piece before had left there.
/// </summary>
public class SameSeedSamePieceTests
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>The place left behind by an earlier piece: the fourth crotchet is the one the rule reads.</summary>
    [Fact]
    public void ThePieceOfASeedDoesNotDependOnWhatAnEarlierPieceLeftBehind()
    {
        int before = GrammarParser.JudgedStrikePlace;
        try
        {
            GrammarParser.JudgedStrikePlace = 0;
            string onAFreshThread = Compose(7);
            foreach (int left in new[] { 3, -1 })
            {
                GrammarParser.JudgedStrikePlace = left;
                Assert.Equal(onAFreshThread, Compose(7));
            }
        }
        finally { GrammarParser.JudgedStrikePlace = before; }
    }

    /// <summary>A new agent in Palestrina's style over a melody in whole notes, one voice above it and one below.</summary>
    internal static string Compose(long seed, int above = 1, int below = 1, bool mustBeWritten = true)
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew("Same seed agent", new List<TextureUnitEntry> { new("organum-a", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
            with
        {
            StyleLabel = StyleLibrary.Palestrina, StyleYear = 1570, UsesStylePresets = true, RealizationManner = "StyleApproximation",
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var score = new Composition(surfaceChannelCount: above + below, initialMeasureCount: 18);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = IdiomDefaults.DefaultCMajorLike();
        record.StyleName = StyleLibrary.Palestrina;
        var mode = new ZyAttribute { Name = "Mode", AttributeType = AttributeType.Idiomatic };
        mode.Atoms.Add(new Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = "Dorian" });
        mode.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = "62" });
        record.Attributes.TryAdd(mode);
        int staff = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        int[] pitches = { 62, 65, 64, 62, 65, 67, 69, 67, 65, 64, 65, 67, 64, 62 };
        for (int i = 0; i < pitches.Length; i++)
        {
            var measure = score.GetMeasure(3 + i)!;
            measure.GetChannelBar(staff)!.AddEvent(new ZyNote(0UL, W, pitches[i], velocity: 90, channel: staff, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = measure.StartTime, MetricChronons = W, MeasureNumber = measure.MeasureNumber,
            }, score);
        }
        var outcome = CounterpointAgentApplication.Apply(score, new ChrononSpan(2 * W, 14 * W), agent, seed: seed);
        if (!outcome.Success && !mustBeWritten) return "NONE";
        Assert.True(outcome.Success, outcome.Message);
        return string.Join("\n", score.Measures.SelectMany(m => score.GetSurfaceChannelsByScoreOrder()
            .SelectMany(c => (m.GetChannelBar(c.ChannelIndex)?.Events ?? (IReadOnlyList<ChannelEvent>)Array.Empty<ChannelEvent>()).OfType<ZyNote>()
                .Select(n => $"{c.ChannelIndex} {n.AbsoluteStartTime} {n.MidiNoteNum} {n.MetricChronons}"))));
    }
}
