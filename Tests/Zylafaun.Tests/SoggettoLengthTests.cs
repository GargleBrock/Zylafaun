using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C208 (2026-12-27, his "make that one number, but make it a parameter the user can set"):
/// one number says how many notes a soggetto has. The notes cut from the given melody, the notes the
/// voices state and the notes the Navigator shows in blue are the same notes, all of them the melody's.
/// </summary>
public class SoggettoLengthTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly int[] WhiteKeys = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly ModeContext Dorian = new(Finalis: 62, PitchClasses: ImmutableArray.Create(WhiteKeys), AllowFicta: true);

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly FreeVoiceSlotSpec[] Voices =
    {
        Slot("Voice 1", true, 2, 62, 81), Slot("Voice 2", true, 1, 55, 74),
        Slot("Voice 3", false, 1, 50, 69), Slot("Voice 4", false, 2, 43, 62),
    };

    /// <summary>A melody in minims, by step, with no two notes alike in succession.</summary>
    private static List<VoiceEvent> Melody(int notes = 120)
    {
        int[] turn = { 62, 64, 65, 67, 69, 71, 69, 67, 65, 67, 65, 64 };
        return Enumerable.Range(0, notes).Select(i => new VoiceEvent(i * W / 2, W / 2, turn[i % turn.Length])).ToList();
    }

    // B flat is counted as the letter B.
    private static int Degree(int pitch) => 7 * (pitch / 12) + Array.IndexOf(WhiteKeys, pitch % 12 == 10 ? 11 : pitch % 12);
    private static string Steps(IEnumerable<int> pitches)
    {
        var degrees = pitches.Select(Degree).ToList();
        return string.Join(" ", degrees.Skip(1).Select((d, i) => d - degrees[i]));
    }

    private static IEnumerable<int> Stated(ImitationEntry entry) =>
        entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(p => p.Pitch);

    [Theory]
    [InlineData(2)] [InlineData(4)] [InlineData(5)] [InlineData(7)] [InlineData(9)] [InlineData(12)]
    public void EachSectionsSoggetto_IsThatManyNotesOfTheMelody(int tones)
    {
        var melody = Melody();
        var plan = ChantLedPlanBuilder.BuildBars(melody, Dorian, strict: false, soggettoTones: tones).Plan;
        Assert.True(plan.Points.Count >= 3);
        // The last section ends with the melody and may be too short for it.
        foreach (var point in plan.Points.Take(plan.Points.Count - 1)) Assert.Equal(tones, point.Soggetto.ToneCount);
        var source = new SoggettoSourceLine(melody, W / 4) { Plan = plan };
        for (int k = 0; k < plan.Points.Count - 1; k++)
        {
            // What the Navigator shows in blue.
            var blue = source.PhraseOfTheSoggetto(k, firstGivenIndex: 0, tonesStated: tones)!;
            Assert.Equal(tones, blue.SoggettoNoteCount);
        }
    }

    [Theory]
    [InlineData(5)] [InlineData(6)] [InlineData(7)]
    public void EveryVoiceStatesTheSoggettoThePlanNames_NotThePlansLine(int tones)
    {
        // The plan's line of three sections of twelve bars: four notes, then only the final.
        int[] named = { 62, 65, 64, 65, 67, 69, 67 };
        const int bars = 12;
        var line = Enumerable.Range(0, 3 * bars).Select(b => new VoiceEvent(b * W, W, b % bars < 4 ? named[b % bars] : 62)).ToList();
        var sections = Enumerable.Range(0, 3).Select(s => ((ulong)(s * bars * W), (ulong)((s + 1) * bars * W))).ToList();
        var soggetto = named.Take(tones).ToList();
        int statements = 0;
        for (long seed = 1; seed <= 40; seed++)
            foreach (var entry in ImitationPlanner.Plan(line, sections, Voices, Dorian,
                         ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true }, seed, cantusSounds: false,
                         style: PalestrinaCorpusProfiles.Imitation with { AnswerFirstNoteChangedShare = 0 },
                         soggetti: new[] { soggetto, soggetto, soggetto }).SelectMany(p => p.Entries).Where(e => e.Pins.Count > 0))
            {
                Assert.Equal(Steps(soggetto), Steps(Stated(entry)));
                statements++;
            }
        Assert.True(statements > 40, $"{statements}");
    }

    [Theory]
    [InlineData(5, 1)] [InlineData(7, 1)]
    public void InAWholePiece_EveryStatementIsASectionsOwnNotesOfTheMelody(int tones, long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        IReadOnlyList<ImitationPlanEntry>? points = null;
        MultiVoiceComposer.ProbeImitationRecorded = (recorded, _, _) => points = recorded;
        try
        {
            const string style = StyleSettingsPresets.Palestrina;
            var plan = CounterpointPlanSettings.Values.PracticeDefault;
            var agent = CounterpointStyleAgentDefinition.CreateNew("Soggetto length test agent",
                new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 1, FreeVoicesBelow: 1) })
            with
            {
                RealizationManner = "StyleApproximation",
                DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
                StyleLabel = style,
                StyleYear = 1575,
                UsesStylePresets = true,
                PlanSettings = plan with
                {
                    WritingTechnique = WritingTechnique.ByLengthPitchTogether,
                    Imitation = plan.Imitation with { SoggettoToneCount = tones },
                },
            };
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(240), _ => false), CaptureAnnotations: false));
            Assert.True(result.Success, result.Message);
            var sections = CantusTrunk.Of(result.Piece!.StructureTree!)!.PlanSections!;
            // Each section's own soggetto: the notes the Navigator shows in blue.
            var own = sections.Where(s => s.SoggettoPhrase is not null).ToDictionary(s => s.Number - 1,
                s => s.SoggettoPhrase!.Notes.Skip(s.SoggettoPhrase.SoggettoFirstNote - 1).Take(s.SoggettoPhrase.SoggettoNoteCount).Select(n => n.Pitch).ToList());
            Assert.All(own.Values, notes => Assert.InRange(notes.Count, 1, tones));
            Assert.Contains(own.Values, notes => notes.Count == tones);
            int statements = 0;
            foreach (var point in points!)
                foreach (var entry in point.Entries.Where(e => e.Pins.Count > 0))
                {
                    // Of its own section, or of the one whose soggetto it goes on with; a statement that
                    // had no room for the last notes is the soggetto's beginning.
                    var sung = Stated(entry).ToList();
                    Assert.InRange(sung.Count, Math.Min(4, tones), tones);
                    Assert.True(own.Values.Any(notes => Steps(notes.Take(sung.Count)) == Steps(sung)),
                        $"section {point.Phrase + 1}, voice {entry.Slot}: {string.Join(" ", sung)}; the sections' own: {string.Join(" | ", own.Select(s => $"{s.Key + 1}: {string.Join(" ", s.Value)}"))}");
                    statements++;
                }
            Assert.True(statements >= 4, $"{statements}");
        }
        finally
        {
            MultiVoiceComposer.ProbeImitationRecorded = null;
            CounterpointPlanSettings.Current = planBefore;
        }
    }
}
