using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// Phase 3 of the counterpoint agent generator: live deployment. Pins the
/// section-length semantics, the piece host's defer/fail/success paths on a real
/// blackboard, deployment determinism, and the production Gregorian-backed
/// commissioner (mode mapping pure-tested; generation tests self-skip when the
/// local melody store has no usable template, same as the composer tests).
/// </summary>
public class CounterpointDeploymentTests
{
    private const long Seed = 424242;

    private static ModeContext DDorian() => new(
        Finalis: 62,
        PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        AllowFicta: true);

    /// <summary>A well-formed metric, recipe-bearing store asset, or null (test self-skips).</summary>
    private static MelodyAsset? StoreTemplate()
    {
        return StoreCfTestSource.FirstWellFormedMetricCf();
    }

    // organum-a: naturally ONE voice above, so the single-voice assertions hold.
    // (cf-upper-free now realizes its natural TWO upper voices — the 2026-07-08
    // texture-nature fix; TextureNatureAndDroneTests pins that behavior.)
    private static CounterpointStyleAgentDefinition Agent(string name = "Test agent") =>
        CounterpointStyleAgentDefinition.CreateNew(
            name, new List<TextureUnitEntry> { new("organum-a", 1.0) });

    // ── Texture-section length semantics ─────────────────────────────────────

    [Fact]
    public void Lengths_SingleTexture_TakesTheWholeDuration()
    {
        var textureSection = new List<TextureUnitEntry> { new("organum-a", 3.7) };
        var lengths = TextureSectionLengthResolver.Resolve(textureSection, durationChronons: 1_000_000UL);
        Assert.Equal(new[] { 1_000_000UL }, lengths);
    }

    [Fact]
    public void Lengths_Weights_DivideTheDurationExactly()
    {
        var textureSection = new List<TextureUnitEntry>
        {
            new("organum-a", 1.0), new("cf-drone", 2.0), new("organum-b", 1.0),
        };
        ulong duration = 1_000_001UL; // deliberately not divisible
        var lengths = TextureSectionLengthResolver.Resolve(textureSection, duration);

        Assert.Equal(3, lengths.Count);
        Assert.Equal(duration, lengths.Aggregate(0UL, (a, b) => a + b)); // exact sum
        Assert.True(lengths[1] > lengths[0] && lengths[1] > lengths[2],
            "the weight-2 unit must take the largest share");
    }

    [Fact]
    public void Lengths_ExplicitList_WinsAndMustMatchCount()
    {
        var textureSection = new List<TextureUnitEntry>
        {
            new("organum-a", 1.0), new("cf-drone", 1.0),
        };
        var explicitLengths = new ulong[] { 111UL, 222UL };

        Assert.Equal(explicitLengths,
            TextureSectionLengthResolver.Resolve(textureSection, 999UL, explicitLengths));
        Assert.Throws<ArgumentException>(() =>
            TextureSectionLengthResolver.Resolve(textureSection, 999UL, new ulong[] { 111UL }));
    }

    // ── The piece host on a real board ───────────────────────────────────────

    [Fact]
    public void PieceHost_Defers_WhenNoCfAndNoCommissioner()
    {
        var host = new CounterpointPieceAbstraction(
            "cp-test-defer", Agent(), Seed, DDorian());
        var board = new InMemoryBlackboard();

        Assert.False(host.ValidateDependencies(board, new Span(0, 100), out var reason));
        Assert.Contains("cantus firmus", reason);

        var result = host.Construct(board, new Span(0, 100));
        Assert.True(result.Deferred, $"expected Defer, got {result.Message}");
    }

    [Fact]
    public void PieceHost_Fails_OnARecipelessCf()
    {
        // A hand-built asset with no recipe: the piece pipeline cannot read its
        // phrase form, so the build must FAIL (not defer) with a clear reason.
        var bare = new MelodyAsset
        {
            Bars = ImmutableArray<ChannelBar>.Empty,
            BarKind = SurfaceBarKind.Metric,
            ResourceNameId = "bare",
        };
        var host = new CounterpointPieceAbstraction(
            "cp-test-recipeless", Agent(), Seed, DDorian(), suppliedCantusFirmus: bare);
        var result = host.Construct(new InMemoryBlackboard(), new Span(0, 100));

        Assert.False(result.Success);
        Assert.False(result.Deferred);
        Assert.Contains("recipe", result.Message);
    }

    [Fact]
    public void Deployment_AgentPlanSettings_GovernTheSolve_AndALegacyAgentLeavesTheLiveRecord()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip (CI-safe)

        var before = CounterpointPlanSettings.Current;
        try
        {
            // Ruling C67 (2026-08-26): an agent carrying plan settings governs
            // the solve with them — the deployment writes them into the live
            // record the composer reads at every planning site. (The changed
            // values here are florid-only reads, so this 1:1 solve itself is
            // unaffected; the pin is the record, not the score.)
            var stored = CounterpointPlanSettings.Values.PracticeDefault with
            { FormPointCount = 9, VoiceWindowReachSemitones = 8 };
            CounterpointPlanSettings.Current = CounterpointPlanSettings.Values.PracticeDefault;
            var result = CounterpointAgentDeployment.Deploy(
                new InMemoryBlackboard(), Agent() with { PlanSettings = stored },
                Seed, cf, new GregorianCantusFirmusCommissioner());
            Assert.True(result.Success, result.Message);
            Assert.Equal(stored, CounterpointPlanSettings.Current);

            // A legacy agent (null PlanSettings — every pre-C67 file) leaves
            // the live record exactly as the caller set it.
            var sentinel = CounterpointPlanSettings.Values.PracticeDefault with
            { FormPointCount = 13 };
            CounterpointPlanSettings.Current = sentinel;
            var legacy = CounterpointAgentDeployment.Deploy(
                new InMemoryBlackboard(), Agent(), Seed, cf,
                new GregorianCantusFirmusCommissioner());
            Assert.True(legacy.Success, legacy.Message);
            Assert.Equal(sentinel, CounterpointPlanSettings.Current);
        }
        finally
        {
            CounterpointPlanSettings.Current = before;
        }
    }

    [Fact]
    public void Deployment_SuppliedCf_PublishesPlaysAndMarksCompleted()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip (CI-safe)

        var board = new InMemoryBlackboard();
        var result = CounterpointAgentDeployment.Deploy(
            board, Agent(), Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        Assert.NotNull(result.Piece);
        Assert.NotNull(result.Assembled);
        Assert.False(result.CantusFirmusWasCommissioned);
        var freeVoice = Assert.Single(result.Piece!.Voices); // default counts: one above
        Assert.True(freeVoice.Events.Count > 0, "the free voice must have notes");
        Assert.Equal(result.Piece.CantusFirmus.Count, freeVoice.Events.Count); // 1:1
        Assert.True(result.Assembled!.PlaybackNotes.Count > 0);

        // The run left its trace on the live board: the piece resource + completion.
        var span = new Span(0, Math.Max(1UL, cf.TotalChronons));
        Assert.NotEmpty(board.QueryResources(
            CounterpointPieceResourceTypes.CounterpointPiece, span));
    }

    [Fact]
    public void Deployment_SustainedTenorStyle_RealizesFloridOrganum()
    {
        // FLORID_ORGANUM_CALLER_DESIGN §3.4: an agent whose persisted style is a
        // sustained-tenor practice deploys the florid caller (medieval sonority),
        // so the free voice carries MORE notes than the tenor — a melisma, not 1:1.
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var agent = Agent("Aquitanian test agent") with { StyleLabel = "Aquitanian polyphony" };
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        var freeVoice = Assert.Single(result.Piece!.Voices);
        Assert.True(freeVoice.Events.Count > result.Piece.CantusFirmus.Count,
            $"florid organum must elaborate: {freeVoice.Events.Count} free notes over "
            + $"{result.Piece.CantusFirmus.Count} CF notes");
        Assert.Contains("florid organum", result.Message);
    }

    [Fact]
    public void Deployment_IsDeterministic_ForAFixedSeed()
    {
        var cf = StoreTemplate();
        if (cf is null) return; // no local store — self-skip

        var agent = Agent();
        var first = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());
        var second = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent, Seed, cf, new GregorianCantusFirmusCommissioner());

        Assert.True(first.Success && second.Success);
        Assert.Equal(
            first.Piece!.Voices[0].Events.Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)),
            second.Piece!.Voices[0].Events.Select(n => (n.StartChronons, n.LengthChronons, n.Pitch)));
    }

    // ── The production commissioner ──────────────────────────────────────────

    [Theory]
    [InlineData(62, 1)] // D over the white keys → Dorian
    [InlineData(64, 3)] // E → Phrygian
    [InlineData(65, 5)] // F → Lydian
    [InlineData(67, 7)] // G → Mixolydian
    public void ChurchMode_MapsFinalisWithinTheWhiteKeyCollection(int finalis, int expected)
    {
        var mode = new ModeContext(
            finalis, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        Assert.Equal(expected, GregorianCantusFirmusCommissioner.ChurchModeFor(mode));
    }

    [Fact]
    public void ChurchMode_UnconstrainedContext_FallsBackToDorian()
    {
        var mode = new ModeContext(60, ImmutableArray<int>.Empty, AllowFicta: true);
        Assert.Equal(1, GregorianCantusFirmusCommissioner.ChurchModeFor(mode));
    }

    [Fact]
    public void Commissioner_ProducesAMetricRecipeBearingCf_Deterministically()
    {
        if (StoreTemplate() is null) return; // no template in the store — self-skip

        var commissioner = new GregorianCantusFirmusCommissioner();
        var caps = ContrapuntalCapabilities.ModalTwoVoice;

        var first = commissioner.Commission(DDorian(), caps, Seed);
        Assert.NotNull(first);
        Assert.NotNull(first!.Recipe);
        Assert.NotEqual(SurfaceBarKind.Ametric, first.BarKind);
        Assert.Equal(1, first.Mode);        // commissioned IN the requested mode
        Assert.Equal(62, first.FinalisMidi); // D

        var second = commissioner.Commission(DDorian(), caps, Seed);
        Assert.NotNull(second);
        Assert.Equal(NotePitches(first), NotePitches(second!)); // same seed, same CF
    }

    [Fact]
    public void Deployment_CommissionedCf_BuildsAWholePiece()
    {
        if (StoreTemplate() is null) return; // no template in the store — self-skip

        var board = new InMemoryBlackboard();
        var result = CounterpointAgentDeployment.Deploy(
            board, Agent(), Seed, suppliedCantusFirmus: null,
            new GregorianCantusFirmusCommissioner());

        Assert.True(result.Success, result.Message);
        Assert.True(result.CantusFirmusWasCommissioned);
        Assert.True(result.Piece!.Voices[0].Events.Count > 0);
        Assert.True(result.Assembled!.PlaybackNotes.Count > 0);
    }

    private static List<int> NotePitches(MelodyAsset asset) =>
        asset.Bars.OfType<ChannelBar_Voice>()
            .SelectMany(b => b.Notes)
            .OrderBy(n => n.AbsoluteStartTime)
            .Select(n => n.MidiNoteNum)
            .ToList();
}
