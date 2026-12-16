using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Search Replay stage 2: the replay state model over real engine traces.
/// Pins: the full forward walk lands exactly on the solved voices; seeking is
/// direction-independent; every step changes the placed-note set by one.
/// </summary>
public class SearchReplayModelTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static List<VoiceEvent> Cantus()
    {
        int[] pitches = { 62, 64, 65, 67, 65, 64, 62, 62, 65, 67, 69, 67, 65, 64, 62, 62 };
        return pitches.Select((p, i) => new VoiceEvent(i * 480L, 480L, p)).ToList();
    }

    private static JointVoiceSearchRequest Request() => new(
        new List<FixedVoiceSpec> { new("Cantus", Cantus(), JudgePairwise: true) },
        new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76)),
            new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(72, 88)),
        },
        new List<(ulong, ulong)> { (0UL, 8 * 480UL), (8 * 480UL, 16 * 480UL) },
        new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true),
        RuleWeights.None, SeamBacktrackingLimit: 2, Seed: 12345);

    private static (SearchReplayModel Model, JointVoiceSearchSuccess Success) SolvedReplay()
    {
        var recorder = new SearchTraceRecorder();
        var policy = new SonorityPolicy(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);
        var result = new JointVoiceSearchEngine(policy, recorder: recorder).Solve(Request());
        return (new SearchReplayModel(recorder.Events), Assert.IsType<JointVoiceSearchSuccess>(result));
    }

    [Fact]
    public void FullForwardWalk_LandsOnTheSolvedVoices()
    {
        var (model, success) = SolvedReplay();
        Assert.True(model.Ending is { Solved: true });

        model.SeekTo(model.StepCount);
        var placed = model.PlacedNotes.ToDictionary(n => (n.FreeSlot, n.OnsetIndex), n => n);

        int expected = 0;
        for (int v = 0; v < success.Voices.Count; v++)
        {
            var events = success.Voices[v].Events;
            expected += events.Count;
            for (int o = 0; o < events.Count; o++)
            {
                var note = placed[(v, o)];
                Assert.Equal(events[o].Pitch, note.Pitch);
                Assert.Equal(events[o].StartChronons, note.StartChronons);
                Assert.Equal(events[o].LengthChronons, note.LengthChronons);
            }
        }
        Assert.Equal(expected, placed.Count);
    }

    [Fact]
    public void EveryStep_ChangesThePlacedSetByExactlyOne()
    {
        var (model, _) = SolvedReplay();
        int previous = model.PlacedNotes.Count;
        while (model.StepForward())
        {
            int now = model.PlacedNotes.Count;
            Assert.Equal(1, Math.Abs(now - previous));
            var step = model.CurrentStepInfo!;
            Assert.Equal(step.IsPlacement ? previous + 1 : previous - 1, now);
            previous = now;
        }
        Assert.Equal(model.StepCount, model.CurrentStep);
    }

    [Fact]
    public void Seeking_IsDirectionIndependent()
    {
        var (model, _) = SolvedReplay();
        var targets = new[] { model.StepCount / 3, model.StepCount, model.StepCount / 2, 0, 2 * model.StepCount / 3 };

        foreach (int target in targets)
        {
            model.SeekTo(target);
            var here = model.PlacedNotes.OrderBy(n => (n.FreeSlot, n.OnsetIndex)).ToList();

            // The same position reached fresh, forward-only.
            var fresh = SolvedReplay().Model;
            fresh.SeekTo(target);
            var there = fresh.PlacedNotes.OrderBy(n => (n.FreeSlot, n.OnsetIndex)).ToList();

            Assert.Equal(there, here);
            Assert.Equal(target, model.CurrentStep);
        }
    }

    [Fact]
    public void RefusalMarks_CarryTheCurrentDecisionsRefusals()
    {
        var (model, _) = SolvedReplay();
        bool sawCantusSide = false;
        while (model.StepForward())
        {
            if (model.CurrentRefusalMarks.Any(m => m.Reason == "cantus-side"))
            { sawCantusSide = true; break; }
        }
        Assert.True(sawCantusSide,
            "no step surfaced a cantus-side refusal mark, though the 60..76 window straddles the cantus");
    }

    [Fact]
    public void DeadEndTrace_StillCarriesTheFixedVoices_AndTheyAssemble()
    {
        // Ruling D39: a dead-ended audit loads Search Replay anyway — the
        // given voices come from the trace and assemble into a playable,
        // drawable fixed-voices-only piece.
        var hostile = new SonorityPolicy(
            Tension: _ => 999.0, TensionWithout: (_, _) => 999.0, Limit: 8.2);
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(hostile, recorder: recorder).Solve(Request());
        Assert.IsType<JointVoiceSearchDeadEnd>(result);

        var model = new SearchReplayModel(recorder.Events);
        Assert.True(model.Ending is { Solved: false });
        var cantus = Assert.Single(model.FixedVoices);
        Assert.Equal("Cantus", cantus.Name);

        var snapshot = new Zylafaun.Services.Composing.LastCompositionSnapshot(
            ComposedAt: "2026-07-27T00:00:00Z", AgentName: "test", Seed: 12345,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "species-table", TextureKeys: new List<string>(),
            DeployMessage: "dead end",
            Voices: model.FixedVoices
                .Select(f => new Zylafaun.Services.Composing.RetainedVoice(f.Name, f.Events
                    .Select(ev => new Zylafaun.Services.Composing.RetainedVoiceEvent(
                        ev.StartChronons, ev.LengthChronons, ev.Pitch))
                    .ToList()))
                .ToList());
        var assembled = Zylafaun.Services.Composing.PieceAssembler.AssembleSnapshot(
            snapshot, "dead end probe");
        Assert.NotNull(assembled);
        int notes = assembled!.Composition.Measures
            .SelectMany(m => m.GetAllEvents())
            .OfType<Zylafaun.Models.ZyNote>()
            .Count();
        Assert.Equal(16, notes);
    }

    [Fact]
    public void EmptyTrace_YieldsAnEmptyReplay()
    {
        var model = new SearchReplayModel(Array.Empty<SearchTraceEvent>());
        Assert.Equal(0, model.StepCount);
        Assert.Null(model.CurrentStepInfo);
        Assert.Empty(model.PlacedNotes);
        Assert.Empty(model.CurrentRefusalMarks);
        Assert.False(model.StepForward());
        Assert.False(model.StepBackward());
        model.SeekTo(5); // clamps, no throw
        Assert.Equal(0, model.CurrentStep);
    }
}
