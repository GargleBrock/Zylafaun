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
/// slow statement of its soggetto and two measures more, they are an opening: a voice states the
/// soggetto slowly (every length twice the melody's), and no note there whose length the search
/// draws is longer than a whole note. With fewer measures no opening is made and the piece is
/// written as before. Ruling C208 (2026-12-27): where the statements of the opening cannot stand
/// together the piece is composed again with the first voice alone stating the soggetto, and
/// failing that without an opening.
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
    /// empty measures, each of <paramref name="seeds"/>: the pieces written, the slow statements of
    /// the soggetto before the melody (its first four notes: half, half, whole, then a whole note; a step
    /// down, back, a third up), and the notes longer than a whole note that begin before the melody.</summary>
    private static (int Written, int SlowStatements, int LongNotes) Openings(int lead, int soggettoTones, params long[] seeds)
    {
        var practice = CounterpointPlanSettings.Values.PracticeDefault;
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Opening test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.Palestrina)!.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.Palestrina,
            StyleYear = 1570,
            UsesStylePresets = true,
            PlanSettings = practice with
            {
                WritingTechnique = WritingTechnique.ByLengthPitchTogether,
                // A number of notes is the user's own; 0 here is "Set by the program" (C208 first amendment).
                Imitation = practice.Imitation with { SoggettoToneCount = soggettoTones > 0 ? soggettoTones : 5, SoggettoTonesSetByTheProgram = soggettoTones == 0 },
            },
        };
        var melody = new List<VoiceEvent>();
        long at = lead * W;
        foreach (var (length, pitch) in MelodyInQuarters) { melody.Add(new VoiceEvent(at, length * Q, pitch)); at += length * Q; }
        int bars = (int)(at / W) + 5;
        var pieces = SideBySide.Compose(seeds, seed =>
        {
            int slow = 0, longNotes = 0;
            var score = SpanTechniqueTrial.ScoreWith(bars, "Dorian", 62, 1, melody, null, "Melody", emptyAbove: 2, emptyBelow: 1);
            var span = new ChrononSpan(0, (ulong)(bars * W));
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            var offers = CounterpointAgentApplication.StavesOf(score, span);
            var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
            int melodyOn = offers.Single(o => o.HoldsNotesInSpan).Channel;
            var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: melodyOn,
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), worked => worked < System.TimeSpan.FromMinutes(5)), captureAnnotations: false,
                voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
            if (!outcome.Success) return (Written: 0, Slow: 0, LongNotes: 0);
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
            return (Written: 1, Slow: slow, LongNotes: longNotes);
        });
        return (pieces.Sum(p => p.Written), pieces.Sum(p => p.Slow), pieces.Sum(p => p.LongNotes));
    }

    [Fact]
    public void SixMeasuresBeforeTheMelodyAreAnOpening()
    {
        // Four of the 20 seeds, of 24, written at the first attempt (seeds 2, 4, 5 and 10 are composed twice).
        var (written, slow, longNotes) = Openings(6, 5, 3, 6, 7, 8);
        _output.WriteLine($"six measures: {written} of 4 written, {slow} slow statements, {longNotes} notes longer than a whole note in the opening");
        Assert.Equal(4, written);
        Assert.True(slow >= written, $"{slow} slow statements in {written} pieces");
        Assert.Equal(0, longNotes);
    }

    // Six notes and six empty measures: with a statement in every voice none of 24 seeds was
    // written (2026-12-27); composed again with the first voice alone stating the soggetto, all 24.
    // Since ruling C222 (2026-12-31) the planner keeps the last statement out of the melody: six of
    // the eighteen notes can be stated together, the first voice's, and the piece is written at once.
    [Fact]
    public void AnOpeningWhoseStatementsCannotStandTogether_IsStatedByTheFirstVoiceAlone_AndThePieceIsWritten()
    {
        var (written, slow, longNotes) = Openings(6, 6, 13);
        _output.WriteLine($"six notes, six measures: {written} of 1 written, {slow} slow statements, {longNotes} notes longer than a whole note in the opening");
        Assert.Equal(1, written);
        Assert.Equal(1, slow);
        Assert.Equal(0, longNotes);
    }

    [Fact]
    public void FourMeasuresBeforeTheMelodyAreTooFewForAnOpening_AndThePieceIsWritten()
    {
        var (written, slow, _) = Openings(4, 5, 1, 2, 3, 4);
        _output.WriteLine($"four measures: {written} of 4 written, {slow} slow statements");
        Assert.Equal(4, written);
        Assert.Equal(0, slow);
    }

    // Ruling C222: four notes and seven empty measures. Before the rule the last voice's slow statement
    // began in the seventh measure and ran two measures into the melody; none of 12 seeds was written
    // at the first attempt. A piece that cannot be finished with its opening is lost here, not composed again.
    [Fact]
    public void TheLastVoicesStatementRunsNoFurtherThanOneMeasureIntoTheMelody_AndThePieceIsWrittenAtTheFirstAttempt()
    {
        ByLengthPitchTogetherWriting.ProbeOpeningNotTriedAgain = true;
        try
        {
            var (written, slow, longNotes) = Openings(7, 4, 1, 2);
            _output.WriteLine($"four notes, seven measures: {written} of 2 written at the first attempt, {slow} slow statements, {longNotes} notes longer than a whole note in the opening");
            Assert.Equal(2, written);
            Assert.Equal(0, longNotes);
        }
        finally { ByLengthPitchTogetherWriting.ProbeOpeningNotTriedAgain = false; }
    }

    // Ruling C222: "Set by the program" draws six notes for this melody's first section. Before the rule
    // none of 24 seeds was written at the first attempt with six empty measures.
    [Fact]
    public void WhereTheProgramSetsTheNumberOfNotes_SixMeasuresBeforeTheMelodyAreAnOpening_WrittenAtTheFirstAttempt()
    {
        ByLengthPitchTogetherWriting.ProbeOpeningNotTriedAgain = true;
        try
        {
            var (written, slow, longNotes) = Openings(6, 0, 1, 2);
            _output.WriteLine($"set by the program, six measures: {written} of 2 written at the first attempt, {slow} slow statements, {longNotes} notes longer than a whole note in the opening");
            Assert.Equal(2, written);
            Assert.True(slow >= 1, $"{slow} slow statements in {written} pieces");
            Assert.Equal(0, longNotes);
        }
        finally { ByLengthPitchTogetherWriting.ProbeOpeningNotTriedAgain = false; }
    }
}
