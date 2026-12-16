using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// A generated piece leaves no artifact (his order 2026-11-07, on bar 42 of an audit's
/// alto: "These processes should never leave an artifact"). Every new bar starts as
/// one whole-bar artifact (D265) and the placed notes carve it; the assembler's rest
/// fill had read the leftover artifact as filled time, so every silence of every
/// generated piece was an artifact and none a rest. These tests guard the fill.
/// </summary>
public class GeneratedPieceRestTests
{
    private static readonly ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static Composition Assembled(params RetainedVoiceEvent[] events)
    {
        var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test",
            Voices: new List<RetainedVoice> { new("V", events.ToList()) });
        var built = PieceAssembler.AssembleSnapshot(snapshot, "test");
        Assert.NotNull(built);
        return built!.Composition;
    }

    [Fact]
    public void ASilenceBetweenNotes_IsARest_NotAnArtifact()
    {
        // A minim, a minim's silence, then a semibreve in the next bar, then a bar
        // of silence before the last note.
        var composition = Assembled(
            new RetainedVoiceEvent(0, (long)(Whole / 2), 60),
            new RetainedVoiceEvent((long)Whole, (long)Whole, 62),
            new RetainedVoiceEvent((long)(3 * Whole), (long)Whole, 64));

        var events = composition.Measures.SelectMany(m => m.GetAllEvents()).ToList();
        Assert.DoesNotContain(events, e => e is ZyArtifact);

        var rests = events.OfType<ZyRest>().OrderBy(r => r.AbsoluteStartTime).ToList();
        Assert.Contains(rests, r => r.AbsoluteStartTime == Whole / 2 && r.MetricChronons == Whole / 2);
        Assert.Contains(rests, r => r.AbsoluteStartTime == 2 * Whole && r.MetricChronons == Whole);
    }

    [Fact]
    public void EveryBarOfAGeneratedVoice_IsTiledByNotesAndRests()
    {
        var composition = Assembled(
            new RetainedVoiceEvent((long)(Whole / 4), (long)(Whole / 4), 60),
            new RetainedVoiceEvent((long)(3 * Whole / 2), (long)Whole, 62));

        foreach (var measure in composition.Measures)
            foreach (var e in measure.GetAllEvents().Where(e => e is ZyNote or ZyRest or ZyArtifact))
                Assert.True(e is not ZyArtifact,
                    $"bar {measure.MeasureNumber} holds an artifact at {e.StartTime}");
    }
}
