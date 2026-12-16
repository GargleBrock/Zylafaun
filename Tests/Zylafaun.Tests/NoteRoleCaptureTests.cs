using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// D124 Stage B: the engine captures each placed note's dissonance-device
/// identity at commit time, stamps realized cadence pins with their planned
/// roles at emission, and the assembler copies the records onto the stored
/// notes. Capture is pure — solve outputs are byte-identical with or without
/// it (the suite's standing pins are that guarantee).
/// </summary>
public class NoteRoleCaptureTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    // Ruling C53 (2026-08-18): note durations are melodically meaningful now —
    // the interval-by-value rules read them — so the fixture's given notes are
    // real semibreves, not the old toy 480-chronon ticks (which classify as
    // fusas and would put every leap under the fusa-class admission rule).
    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static List<VoiceEvent> Cantus(params int[] pitches) =>
        pitches.Select((p, i) => new VoiceEvent(i * U, U, p)).ToList();

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<VoiceEvent> cantus,
        IReadOnlyList<CadencePlanEntry>? plans,
        params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots.ToList(),
            new List<(ulong, ulong)> { (0UL, (ulong)(cantus.Count * U)) },
            DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: plans);

    [Fact]
    public void EveryEmittedNote_CarriesTheCounterpointVocabulary()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, null, slots)));

        foreach (var voice in success.Voices)
            Assert.All(voice.Events, e =>
                Assert.Equal(RoleVocabulary.Counterpoint, e.Role.Vocabulary));
    }

    [Fact]
    public void AFloridSolve_TagsAtLeastOneDissonanceDevice()
    {
        // A florid voice subdividing against sustained tones strikes weak
        // dissonances (passing/neighbor and the rest of the licensed
        // vocabulary); the capture must record some of them. This does not
        // pin WHICH notes carry which device — that is the seed's affair —
        // only that the channel is live.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, null, slots)));

        int tagged = success.Voices
            .SelectMany(v => v.Events)
            .Count(e => CounterpointNoteRole.Read(e.Role) is { } view
                        && view.Dissonance != DissonanceRole.None);
        Assert.True(tagged >= 1,
            "no emitted note carries a dissonance-device tag — the capture channel is dead");
    }

    [Fact]
    public void RealizedCadencePins_CarryTheirPlannedRoles()
    {
        // The CadencePlannerTests fixture: chant ending F E D, one phrase,
        // Full grade — the cantizans suspension chain and the bass
        // fifth-fall realize (pinned by that suite). Here: the realized
        // pinned notes carry the ROLES the plan assigned them.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = CadencePlanner.Plan(cf,
            new List<(ulong, ulong)> { (0UL, 8UL * (ulong)U) },
            slots, DDorian(), CadencePlannerOptions.PracticeDefault, seed: 12345);
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, plans, slots)));

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        // The cantizans chain: preparation (tied), resolution, close — all
        // three pinned tones carry the Cantizans role and the Suspension
        // device the plan staged.
        foreach (long start in new[] { 5 * U + U / 2, 6 * U + U / 2, 7 * U })
        {
            var view = CounterpointNoteRole.Read(above.Single(e => e.StartChronons == start).Role);
            Assert.NotNull(view);
            Assert.Equal(CadenceRole.Cantizans, view!.Value.Cadence);
            Assert.Equal(CadenceDevice.Suspension, view.Value.Device);
        }

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        var arrival = CounterpointNoteRole.Read(
            below.Single(e => e.StartChronons == 7 * U).Role);
        Assert.NotNull(arrival);
        Assert.Equal(CadenceRole.Basizans, arrival!.Value.Cadence);

        // An unpinned mid-phrase note carries NO cadence role.
        var early = CounterpointNoteRole.Read(above.First(e => e.StartChronons < 2 * U).Role);
        Assert.NotNull(early);
        Assert.Null(early!.Value.Cadence);
    }

    [Fact]
    public void Deploy_AssembledNotes_CarryTheEngineRecords()
    {
        // Through the whole pipeline: deploy → assembler → ZyNotes. The
        // playback notes of the free-voice channels carry the counterpoint
        // vocabulary the engine stamped. Self-skips without a local store.
        var cfAsset = StoreCfTestSource.FirstWellFormedMetricCf();
        if (cfAsset is null) return;

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "role capture probe",
            new List<TextureUnitEntry> { new("organum-a", 1.0) }) with
        {
            StyleLabel = "Late Renaissance polyphony",
            StyleYear = 1570,
            RealizationManner = "StyleApproximation",
        };
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, 424242, cfAsset,
            new GregorianCantusFirmusCommissioner());
        Assert.True(result.Success, result.Message);

        var freeChannels = result.Assembled!.VoiceChannelIndices.ToHashSet();
        var tagged = result.Assembled.PlaybackNotes
            .Where(n => freeChannels.Contains(n.Channel)).ToList();
        Assert.NotEmpty(tagged);
        Assert.All(tagged, n =>
            Assert.Equal(RoleVocabulary.Counterpoint, n.Role.Vocabulary));
    }
}
