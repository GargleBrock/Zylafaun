using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C195 (2026-12-20) and its amendments: where the measures before a given melody hold the
/// slow statement of its subject and two measures more, they are an opening: a voice states the
/// subject slowly (every length twice the melody's), and no note there whose length the search
/// draws is longer than a whole note. With fewer measures no opening is made and the piece is
/// written as before.
/// </summary>
public class OpeningBeforeTheMelodyTests
{
    private readonly ITestOutputHelper _output;
    public OpeningBeforeTheMelodyTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    // (length in quarter notes, MIDI pitch): seven measures opening D, C, D, F in quarter and half notes.
    private static readonly (int Length, int Pitch)[] MelodyInQuarters =
    {
        (1, 62), (1, 60), (2, 62), (2, 65), (1, 67), (1, 65), (2, 67), (2, 69), (1, 72), (1, 71), (2, 72),
        (2, 69), (2, 67), (1, 65), (1, 64), (2, 65), (2, 64), (2, 65), (4, 64), (4, 62),
    };

    /// <summary>The agent applied over <paramref name="lead"/> empty measures, the melody and five
    /// empty measures, seeds 1 to 4: the pieces written, the slow statements of the subject before
    /// the melody (half, half, whole, then a whole note; a step down, back, a third up), and the
    /// notes longer than a whole note that begin before the melody.</summary>
    private static (int Written, int SlowStatements, int LongNotes) Openings(int lead)
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Opening test agent",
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
        long at = lead * W;
        foreach (var (length, pitch) in MelodyInQuarters) { melody.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        int bars = (int)(at / W) + 5;
        int written = 0, slow = 0, longNotes = 0;
        for (long seed = 1; seed <= 4; seed++)
        {
            var score = SpanTechniqueTrial.ScoreWith(bars, "Dorian", 62, 1, melody, null, "Melody", emptyAbove: 2, emptyBelow: 1);
            var span = new ChrononSpan(0, (ulong)(bars * W));
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            var offers = CounterpointAgentApplication.StavesOf(score, span);
            var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
            int melodyOn = offers.Single(o => o.HoldsNotesInSpan).Channel;
            var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: melodyOn,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
                voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
            if (!outcome.Success) continue;
            written++;
            foreach (var o in offers.Where(o => o.Channel != melodyOn))
            {
                var n = CounterpointAgentApplication.EventsIn(score, o.Channel, span);
                longNotes += n.Count(e => e.StartChronons < lead * W && e.LengthChronons > W);
                for (int i = 0; i + 3 < n.Count && n[i].StartChronons < lead * W; i++)
                    if (n[i].LengthChronons == 2 * Q && n[i + 1].LengthChronons == 2 * Q && n[i + 2].LengthChronons == 4 * Q && n[i + 3].LengthChronons >= 4 * Q
                        && n[i].StartChronons + 2 * Q == n[i + 1].StartChronons && n[i + 1].StartChronons + 2 * Q == n[i + 2].StartChronons
                        && n[i + 2].StartChronons + 4 * Q == n[i + 3].StartChronons
                        && n[i].Pitch - n[i + 1].Pitch is 1 or 2 && n[i + 2].Pitch == n[i].Pitch && n[i + 3].Pitch - n[i + 2].Pitch is 3 or 4)
                        slow++;
            }
        }
        return (written, slow, longNotes);
    }

    [Fact]
    public void SixMeasuresBeforeTheMelodyAreAnOpening()
    {
        var (written, slow, longNotes) = Openings(6);
        _output.WriteLine($"six measures: {written} of 4 written, {slow} slow statements, {longNotes} notes longer than a whole note in the opening");
        Assert.True(written >= 3, $"{written} of 4 written");
        Assert.True(slow >= written, $"{slow} slow statements in {written} pieces");
        Assert.Equal(0, longNotes);
    }

    [Fact]
    public void FourMeasuresBeforeTheMelodyAreTooFewForAnOpening_AndThePieceIsWritten()
    {
        var (written, slow, _) = Openings(4);
        _output.WriteLine($"four measures: {written} of 4 written, {slow} slow statements");
        Assert.Equal(4, written);
        Assert.Equal(0, slow);
    }
}
