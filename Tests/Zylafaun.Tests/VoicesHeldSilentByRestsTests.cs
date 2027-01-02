using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C224 stage 2 (2027-01-01, his words: the user holds a voice silent "by placing rests in the
/// voices they want to hold silent and artifacts in the voices they want written over a given passage
/// assigned to the agent", and the agent "must be able to adapt on the fly"): inside one span, a staff
/// chosen for a generated voice is silent in the measures that rests set by the user fill, and written
/// everywhere else.
/// </summary>
public class VoicesHeldSilentByRestsTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    // (length in quarter notes, MIDI pitch): eight measures in D Dorian, closing on D by step.
    private static readonly (int Length, int Pitch)[] Melody =
    {
        (2, 62), (2, 65), (2, 67), (2, 69), (4, 69), (2, 67), (2, 65), (2, 64), (2, 65), (4, 67), (2, 65), (2, 64), (4, 62),
    };

    /// <summary>The melody twice: sixteen measures.</summary>
    private static List<VoiceEvent> SixteenMeasures()
    {
        var notes = new List<VoiceEvent>();
        long at = 0;
        for (int time = 0; time < 2; time++)
            foreach (var (length, pitch) in Melody) { notes.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        return notes;
    }

    private static CounterpointStyleAgentDefinition Agent(int above = 2) => CounterpointStyleAgentDefinition.CreateNew(
            "Voices held silent test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.Palestrina)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.Palestrina,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };

    /// <summary>A rest of one whole measure in that staff, as the user sets one (or as the program writes its own).</summary>
    private static ZyRest RestIn(Composition score, int channel, int measureNumber, EventSourceKind kind = EventSourceKind.User)
    {
        var measure = score.GetMeasure(measureNumber)!;
        var rest = new ZyRest(0UL, measure.Duration, channel, kind)
        {
            MeasureNumber = measure.MeasureNumber, AbsoluteStartTime = measure.StartTime,
        };
        measure.GetChannelBar(channel)!.AddEvent(rest, score);
        return rest;
    }

    private static (Composition Score, ChrononSpan Span, IReadOnlyList<CounterpointAgentApplication.VoiceStaff> Staves, int MelodyOn) Passage(int above = 2)
    {
        const int bars = 16;
        var score = SpanTechniqueTrial.ScoreWith(bars + 2, "Dorian", 62, 1, SixteenMeasures(), null, "Melody", emptyAbove: above, emptyBelow: 1);
        var span = new ChrononSpan(0, (ulong)(bars * W));
        var voices = CounterpointAgentApplication.GeneratedVoicesOf(Agent(above));
        var offers = CounterpointAgentApplication.StavesOf(score, span);
        var chosen = CounterpointAgentApplication.DefaultStaves(voices, offers);
        var staves = voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, chosen[i]!.Value)).ToList();
        return (score, span, staves, offers.Single(o => o.HoldsNotesInSpan).Channel);
    }

    private static List<int> MeasuresWithNotes(Composition score, int channel) => score.Measures
        .Where(m => m.GetChannelBar(channel)!.Events.OfType<ZyNote>().Any()).Select(m => m.MeasureNumber).ToList();

    [Fact]
    public void OnlyWholeMeasuresOfRestsTheUserSet_MarkASilence()
    {
        var (score, span, staves, _) = Passage();
        // Nothing set: the staves hold undefined time, and every voice is written everywhere.
        Assert.Empty(CounterpointAgentApplication.SilencesMarkedIn(score, span, staves));

        int top = staves[0].Channel, inner = staves[1].Channel, low = staves[2].Channel;
        foreach (int measure in new[] { 5, 6, 7, 8, 12 }) RestIn(score, top, measure);
        // A rest the program wrote is no mark of his.
        RestIn(score, inner, 3, EventSourceKind.Generated);
        // A rest shorter than its measure is none either.
        var half = score.GetMeasure(9)!;
        half.GetChannelBar(low)!.AddEvent(new ZyRest(0UL, half.Duration / 2, low) { MeasureNumber = 9, AbsoluteStartTime = half.StartTime }, score);

        var silences = CounterpointAgentApplication.SilencesMarkedIn(score, span, staves);
        Assert.Equal(new[] { (true, 2, 4 * W, 8 * W), (true, 2, 11 * W, 12 * W) },
            silences.Select(s => (s.Above, s.StackIndex, s.Start, s.End)));

        // What is written in that staff: everything but the silences.
        Assert.Equal(new[] { (0UL, (ulong)(4 * W)), ((ulong)(8 * W), (ulong)(11 * W)), ((ulong)(12 * W), (ulong)(16 * W)) },
            CounterpointAgentApplication.WrittenStretches(staves[0], silences, span, 0UL, (ulong)(16 * W)));
        Assert.Equal(new[] { (0UL, (ulong)(16 * W)) },
            CounterpointAgentApplication.WrittenStretches(staves[1], silences, span, 0UL, (ulong)(16 * W)));

        // The given notes of a melody of one note a measure that lie wholly inside a silence.
        var given = Enumerable.Range(0, 16).Select(i => new VoiceEvent(i * W, W, 62)).ToList();
        Assert.Equal(new[] { 4, 5, 6, 7, 11 }, MultiVoiceComposer.SilentGivens(silences, above: true, stackIndex: 2, given));
        Assert.Empty(MultiVoiceComposer.SilentGivens(silences, above: true, stackIndex: 1, given));
    }

    [Fact]
    public void AVoiceIsSilentWhereItsStaffHoldsTheUsersRests_AndWrittenBeforeAndAfter()
    {
        var (score, span, staves, melodyOn) = Passage();
        int top = staves[0].Channel;
        var rests = new[] { 5, 6, 7, 8 }.Select(m => RestIn(score, top, m)).ToList();

        var outcome = CounterpointAgentApplication.Apply(score, span, Agent(), seed: 3, melodyChannel: melodyOn,
            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), captureAnnotations: false, voiceStaves: staves);
        Assert.True(outcome.Success, outcome.Message);

        // The top staff: no note in measures 5 to 8, and his rests stand there as he set them.
        var withNotes = MeasuresWithNotes(score, top);
        Assert.DoesNotContain(withNotes, m => m is >= 5 and <= 8);
        foreach (var (rest, measure) in rests.Zip(new[] { 5, 6, 7, 8 }))
        {
            var held = Assert.Single(score.GetMeasure(measure)!.GetChannelBar(top)!.Events);
            Assert.Same(rest, held);
            Assert.True(UserSetMark.IsSetByUser(held));
        }
        // It is written before and after.
        Assert.Contains(withNotes, m => m <= 4);
        Assert.Contains(withNotes, m => m >= 9);
        // The other voices go on through those measures.
        foreach (var other in staves.Skip(1))
            Assert.Contains(MeasuresWithNotes(score, other.Channel), m => m is >= 5 and <= 8);
    }

    /// <summary>The plan follows the voices: a section begins where a voice held silent comes in, and that
    /// voice stands first in the order of the section's entries.</summary>
    [Fact]
    public void ASectionBeginsWhereAVoiceComesIn_AndThatVoiceIsFirstInTheOrderOfItsEntries()
    {
        var (score, span, staves, melodyOn) = Passage();
        foreach (int measure in new[] { 5, 6, 7, 8 }) RestIn(score, staves[0].Channel, measure);
        var told = new List<string>();
        EngagedVoices.ProbeTrace = line => { lock (told) told.Add(line); };
        try
        {
            var outcome = CounterpointAgentApplication.Apply(score, span, Agent(), seed: 3, melodyChannel: melodyOn,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), captureAnnotations: false, voiceStaves: staves);
            Assert.True(outcome.Success, outcome.Message);
        }
        finally { EngagedVoices.ProbeTrace = null; }
        // The given notes are one a measure, counted from 0: the Soprano comes in at the ninth.
        Assert.Contains(told, line => line.StartsWith("section 2: given notes 8 to ", StringComparison.Ordinal) && line.EndsWith("coming in 1", StringComparison.Ordinal));
        // With four voices and the figures the style holds today, the values are the same for four and for three.
        Assert.DoesNotContain(told, line => line.StartsWith("the search reads the values", StringComparison.Ordinal));
    }

    /// <summary>Ruling C224: a value that holds a figure for five voices is read with it where five voices are
    /// engaged, and with its one figure where one of the five is held silent and four are engaged.</summary>
    [Fact]
    public void WhereOneOfFiveVoicesIsHeldSilent_TheSearchReadsTheValuesForFourVoices_AndForFiveElsewhere()
    {
        var (score, span, staves, melodyOn) = Passage(above: 3);
        Assert.Equal(5, Agent(above: 3).NumberOfVoices);
        foreach (int measure in new[] { 5, 6, 7, 8 }) RestIn(score, staves[0].Channel, measure);
        var told = new List<string>();
        EngagedVoices.ProbeTrace = line => { lock (told) told.Add(line); };
        try
        {
            // Whether this piece of five voices is finished in the time is not what is tested here.
            CounterpointAgentApplication.Apply(score, span, Agent(above: 3), seed: 3, melodyChannel: melodyOn,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false, voiceStaves: staves);
        }
        finally { EngagedVoices.ProbeTrace = null; }
        Assert.Contains("the search reads the values for 4 voices", told);
        Assert.Contains("the search reads the values for 5 voices", told);
        Assert.DoesNotContain(told, line => line.StartsWith("the search reads the values", StringComparison.Ordinal)
            && line is not ("the search reads the values for 4 voices" or "the search reads the values for 5 voices"));
    }
}
