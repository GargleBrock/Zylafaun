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

    /// <summary>Composes with one of the style's organum values changed.</summary>
    private static CounterpointAgentDeployment.DeploymentResult ComposeWith(int above, int below, params (string Value, object Is)[] changes)
    {
        try
        {
            foreach (var (value, to) in changes)
                Assert.Null(StyleLibrary.Current.Change(StyleSettingsPresets.EarlyOrganum, "OrganumProfile/" + value, to));
            return Compose(Agent(above, below), Dorian, 1);
        }
        finally { StyleLibrary.Current.RestoreDefaults(StyleSettingsPresets.EarlyOrganum); }
    }

    /// <summary>Ruling C213: as shipped every added voice keeps one distance from the chant from the
    /// first note to the last, and only unisons, fourths, fifths and octaves sound.</summary>
    [Theory]
    [InlineData(0, 1, new[] { -7 })]
    [InlineData(1, 2, new[] { -12, -7, 5 })] // the order of the treatise's own example
    [InlineData(2, 1, new[] { -7, 5, 12 })]  // the men's two voices, doubled by the boys an octave higher
    public void AsShipped_EveryVoiceIsStrictlyParallelToTheChant(int above, int below, int[] distances)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = Compose(Agent(above, below), Dorian, 1);
        Assert.True(result.Success, result.Message);
        Assert.Contains("organum at the fifth", result.Message);
        var chant = result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList();
        Assert.True(chant.Count > 100);
        var found = new List<int>();
        foreach (var voice in result.Piece.Voices)
        {
            var notes = voice.Events.OrderBy(n => n.StartChronons).ToList();
            Assert.Equal(chant.Select(n => (n.StartChronons, n.LengthChronons)), notes.Select(n => (n.StartChronons, n.LengthChronons)));
            found.Add(Assert.Single(notes.Zip(chant, (n, c) => n.Pitch - c.Pitch).Distinct()));
        }
        Assert.Equal(distances, found.OrderBy(d => d));
        // The voices do not meet: every breath of the chant closes with a clausula.
        var squares = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(result.Assembled!.Composition);
        Assert.Equal(EarlyOrganumWriter.Parts(chant).Count, squares.Count);
        Assert.All(squares, s => Assert.Equal(NoteCadenceKind.Clausula, s.Cadence.Kind));
        // No interval of a tension of 2.55 or more: what he first asked for follows from the intervals.
        if (above + below == 1)
            Assert.All(Tensions(result), t => Assert.True(t < 2.55, $"tension {t}"));
    }

    /// <summary>Ruling C217: whatever rhythm the melody store's template has, the chant of this style is
    /// in Pseudo-metric: the same pitches, no note shorter than a quaver and none off the quaver grid.</summary>
    [Fact]
    public void TheChant_IsInPseudoMetric()
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        ICantusFirmusCommissioner commissioner = new GregorianCantusFirmusCommissioner();
        foreach (long seed in new long[] { 1, 2, 3 })
        {
            var mode = CounterpointRequest.ModeContextOf(Dorian);
            var template = commissioner.Commission(mode, ModeAmbitus.Authentic, ContrapuntalCapabilities.ModalTwoVoice, seed)!;
            var pseudoMetric = commissioner.CommissionPseudoMetric(mode, ModeAmbitus.Authentic, ContrapuntalCapabilities.ModalTwoVoice, seed)!;
            Assert.False(pseudoMetric.Recipe!.PseudoMetricRhythm!.IsFreeMetric);
            Assert.Equal(MultiVoiceComposer.ReadCfEvents(template).Select(n => n.Pitch), MultiVoiceComposer.ReadCfEvents(pseudoMetric).Select(n => n.Pitch));

            var chant = Compose(Agent(0, 1), Dorian, seed).Piece!.CantusFirmus;
            Assert.Equal(MultiVoiceComposer.ReadCfEvents(pseudoMetric).Select(n => n.Pitch), chant.Select(n => n.Pitch));
            long quaver = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 8);
            Assert.All(chant, n => Assert.True(n.LengthChronons >= quaver && n.StartChronons % quaver == 0 && n.LengthChronons % quaver == 0,
                $"seed {seed}: at {n.StartChronons / (double)quaver} quavers, {n.LengthChronons / (double)quaver} long"));
        }
    }

    /// <summary>Ruling C216: organum that alternates begins and ends with the chant alone, every added voice
    /// silent there; between, the voices sing what they sing throughout.</summary>
    [Theory]
    [InlineData(0, 1, "Fifth", "VersesOnly", "in the soloists' verses")]
    [InlineData(2, 1, "Fifth", "VersesOnly", "in the soloists' verses")]
    [InlineData(0, 1, "Fourth", "VersesOnly", "in the soloists' verses")]
    [InlineData(0, 1, "Fifth", "EveryOtherPhrase", "in every other phrase")]
    public void Alternating_ThePieceBeginsAndEndsWithTheChantAlone(int above, int below, string interval, string alternation, string where)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var whole = ComposeWith(above, below, ("Interval", interval));
        var result = ComposeWith(above, below, ("Interval", interval), ("Alternation", alternation));
        Assert.True(result.Success, result.Message);
        Assert.Contains(where, result.Message);
        var chant = result.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList();
        Assert.Equal(whole.Piece!.CantusFirmus.Select(n => (n.StartChronons, n.Pitch)), chant.Select(n => (n.StartChronons, n.Pitch)));
        var organum = InOrganum(result);
        Assert.InRange(organum.Count, 20, chant.Count - 20);
        Assert.DoesNotContain(chant[0].StartChronons, organum);
        Assert.DoesNotContain(chant[^1].StartChronons, organum);
        Assert.Equal(above + below, result.Piece.Voices.Count);
        foreach (var (voice, throughout) in result.Piece.Voices.Zip(whole.Piece.Voices))
        {
            Assert.Equal(throughout.Events.Where(n => organum.Contains(n.StartChronons)).Select(n => (n.StartChronons, n.LengthChronons)),
                voice.Events.Select(n => (n.StartChronons, n.LengthChronons)));
            // At the fourth a passage has a close of its own, in unison, before the choir's word.
            if (interval == "Fifth")
                Assert.Equal(throughout.Events.Where(n => organum.Contains(n.StartChronons)).Select(n => n.Pitch), voice.Events.Select(n => n.Pitch));
        }
        // The cadence squares of the chant stay, those of the passages without organum too.
        var squares = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(result.Assembled!.Composition);
        Assert.Equal(EarlyOrganumWriter.Parts(chant).Count, squares.Count);
    }

    /// <summary>The starts of the chant's notes at which an added voice sings.</summary>
    private static HashSet<long> InOrganum(CounterpointAgentDeployment.DeploymentResult result) =>
        result.Piece!.Voices.SelectMany(v => v.Events).Select(n => n.StartChronons).ToHashSet();

    private static List<double> Tensions(CounterpointAgentDeployment.DeploymentResult result) =>
        result.Assembled!.Composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyHarmonicTension>().Select(t => t.Tension).ToList();

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)] // composite: the added voice doubled above, the chant doubled below
    public void AtTheFourth_APieceIsWrittenByTheTreatisesRule(int above, int below)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var result = ComposeWith(above, below, ("Interval", "Fourth"));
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
        // C212: the chant's last note before each breath stands out from the notes before it.
        var rule = Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters;
        Assert.All(parts.SkipLast(1), part => Assert.Equal(0, Zylafaun.Services.Generators.Counterpoint.Cadences.ChantLastNoteLengthening.Needs(part, rule)));
        // C50 eleventh amendment: a square at each, an occursus where an added voice sings there.
        var squares = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CompositionCadences.Read(result.Assembled!.Composition);
        Assert.Equal(parts.Select(part => (ulong)part[^1].StartChronons), squares.Select(s => s.Arrival));
        Assert.All(squares, s => Assert.Equal(
            sung.ContainsKey((long)s.Arrival) ? NoteCadenceKind.Occursus : NoteCadenceKind.Clausula, s.Cadence.Kind));
        Assert.Contains(squares, s => s.Cadence.Kind == NoteCadenceKind.Occursus);
        Assert.True(squares[^1].Cadence.EndsThePiece);
    }

    /// <summary>Ruling C213: at the fourth only perfect intervals are sung, unless the style says otherwise.</summary>
    [Theory]
    [InlineData("Unison")]
    [InlineData("FourthOrFifth")]
    public void AtTheFourth_OnlyPerfectIntervalsAreSung_UnlessTheStyleSaysOtherwise(string instead)
    {
        if (StoreCfTestSource.FirstWellFormedMetricCf() is null) return;
        var sung = Tensions(ComposeWith(0, 1, ("Interval", "Fourth"), ("WhereAnIntervalIsRejected", instead)));
        Assert.True(sung.Count > 100);
        Assert.All(sung, t => Assert.True(t < 2.55, $"tension {t}"));
        Assert.Contains(sung, t => t > 2.4); // the fourth
        // The treatise's own thirds come back.
        Assert.Contains(Tensions(ComposeWith(0, 1, ("Interval", "Fourth"), ("WhereAnIntervalIsRejected", instead), ("PerfectIntervalsOnly", false))),
            t => t >= 2.55);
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
                    Assert.Equal(new[] { 55, 58, 60, 60, 60, 60, 60, 62, 58, 57, 55, 60, 64, 65, 65, 65, 65, 65, 67, 64, 62, 60 },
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

        // The treatise's own example at the fifth (chapter 15), "Sit gloria Domini in saecula" and
        // "Laetabitur Dominus in operibus suis", an octave higher.
        long half = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 2), at = 0;
        var chant = new List<VoiceEvent>();
        foreach (var line in new[]
                 {
                     new[] { 65, 64, 65, 65, 65, 69, 67, 67, 65, 64, 65, 65 },
                     new[] { 62, 64, 65, 65, 65, 65, 65, 65, 65, 67, 65, 64, 67, 65 },
                 })
        {
            foreach (int pitch in line) { chant.Add(new VoiceEvent(at, half, pitch)); at += half; }
            chant[^1] = chant[^1] with { LengthChronons = 2 * half };
            at += 3 * half;
            at += (4 * half - at % (4 * half)) % (4 * half);
        }
        var treatise = CounterpointAgentApplication.MelodyAssetOf(chant, (ulong)(chant[^1].StartChronons + chant[^1].LengthChronons),
            On(3, PolyphonyMode.Lydian), "Musica enchiriadis, chapter 15");
        Save("303 the treatise's own example at the fifth, four voices", Compose(Agent(1, 2), On(3, PolyphonyMode.Lydian), 1, treatise));
        var passages = ComposeWith(0, 1, ("Alternation", "VersesOnly"));
        Save("306 the chant of 304 in Pseudo-metric, organum in passages", passages);
        Save("307 the chant of 306, strict fifths throughout", Compose(Agent(0, 1), On(1, PolyphonyMode.Dorian), 1));
        Save("308 the chant of 306, strict parallels, men and boys", Compose(Agent(2, 1), On(1, PolyphonyMode.Dorian), 1));
        // Where each passage begins and ends, in measures, for the guide.
        double whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        string At(long time) => (time / whole + 1).ToString("0.00", CultureInfo.InvariantCulture);
        var notes = passages.Piece!.CantusFirmus.OrderBy(n => n.StartChronons).ToList();
        var organum = InOrganum(passages);
        var lines = new List<string> { passages.Message };
        for (int i = 0, from = 0; i < notes.Count; i++)
        {
            bool inOrganum = organum.Contains(notes[i].StartChronons);
            if (i < notes.Count - 1 && organum.Contains(notes[i + 1].StartChronons) == inOrganum) continue;
            lines.Add($"{(inOrganum ? "organum" : "chant alone")}: {At(notes[from].StartChronons)} to "
                + $"{At(notes[i].StartChronons + notes[i].LengthChronons)}, {i - from + 1} notes: {string.Join(' ', notes.Skip(from).Take(i - from + 1).Select(n => n.Pitch))}");
            from = i + 1;
        }
        File.WriteAllLines(Path.Combine(folder, "306 passages.txt"), lines);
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
        // ORGANUM_WHERE: at the fourth, with this choice for where an interval is rejected.
        if (Environment.GetEnvironmentVariable("ORGANUM_WHERE") is { Length: > 0 } where)
        {
            Assert.Null(StyleLibrary.Current.Change(StyleSettingsPresets.EarlyOrganum, "OrganumProfile/Interval", "Fourth"));
            Assert.Null(StyleLibrary.Current.Change(StyleSettingsPresets.EarlyOrganum, "OrganumProfile/WhereAnIntervalIsRejected", where));
        }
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
                // The added voice's own moves inside a part: their sum in semitones, those of a fifth, those wider.
                int moves = 0, moved = 0, fifths = 0, wider = 0, turns = 0;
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
                        int? from = null, lastMove = null;
                        double second = 0;
                        notes += chant.Count;
                        flats += chant.Count(e => e.Pitch % 12 == 10);
                        if (!chant.Any(e => organal.ContainsKey(e.StartChronons))) silent++;
                        foreach (var e in chant)
                        {
                            if (!organal.TryGetValue(e.StartChronons, out int o)) continue;
                            int d = e.Pitch - o;
                            if (from is int f)
                            {
                                int move = o - f;
                                moves++; moved += Math.Abs(move);
                                if (Math.Abs(move) == 7) fifths++;
                                if (Math.Abs(move) > 7) wider++;
                                if (lastMove is int l && Math.Abs(l) >= 5 && Math.Abs(move) >= 5 && Math.Sign(l) != Math.Sign(move)) turns++;
                                lastMove = move;
                            }
                            from = o;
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
                    + $"added voice: {(double)moved / Math.Max(1, moves):0.00} semitones a move, leaps of a fifth {100.0 * fifths / Math.Max(1, moves):0.0}%, wider {wider}, a leap of a fourth or more turned back at once by another {turns}; "
                    + $"seconds longer than a crotchet {heldSeconds}, the longest {longestSecond:0.00} crotchets; "
                    + string.Join(", ", intervals.Select(i => $"{i.Key}: {100.0 * i.Value / Math.Max(1, sung):0.0}%")));
            }
        StyleLibrary.Current.RestoreDefaults(StyleSettingsPresets.EarlyOrganum);
        report.Add($"{clock.Elapsed.TotalSeconds:0} s");
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        File.WriteAllLines(Path.Combine(folder, "phrases.txt"), phrasesOut);
    }
}
