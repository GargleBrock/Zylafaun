using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C204 (2026-12-24): Gesualdo is a style with values of his own, begun as copies of Lassus's;
/// they are counted in his five-voice madrigals or fitted to what was counted, provisionally. An agent whose style is Gesualdo is
/// composed from Gesualdo's values and from none that are Palestrina's alone; given Lassus's values it
/// composes Lassus's piece.
/// </summary>
public class GesualdoStyleTests
{
    private readonly ITestOutputHelper _output;
    public GesualdoStyleTests(ITestOutputHelper output) => _output = output;

    private static readonly long Crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    // ── The values ───────────────────────────────────────────────────────────────

    /// <summary>The paths of the values in which Gesualdo as shipped differs from Lassus as shipped, those Lassus
    /// has not among them. The values themselves stand in ShippedStyleValues\gesualdo.txt (NoStyleChangesAnotherTests).</summary>
    private static List<string> HisOwn()
    {
        var library = new StyleLibrary();
        var lassuss = library.ValuesOf(StyleLibrary.Lassus).ToDictionary(v => v.Path, v => v.Shipped);
        return library.ValuesOf(StyleLibrary.Gesualdo)
            .Where(v => !lassuss.TryGetValue(v.Path, out var shipped) || !Equals(shipped, v.Shipped)).Select(v => v.Path).ToList();
    }

    [Fact]
    public void GesualdoHoldsEveryValueLassusHolds_InObjectsOfHisOwn_AndHasHisOwnFigures()
    {
        var library = new StyleLibrary();
        var lassuss = library.ValuesOf(StyleLibrary.Lassus);
        var his = library.ValuesOf(StyleLibrary.Gesualdo);
        // In Phrygian his lowest voice comes to the last chord from the fifth too, which Lassus's never does.
        const string onlyHis = "CadenceProfile/LastBassWaysPhrygian/ThirdAfterTheFifth/";
        Assert.Equal(lassuss.Select(v => (v.Path, v.Kind)), his.Where(v => !v.Path.StartsWith(onlyHis, StringComparison.Ordinal)).Select(v => (v.Path, v.Kind)));
        Assert.Equal(lassuss.Count + 4, his.Count);
        var own = HisOwn();
        _output.WriteLine($"{own.Count} of {his.Count} values are his own");
        // Counted or fitted to his madrigals (C204 twenty-ninth amendment): one of each block, and the technique's of every mode.
        foreach (string path in new[]
        {
            "MelodicProfile/PhraseBeginsOnItsHighPointShare", "CadenceProfile/FullCadenceShareOnTheFinal", "CadenceProfile/SupplementumShare",
            "SonorityProfile/ThirdInLowestVoicePrice", "ImitationProfile/PairedOpeningShare",
            "ByLengthPitchTogether/AllModes/LengthOverBarLineFactorUpper", "ByLengthPitchTogether/AllModes/StrictCadenceTest",
        }.Concat(ByLengthPitchTogetherWritingSettings.FittedModes.Select(m => $"ByLengthPitchTogether/{m}/MovePricesByVoice/1/1")))
            Assert.Contains(path, own);
        Assert.All(his, v => Assert.False(v.Changed));
        Assert.Equal(StyleLibrary.Gesualdo, library.SettingsOwnerOf(StyleLibrary.Gesualdo));

        var gesualdo = StyleSettingsPresets.ShippedFor(StyleLibrary.Gesualdo)!;
        var lassus = StyleSettingsPresets.ShippedFor(StyleLibrary.Lassus)!;
        Assert.NotSame(lassus.RuleWeightSettings, gesualdo.RuleWeightSettings);
        Assert.NotSame(lassus.RefusedDevices, gesualdo.RefusedDevices);
        Assert.NotSame(lassus.MelodicProfile, gesualdo.MelodicProfile);
        Assert.NotSame(lassus.RhythmProfile, gesualdo.RhythmProfile);
        Assert.NotSame(lassus.CadenceProfile, gesualdo.CadenceProfile);
        Assert.NotSame(lassus.SonorityProfile, gesualdo.SonorityProfile);
        Assert.NotSame(lassus.TextureProfile, gesualdo.TextureProfile);
        Assert.NotSame(lassus.ImitationProfile, gesualdo.ImitationProfile);
        Assert.NotSame(lassus.RunProfile, gesualdo.RunProfile);
        Assert.NotSame(lassus.VoiceRangeProfile, gesualdo.VoiceRangeProfile);
        Assert.NotSame(lassus.FormProfile, gesualdo.FormProfile);
        Assert.NotSame(lassus.CadenceProfile!.LastCloseProcedures, gesualdo.CadenceProfile!.LastCloseProcedures);
        Assert.NotSame(lassus.CadenceProfile.LastBassWaysDorian, gesualdo.CadenceProfile.LastBassWaysDorian);
        Assert.NotSame(lassus.ImitationProfile!.EntryLagWeights, gesualdo.ImitationProfile!.EntryLagWeights);
        Assert.NotSame(lassus.ImitationProfile.EntryHalfLagWeights, gesualdo.ImitationProfile.EntryHalfLagWeights);
        Assert.NotSame(lassus.VoiceRangeProfile!.RangesByMode, gesualdo.VoiceRangeProfile!.RangesByMode);
        Assert.NotSame(lassus.FormProfile!.PointLengthWeights, gesualdo.FormProfile!.PointLengthWeights);
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.NotSame(ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus),
                ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Gesualdo));
        // Written florid, as Lassus is; no label of the wheel; his own cadence degrees.
        Assert.Equal(StyleFloridShapeChooser.ByStyle[StyleLibrary.Lassus], StyleFloridShapeChooser.ByStyle[StyleLibrary.Gesualdo]);
        Assert.DoesNotContain(StyleLibrary.Gesualdo, StyleSettingsPresets.PresetLabels);
        Assert.Equal(100.0, CadenceDegreeDraw.Gesualdo.Sum(), 6);
        foreach (var (mode, degrees) in CadenceDegreeDraw.GesualdoDegrees)
        {
            Assert.Same(degrees, CadenceDegreeDraw.DegreesFor(mode, StyleLibrary.Gesualdo));
            Assert.Same(degrees, CadenceDegreeDraw.DegreesFor("Hypo" + mode.ToLowerInvariant(), StyleLibrary.Gesualdo));
            Assert.Equal(7, degrees.Length);
            Assert.InRange(degrees.Sum(), 99.8, 100.2);
        }
    }

    /// <summary>A change made in Lassus or in Palestrina does not reach Gesualdo, whose own is his alone (ruling C223).</summary>
    [Fact]
    public void NoChangeOfLassussOrPalestrinas_ReachesGesualdo()
    {
        const string peak = "MelodicProfile/PeakRetouchPrice", triad = "ByLengthPitchTogether/AllModes/IncompleteTriadPrice";
        var library = new StyleLibrary();
        double PeakOf(string label) => library.Effective(StyleSettingsPresets.ShippedFor(label)!).MelodicProfile!.PeakRetouchPrice;
        double TriadOf(string style) => library.Effective("Dorian", ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", style), style).IncompleteTriadPrice;

        Assert.Null(library.Change(StyleLibrary.Palestrina, peak, 45));
        Assert.Null(library.Change(StyleLibrary.Palestrina, triad, 700));
        Assert.Null(library.Change(StyleLibrary.Lassus, triad, 1200));
        Assert.Equal((30.0, 30.0), (PeakOf(StyleLibrary.Lassus), PeakOf(StyleLibrary.Gesualdo)));
        Assert.Equal((700.0, 1200.0, 4000.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Gesualdo)));
        Assert.Equal(0, library.ChangedCount(StyleLibrary.Gesualdo));

        Assert.Null(library.Change(StyleLibrary.Gesualdo, triad, 300));
        Assert.Equal((700.0, 1200.0, 300.0), (TriadOf(StyleLibrary.Palestrina), TriadOf(StyleLibrary.Lassus), TriadOf(StyleLibrary.Gesualdo)));
        Assert.Equal(1, library.RestoreDefaults(StyleLibrary.Gesualdo));
        Assert.Equal(4000.0, TriadOf(StyleLibrary.Gesualdo));
    }

    // ── The piece ────────────────────────────────────────────────────────────────

    private static CounterpointStyleAgentDefinition Agent(string style, WritingTechnique technique) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "Gesualdo style test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = 1600,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique },
        };

    /// <summary>Pieces composed side by side (ruling D619), each in its style with the values named in force for it
    /// alone. Where a value is named twice the last counts.</summary>
    private static T[] ComposedWith<T>(Func<string, T> compose, params (string Style, (string Path, double Value)[] Values)[] pieces) =>
        SideBySide.Compose(pieces, piece =>
        {
            var values = piece.Values.GroupBy(v => v.Path).Select(g => new KeyValuePair<string, string>(g.Key, StyleLibrary.TextOf(g.Last().Value)));
            using (StyleLibrary.Current.ComposeWithStoredValues(piece.Style, values, out int notRead))
            {
                Assert.Equal(0, notRead);
                return compose(piece.Style);
            }
        });
    private const string AllModes = "ByLengthPitchTogether/AllModes/";
    private static readonly (string, double)[] AsShipped = Array.Empty<(string, double)>();

    /// <summary>A melody in D Dorian, two phrases with a bar's rest between them (lengths in crotchets).</summary>
    private static MelodyAsset Melody()
    {
        (int Pitch, int Crotchets)[] notes =
        {
            (62, 2), (65, 2), (67, 2), (69, 2), (69, 1), (67, 1), (65, 2), (64, 2), (65, 1), (67, 1),
            (69, 2), (67, 2), (65, 2), (64, 2), (62, 4), (-1, 4),
            (69, 2), (72, 2), (71, 2), (69, 2), (67, 2), (65, 2), (64, 2), (65, 2), (67, 2), (65, 2), (64, 4), (62, 4),
        };
        var events = new List<VoiceEvent>();
        long at = 0;
        foreach (var (pitch, crotchets) in notes)
        {
            if (pitch >= 0) events.Add(new VoiceEvent(at, crotchets * Crotchet, pitch));
            at += crotchets * Crotchet;
        }
        return CounterpointAgentApplication.MelodyAssetOf(events, (ulong)at,
            CounterpointAgentApplication.ModeSignatureOf(PolyphonyMode.Dorian, ModeAmbitus.Authentic, 2), "Gesualdo test melody");
    }

    /// <summary>The piece an agent in <paramref name="style"/> writes, note by note as text (or why
    /// none was written), and the names of Palestrina's own values read while it was written.</summary>
    private static (string Piece, bool Written, List<string> PalestrinasRead) Compose(string style, WritingTechnique technique, long seed)
    {
        var agent = Agent(style, technique);
        var read = new HashSet<string>(StringComparer.Ordinal);
        PalestrinaValueReads.Probe = name => { lock (read) read.Add(name); };
        try
        {
            var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                agent, seed, GivenMelody: Melody(), Commissioner: new GregorianCantusFirmusCommissioner(),
                TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(120), _ => false), CaptureAnnotations: false));
            string piece = result is { Success: true, Piece: { } p }
                ? string.Join("\n", p.Voices.Select(v => v.Name + ": " + Notes(v.Events)).Append("Cantus: " + Notes(p.CantusFirmus)))
                : "not written: " + result.Message;
            return (piece, result.Success, read.OrderBy(n => n, StringComparer.Ordinal).ToList());
        }
        finally
        {
            PalestrinaValueReads.Probe = null;
        }

        static string Notes(IEnumerable<VoiceEvent> events) =>
            string.Join(" ", events.Select(e => $"{e.Pitch}@{e.StartChronons / (double)Crotchet:0.##}+{e.LengthChronons / (double)Crotchet:0.##}"));
    }

    /// <summary>THE GUARD. Gesualdo's own values are set back to Lassus's, so that under the
    /// technique that reads only values of the library the two pieces must be the same note for note:
    /// a value of Gesualdo's that does not reach the composing code, or reaches it by another way than
    /// Lassus's, shows as a difference. Under both techniques a Gesualdo piece reads no value that is
    /// Palestrina's alone. (Under By length pitch together his cadence degrees are a table of his own
    /// in the code, so the pieces differ there.)</summary>
    [Theory]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, new long[] { 1, 4 }, true)]
    [InlineData(WritingTechnique.ByLengthPitchTogether, new long[] { 1, 3 }, false)]
    public void GivenLassussValues_AGesualdoPieceIsLassuss_AndReadsNoValueThatIsPalestrinasAlone(
        WritingTechnique technique, long[] seeds, bool sameNotes)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var inForce = StyleLibrary.Current.ValuesOf(StyleLibrary.Lassus).ToDictionary(v => v.Path, v => v.Current);
            foreach (string path in HisOwn().Where(inForce.ContainsKey))
                Assert.Null(StyleLibrary.Current.Change(StyleLibrary.Gesualdo, path, inForce[path]));
            foreach (long seed in seeds)
            {
                var lassus = Compose(StyleLibrary.Lassus, technique, seed);
                var gesualdo = Compose(StyleLibrary.Gesualdo, technique, seed);
                Assert.True(lassus.Written, lassus.Piece);
                Assert.True(gesualdo.Written, gesualdo.Piece);
                if (sameNotes) Assert.Equal(lassus.Piece, gesualdo.Piece);
                Assert.Empty(gesualdo.PalestrinasRead);
                _output.WriteLine($"{technique}, seed {seed}: Gesualdo read " + string.Join(", ", gesualdo.PalestrinasRead));
            }
        }
        finally
        {
            StyleLibrary.Current.RestoreDefaults(StyleLibrary.Gesualdo);
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 second amendment: QUAVERS. A Gesualdo piece in D Dorian (seed 1) has quavers
    /// written into it, more than one note in forty; every quaver stands on a quaver's place and the
    /// voices have no gap and no overlap that the piece without quavers does not have. With their
    /// shares at 0, or with every section slow, none is written, and the piece's notes are those of the piece with
    /// quavers before they were written: the composing is not changed by them. A Lassus piece has only
    /// the quavers of ruling C200, at cadences.</summary>
    [Fact]
    public void AGesualdoPieceHasQuavers_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        long quaver = Crotchet / 2, least = Crotchet / 4;
        (bool Written, int Groups, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            int groups = -1;
            MultiVoiceComposer.ProbeQuavers = q => groups = q.Groups;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, groups, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuavers = null;
            }
        }
        try
        {
            // Every section with quavers (fifteenth amendment), and no runs, which take the place of composed
            // notes (fourth amendment): the smaller groups alone, all of them written.
            var alone = new (string, double)[]
            {
                (AllModes + "SectionPaceWeights/Slow", 0), (AllModes + "SectionPaceWeights/In crotchets", 0), (AllModes + "PieceBeginsSlowShare", 0),
                (AllModes + "SemiquaverShare", 1), (AllModes + "QuaverRunsPerHundredCrotchets", 0), (AllModes + "ChromaticSuccessionsPerHundredCrotchets", 0),
                // Nor any leap into a dissonance (twenty-eighth amendment): they are written after the quavers, round them.
                (AllModes + "LeapsIntoDissonancePerHundredNotes", 0), (AllModes + "DissonancesAfterARestPerHundredNotes", 0),
                // Nor the closing passage sung again: which passage that is depends on the finished notes, the quavers among them.
                ("CadenceProfile/ClosingRepetitionShare", 0),
            };
            var none = alone.Concat(new[] { "OneQuaverShare", "TwoQuaversShare", "FourQuaversShare", "RepeatedQuaverShare" }.Select(kind => (AllModes + kind, 0.0))).ToArray();
            var everySectionSlow = none.Concat(new (string, double)[] { (AllModes + "OneQuaverShare", 1), (AllModes + "TwoQuaversShare", 1),
                (AllModes + "SectionPaceWeights/Slow", 1), (AllModes + "SectionPaceWeights/With quavers", 0) }).ToArray();
            var composed = ComposedWith(Compose, (StyleLibrary.Gesualdo, alone), (StyleLibrary.Gesualdo, none), (StyleLibrary.Gesualdo, everySectionSlow), (StyleLibrary.Lassus, AsShipped));
            var (gesualdo, without, slow, lassus) = (composed[0], composed[1], composed[2], composed[3]);
            Assert.True(gesualdo.Written);
            Assert.True(gesualdo.Groups >= 8, $"only {gesualdo.Groups} group(s) of quavers were written");
            var all = gesualdo.Voices.SelectMany(v => v).ToList();
            int quavers = all.Count(e => e.LengthChronons <= quaver);
            Assert.True(quavers * 40 > all.Count, $"{quavers} quavers and semiquavers of {all.Count} notes");
            Assert.All(all, e => Assert.True(e.LengthChronons >= least && e.StartChronons % least == 0));
            _output.WriteLine($"{gesualdo.Groups} groups; {quavers} quavers and semiquavers of {all.Count} notes");

            Assert.True(without.Written);
            Assert.Equal(-1, without.Groups);   // the writing is not called
            // The piece with quavers holds every note of the piece without, at its place and pitch.
            for (int v = 0; v < without.Voices.Count; v++)
                foreach (var e in without.Voices[v])
                    Assert.Contains(gesualdo.Voices[v], w => w.StartChronons == e.StartChronons && w.Pitch == e.Pitch);
            // And no voice has a gap or an overlap the piece without quavers does not have.
            for (int v = 0; v < without.Voices.Count; v++)
            {
                long Sung(List<VoiceEvent> line) => line.Sum(e => e.LengthChronons);
                Assert.Equal(Sung(without.Voices[v]), Sung(gesualdo.Voices[v]));
                for (int i = 0; i + 1 < gesualdo.Voices[v].Count; i++)
                    Assert.True(gesualdo.Voices[v][i].StartChronons + gesualdo.Voices[v][i].LengthChronons <= gesualdo.Voices[v][i + 1].StartChronons);
            }

            // Every section slow: nothing is written, whatever the shares, and the piece has only the quavers of
            // ruling C200, two at a cadence's resolution.
            Assert.True(slow.Written);
            Assert.Equal(-1, slow.Groups);
            Assert.True(slow.Voices.SelectMany(v => v).Count(e => e.LengthChronons <= quaver) <= 8);

            Assert.True(lassus.Written);
            Assert.Equal(-1, lassus.Groups);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 third amendment: SECTIONS AT HALF THE NOTE VALUES. A Gesualdo piece in D
    /// Dorian (seed 1), with no quavers written so that the halving stands alone: some of its sections
    /// are halved, and it is then the piece composed without halving, note for note in every voice, with
    /// each note no later, no longer and no less than half as long; it is shorter, and it has quavers
    /// where the other has crotchets. A Lassus piece has no halved section.</summary>
    [Fact]
    public void AGesualdoPieceHasSectionsAtHalfTheNoteValues_TheSameNotesHalfAsLong()
    {
        var planBefore = CounterpointPlanSettings.Current;
        long quaver = Crotchet / 2;
        (bool Written, int Halved, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            int halved = -1;
            MultiVoiceComposer.ProbeHalvedSections = h => halved = h;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, halved, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeHalvedSections = null;
            }
        }
        try
        {
            // Every section with quavers, but none written.
            var alone = new[] { "SectionPaceWeights/Slow", "SectionPaceWeights/In crotchets", "PieceBeginsSlowShare", "SemiquaverShare",
                "OneQuaverShare", "TwoQuaversShare", "RepeatedQuaverShare", "QuaverRunsPerHundredCrotchets", "QuickFigurePointsPerHundredCrotchets",
                // Nor any leap into a dissonance (twenty-eighth amendment): where they stand depends on the sounding lengths.
                "LeapsIntoDissonancePerHundredNotes", "DissonancesAfterARestPerHundredNotes",
                // Nor any triad altered (ninth amendment): how many depends on how long the piece sounds.
                "ChromaticSuccessionsPerHundredCrotchets" }.Select(value => (AllModes + value, 0.0))
                // Nor the opening drawn (thirty-first amendment): the voices come in at distances of the sounding piece.
                .Concat(new[] { "OneVoice", "TwoVoices", "ThreeVoices", "AllVoices" }.Select(how => ($"ImitationProfile/{how}" + (how == "OneVoice" ? "Begins" : "Begin") + "ThePieceShare", 0.0))).ToArray();
            var composed = ComposedWith(Compose, (StyleLibrary.Gesualdo, alone),
                (StyleLibrary.Gesualdo, alone.Append((AllModes + "SectionPaceWeights/With quavers", 0.0)).ToArray()), (StyleLibrary.Lassus, AsShipped));
            var (halved, plain, lassus) = (composed[0], composed[1], composed[2]);
            Assert.True(halved.Written);
            Assert.True(halved.Halved >= 3, $"only {halved.Halved} section(s) were halved");

            Assert.True(plain.Written);
            Assert.Equal(0, plain.Halved);

            Assert.Equal(plain.Voices.Count, halved.Voices.Count);
            long End(List<List<VoiceEvent>> voices) => voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons);
            Assert.True(End(halved.Voices) < End(plain.Voices));
            Assert.Equal(0, End(halved.Voices) % (4 * Crotchet));   // whole measures still
            for (int v = 0; v < plain.Voices.Count; v++)
            {
                Assert.Equal(plain.Voices[v].Select(e => e.Pitch), halved.Voices[v].Select(e => e.Pitch));
                for (int i = 0; i < plain.Voices[v].Count; i++)
                {
                    VoiceEvent was = plain.Voices[v][i], now = halved.Voices[v][i];
                    Assert.True(now.StartChronons <= was.StartChronons);
                    Assert.True(now.LengthChronons <= was.LengthChronons && 2 * now.LengthChronons >= was.LengthChronons);
                }
            }
            int Quavers(List<List<VoiceEvent>> voices) => voices.SelectMany(v => v).Count(e => e.LengthChronons == quaver);
            Assert.True(Quavers(halved.Voices) > Quavers(plain.Voices) + 20);
            _output.WriteLine($"{halved.Halved} sections halved; {End(plain.Voices) / (4 * Crotchet)} measures become {End(halved.Voices) / (4 * Crotchet)}; "
                + $"{Quavers(halved.Voices)} quavers ({Quavers(plain.Voices)} as composed)");

            Assert.True(lassus.Written);
            Assert.Equal(0, lassus.Halved);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204, thirty-seventh amendment (2027-01-01), his "The phrases seem too short": with "Quick section length
    /// factor" at 2 a Gesualdo piece has fewer sections, and those sung at half the note values sound longer; a style that
    /// has no such sections composes the same piece at any factor.</summary>
    [Fact]
    public void WithTheQuickSectionsPlannedLonger_APieceHasFewerSections_AndTheQuickOnesSoundLonger()
    {
        var planBefore = CounterpointPlanSettings.Current;
        (List<PacedSection> Sections, string Notes) Compose(string style, long seed)
        {
            List<PacedSection> sections = new();
            MultiVoiceComposer.ProbeSectionPaces = s => sections = s.ToList();
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                Assert.True(result.Success);
                return (sections, string.Join(" ", result.Piece!.Voices.SelectMany(v => v.Events).Select(e => $"{e.StartChronons}:{e.LengthChronons}:{e.Pitch}")));
            }
            finally { MultiVoiceComposer.ProbeSectionPaces = null; }
        }
        try
        {
            var asked = (from seed in new long[] { 1, 2, 3 } from factor in new[] { 1.0, 2.0 } select (Style: StyleLibrary.Gesualdo, Seed: seed, Factor: factor))
                .Concat(new[] { (Style: StyleLibrary.Lassus, Seed: 1L, Factor: 1.0), (Style: StyleLibrary.Lassus, Seed: 1L, Factor: 2.0) }).ToArray();
            var pieces = SideBySide.Compose(asked, p =>
            {
                using var values = StyleLibrary.Current.ComposeWithStoredValues(p.Style,
                    new Dictionary<string, string> { [AllModes + "QuickSectionLengthFactor"] = StyleLibrary.TextOf(p.Factor) }, out int notRead);
                Assert.Equal(0, notRead);
                return (Asked: p, Made: Compose(p.Style, p.Seed));
            });
            double Measures(double factor) => pieces.Where(p => p.Asked.Style == StyleLibrary.Gesualdo && p.Asked.Factor == factor)
                .SelectMany(p => p.Made.Sections).Where(s => s.Pace != SectionPace.Slow).Average(s => (s.End - s.Start) / (8.0 * Crotchet));
            int Sections(double factor) => pieces.Where(p => p.Asked.Style == StyleLibrary.Gesualdo && p.Asked.Factor == factor).Sum(p => p.Made.Sections.Count);
            _output.WriteLine($"quick sections sound {Measures(1):0.0} and {Measures(2):0.0} measures; sections {Sections(1)} and {Sections(2)}");
            Assert.True(Measures(2) > 1.4 * Measures(1));
            Assert.True(Sections(2) < 0.8 * Sections(1));
            Assert.Equal(pieces[^2].Made.Notes, pieces[^1].Made.Notes);
        }
        finally { CounterpointPlanSettings.Current = planBefore; }
    }

    /// <summary>Ruling C204 ninth amendment: CHROMATIC SUCCESSIONS OF TRIADS. A Gesualdo piece in D Dorian
    /// (seed 1) holds them at about the rate of his Books V and VI; with the value at 0 no triad is
    /// altered, and in a Lassus piece none is. Taken alone, without quick notes: every note keeps its
    /// place and is a semitone from the composed one at most.</summary>
    [Fact]
    public void AGesualdoPieceHasChromaticSuccessionsOfTriads_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        (bool Written, List<AlteredTriad>? Altered, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<AlteredTriad>? altered = null;
            MultiVoiceComposer.ProbeChromaticTriads = t => altered = t;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, altered, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeChromaticTriads = null;
            }
        }
        double PerHundredCrotchets(List<List<VoiceEvent>> voices)
        {
            var triads = ChromaticTriadWriting.Triads(voices, new[] { 0, 2, 4, 5, 7, 9, 11 });
            int chromatic = Enumerable.Range(1, triads.Count - 1).Count(i => triads[i].Follows
                && new ChromaticSuccession(triads[i - 1].Major, (triads[i].Root - triads[i - 1].Root + 12) % 12, triads[i].Major).IsChromatic);
            return 100.0 * chromatic * Crotchet / voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons);
        }
        try
        {
            // Taken alone: without quick notes, and without the dissonances leapt into (twenty-eighth amendment).
            var alone = new[] { "SectionPaceWeights/In crotchets", "SectionPaceWeights/With quavers", "LeapsIntoDissonancePerHundredNotes", "DissonancesAfterARestPerHundredNotes" }
                .Select(value => (AllModes + value, 0.0)).ToArray();
            var pieces = ComposedWith(Compose, (StyleLibrary.Gesualdo, alone),
                (StyleLibrary.Gesualdo, alone.Append((AllModes + "ChromaticSuccessionsPerHundredCrotchets", 0.0)).ToArray()), (StyleLibrary.Lassus, AsShipped));
            var (his, without, lassus) = (pieces[0], pieces[1], pieces[2]);
            Assert.True(his.Written);
            Assert.True(his.Altered is { Count: >= 10 }, $"{his.Altered?.Count} triads were altered");
            Assert.All(his.Altered!, t => Assert.True(t.End - t.Start >= 2 * Crotchet));   // twelfth amendment: a minim or longer

            Assert.True(without.Written);
            Assert.Null(without.Altered);   // the writing is not called
            double with = PerHundredCrotchets(his.Voices), composed = PerHundredCrotchets(without.Voices);
            _output.WriteLine($"{his.Altered!.Count} triads altered, {his.Altered.Sum(t => t.NotesAltered)} notes; {with:0.0} chromatic successions in 100 crotchets, {composed:0.0} as composed");
            Assert.InRange(with, 4, 12);
            Assert.True(with > composed + 2);

            // A note moves by a semitone; for the sake of a half-step slide, while a triad is held, now and then by
            // a whole tone or a third (seventeenth amendment).
            int further = 0;
            for (int v = 0; v < without.Voices.Count; v++)
            {
                Assert.Equal(without.Voices[v].Sum(e => e.LengthChronons), his.Voices[v].Sum(e => e.LengthChronons));
                foreach (var e in his.Voices[v])
                {
                    var was = without.Voices[v].Last(w => w.StartChronons <= e.StartChronons);
                    Assert.InRange(Math.Abs(e.Pitch - was.Pitch), 0, 4);
                    if (Math.Abs(e.Pitch - was.Pitch) > 1) further++;
                    Assert.True(e.StartChronons + e.LengthChronons <= was.StartChronons + was.LengthChronons);
                }
            }
            Assert.InRange(further, 0, 6);
            // The last sonority is the composed one.
            Assert.Equal(without.Voices.Select(v => v[^1].Pitch), his.Voices.Select(v => v[^1].Pitch));

            Assert.True(lassus.Written);
            Assert.Null(lassus.Altered);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 twentieth amendment: IMITATION ON QUICK FIGURES. A Gesualdo piece in D Dorian (seed 1) holds passages in
    /// which two voices or more sing one figure with quick notes, and every statement is in the finished piece note for note, at half
    /// the lengths where its section is halved: no triad is altered in it and no smaller group written over it. With the value at 0 there is
    /// none, and a Lassus piece has none.</summary>
    [Fact]
    public void AGesualdoPieceHasQuickFiguresInImitation_AndNotWhereTheValueIsZero() => QuickFiguresInImitation(seed: 1);

    internal void QuickFiguresInImitation(long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        (bool Written, List<WrittenRun>? Figures, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<WrittenRun>? figures = null;
            MultiVoiceComposer.ProbeQuickFigures = f => figures = f;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                // The piece keeps its cantus voice, the last of the voices composed, apart from the others: a statement may be that voice's.
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Events).Append(piece.CantusFirmus)
                        .Select(v => v.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, figures, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuickFigures = null;
            }
        }
        try
        {
            var composed = ComposedWith(Compose, (StyleLibrary.Gesualdo, AsShipped),
                (StyleLibrary.Gesualdo, new[] { (AllModes + "QuickFigurePointsPerHundredCrotchets", 0.0) }), (StyleLibrary.Lassus, AsShipped));
            var (his, without, lassus) = (composed[0], composed[1], composed[2]);
            Assert.True(his.Written);
            var points = his.Figures!.GroupBy(f => f.Passing).ToList();
            _output.WriteLine($"{points.Count} points, {his.Figures!.Count} statements");
            Assert.True(points.Count >= 3);
            Assert.All(points, p => Assert.True(p.Select(s => s.Voice).Distinct().Count() > 1));
            foreach (var s in his.Figures!)
            {
                // The figure's notes in the voice it was written for, one after another: the lengths as sung, and the moves up, down or none.
                long semiquaver = Crotchet / 4;
                var line = his.Voices[s.Voice];
                bool found = Enumerable.Range(0, Math.Max(0, line.Count - s.Shape.Lengths.Length + 1)).Any(i =>
                    Enumerable.Range(0, s.Shape.Lengths.Length).All(k => line[i + k].LengthChronons == s.Shape.Lengths[k] * semiquaver
                        && (k == 0 || line[i + k].StartChronons == line[i + k - 1].StartChronons + line[i + k - 1].LengthChronons
                            && Math.Sign(line[i + k].Pitch - line[i + k - 1].Pitch) == Math.Sign(s.Shape.Moves[k - 1]))));
                Assert.True(found, $"voice {s.Voice + 1}: {string.Join(" ", s.Shape.Lengths)} / {string.Join(" ", s.Shape.Moves)} is not in the finished piece");
            }
            Assert.All(his.Voices.SelectMany(v => v), e => Assert.True(e.LengthChronons >= Crotchet / 4));

            Assert.True(without.Written && without.Figures is null or { Count: 0 });
            Assert.True(lassus.Written && lassus.Figures is null or { Count: 0 });
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 fourth amendment: RUNS OF QUICK NOTES. A Gesualdo piece in D Dorian (seed 1) holds
    /// runs in his shapes, at about the rate of his madrigals; every one is sung in the finished piece
    /// note for note, at half the lengths where its section is halved; some shapes pass to another
    /// voice. With the value at 0 none is written, and a Lassus piece has none. Taken alone, without the figures of the
    /// twentieth amendment, whose runs count among those asked for.</summary>
    [Fact]
    public void AGesualdoPieceHasRunsInHisShapes_SomeAnsweredByAnotherVoice_AndNotWhereTheValueIsZero()
    {
        var planBefore = CounterpointPlanSettings.Current;
        (bool Written, List<Zylafaun.Services.Generators.Counterpoint.Figures.WrittenRun>? Runs, List<List<VoiceEvent>> Voices) Compose(string style)
        {
            List<Zylafaun.Services.Generators.Counterpoint.Figures.WrittenRun>? runs = null;
            MultiVoiceComposer.ProbeQuaverRuns = r => runs = r;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), 1, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var voices = result is { Success: true, Piece: { } piece }
                    ? piece.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList() : new List<List<VoiceEvent>>();
                return (result.Success, runs, voices);
            }
            finally
            {
                MultiVoiceComposer.ProbeQuaverRuns = null;
            }
        }
        try
        {
            var alone = new[] { (AllModes + "QuickFigurePointsPerHundredCrotchets", 0.0) };
            var composed = ComposedWith(Compose, (StyleLibrary.Gesualdo, alone),
                (StyleLibrary.Gesualdo, alone.Append((AllModes + "QuaverRunsPerHundredCrotchets", 0.0)).ToArray()), (StyleLibrary.Lassus, AsShipped));
            var (gesualdo, without, lassus) = (composed[0], composed[1], composed[2]);
            Assert.True(gesualdo.Written);
            Assert.NotNull(gesualdo.Runs);
            double crotchets = gesualdo.Voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons) / (double)Crotchet;
            Assert.InRange(gesualdo.Runs!.Count, 4, 0.1 * crotchets);
            Assert.All(gesualdo.Runs, r => Assert.Contains(r.Shape.Name, QuaverRunShapes.Gesualdos.Keys));
            var passed = gesualdo.Runs.GroupBy(r => r.Passing).Where(g => g.Count() > 1).ToList();
            Assert.NotEmpty(passed);
            Assert.All(passed, g => Assert.True(g.Select(r => r.Voice).Distinct().Count() > 1 && g.Select(r => r.Shape).Distinct().Count() == 1));
            // No voice sings two notes at once, and none sings a note shorter than a semiquaver.
            Assert.All(gesualdo.Voices, line => Assert.All(line.Zip(line.Skip(1)), p => Assert.True(p.First.StartChronons + p.First.LengthChronons <= p.Second.StartChronons)));
            Assert.All(gesualdo.Voices.SelectMany(v => v), e => Assert.True(e.LengthChronons >= Crotchet / 4));
            _output.WriteLine($"{gesualdo.Runs.Count} runs in {crotchets} crotchets, {passed.Count} shapes pass from voice to voice");

            Assert.True(without.Written);
            Assert.Empty(without.Runs!);

            Assert.True(lassus.Written);
            Assert.True(lassus.Runs is null || lassus.Runs.Count == 0);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C207 second amendment (his "Could we try reselecting the high points?"): a piece whose search
    /// is stuck has the Soprano's high points still to come chosen again, and is finished with a plan. The
    /// highest pitches are the same ones, in phrases beside those they were first planned for. Since C204's
    /// nineteenth amendment his pieces are seldom stuck (none of 48); without the statements moved to another
    /// pitch some are.</summary>
    [Fact]
    public void APieceThatIsStuck_HasItsHighPointsChosenAgain_AndIsFinishedWithThem() => StuckPieces(15, 27, 44, 48, 50);

    /// <summary>Which pieces are stuck moves with any change to them, so several seeds are composed side by side (of
    /// seeds 1 to 56, 15, 27, 28, 31, 44, 48 and 50 are stuck, 2026-12-31): every piece is finished, and one at
    /// least of those that were stuck had its high points chosen again each time; those meet what is asserted.</summary>
    internal void StuckPieces(params long[] seeds)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var pieces = SideBySide.Compose(seeds, seed =>
            {
                var stuck = new List<string>(); var plans = new List<int[]?>();
                MultiVoiceComposer.ProbeSeedIncrementTrace = line => { if (line.StartsWith("increment", StringComparison.Ordinal)) stuck.Add(line); };
                MultiVoiceComposer.ProbeHighPoints = (voices, _) => plans.Add(voices.FirstOrDefault(v => v.HighestByPhrase is not null)?.HighestByPhrase!.ToArray());
                try
                {
                    using (StyleLibrary.Current.ComposeWithStoredValues(StyleLibrary.Gesualdo,
                        new[] { new KeyValuePair<string, string>("ImitationProfile/StatementsMovedToAnotherPitch", StyleLibrary.TextOf(false)) }, out int notRead))
                    {
                        Assert.Equal(0, notRead);
                        var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                            Agent(StyleLibrary.Gesualdo, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                            Commissioner: new GregorianCantusFirmusCommissioner(),
                            TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                        return (Seed: seed, result.Success, Stuck: stuck, Plans: plans);
                    }
                }
                finally
                {
                    MultiVoiceComposer.ProbeSeedIncrementTrace = null;
                    MultiVoiceComposer.ProbeHighPoints = null;
                }
            });
            foreach (var piece in pieces) _output.WriteLine($"seed {piece.Seed}, finished {piece.Success}: " + string.Join(" / ", piece.Stuck));
            Assert.All(pieces, piece => Assert.True(piece.Success, $"seed {piece.Seed}"));
            var again = pieces.Where(p => p.Stuck.Count > 0 && p.Stuck.All(line => line.Contains("high points chosen again", StringComparison.Ordinal))).ToList();
            Assert.NotEmpty(again);
            foreach (var (_, _, stuck, plans) in again)
            {
                Assert.Equal(stuck.Count + 1, plans.Count);
                var first = plans[0]!; int highest = first.Max();
                for (int n = 1; n < plans.Count; n++)
                {
                    Assert.NotNull(plans[n]);
                    Assert.NotEqual(plans[n - 1], plans[n]);
                    Assert.Equal(first.OrderBy(h => h), plans[n]!.OrderBy(h => h));
                    var places = Enumerable.Range(0, first.Length).ToList();
                    Assert.All(places.Where(p => first[p] == highest).Zip(places.Where(p => plans[n]![p] == highest)), p => Assert.InRange(p.Second, p.First - 1, p.First + 1));
                }
            }
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>Ruling C204 first amendment: THE CHROMATIC TURN. A Gesualdo piece in D Dorian has it planned at some of its full stops, and sung: a minim of a major triad, then a
    /// minim of the major triad a major third below it, one voice falling a semitone from the first
    /// triad's major third. With the value at 0 none is planned, and a Lassus piece plans none.</summary>
    [Fact]
    public void AGesualdoPieceTurnsChromaticallyAtSomeFullStops_AndNotWhereTheValueIsZero() => TheChromaticTurn(seed: 24);

    /// <summary>The seed is chosen by measurement, since any change to the pieces moves it. Seed 24 since
    /// ruling C204's twenty-ninth amendment of 2026-12-31 (Gesualdo's own values): of seeds 1 to 24, 12 meet
    /// what is asserted (in 9 no full stop admits the turn), and 24, 9 and 1 are composed soonest.</summary>
    internal void TheChromaticTurn(long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        (int Turned, bool Written, List<(int Tone, double At)> Falls) Compose(string style)
        {
            int turned = -1;
            MultiVoiceComposer.ProbeChromaticTurns = t => turned = t.Turned;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                    Agent(style, WritingTechnique.ByLengthPitchTogether), seed, Mode: new PolyphonyModeSignature(1, 0, PolyphonyMode.Dorian, ModeAmbitus.Authentic),
                    Commissioner: new GregorianCantusFirmusCommissioner(),
                    TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(180), _ => false), CaptureAnnotations: false));
                var falls = new List<(int, double)>();
                if (result is { Success: true, Piece: { } piece })
                    foreach (var voice in piece.Voices)
                    {
                        var notes = voice.Events.OrderBy(e => e.StartChronons).ToList();
                        // A minim falling a semitone to a minim, and a rest after it: a full stop's chord lasts a semibreve
                        // (sixteenth amendment).
                        for (int i = 0; i + 1 < notes.Count; i++)
                            if (notes[i].LengthChronons == 2 * Crotchet && notes[i + 1].LengthChronons == 2 * Crotchet
                                && notes[i + 1].StartChronons == notes[i].StartChronons + 2 * Crotchet
                                && i + 2 < notes.Count && notes[i + 2].StartChronons > notes[i + 1].StartChronons + 2 * Crotchet
                                && notes[i + 1].Pitch == notes[i].Pitch - 1 && notes[i].Pitch % 12 is 1 or 6 or 8 or 3)
                                falls.Add((notes[i].Pitch, notes[i].StartChronons / (double)Crotchet));
                    }
                return (turned, result.Success, falls);
            }
            finally
            {
                MultiVoiceComposer.ProbeChromaticTurns = null;
            }
        }
        try
        {
            // The chromatic writing in the finished piece also lets a minim fall a semitone to a minim (D major, then
            // D minor); without it only the turns do.
            var alone = new[] { (AllModes + "ChromaticSuccessionsPerHundredCrotchets", 0.0) };
            var composed = ComposedWith(Compose, (StyleLibrary.Gesualdo, alone),
                (StyleLibrary.Gesualdo, alone.Append((AllModes + "ChromaticTurnAtFullStopShare", 0.0)).ToArray()), (StyleLibrary.Lassus, AsShipped));
            var (gesualdo, without, lassus) = (composed[0], composed[1], composed[2]);
            Assert.True(gesualdo.Written);
            Assert.True(gesualdo.Turned > 0, "no chromatic turn was planned");
            Assert.NotEmpty(gesualdo.Falls);
            _output.WriteLine($"{gesualdo.Turned} turn(s) planned; a sharpened note falls a chromatic semitone at crotchet "
                + string.Join(", ", gesualdo.Falls.Select(f => $"{f.At:0} (from {f.Tone})")));

            Assert.True(without.Written);
            Assert.Equal(-1, without.Turned);   // the planner is not called
            Assert.Empty(without.Falls);

            Assert.Equal(-1, lassus.Turned);
            Assert.Empty(lassus.Falls);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }

    /// <summary>With the values fitted to him a Gesualdo piece is his own, and still reads nothing that
    /// is Palestrina's alone.</summary>
    [Theory]
    [InlineData(WritingTechnique.ByLengthPitchTogether, 1)]
    [InlineData(WritingTechnique.ByRhythmFigureFirst, 2)]
    public void WithHisFittedValues_AGesualdoPieceDiffersFromLassuss(WritingTechnique technique, long seed)
    {
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            var lassus = Compose(StyleLibrary.Lassus, technique, seed);
            var gesualdo = Compose(StyleLibrary.Gesualdo, technique, seed);
            Assert.True(lassus.Written, lassus.Piece);
            Assert.True(gesualdo.Written, gesualdo.Piece);
            Assert.NotEqual(lassus.Piece, gesualdo.Piece);
            Assert.Empty(gesualdo.PalestrinasRead);
        }
        finally
        {
            CounterpointPlanSettings.Current = planBefore;
        }
    }
}
