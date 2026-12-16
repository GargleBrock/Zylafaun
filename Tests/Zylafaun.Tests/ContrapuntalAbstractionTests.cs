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
/// Stage 3 gate: the blackboard host defers when a required cantus firmus is
/// missing, succeeds when one is supplied, and succeeds via commission when none
/// is supplied but the board can commission one (decision A). The host publishes
/// the generated voice as a resource; the engine stays pure behind it.
/// </summary>
public class ContrapuntalAbstractionTests
{
    private const long Seed = 12345;
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static readonly Span FullSpan = new(0, ChrononTime.CHRONONS_PER_WHOLE_NOTE * 2);

    private static ModeContext DDorian() => new(62, WhiteKeys, AllowFicta: true);

    private static MelodyAsset BuildCantusFirmusAsset(string id = "cf")
    {
        long q = (long)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int[] pitches = { 62, 64, 65, 64, 62 };
        var bar = new ChannelBar_Voice(0, 1);
        for (int i = 0; i < pitches.Length; i++)
            bar.AddEvent(new ZyNote((ulong)(i * q), (ulong)q, pitches[i], 100, 0, EventSourceKind.Generated));
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ResourceNameId = id,
            Mode = 1,
            FinalisMidi = 62,
            TotalChronons = (ulong)(pitches.Length * q),
        };
    }

    private static TextureTopology TwoVoiceUpper() => new(
        new List<LateralTreeNode>
        {
            new(0, VoiceKind.Given, 1.0, new Ambitus(60, 72), SpeciesLevel.OneToOne),
            new(1, VoiceKind.Free, 1.0, new Ambitus(67, 81), SpeciesLevel.OneToOne),
        },
        new List<InterTreeObligation> { new(1, 0, true) });

    private static ContrapuntalAbstraction MakeHost(
        MelodyAsset? cf = null, ICantusFirmusCommissioner? commissioner = null) =>
        new(
            id: "cp-host",
            capabilities: ContrapuntalCapabilities.ModalTwoVoice,
            idiom: new ModalRuleset(),
            topology: TwoVoiceUpper(),
            weights: RuleWeights.AllMax(),
            fallbackMode: DDorian(),
            seed: Seed,
            outputNameId: "cp-out",
            suppliedCantusFirmus: cf,
            commissioner: commissioner);

    private sealed class FixedCommissioner : ICantusFirmusCommissioner
    {
        private readonly MelodyAsset? _asset;
        public FixedCommissioner(MelodyAsset? asset) => _asset = asset;
        public MelodyAsset? Commission(ModeContext mode, ContrapuntalCapabilities capabilities, long seed) => _asset;
    }

    [Fact]
    public void Defers_WhenCantusFirmusRequiredButMissing()
    {
        var board = new InMemoryBlackboard();
        var host = MakeHost(cf: null, commissioner: null);

        var result = host.Construct(board, FullSpan);

        Assert.False(result.Success);
        Assert.True(result.Deferred);
        Assert.False(host.CanActivate(board, FullSpan));
    }

    [Fact]
    public void Succeeds_WhenCantusFirmusSupplied_AndPublishesVoice()
    {
        var board = new InMemoryBlackboard();
        var cf = BuildCantusFirmusAsset();
        var host = MakeHost(cf: cf);

        var result = host.Construct(board, FullSpan);

        Assert.True(result.Success, result.Message);
        Assert.Single(result.Published);

        var published = board.QueryResources(CounterpointResourceTypes.CounterpointVoice, FullSpan).ToList();
        Assert.Single(published);
        var payload = Assert.IsType<CounterpointVoicePayload>(published[0].Payload);

        // The published voice must match a direct engine+adapter solve of the same CF.
        var given = CounterpointAssetAdapter.ReadGivenVoice(cf);
        var mode = CounterpointAssetAdapter.ReadModeContext(cf, DDorian());
        var expected = new ContrapuntalEngine().Solve(given, TwoVoiceUpper(), new ModalRuleset(), RuleWeights.AllMax(), mode, Seed);

        var writtenBar = (ChannelBar_Voice)payload.FreeVoiceAsset.Bars.Single();
        var writtenPitches = writtenBar.Notes.OrderBy(n => n.StartTime).Select(n => n.MidiNoteNum).ToArray();
        Assert.Equal(expected.FreeVoice.Select(v => v.Pitch).ToArray(), writtenPitches);
    }

    [Fact]
    public void Succeeds_ViaCommission_WhenNoCantusFirmusSupplied()
    {
        var board = new InMemoryBlackboard();
        var commissioned = BuildCantusFirmusAsset("commissioned-cf");
        var host = MakeHost(cf: null, commissioner: new FixedCommissioner(commissioned));

        // With a commissioner present the host is activatable even with no CF supplied.
        Assert.True(host.CanActivate(board, FullSpan));

        var result = host.Construct(board, FullSpan);

        Assert.True(result.Success, result.Message);
        var published = board.QueryResources(CounterpointResourceTypes.CounterpointVoice, FullSpan).ToList();
        Assert.Single(published);
        var payload = (CounterpointVoicePayload)published[0].Payload;
        Assert.Equal("commissioned-cf", payload.CantusFirmusUsed.ResourceNameId);
    }

    [Fact]
    public void Defers_WhenCommissionerReturnsNull()
    {
        var board = new InMemoryBlackboard();
        var host = MakeHost(cf: null, commissioner: new FixedCommissioner(null));

        // CanActivate is optimistic (a commissioner exists); the defer happens at build
        // time when the commission actually yields nothing.
        var result = host.Construct(board, FullSpan);

        Assert.True(result.Deferred);
        Assert.False(result.Success);
    }
}
