using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-105: a free-metric extension value (e.g. quarter+16th) must present as TWO
/// distinct notes TIED (struck base + sustaining tail), never one unsplit note. These
/// tests exercise the real emission path (EmitMetricUniformBars → EmitFlatEvents →
/// PartitionIntoBars) and dump the actual output so a regression is visible.
/// </summary>
public class ExtensionValueTieTests
{
    private readonly ITestOutputHelper _out;
    public ExtensionValueTieTests(ITestOutputHelper output) => _out = output;

    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
    private static readonly ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private static readonly ulong S16 = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;
    private static readonly ulong S32 = ChrononTime.CHRONONS_PER_32ND_NOTE;

    private void Dump(string title, SurfaceEmission? emission)
    {
        _out.WriteLine($"=== {title} ===");
        if (emission is null) { _out.WriteLine("  (null emission)"); return; }
        foreach (var e in emission.Events.OrderBy(x => x.AbsoluteStartTime))
        {
            var note = e as ZyNote;
            string kind = e.GetType().Name;
            string tie = note?.Tie.ToString() ?? "-";
            string ext = note is null ? "-" : note.IsExtensionValue.ToString();
            _out.WriteLine(
                $"  {kind,-12} abs={e.AbsoluteStartTime,-6} dur={e.MetricChronons,-6} " +
                $"pitch={(note?.MidiNoteNum.ToString() ?? "-"),-4} tie={tie,-6} isExt={ext}");
        }
    }

    [Fact]
    public void ExtensionValue_WithinBar_EmitsTiedPair()
    {
        // quarter+16th at the start of the bar: base quarter (tie Right) then 16th (tie Left).
        ulong extval = Q + S16;
        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: extval,
                AccentWeight: 0.5, TargetChannel: 0));

        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons: W, channelIndex: 0,
            resourceNameId: "ExtWithinBar", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        Dump("ExtensionValue_WithinBar (quarter+16th @ 0)", emission);

        Assert.NotNull(emission);
        var notes = emission!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        Assert.Equal(2, notes.Count);
        Assert.Equal(Q, notes[0].MetricChronons);
        Assert.Equal(S16, notes[1].MetricChronons);
        Assert.Equal(TieFlags.Right, notes[0].Tie);
        Assert.Equal(TieFlags.Left, notes[1].Tie);
    }

    [Fact]
    public void ExtensionValue_StraddlingBarline_StaysFullyTied()
    {
        // quarter+16th whose base quarter crosses the barline: base splits Right→Both,
        // tail stays Left. Chain: Right → Both → Left (no re-attack anywhere).
        ulong extval = Q + S16;
        ulong start = W - E; // base (a quarter) spans (W-E)..(W+E), crossing W.
        var entries = ImmutableArray.Create(
            new TimedPitchEntry(MidiPitch: 60, ChrononStart: start, ChrononDuration: extval,
                AccentWeight: 0.5, TargetChannel: 0));

        var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
            entries, totalChronons: 2 * W, channelIndex: 0,
            resourceNameId: "ExtStraddle", mode: 1, finalisMidi: 60,
            approach: RhythmApproach.PseudoMetric);

        Dump("ExtensionValue_StraddlingBarline (quarter+16th @ W-E)", emission);

        Assert.NotNull(emission);
        var notes = emission!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        Assert.Equal(3, notes.Count);
        Assert.Equal(TieFlags.Right, notes[0].Tie);
        Assert.Equal(TieFlags.Both, notes[1].Tie);
        Assert.Equal(TieFlags.Left, notes[2].Tie);
    }

    [Fact]
    public void AllFourExtensionPatterns_EmitTiedPairs()
    {
        (string name, ulong val, ulong baseDur, ulong ext)[] patterns =
        {
            ("eighth+32nd",  E + S32, E, S32),
            ("eighth+16th",  E + S16, E, S16),
            ("quarter+32nd", Q + S32, Q, S32),
            ("quarter+16th", Q + S16, Q, S16),
        };

        var sb = new StringBuilder();
        foreach (var p in patterns)
        {
            var entries = ImmutableArray.Create(
                new TimedPitchEntry(MidiPitch: 60, ChrononStart: 0, ChrononDuration: p.val,
                    AccentWeight: 0.5, TargetChannel: 0));
            var emission = SchematicSurfaceEmitter.EmitMetricUniformBars(
                entries, totalChronons: W, channelIndex: 0,
                resourceNameId: p.name, mode: 1, finalisMidi: 60,
                approach: RhythmApproach.PseudoMetric);
            var notes = emission!.Events.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
            sb.AppendLine($"{p.name,-13}: {notes.Count} notes  " +
                string.Join(" | ", notes.Select(n => $"{n.MetricChronons}({n.Tie})")));

            Assert.Equal(2, notes.Count);
            Assert.Equal(p.baseDur, notes[0].MetricChronons);
            Assert.Equal(p.ext, notes[1].MetricChronons);
            Assert.Equal(TieFlags.Right, notes[0].Tie);
            Assert.Equal(TieFlags.Left, notes[1].Tie);
        }
        _out.WriteLine(sb.ToString());
    }

    // ════════════════════════════════════════════════════════════════
    // The counterpoint boundary (where the ties were being lost):
    // asset → adapter → engine VoiceEvents → PieceAssembler → composition.
    // ════════════════════════════════════════════════════════════════

    private static ZyNote TiedNote(ulong start, ulong dur, int pitch, TieFlags tie)
    {
        var n = new ZyNote(start, dur, pitch, velocity: 100, channel: 0, EventSourceKind.Generated)
        {
            AbsoluteStartTime = start, // MultiVoiceComposer's reader keys on this
        };
        if (tie != TieFlags.None)
            n.Tie = tie;
        return n;
    }

    [Fact]
    public void Adapter_MergesTiedChain_IntoOneVoiceEvent()
    {
        // Asset bar: quarter(Right) + 16th(Left) tied pair, then a separate untied
        // quarter at the SAME pitch. The pair must merge into one engine event; the
        // untied neighbor must NOT be absorbed.
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        bar.AddEventDirect(TiedNote(0, Q, 60, TieFlags.Right));
        bar.AddEventDirect(TiedNote(Q, S16, 60, TieFlags.Left));
        bar.AddEventDirect(TiedNote(Q + S16, Q, 60, TieFlags.None));

        var asset = new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ChannelKey = 0,
            ResourceNameId = "AdapterMergeTest",
            TotalChronons = 2 * Q + S16,
        };

        var given = CounterpointAssetAdapter.ReadGivenVoice(asset);

        _out.WriteLine(string.Join("\n", given.Notes.Select(
            e => $"  VoiceEvent start={e.StartChronons} len={e.LengthChronons} pitch={e.Pitch}")));

        Assert.Equal(2, given.Notes.Count);
        Assert.Equal((long)(Q + S16), given.Notes[0].LengthChronons); // merged pair
        Assert.Equal((long)Q, given.Notes[1].LengthChronons);         // untied neighbor intact
        Assert.Equal((long)(Q + S16), given.Notes[1].StartChronons);
    }

    [Fact]
    public void MultiVoiceComposer_ReadCfEvents_MergesTiedPair()
    {
        // The STUDIO's CF reader (the path the drone-with-CF piece actually takes;
        // third copy of the asset read, where the ties were still being dropped
        // after the adapter fix). Tied pair must merge; untied neighbor intact.
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        bar.AddEventDirect(TiedNote(0, Q, 60, TieFlags.Right));
        bar.AddEventDirect(TiedNote(Q, S32, 60, TieFlags.Left));
        bar.AddEventDirect(TiedNote(Q + S32, Q, 60, TieFlags.None));

        var asset = new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ChannelKey = 0,
            ResourceNameId = "StudioReaderMergeTest",
            TotalChronons = 2 * Q + S32,
        };

        var events = MultiVoiceComposer.ReadCfEvents(asset);

        _out.WriteLine(string.Join("\n", events.Select(
            e => $"  VoiceEvent start={e.StartChronons} len={e.LengthChronons} pitch={e.Pitch}")));

        Assert.Equal(2, events.Count);
        Assert.Equal((long)(Q + S32), events[0].LengthChronons); // merged pair
        Assert.Equal((long)Q, events[1].LengthChronons);         // untied neighbor intact
    }

    private static CantusFirmusPiece PieceWithCf(params VoiceEvent[] cf)
        => new(
            CantusFirmus: cf,
            FreeVoice: new[] { new VoiceEvent(0, (long)Q, 55) },
            Form: default,        // untouched by Assemble
            Mode: new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), false),
            Violations: Array.Empty<RuleViolation>(),
            StructureTree: null!); // untouched by Assemble

    [Fact]
    public void PieceAssembler_ReDerivesTiedPair_FromMergedEvent()
    {
        // One merged extension event (quarter+16th) within a measure must come out
        // of assembly as TWO tied notes: base quarter (Right) + 16th tail (Left).
        var assembled = PieceAssembler.Assemble(PieceWithCf(
            new VoiceEvent(0, (long)(Q + S16), 60)));

        var cfNotes = assembled.PlaybackNotes
            .Where(n => n.Channel == assembled.CfChannelIndex && n.MidiNoteNum == 60)
            .OrderBy(n => n.AbsoluteStartTime).ToList();

        _out.WriteLine(string.Join("\n", cfNotes.Select(
            n => $"  ZyNote abs={n.AbsoluteStartTime} dur={n.MetricChronons} tie={n.Tie} isExt={n.IsExtensionValue}")));

        Assert.Equal(2, cfNotes.Count);
        Assert.Equal(Q, cfNotes[0].MetricChronons);
        Assert.Equal(S16, cfNotes[1].MetricChronons);
        Assert.Equal(TieFlags.Right, cfNotes[0].Tie);
        Assert.Equal(TieFlags.Left, cfNotes[1].Tie);
        Assert.True(cfNotes[0].IsExtensionValue);
        Assert.True(cfNotes[1].IsExtensionValue);
    }

    [Fact]
    public void PieceAssembler_ExtensionStraddlingBarline_StaysFullyTied()
    {
        // Extension event whose base quarter crosses the measure line: the base
        // splits Right→Both, the tail closes Left — chain Right/Both/Left, zero
        // re-attacks.
        var assembled = PieceAssembler.Assemble(PieceWithCf(
            new VoiceEvent((long)(W - E), (long)(Q + S16), 60)));

        var cfNotes = assembled.PlaybackNotes
            .Where(n => n.Channel == assembled.CfChannelIndex && n.MidiNoteNum == 60)
            .OrderBy(n => n.AbsoluteStartTime).ToList();

        _out.WriteLine(string.Join("\n", cfNotes.Select(
            n => $"  ZyNote abs={n.AbsoluteStartTime} dur={n.MetricChronons} tie={n.Tie}")));

        Assert.Equal(3, cfNotes.Count);
        Assert.Equal(TieFlags.Right, cfNotes[0].Tie);
        Assert.Equal(TieFlags.Both, cfNotes[1].Tie);
        Assert.Equal(TieFlags.Left, cfNotes[2].Tie);
    }

    [Fact]
    public void RoundTrip_AssetPair_ToComposition_TiedPairSurvives()
    {
        // The full boundary crossing that was losing the tie: tied pair in the CF
        // asset → adapter merge → engine event → assembler re-derivation.
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        bar.AddEventDirect(TiedNote(0, Q, 62, TieFlags.Right));
        bar.AddEventDirect(TiedNote(Q, S16, 62, TieFlags.Left));

        var asset = new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ChannelKey = 0,
            ResourceNameId = "RoundTripTest",
            TotalChronons = Q + S16,
        };

        var given = CounterpointAssetAdapter.ReadGivenVoice(asset);
        var assembled = PieceAssembler.Assemble(PieceWithCf(given.Notes.ToArray()));

        var cfNotes = assembled.PlaybackNotes
            .Where(n => n.Channel == assembled.CfChannelIndex && n.MidiNoteNum == 62)
            .OrderBy(n => n.AbsoluteStartTime).ToList();

        Assert.Equal(2, cfNotes.Count);
        Assert.Equal(TieFlags.Right, cfNotes[0].Tie);
        Assert.Equal(TieFlags.Left, cfNotes[1].Tie);
    }
}
