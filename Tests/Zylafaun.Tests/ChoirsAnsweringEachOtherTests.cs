using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C224 stage 3 (2027-01-01): choirs that answer each other inside one span. The staves say what
/// happens: undefined time is written, rests the user set are silent, notes are given. Staves with the same
/// measures to be written are one choir; each run of them is a stretch; the stretches are composed in the
/// order they begin, an answer built on a voice of the choir before it.
/// </summary>
public class ChoirsAnsweringEachOtherTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    // Five measures in D Dorian, closing on a whole note.
    private static readonly (int Length, int Pitch)[] Tune = { (2, 62), (2, 65), (2, 67), (2, 69), (4, 69), (2, 67), (2, 64), (4, 62) };

    private const int Each = 5, Bars = 5 * (Each - 1) + 1;

    /// <summary>Stretch k (from 0) holds measures 4k+1 to 4k+5; the even ones are the upper four staves', the odd ones the lower four's.</summary>
    private static bool Engaged(int staff, int measure) => Enumerable.Range(0, 5).Any(k => k % 2 == (staff < 4 ? 0 : 1)
        && measure >= k * (Each - 1) + 1 && measure <= k * (Each - 1) + Each);

    /// <summary>Eight staves, twenty-one measures: a melody in the third staff in measures 1 to 5; undefined time
    /// where a staff's choir is engaged, rests set by the user everywhere else.</summary>
    private static (Composition Score, ChrononSpan Span, List<int> Staves) TwoChoirs()
    {
        var notes = new List<VoiceEvent>();
        long at = 0;
        foreach (var (length, pitch) in Tune) { notes.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        var score = SpanTechniqueTrial.ScoreWith(Bars, "Dorian", 62, 1, notes, null, "Tenor 1", emptyAbove: 2, emptyBelow: 5);
        var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        for (int staff = 0; staff < staves.Count; staff++)
        {
            var toWrite = Enumerable.Range(1, Bars).Where(m => Engaged(staff, m))
                .Select(m => ((long)score.GetMeasure(m)!.StartTime, (long)(score.GetMeasure(m)!.StartTime + score.GetMeasure(m)!.Duration))).ToList();
            PieceAssembler.MarkEmptyStretches(score, staves[staff], toWrite);
            for (int m = 1; m <= Bars; m++)
            {
                if (Engaged(staff, m)) continue;
                var measure = score.GetMeasure(m)!;
                measure.GetChannelBar(staves[staff])!.AddEvent(
                    new ZyRest(0UL, measure.Duration, staves[staff]) { MeasureNumber = m, AbsoluteStartTime = measure.StartTime }, score);
            }
        }
        return (score, new ChrononSpan(0, (ulong)(Bars * W)), staves);
    }

    private static CounterpointStyleAgentDefinition Agent() => CounterpointStyleAgentDefinition.CreateNew(
            "Choirs test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.Palestrina)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.Palestrina,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };

    [Fact]
    public void TheStavesSayWhatHappens_AndStavesWithTheSameMeasuresAreOneChoir()
    {
        var (score, span, staves) = TwoChoirs();
        // A measure of each kind, in the staves of the first choir.
        Assert.Equal(CounterpointChoirsApplication.MeasureMark.Given, CounterpointChoirsApplication.MarkOf(score.GetMeasure(1)!, staves[2]));
        Assert.Equal(CounterpointChoirsApplication.MeasureMark.Written, CounterpointChoirsApplication.MarkOf(score.GetMeasure(1)!, staves[0]));
        Assert.Equal(CounterpointChoirsApplication.MeasureMark.Silent, CounterpointChoirsApplication.MarkOf(score.GetMeasure(7)!, staves[0]));
        Assert.Equal(CounterpointChoirsApplication.MeasureMark.Written, CounterpointChoirsApplication.MarkOf(score.GetMeasure(9)!, staves[2]));
        // A rest the program wrote is nothing for the agent.
        var probe = score.GetMeasure(7)!;
        foreach (var e in probe.GetChannelBar(staves[1])!.Events.ToList()) probe.GetChannelBar(staves[1])!.RemoveEvent(e);
        probe.GetChannelBar(staves[1])!.AddEvent(new ZyRest(0UL, probe.Duration, staves[1], EventSourceKind.Generated) { MeasureNumber = 7, AbsoluteStartTime = probe.StartTime }, score);
        Assert.Equal(CounterpointChoirsApplication.MeasureMark.LeftAsItIs, CounterpointChoirsApplication.MarkOf(probe, staves[1]));

        var stretches = CounterpointChoirsApplication.StretchesOf(score, span);
        Assert.Equal(new[] { (1, 5), (5, 9), (9, 13), (13, 17), (17, 21) }, stretches.Select(s => (s.FirstMeasure, s.LastMeasure)));
        Assert.All(stretches.Where((_, k) => k % 2 == 0), s => Assert.Equal(staves.Take(4), s.Staves));
        Assert.All(stretches.Where((_, k) => k % 2 == 1), s => Assert.Equal(staves.Skip(4), s.Staves));
        Assert.Equal((ulong)(4 * W), stretches[1].Start);
        Assert.Equal((ulong)(9 * W), stretches[1].End);
    }

    [Fact]
    public void AnAnswersLine_BeginsWhereTheOtherChoirsVoiceEnded_AndTheLastOneEndsOnTheFinal()
    {
        var dorian = new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        // D F G A, a minim each, after a measure of rest: it ended on A, so the answer begins on A, a fourth below.
        var voice = new[] { 62, 65, 67, 69 }.Select((pitch, i) => new VoiceEvent(W + i * 2 * Q, 2 * Q, pitch)).ToList();
        var answer = CounterpointChoirsApplication.AnswerOf(voice, dorian, 4 * W);
        Assert.Equal(new[] { 57, 60, 62, 64 }, answer.Select(e => e.Pitch));
        // From its first note on: the rest before it is not carried over.
        Assert.Equal(new[] { 0L, 2 * Q, 4 * Q, 6 * Q }, answer.Select(e => e.StartChronons));
        // A voice that ended where it began stays at its pitch.
        var closed = new[] { 62, 64, 62 }.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
        Assert.Equal(new[] { 62, 64, 62 }, CounterpointChoirsApplication.AnswerOf(closed, dorian, 3 * W).Select(e => e.Pitch));
        // Cut at the stretch's length: a note that runs past it is shortened, one that begins after it is left out.
        var cut = CounterpointChoirsApplication.AnswerOf(closed, dorian, W + 2 * Q);
        Assert.Equal(new[] { (0L, W), (W, 2 * Q) }, cut.Select(e => (e.StartChronons, e.LengthChronons)));
        // The span's last stretch: it begins where the other ended all the same, and its last note is the mode's final.
        var last = CounterpointChoirsApplication.AnswerOf(voice, dorian, 4 * W, endsOnTheFinal: true);
        Assert.Equal(new[] { 57, 60, 62, 62 }, last.Select(e => e.Pitch));
        Assert.Empty(CounterpointChoirsApplication.AnswerOf(Array.Empty<VoiceEvent>(), dorian, W));
    }

    [Fact]
    public void TwoChoirsAnswerEachOther_EachSilentWhereItsRestsStand_AndThePieceClosesOnTheFinal()
    {
        var (score, span, staves) = TwoChoirs();
        var outcome = CounterpointChoirsApplication.Apply(score, span, Agent(), seed: 6,
            () => new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false);
        Assert.True(outcome.Success, outcome.Message);
        Assert.Equal(5, outcome.Stretches.Count);
        Assert.All(outcome.Stretches, s => Assert.True(s.Outcome.Success));
        // The first stretch is built on the melody he wrote; every other on a voice of the choir before it.
        Assert.Equal(staves[2], outcome.Stretches[0].MelodyStaff);
        Assert.StartsWith("the melody standing in", outcome.Stretches[0].GivenMelody);
        Assert.All(outcome.Stretches.Skip(1), s => Assert.True(
            s.GivenMelody.StartsWith("the lowest voice of", StringComparison.Ordinal) || s.GivenMelody.StartsWith("the second voice from the bottom of", StringComparison.Ordinal), s.GivenMelody));

        for (int staff = 0; staff < staves.Count; staff++)
            for (int m = 1; m <= Bars; m++)
            {
                var bar = score.GetMeasure(m)!.GetChannelBar(staves[staff])!;
                if (Engaged(staff, m))
                    Assert.True(bar.Events.OfType<ZyNote>().Any() || bar.Events.OfType<ZyRest>().Any(), $"staff {staff + 1}, measure {m}: nothing written");
                else
                {
                    // Silent: no note, and his rest stands as he set it.
                    Assert.DoesNotContain(bar.Events, e => e is ZyNote or ZyArtifact);
                    Assert.True(UserSetMark.IsSetByUser(Assert.Single(bar.Events.OfType<ZyRest>())));
                }
            }
        // In the measures the choirs share, both sing.
        foreach (int shared in new[] { 5, 9, 13, 17 })
            foreach (int staff in new[] { 0, 3, 4, 7 })
                Assert.Contains(score.Measures, m => m.MeasureNumber >= shared - 1 && m.MeasureNumber <= shared
                    && m.GetChannelBar(staves[staff])!.Events.OfType<ZyNote>().Any(n => m.StartTime + n.StartTime + (n.MetricChronons ?? 0UL) > score.GetMeasure(shared)!.StartTime));
        // The piece closes on the final: the last stretch's given line ends on D.
        int lastStaff = outcome.Stretches[^1].MelodyStaff;
        var lastNote = score.Measures.SelectMany(m => m.GetChannelBar(lastStaff)!.Events.OfType<ZyNote>()
            .Select(n => (At: m.StartTime + n.StartTime, n.MidiNoteNum))).OrderBy(n => n.At).Last();
        Assert.Equal(2, lastNote.MidiNoteNum % 12);
    }

    [Fact]
    public void WithNoMelodyInTheFirstStretch_NothingIsWritten_AndTheReasonIsSaid()
    {
        var (score, span, staves) = TwoChoirs();
        foreach (var measure in score.Measures.Where(m => m.MeasureNumber <= 5))
        {
            var bar = measure.GetChannelBar(staves[2])!;
            foreach (var e in bar.Events.ToList()) bar.RemoveEvent(e);
            bar.AddEvent(new ZyArtifact(0UL, measure.Duration, staves[2]) { MeasureNumber = measure.MeasureNumber, AbsoluteStartTime = measure.StartTime }, score);
        }
        var outcome = CounterpointChoirsApplication.Apply(score, span, Agent(), seed: 6);
        Assert.False(outcome.Success);
        Assert.Contains("Write a melody in one of its staves", outcome.Message);
        Assert.DoesNotContain(score.Measures, m => staves.Any(s => m.GetChannelBar(s)!.Events.OfType<ZyNote>().Any()));
    }
}
