using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Search Replay stage 1: the JointVoiceSearchEngine's trace recorder. The pins that
/// matter: (1) an attached recorder changes NOTHING about the search (seed
/// determinism, ISS-037); (2) folding the placement/retraction events
/// reproduces the solved voices exactly; (3) the caps drop recording only.
/// </summary>
public class SearchTraceTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static List<VoiceEvent> Cantus()
    {
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62, 62, 65, 67, 69, 67, 65, 64, 62, 62 };
        return pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();
    }

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static JointVoiceSearchRequest Request(long seed = 12345) => new(
        new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
        new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76)),
            new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(72, 88)),
        },
        new List<(ulong, ulong)> { (0UL, 8 * 480UL), (8 * 480UL, 16 * 480UL) },
        DDorian(), RuleWeights.None, seed);

    [Fact]
    public void AttachedRecorder_ChangesNoEngineResult()
    {
        var bare = new JointVoiceSearchEngine(CalmPolicy()).Solve(Request());
        var recorder = new SearchTraceRecorder();
        var recorded = new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder).Solve(Request());

        var a = Assert.IsType<JointVoiceSearchSuccess>(bare);
        var b = Assert.IsType<JointVoiceSearchSuccess>(recorded);
        Assert.Equal(a.Diagnostics.StepsUsed, b.Diagnostics.StepsUsed);
        for (int v = 0; v < a.Voices.Count; v++)
            Assert.Equal(
                a.Voices[v].Events.Select(e => e.Pitch),
                b.Voices[v].Events.Select(e => e.Pitch));
        Assert.NotEmpty(recorder.Events);
    }

    [Fact]
    public void FoldingPlacementsAndRetractions_ReproducesTheSolvedVoices()
    {
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder).Solve(Request());
        var success = Assert.IsType<JointVoiceSearchSuccess>(result);

        var started = Assert.IsType<SearchStartedTraceEvent>(recorder.Events[0]);
        var cantus = Assert.Single(started.FixedVoices);
        Assert.Equal("Cantus", cantus.Name);
        Assert.Equal(16, cantus.Events.Count);
        Assert.IsType<PhaseStartedTraceEvent>(recorder.Events[1]);
        var ended = Assert.IsType<RunEndedTraceEvent>(recorder.Events[^1]);
        Assert.True(ended.Solved);

        var state = new Dictionary<(int Slot, int Onset), int>();
        foreach (var e in recorder.Events)
        {
            switch (e)
            {
                case NotePlacedTraceEvent placed:
                    Assert.False(state.ContainsKey((placed.FreeSlot, placed.OnsetIndex)),
                        $"double placement at slot {placed.FreeSlot} onset {placed.OnsetIndex}");
                    state[(placed.FreeSlot, placed.OnsetIndex)] = placed.Pitch;
                    break;
                case NoteRetractedTraceEvent retracted:
                    Assert.True(state.Remove((retracted.FreeSlot, retracted.OnsetIndex)),
                        $"retraction of an empty position at slot {retracted.FreeSlot} onset {retracted.OnsetIndex}");
                    break;
            }
        }

        for (int v = 0; v < success.Voices.Count; v++)
        {
            var events = success.Voices[v].Events;
            for (int o = 0; o < events.Count; o++)
                Assert.Equal(events[o].Pitch, state[(v, o)]);
        }
        Assert.Equal(success.Voices.Sum(v => v.Events.Count), state.Count);
    }

    [Fact]
    public void RefusedPitches_AreRecordedWithTheirReasons()
    {
        // The 60..76 window straddles the cantus (62..69), so the strictly-above
        // side rule (C9-28) must refuse the low pitches at enumeration time.
        var recorder = new SearchTraceRecorder();
        new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder).Solve(Request());

        var refusals = recorder.Events
            .OfType<DecisionPreparedTraceEvent>()
            .SelectMany(d => d.RefusedPitches)
            .ToList();
        Assert.Contains(refusals, r => r.Reason == "cantus-side");
        Assert.False(recorder.RefusalDetailTruncated);
    }

    [Fact]
    public void CantusSideFree_LiftsTheSideRule()
    {
        // Ruling C120: the same window with the side freed — no pitch is
        // refused for its side of the cantus, and a voice placed above may
        // sound below it.
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder)
            .Solve(Request() with { CantusSideFree = true });

        var refusals = recorder.Events
            .OfType<DecisionPreparedTraceEvent>()
            .SelectMany(d => d.RefusedPitches)
            .ToList();
        Assert.DoesNotContain(refusals, r => r.Reason == "cantus-side");
        Assert.IsType<JointVoiceSearchSuccess>(result);
    }

    [Fact]
    public void DeadEnd_EndsTheTraceUnsolved_WithTheCause()
    {
        var hostile = new SonorityPolicy(
            Tension: _ => 999.0, TensionWithout: (_, _) => 999.0, Limit: 8.2);
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(hostile, recorder: recorder).Solve(Request());

        var dead = Assert.IsType<JointVoiceSearchDeadEnd>(result);
        var ended = Assert.IsType<RunEndedTraceEvent>(recorder.Events[^1]);
        Assert.False(ended.Solved);
        Assert.Equal(dead.Cause.ToString(), ended.Cause);
        Assert.Equal(dead.VoiceName, ended.DeadEndVoiceName);
        Assert.Contains(recorder.Events, e =>
            e is CandidateRefusedTraceEvent { Reason: "sonority-unresolvable" });
    }

    [Fact]
    public void EventCap_DropsRecordingButKeepsTheEnding()
    {
        var recorder = new SearchTraceRecorder(maxEvents: 10);
        var result = new JointVoiceSearchEngine(CalmPolicy(), recorder: recorder).Solve(Request());

        Assert.IsType<JointVoiceSearchSuccess>(result);
        Assert.True(recorder.EventsTruncated);
        Assert.Equal(11, recorder.Events.Count); // 10 kept + the ending
        var ended = Assert.IsType<RunEndedTraceEvent>(recorder.Events[^1]);
        Assert.True(ended.Solved);
    }
}
