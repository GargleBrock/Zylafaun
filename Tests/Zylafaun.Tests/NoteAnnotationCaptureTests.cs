using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C50: the full per-note annotation record — captured at emission
/// against the committed texture, carried by the VoiceEvent, and persisted
/// with the note. Capture is emission-only: the solved score is identical
/// with the switch on or off.
/// </summary>
public class NoteAnnotationCaptureTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static List<VoiceEvent> Cantus(params int[] pitches) =>
        pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<VoiceEvent> cantus,
        IReadOnlyList<CadencePlanEntry>? plans,
        bool captureAnnotations,
        params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots.ToList(),
            new List<(ulong, ulong)> { (0UL, (ulong)(cantus.Count * 480)) },
            DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: plans,
            CaptureAnnotations: captureAnnotations);

    [Fact]
    public void EveryEmittedNote_CarriesTheRecord_AndItMatchesTheNote()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, null, captureAnnotations: true, slots)));

        foreach (var voice in success.Voices)
            Assert.All(voice.Events, e =>
            {
                Assert.NotNull(e.Annotation);
                Assert.Equal(e.Pitch, e.Annotation!.GeneratedPitch);
                Assert.Equal(e.StartChronons, e.Annotation.GeneratedStartChronons);
                Assert.Equal(e.LengthChronons, e.Annotation.GeneratedLengthChronons);
                Assert.Equal(8.2, e.Annotation.TensionCeiling);
            });
    }

    [Fact]
    public void CaptureOff_EmitsNoRecords_AndTheScoreIsIdentical()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);

        var on = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, null, captureAnnotations: true, FloridAbove(), FloridBelow())));
        var off = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, null, captureAnnotations: false, FloridAbove(), FloridBelow())));

        Assert.Equal(on.Voices.Count, off.Voices.Count);
        for (int v = 0; v < on.Voices.Count; v++)
        {
            var a = on.Voices[v].Events;
            var b = off.Voices[v].Events;
            Assert.Equal(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.Null(b[i].Annotation);
                Assert.Equal(a[i].StartChronons, b[i].StartChronons);
                Assert.Equal(a[i].LengthChronons, b[i].LengthChronons);
                Assert.Equal(a[i].Pitch, b[i].Pitch);
                Assert.Equal(a[i].Role, b[i].Role);
            }
        }
    }

    [Fact]
    public void CadencePinnedNotes_ReportTheCadencePinBinding()
    {
        // The CadencePlannerTests fixture (same as NoteRoleCaptureTests): the
        // realized pinned tones must say the cadence plan bound their pitch.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = CadencePlanner.Plan(cf,
            new List<(ulong, ulong)> { (0UL, 8UL * 480) },
            slots, DDorian(), CadencePlannerOptions.PracticeDefault, seed: 12345);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, plans, captureAnnotations: true, slots)));

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        var close = above.Single(e => e.StartChronons == 7 * 480L);
        Assert.NotNull(close.Annotation);
        Assert.Equal(NoteBindingKind.CadencePin, close.Annotation!.Binding);

        // An early free tone is the search's own choice.
        var early = above.First(e => e.StartChronons < 2 * 480);
        Assert.Equal(NoteBindingKind.FreeDraw, early.Annotation!.Binding);
    }

    [Fact]
    public void TheRecord_RoundTrips_ThroughTheCompositionFile()
    {
        var record = new NoteAnnotationRecord(
            GeneratedPitch: 69,
            GeneratedStartChronons: 960,
            GeneratedLengthChronons: 480,
            Binding: NoteBindingKind.ImitationPin,
            ShapeDrawn: 1,
            WrittenAgainstGiven: 4,
            TensionAtAdmission: 3.25,
            TensionCeiling: 11.5,
            Charges: new List<NoteChargeEntry>
            {
                new("passing-tone", 0.05),
                new("weak-beat-struck-dissonance", 0.9),
            });
        var note = new ZyNote(
            startTime: 0, duration: 480, pitch: 69, velocity: 80, channel: 1,
            sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = 960,
            MetricChronons = 480,
            Annotation = record,
        };

        var dto = CompositionMapper.ToDto(note);
        var restored = Assert.IsType<ZyNote>(CompositionMapper.FromDto(dto));

        Assert.NotNull(restored.Annotation);
        var r = restored.Annotation!;
        Assert.Equal(record.GeneratedPitch, r.GeneratedPitch);
        Assert.Equal(record.GeneratedStartChronons, r.GeneratedStartChronons);
        Assert.Equal(record.GeneratedLengthChronons, r.GeneratedLengthChronons);
        Assert.Equal(record.Binding, r.Binding);
        Assert.Equal(record.ShapeDrawn, r.ShapeDrawn);
        Assert.Equal(record.WrittenAgainstGiven, r.WrittenAgainstGiven);
        Assert.Equal(record.TensionAtAdmission, r.TensionAtAdmission);
        Assert.Equal(record.TensionCeiling, r.TensionCeiling);
        Assert.Equal(record.Charges.Count, r.Charges.Count);
        for (int i = 0; i < record.Charges.Count; i++)
        {
            Assert.Equal(record.Charges[i].RuleId, r.Charges[i].RuleId);
            Assert.Equal(record.Charges[i].Penalty, r.Charges[i].Penalty);
        }

        // A note with no record writes no row and reads back null.
        var bare = new ZyNote(
            startTime: 0, duration: 480, pitch: 60, velocity: 80, channel: 1,
            sourceKind: EventSourceKind.Generated)
        { MetricChronons = 480 };
        var bareDto = CompositionMapper.ToDto(bare);
        Assert.Null(bareDto.NoteAnnotation);
        Assert.Null(Assert.IsType<ZyNote>(CompositionMapper.FromDto(bareDto)).Annotation);
    }
}
