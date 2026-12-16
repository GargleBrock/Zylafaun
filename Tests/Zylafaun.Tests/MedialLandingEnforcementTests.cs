using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Pins the medial-landing ENFORCEMENT (2026-07-11, ISS-106 — the "escape
/// leak"): a cadence-less phrase's last word must actually close on a licit
/// medial degree (the tenor or the mediant), on every realization path. The
/// pre-fix behavior was best-effort — a walk whose snap was refused (too far,
/// leap, tritone) or an authored fragment closing elsewhere shipped its own
/// ending, heard as drone-breaking cadences on non-cadence degrees (the
/// user's Dorian E report).
/// </summary>
public class MedialLandingEnforcementTests
{
    private const int TestMode = 1; // Dorian: final 0 (D), mediant 2 (F), tenor 4 (A)

    private static MelodicSegmentRequest WalkRequest(
        int seed, int anchorDegree, MelodicSegmentKind kind = MelodicSegmentKind.Cauda)
        => new()
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = TestMode,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Stochastic,
            TargetDegreeCount = 5,
            Rng = new Random(seed),
            EndAnchorDegree = anchorDegree,
            EndAnchorIsMedialLanding = true
        };

    // ── SnapMedialLanding: the widened (two-degree) snap ──

    [Fact]
    public void Snap_PrimaryRefusedByLeap_SnapsToOtherLicitDegree()
    {
        // Anchor = mediant (2/F); walked ending G after a high d' (7):
        // snapping G→F would forge a sixth against the penultimate (past the
        // fifth bound), so the primary is refused — the pre-fix snap shipped
        // the G. The tenor (4/A) is one step away and legal against d', so
        // the widened snap closes there.
        var request = WalkRequest(seed: 0, anchorDegree: 2);
        var degrees = ImmutableArray.Create(0, 7, 3); // D, d', G

        var snapped = DefaultMelodicSegmentBehavior.SnapMedialLanding(request, degrees);

        Assert.Equal(new[] { 0, 7, 4 }, snapped);
    }

    [Fact]
    public void Snap_EndingAlreadyOnOtherLicitDegree_IsLeftAlone()
    {
        // Anchor = mediant (2/F) but the walk already closed on the tenor
        // (4/A) — a licit medial landing under the same contract. The primary
        // snap is refused (a sixth against the d' penultimate); the ending
        // must NOT be moved.
        var request = WalkRequest(seed: 0, anchorDegree: 2);
        var degrees = ImmutableArray.Create(0, 7, 4); // D, d', A

        var snapped = DefaultMelodicSegmentBehavior.SnapMedialLanding(request, degrees);

        Assert.Equal(new[] { 0, 7, 4 }, snapped);
    }

    [Fact]
    public void Snap_PrimaryLegal_StillSnapsToPrimary_ByteIdenticalToOldBehavior()
    {
        // The original single-degree snap must be preserved wherever it
        // succeeded: anchor = tenor (4/A), walked ending G after D — within a
        // third, no leap past a fifth, no tritone → stamps the tenor.
        var request = WalkRequest(seed: 0, anchorDegree: 4);
        var degrees = ImmutableArray.Create(2, 0, 3); // F, D, G

        var snapped = DefaultMelodicSegmentBehavior.SnapMedialLanding(request, degrees);

        Assert.Equal(new[] { 2, 0, 4 }, snapped);
    }

    // ── The walker path end-to-end: re-walks until the landing is licit ──

    [Fact]
    public void StochasticRealization_UnderMedialContract_ClosesLicitly_AcrossSeeds()
    {
        var contract = ModalContract.Get(TestMode);
        foreach (int seed in Enumerable25())
        {
            var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Cauda);
            var result = behavior.Generate(WalkRequest(seed, anchorDegree: contract.TenorDegree));

            Assert.False(result.Degrees.IsDefaultOrEmpty);
            Assert.Contains(
                result.Degrees[^1],
                new[] { contract.TenorDegree, contract.MediantDegree });
        }
    }

    [Fact]
    public void StochasticRealization_UnderMedialContract_IsDeterministicPerSeed()
    {
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Cauda);
        var first = behavior.Generate(WalkRequest(seed: 11, anchorDegree: 4));
        var second = behavior.Generate(WalkRequest(seed: 11, anchorDegree: 4));

        Assert.True(
            System.Linq.Enumerable.SequenceEqual(first.Degrees, second.Degrees),
            $"Same seed diverged: [{string.Join(",", first.Degrees)}] vs [{string.Join(",", second.Degrees)}].");
    }

    // ── The orchestrator end-to-end: the original defect shape ──

    [Fact]
    public void CadenceLessPhrase_LastWord_IsNoLongerLanded_ButAUnitFinalCaudaStillCloses()
    {
        // D532 (2026-11-19): the orchestrator no longer lands a cadence-less phrase's last
        // word on the tenor or the mediant (the medial-closure fallback is retired); the
        // engine's landing enforcement above still holds for any word that IS given a landing
        // contract — D277's unit-final Cauda, which closes on the final, across seeds.
        var contract = ModalContract.Get(TestMode);
        var landings = new HashSet<int>();
        foreach (int seed in Enumerable25())
        {
            var inner = CreateWords(new[] { MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda }, seed);
            ChantPhraseOrchestrator.ProjectPhrase(inner, mode: TestMode, cellRng: new Random(0));
            Assert.NotNull(inner[1].Output);
            Assert.False(inner[1].EndAnchorIsMedialLanding);
            landings.Add(inner[1].Output!.Degrees[^1]);

            var last = CreateWords(new[] { MelodicSegmentKind.Tenor, MelodicSegmentKind.Cauda }, seed);
            ChantPhraseOrchestrator.ProjectPhrase(last, mode: TestMode, cellRng: new Random(0), isUnitFinalPhrase: true);
            Assert.NotNull(last[1].Output);
            Assert.Equal(contract.FinalisDegree, last[1].Output!.Degrees[^1]);
        }
        // Free endings: not all on the two degrees the retired fallback forced.
        Assert.Contains(landings, d => d != contract.TenorDegree && d != contract.MediantDegree);
    }

    private static IEnumerable<int> Enumerable25()
    {
        for (int seed = 0; seed < 25; seed++)
            yield return seed;
    }

    private static List<ChantWordProjector> CreateWords(
        IReadOnlyList<MelodicSegmentKind> kinds, int seed)
    {
        var rng = new Random(seed);
        var list = new List<ChantWordProjector>(kinds.Count);
        foreach (var kind in kinds)
        {
            list.Add(new ChantWordProjector
            {
                SegmentKind = kind,
                Texture = TextureState.SemiOrnate,
                Hint = RealizationHint.Stochastic,
                Mode = TestMode,
                FinalisMidi = 62,
                Rng = rng
            });
        }
        return list;
    }
}
