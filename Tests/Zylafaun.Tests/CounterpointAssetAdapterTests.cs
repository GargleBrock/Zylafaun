using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 2 gate: the given voice is read from a MelodyAsset, solved, and the
/// free voice written back to a MelodyAsset — chronons and pitches preserved
/// end to end. The engine never sees asset types (purity); only the adapter does.
/// </summary>
public class CounterpointAssetAdapterTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static MelodyAsset BuildCantusFirmusAsset()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int[] pitches = { 62, 64, 65, 64, 62 }; // D E F E D (D-Dorian)

        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        for (int i = 0; i < pitches.Length; i++)
        {
            var note = new ZyNote(
                startTime: (ulong)(i * q),
                duration: (ulong)q,
                pitch: pitches[i],
                velocity: 100,
                channel: 0,
                sourceKind: EventSourceKind.Generated);
            bar.AddEvent(note);
        }

        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ChannelKey = 0,
            ResourceNameId = "test-cf-d-dorian",
            Mode = 1,          // Dorian
            FinalisMidi = 62,  // D
            TotalChronons = (ulong)(pitches.Length * q),
        };
    }

    [Fact]
    public void ReadGivenVoice_RecoversPitchesAndChronons()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var asset = BuildCantusFirmusAsset();

        var given = CounterpointAssetAdapter.ReadGivenVoice(asset);

        Assert.Equal(5, given.Notes.Count);
        Assert.Equal(new[] { 62, 64, 65, 64, 62 }, given.Notes.Select(n => n.Pitch).ToArray());
        for (int i = 0; i < given.Notes.Count; i++)
        {
            Assert.Equal(i * q, given.Notes[i].StartChronons);
            Assert.Equal(q, given.Notes[i].LengthChronons);
        }
    }

    [Fact]
    public void ReadModeContext_UsesAssetSelfDescription()
    {
        var asset = BuildCantusFirmusAsset();
        var fallback = new ModeContext(0, ImmutableArray<int>.Empty);

        var mode = CounterpointAssetAdapter.ReadModeContext(asset, fallback);

        Assert.Equal(62, mode.Finalis);
        // D-Dorian draws from the white-key collection.
        Assert.Equal(WhiteKeys.OrderBy(x => x), mode.PitchClasses.OrderBy(x => x));
        // The finalis pitch class (D = 2) must be a member of its own mode.
        Assert.Contains(2, mode.PitchClasses);
    }

    [Fact]
    public void ReadModeContext_NoFinalis_FallsBack()
    {
        var asset = BuildCantusFirmusAsset() with { FinalisMidi = null, Mode = null };
        var fallback = new ModeContext(60, WhiteKeys, AllowFicta: false);

        var mode = CounterpointAssetAdapter.ReadModeContext(asset, fallback);

        Assert.Equal(60, mode.Finalis);
        Assert.False(mode.AllowFicta);
    }

    [Fact]
    public void RoundTrip_AssetToEngineToAsset_PreservesEverything()
    {
        var cfAsset = BuildCantusFirmusAsset();

        // Read in.
        var given = CounterpointAssetAdapter.ReadGivenVoice(cfAsset);
        var mode = CounterpointAssetAdapter.ReadModeContext(cfAsset, new ModeContext(62, WhiteKeys));

        // Solve (free voice above).
        var topo = new TextureTopology(
            new List<LateralTreeNode>
            {
                new(0, VoiceKind.Given, 1.0, new Ambitus(60, 72), SpeciesLevel.OneToOne),
                new(1, VoiceKind.Free, 1.0, new Ambitus(67, 81), SpeciesLevel.OneToOne),
            },
            new List<InterTreeObligation> { new(1, 0, true) });
        var outcome = new ContrapuntalEngine().Solve(
            given, topo, new ModalRuleset(), RuleWeights.AllMax(), mode, seed: 12345);

        // Write out.
        var freeAsset = CounterpointAssetAdapter.WriteFreeVoice(outcome, "test-free", mode, channelKey: 1);

        // The output asset's notes equal the engine's free voice, chronons intact.
        Assert.Equal(SurfaceBarKind.Metric, freeAsset.BarKind);
        Assert.Equal(CounterpointAssetAdapter.GeneratorCounterpoint, freeAsset.GeneratorProvenance);

        var writtenBar = (ChannelBar_Voice)freeAsset.Bars.Single();
        var writtenNotes = writtenBar.Notes.OrderBy(n => n.StartTime).ToList();

        Assert.Equal(outcome.FreeVoice.Count, writtenNotes.Count);
        for (int i = 0; i < writtenNotes.Count; i++)
        {
            Assert.Equal(outcome.FreeVoice[i].Pitch, writtenNotes[i].MidiNoteNum);
            Assert.Equal((ulong)outcome.FreeVoice[i].StartChronons, writtenNotes[i].StartTime);
            Assert.Equal((ulong)outcome.FreeVoice[i].LengthChronons, writtenNotes[i].MetricChronons!.Value);
        }

        // And re-reading the written asset reproduces the same VoiceEvents.
        var reRead = CounterpointAssetAdapter.ReadGivenVoice(freeAsset);
        Assert.Equal(outcome.FreeVoice, reRead.Notes);
    }

    [Fact]
    public void ReadGivenVoice_AmetricAsset_Throws()
    {
        var asset = BuildCantusFirmusAsset() with { BarKind = SurfaceBarKind.Ametric };
        Assert.Throws<System.NotSupportedException>(() => CounterpointAssetAdapter.ReadGivenVoice(asset));
    }

    // ── Ruling C167 (2026-12-03): a raised note the given melody sings stays the melody's alone ──

    /// <summary>A D Dorian melody of crotchets on the given pitches.</summary>
    private static MelodyAsset DorianMelody(params int[] pitches)
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        for (int i = 0; i < pitches.Length; i++)
            bar.AddEvent(new ZyNote(
                startTime: (ulong)(i * q), duration: (ulong)q, pitch: pitches[i],
                velocity: 100, channel: 0, sourceKind: EventSourceKind.Generated));
        return BuildCantusFirmusAsset() with
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            TotalChronons = (ulong)(pitches.Length * q),
        };
    }

    [Fact]
    public void ReadModeContext_TheMelodysCadentialCSharp_IsNotJoinedToTheMode()
    {
        // D E F E C sharp D: the tenor's raised leading tone at its cadence.
        var mode = CounterpointAssetAdapter.ReadModeContext(
            DorianMelody(62, 64, 65, 64, 61, 62), new ModeContext(0, ImmutableArray<int>.Empty));

        Assert.Equal(WhiteKeys.ToArray(), mode.PitchClasses.ToArray());
        Assert.False(mode.IsInMode(61));
        // Its pair is C beside C sharp, so a C against it is the cross-relation.
        Assert.Equal(new[] { 0 }, mode.InflectionPairLows.ToArray());
    }

    [Fact]
    public void ReadModeContext_EveryRaisedNote_StaysOut_AndNamesTheToneBelowIt()
    {
        // C sharp, F sharp and G sharp among the mode's own tones.
        var mode = CounterpointAssetAdapter.ReadModeContext(
            DorianMelody(62, 61, 62, 66, 67, 68, 69), new ModeContext(0, ImmutableArray<int>.Empty));

        Assert.Equal(WhiteKeys.ToArray(), mode.PitchClasses.ToArray());
        Assert.Equal(new[] { 0, 5, 7 }, mode.InflectionPairLows.OrderBy(x => x).ToArray());
    }

    [Fact]
    public void ReadModeContext_TheChantsBFlat_IsJoinedAsBefore()
    {
        // D F G A B flat A: the chant's own lowered tone (C14.5 stands for it).
        var mode = CounterpointAssetAdapter.ReadModeContext(
            DorianMelody(62, 65, 67, 69, 70, 69), new ModeContext(0, ImmutableArray<int>.Empty));

        Assert.True(mode.IsInMode(70));
        Assert.Equal(new[] { 0, 2, 4, 5, 7, 9, 10, 11 }, mode.PitchClasses.ToArray());
        Assert.Equal(new[] { 10 }, mode.InflectionPairLows.ToArray());
    }

    [Fact]
    public void ReadModeContext_AMelodyWithBFlatAndCSharp_JoinsOnlyTheBFlat()
    {
        var mode = CounterpointAssetAdapter.ReadModeContext(
            DorianMelody(62, 70, 69, 61, 62, 63), new ModeContext(0, ImmutableArray<int>.Empty));

        // B flat and E flat are lowered tones and join; C sharp does not.
        Assert.Equal(new[] { 0, 2, 3, 4, 5, 7, 9, 10, 11 }, mode.PitchClasses.ToArray());
        Assert.Equal(new[] { 0, 3, 10 }, mode.InflectionPairLows.OrderBy(x => x).ToArray());
    }
}
