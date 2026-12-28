using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Early organum on the app's own path (ruling C210): an agent in the style Early organum, a chant
/// from the chant generator, and the added voices written by <see cref="EarlyOrganumWriter"/>.
/// The tests skip themselves where the melody store holds no chant to take as a template.
/// </summary>
public class EarlyOrganumPiecesTests
{
    private static CounterpointStyleAgentDefinition Agent(int above, int below, string? manner = "StyleApproximation") =>
        CounterpointStyleAgentDefinition.CreateNew("Organum test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
        with
        {
            StyleLabel = StyleSettingsPresets.EarlyOrganum,
            StyleYear = 900,
            UsesStylePresets = true,
            RealizationManner = manner,
            DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)!.DissonanceMethodId,
            IntervalTableId = StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)!.IntervalTableId,
            PlanSettings = CounterpointPlanSettings.Values.NewAgentStart, // as the Studio starts a new agent
        };

    private static CounterpointAgentDeployment.DeploymentResult Compose(CounterpointStyleAgentDefinition agent, PolyphonyModeSignature mode, long seed, MelodyAsset? given = null)
    {
        var before = CounterpointPlanSettings.Current;
        try
        {
            return CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, Mode: mode, GivenMelody: given, Commissioner: new GregorianCantusFirmusCommissioner()));
        }
        finally { CounterpointPlanSettings.Current = before; }
    }

    private static readonly PolyphonyModeSignature Dorian = new(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)] // composite: the added voice doubled above, the chant doubled below
    public void AnEarlyOrganumPiece_IsWrittenByTheTreatisesRule(int above, int below)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = Compose(Agent(above, below), Dorian, 1);
        Assert.True(result.Success, result.Message);
        Assert.Contains("organum at the fourth", result.Message);

        var piece = result.Piece!;
        Assert.Equal(above + below, piece.Voices.Count);
        var chant = piece.CantusFirmus.ToDictionary(n => n.StartChronons, n => n.Pitch);
        foreach (var voice in piece.Voices)
        {
            Assert.NotEmpty(voice.Events);
            foreach (var note in voice.Events)
            {
                int distance = Math.Abs(chant[note.StartChronons] - note.Pitch) % 12;
                Assert.NotEqual(6, distance);
            }
        }
        // The added voice below the chant closes in unison with it at every breath of the chant.
        var organal = piece.Voices.Single(v => !v.Above && v.StackIndex == 1).Events;
        Assert.All(organal, n => Assert.InRange(chant[n.StartChronons] - n.Pitch, 0, 5));
        var sung = organal.ToDictionary(n => n.StartChronons, n => n.Pitch);
        var parts = EarlyOrganumWriter.Parts(piece.CantusFirmus.OrderBy(n => n.StartChronons).ToList());
        Assert.True(parts.Count > 1);
        foreach (var last in parts.Select(part => part[^1]).Where(last => sung.ContainsKey(last.StartChronons)))
            Assert.Equal(last.Pitch, sung[last.StartChronons]);
    }

    [Fact]
    public void OverAScoresSpan_TheMelodyIsTheChant_WhateverTechniqueAndSoggettoSourceTheAgentHas()
    {
        // "Tu patris" and its fourth transposition (chapter 18), an octave higher, a bar's rest between them.
        ulong bar = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var score = CounterpointAgentApplicationTests.Score(24);
        CounterpointAgentApplicationTests.NameTheMode(score, "Dorian", 62);
        score.Idioms[0].StyleName = StyleSettingsPresets.EarlyOrganum;
        int melody = CounterpointAgentApplicationTests.Ch(score, 0);
        CounterpointAgentApplicationTests.PutWholeNotes(score, melody, 1, 62, 65, 67, 67, 67, 67, 67, 69, 65, 64, 62);
        CounterpointAgentApplicationTests.PutWholeNotes(score, melody, 13, 67, 71, 72, 72, 72, 72, 72, 74, 71, 69, 67);
        foreach (var technique in Enum.GetValues<WritingTechnique>())
            foreach (var source in Enum.GetValues<SoggettoSourceApproach>())
            {
                var agent = Agent(0, 1) with
                {
                    PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique, SoggettoSource = source },
                };
                var before = CounterpointPlanSettings.Current;
                try
                {
                    var prepared = CounterpointAgentApplication.Prepare(score, new ChrononSpan(0, 23 * bar), agent, seed: 1);
                    Assert.True(prepared.Request is not null, prepared.Message);
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), prepared.Request!);
                    Assert.True(result.Success, result.Message);
                    Assert.Equal(new[] { 57, 60, 62, 62, 62, 62, 62, 64, 60, 60, 62, 67, 67, 67, 67, 67, 67, 67, 69, 67, 69, 67 },
                        result.Piece!.Voices.Single().Events.Select(e => e.Pitch));
                }
                finally { CounterpointPlanSettings.Current = before; }
            }
    }

    /// <summary>By hand (ORGANUM_SCORES a folder): the pieces for his listening.</summary>
    [Fact]
    public void ListeningPieces()
    {
        string folder = Environment.GetEnvironmentVariable("ORGANUM_SCORES") ?? "";
        if (folder.Length == 0) return;
        Directory.CreateDirectory(folder);
        void Save(string title, CounterpointAgentDeployment.DeploymentResult result)
        {
            Assert.True(result.Success, result.Message);
            var score = result.Assembled!.Composition;
            score.GenerativeTree = result.Piece!.StructureTree;
            score.Title = title;
            if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = title });
            CompositionFileService.Save(score, Path.Combine(folder, title + ".zycomp"), storeDerivedAnnotations: true, storeGenerativeTree: true);
        }
        PolyphonyModeSignature On(int step, PolyphonyMode mode) => new(step, 0, mode, ModeAmbitus.Authentic);

        // The treatise's own lines: "Rex caeli", then "Tu patris" on D and on G, an octave higher.
        long half = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2), at = 0;
        var chant = new List<VoiceEvent>();
        foreach (var line in new[]
                 {
                     new[] { 60, 62, 64, 65, 67, 67, 69, 69, 67, 65, 62, 64 },
                     new[] { 62, 65, 67, 67, 67, 67, 67, 69, 65, 64, 62 },
                     new[] { 67, 71, 72, 72, 72, 72, 72, 74, 71, 69, 67 },
                 })
        {
            foreach (int pitch in line) { chant.Add(new VoiceEvent(at, half, pitch)); at += half; }
            chant[^1] = chant[^1] with { LengthChronons = 2 * half };
            at += 3 * half;
            at += (4 * half - at % (4 * half)) % (4 * half);
        }
        var treatise = CounterpointAgentApplication.MelodyAssetOf(chant, (ulong)(chant[^1].StartChronons + chant[^1].LengthChronons),
            On(1, PolyphonyMode.Dorian), "Musica enchiriadis, three lines");
        Save("288 the treatise's three lines, no held second", Compose(Agent(0, 1), On(1, PolyphonyMode.Dorian), 1, treatise));
        Save("287 the chant of 283, no held second", Compose(Agent(0, 1), On(1, PolyphonyMode.Dorian), 1));
        Save("289 the chant of 284, no held second", Compose(Agent(0, 1), On(4, PolyphonyMode.Mixolydian), 1));
        Save("290 the chant of 285 in four voices, no held second", Compose(Agent(1, 2), On(1, PolyphonyMode.Dorian), 1));
        try
        {
            Assert.Null(StyleLibrary.Current.Change(StyleSettingsPresets.EarlyOrganum, "OrganumProfile/Interval", "Fifth"));
            Save("286 D Dorian, two voices at the fifth", Compose(Agent(0, 1), On(1, PolyphonyMode.Dorian), 1));
        }
        finally { StyleLibrary.Current.RestoreDefaults(StyleSettingsPresets.EarlyOrganum); }
    }

    /// <summary>
    /// By hand (ORGANUM_OUT a folder): measures the added voice over the chants of the eight modes,
    /// ORGANUM_SEEDS seeds a mode (default 8).
    /// </summary>
    [Fact]
    public void Measure()
    {
        string folder = Environment.GetEnvironmentVariable("ORGANUM_OUT") ?? "";
        if (folder.Length == 0) return;
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("ORGANUM_SEEDS"), out int n) && n > 0 ? n : 8;
        Directory.CreateDirectory(folder);
        string[] names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
        string Name(int pitch) => names[pitch % 12] + (pitch / 12 - 1).ToString(CultureInfo.InvariantCulture);
        var report = new List<string>();
        var phrasesOut = new List<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (mode, onStep) in new[] { (PolyphonyMode.Dorian, 1), (PolyphonyMode.Phrygian, 2), (PolyphonyMode.Lydian, 3), (PolyphonyMode.Mixolydian, 4) })
            foreach (var ambitus in new[] { ModeAmbitus.Authentic, ModeAmbitus.Plagal })
            {
                var intervals = new SortedDictionary<int, int>();
                var modeClock = System.Diagnostics.Stopwatch.StartNew();
                int phrases = 0, silent = 0, notes = 0, flats = 0, longestUnison = 0, composed = 0, heldSeconds = 0;
                // Lengths in crotchets: all the time sung, the time in unison and in seconds, the longest
                // second (seconds that follow one another counted as one).
                double time = 0, unisonTime = 0, secondTime = 0, longestSecond = 0;
                for (long seed = 1; seed <= seeds; seed++)
                {
                    var signature = new PolyphonyModeSignature(onStep, 0, mode, ambitus);
                    var agent = Agent(0, 1);
                    var result = Compose(agent, signature, seed);
                    if (!result.Success || result.Piece is not { } piece) { report.Add($"{ambitus} {mode} {seed}: {result.Message}"); continue; }
                    composed++;
                    var organal = piece.Voices[0].Events.ToDictionary(e => e.StartChronons, e => e.Pitch);
                    int unison = 0;
                    foreach (var chant in EarlyOrganumWriter.Parts(piece.CantusFirmus.OrderBy(e => e.StartChronons).ToList()))
                    {
                        phrases++;
                        unison = 0;
                        double second = 0;
                        notes += chant.Count;
                        flats += chant.Count(e => e.Pitch % 12 == 10);
                        if (!chant.Any(e => organal.ContainsKey(e.StartChronons))) silent++;
                        foreach (var e in chant)
                        {
                            if (!organal.TryGetValue(e.StartChronons, out int o)) continue;
                            int d = e.Pitch - o;
                            intervals[d] = intervals.GetValueOrDefault(d) + 1;
                            unison = d == 0 ? unison + 1 : 0;
                            longestUnison = Math.Max(longestUnison, unison);
                            double length = e.LengthChronons / (ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0);
                            time += length;
                            if (d == 0) unisonTime += length;
                            if (d is 1 or 2) secondTime += length;
                            if (d is 1 or 2 && second <= 1 && second + length > 1) heldSeconds++;
                            second = d is 1 or 2 ? second + length : 0;
                            longestSecond = Math.Max(longestSecond, second);
                        }
                        if (seed <= 2)
                            phrasesOut.Add($"{ambitus} {mode} {seed} | {string.Join(' ', chant.Select(e => Name(e.Pitch)))} | {string.Join(' ', chant.Select(e => organal.TryGetValue(e.StartChronons, out int o) ? Name(o) : "-"))}");
                    }
                }
                int sung = intervals.Values.Sum();
                report.Add($"{ambitus} {mode}: {composed} pieces in {modeClock.Elapsed.TotalSeconds:0.0} s, {phrases} parts, {notes} notes, {silent} parts without organum, "
                    + $"B flats {flats}, longest unison {longestUnison}; time in unison {100 * unisonTime / Math.Max(1, time):0.0}%, in seconds {100 * secondTime / Math.Max(1, time):0.0}%, "
                    + $"seconds longer than a crotchet {heldSeconds}, the longest {longestSecond:0.00} crotchets; "
                    + string.Join(", ", intervals.Select(i => $"{i.Key}: {100.0 * i.Value / Math.Max(1, sung):0.0}%")));
            }
        report.Add($"{clock.Elapsed.TotalSeconds:0} s");
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        File.WriteAllLines(Path.Combine(folder, "phrases.txt"), phrasesOut);
    }
}
