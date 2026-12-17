using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Writes the listening files of D589: a piece of two sections, the first in D Dorian and the
/// second in E Phrygian, each mode given only by the section's key signature in the Sketch; once
/// with the melody alone, for applying the agent by hand, and once with the agent applied over
/// each section. Runs only when TWO_MODES_OUT names a folder.
/// </summary>
public class TwoSectionModesAudition
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const int SectionBars = 6;

    /// <summary>(length in crotchets, MIDI pitch), six bars each.</summary>
    private static readonly (int Length, int Pitch)[] Dorian =
        { (4, 62), (2, 65), (2, 67), (4, 69), (2, 67), (2, 65), (4, 64), (4, 62) };
    private static readonly (int Length, int Pitch)[] Phrygian =
        { (4, 64), (2, 67), (2, 69), (4, 72), (2, 71), (2, 69), (4, 65), (4, 64) };

    private static Composition Piece()
    {
        var score = new Composition(surfaceChannelCount: 4, initialMeasureCount: 2 * SectionBars);
        var first = new FormSection { Label = "Dorian section", KeySignature = new() { TonicLetter = 1, Mode = "Dorian" } };
        var second = new FormSection { Label = "Phrygian section", KeySignature = new() { TonicLetter = 2, Mode = "Phrygian" } };
        score.SketchForm.Members.Add(first);
        score.SketchForm.Members.Add(second);
        for (int i = 0; i < score.Measures.Count; i++)
            score.Measures[i].SketchLeafId = (i < SectionBars ? first : second).Id;

        var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        var names = new[] { "Empty staff 1", "Empty staff 2", "Melody", "Empty staff 3" };
        for (int i = 0; i < staves.Count; i++) score.GetChannelMetadata(staves[i])!.Name = names[i];

        long crotchet = (long)(W / 4), at = 0;
        var melody = new List<VoiceEvent>();
        foreach (var (length, pitch) in Dorian.Concat(Phrygian))
        {
            melody.Add(new VoiceEvent(at, length * crotchet, pitch));
            at += length * crotchet;
        }
        PieceAssembler.ReplaceRange(score, staves[2], melody, 0UL, (ulong)score.Measures.Count * W);
        return score;
    }

    private static string Save(Composition score, string folder, string name)
    {
        score.Title = name;
        if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = name });
        string path = Path.Combine(folder, name + ".zycomp");
        CompositionFileService.Save(score, path, storeDerivedAnnotations: true, storeGenerativeTree: true);
        return path;
    }

    [Fact]
    public void Write()
    {
        string? folder = Environment.GetEnvironmentVariable("TWO_MODES_OUT");
        if (string.IsNullOrEmpty(folder)) return;
        Directory.CreateDirectory(folder);
        var agent = CounterpointStyleAgentDefinition.CreateNew("Two modes agent",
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

        string alone = Save(Piece(), folder, "01 Two sections, the melody alone");
        // The file opened again holds all the agent needs: the modes are read from it.
        var score = CompositionFileService.Load(alone).Composition;
        var log = new List<string>();
        for (int section = 0; section < 2; section++)
        {
            var span = new ChrononSpan((ulong)(section * SectionBars) * W, SectionBars * W);
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            var offers = CounterpointAgentApplication.StavesOf(score, span);
            var staves = CounterpointAgentApplication.DefaultStaves(voices, offers);
            var melody = score.GetSurfaceChannelsByScoreOrder().ElementAt(2).ChannelIndex;
            CounterpointAgentApplication.Outcome? outcome = null;
            for (long seed = 1; seed <= 40 && outcome?.Success != true; seed++)
            {
                outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: melody,
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(60), _ => false), captureAnnotations: false,
                    voiceStaves: voices.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
                log.Add($"section {section + 1}, seed {seed}: {outcome.Success}, {outcome.Mode?.LaneName}, {outcome.Message.Split('\n')[0]}");
            }
            Assert.True(outcome!.Success, outcome.Message);
            foreach (int channel in staves.OfType<int>())
                log.Add($"  {score.GetChannelMetadata(channel)?.Name}: "
                    + string.Join(" ", CounterpointAgentApplication.EventsIn(score, channel, span).Select(e => e.Pitch)));
        }
        Save(score, folder, "02 Two sections, the agent applied to each");
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "two-modes-log.txt"), log);
    }
}
