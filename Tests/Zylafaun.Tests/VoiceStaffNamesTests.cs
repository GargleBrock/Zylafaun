using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Notation;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C209 (2026-12-27): a piece for more than four voices stands on staves that are all
/// named, the lowest voice on the Bass staff. Before, the fifth staff and those after it were
/// "Voice 5", "Voice 6", so the lowest voice of a piece for five stood on "Voice 5" and the
/// staff named Bass held the voice above it.
/// </summary>
public class VoiceStaffNamesTests
{
    private static readonly long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    [Fact]
    public void UpToFourStavesKeepTheirNames()
    {
        string[] four = { "Soprano", "Alto", "Tenor", "Bass" };
        for (int n = 0; n <= 4; n++) Assert.Equal(four.Take(n), VoiceStaffNames.For(n));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void FromFiveToEight_EveryStaffHasAnotherName_TheLowestIsABass_AndTheClefChoiceKnowsThemAll(int count)
    {
        var names = VoiceStaffNames.For(count);
        Assert.Equal(count, names.Count);
        Assert.Equal(count, names.Distinct().Count());
        Assert.EndsWith("Soprano", names[0]);
        Assert.EndsWith("Bass", names[^1]);
        foreach (string name in names)
        {
            Assert.Equal(name.Split(' ')[^1] + " voice", ClefPractice.For(null, name).Family);
            // The Navigator names a phrase by its voice and a number: "Tenor 2" is the Tenor's second phrase.
            Assert.DoesNotContain(name, char.IsDigit);
        }
    }

    [Fact]
    public void TheNotationWritesEveryStaffsNameWhole()
    {
        var score = new Composition(surfaceChannelCount: 8, initialMeasureCount: 2);
        var staves = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        for (int count = 5; count <= 8; count++)
        {
            var names = VoiceStaffNames.For(count);
            var drawn = CompositionToAlphaTab.Build(score.Measures, staves.Take(count).ToList(), "", ch => names[staves.IndexOf(ch)]);
            Assert.Equal(names, drawn.Tracks.Select(t => t.ShortName));
        }
    }

    [Fact]
    public void BeyondEight_TheStavesAfterTheEighthAreNumbered()
    {
        var names = VoiceStaffNames.For(10);
        Assert.Equal(VoiceStaffNames.For(8), names.Take(8));
        Assert.Equal(new[] { "Voice 9", "Voice 10" }, names.Skip(8));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    public void APieceStandsOnItsStavesFromTheHighestVoiceToTheLowest_AndOpensAgainSo(int count)
    {
        // The engine's order is not the register's: the voices are given from the lowest up.
        var pitches = Enumerable.Range(0, count).Select(i => 43 + 30 * i / (count - 1)).ToArray();
        var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test",
            Voices: pitches.Select((p, i) => new RetainedVoice(i == 0 ? "Cantus" : $"Free voice {i} (above)",
                new List<RetainedVoiceEvent> { new(0, Whole, p) })).ToList());
        var piece = PieceAssembler.AssembleSnapshot(snapshot, "test")!;
        string path = Path.Combine(Path.GetTempPath(), $"voice-staff-names-{Guid.NewGuid():N}.zycomp");
        try
        {
            CompositionFileService.Save(piece.Composition, path);
            foreach (var score in new[] { piece.Composition, CompositionFileService.Load(path).Composition })
            {
                var staves = score.GetSurfaceChannelsByScoreOrder().ToList();
                Assert.Equal(VoiceStaffNames.For(count), staves.Select(s => s.Name));
                Assert.Equal(pitches.Reverse(), staves.Select(s =>
                    score.Measures[0].GetChannelBar(s.ChannelIndex)!.Events.OfType<ZyNote>().Single().MidiNoteNum));
            }
        }
        finally { File.Delete(path); }
    }

    /// <summary>Not a check: with VOICE_FILES_FROM naming a folder of MoreVoicesProbe's note
    /// files and VOICE_FILES_TO another, writes each piece as a composition file that opens in
    /// the program. VOICE_FILES_DOUBLED = n: the piece's highest voices are given again a third
    /// lower until there are n, only to look at the windows with that many staves.</summary>
    [Fact]
    public void Writes_note_files_as_compositions()
    {
        string? from = Environment.GetEnvironmentVariable("VOICE_FILES_FROM"), to = Environment.GetEnvironmentVariable("VOICE_FILES_TO");
        if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return;
        Directory.CreateDirectory(to);
        int doubled = int.TryParse(Environment.GetEnvironmentVariable("VOICE_FILES_DOUBLED"), out int d) ? d : 0;
        foreach (string file in Directory.GetFiles(from, "*.txt"))
        {
            var voices = new List<RetainedVoice>();
            foreach (string line in File.ReadAllLines(file))
            {
                var f = line.Split('|');
                if (f[0] == "V") { voices.Add(new RetainedVoice(f[1], new List<RetainedVoiceEvent>())); continue; }
                long At(string s) => (long)Math.Round(double.Parse(s, CultureInfo.InvariantCulture) * (Whole / 4));
                ((List<RetainedVoiceEvent>)voices[^1].Events).Add(new(At(f[0]), At(f[1]), int.Parse(f[2])));
            }
            for (int i = 0; voices.Count < doubled; i++)
                voices.Add(new RetainedVoice($"Doubled {i + 1}", voices[i].Events.Select(e => e with { Pitch = e.Pitch - 3 }).ToList()));
            string title = Path.GetFileNameWithoutExtension(file);
            var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
                CantusFirmusName: null, CantusFirmusCommissioned: false,
                DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
                DeployMessage: "test", Voices: voices);
            CompositionFileService.Save(PieceAssembler.AssembleSnapshot(snapshot, title)!.Composition, Path.Combine(to, title + ".zycomp"));
        }
    }
}
