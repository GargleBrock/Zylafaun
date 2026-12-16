using System;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D279 second amendment (2026-09-04): the recitation ornament's two-pitch cycling
/// is capped at the corpus depth. The first amendment removed the period-2 wobble
/// bans inside the ornament scope with no replacement ceiling; the corpus's
/// tenor-scope alternations (413 segments over 658 mode-known chants) reach depth 5
/// in 1.7% and depth 6 NEVER, so the cap's fresh default is 5. The bare-record
/// value is 0 (uncapped) so every pre-knob recipe rehydrates to the old behavior
/// and stored melodies regenerate byte-identically.
/// </summary>
public class WalkerOrnamentAlternationCapTests
{
    [Fact]
    public void FreshDefault_IsTheCorpusCeiling_BareRecordIsUncapped()
    {
        Assert.Equal(5, WalkerRecitationParameters.CorpusOrnamentAlternationDepthCap);
        Assert.Equal(5, WalkerParameters.Default.Recitation.OrnamentAlternationDepthCap);
        // The bare record is what an old recipe's JSON (no such field) rehydrates
        // to — uncapped, the pre-knob world.
        Assert.Equal(0, new WalkerRecitationParameters().OrnamentAlternationDepthCap);
    }

    [Fact]
    public void OldRecipeJson_RehydratesUncapped_FreshDefaultRoundTrips()
    {
        // A stored record from before the field existed carries no such property.
        var old = JsonSerializer.Deserialize<WalkerParameters>("{}");
        Assert.NotNull(old);
        Assert.Equal(0, old!.Recitation.OrnamentAlternationDepthCap);

        // A record saved from a fresh suite carries the corpus default and keeps it.
        string json = JsonSerializer.Serialize(WalkerParameters.Default);
        var round = JsonSerializer.Deserialize<WalkerParameters>(json);
        Assert.Equal(5, round!.Recitation.OrnamentAlternationDepthCap);
    }

    [Fact]
    public void Override_AppliesAndReportsNonEmpty()
    {
        var ov = new WalkerParameterOverrides { OrnamentAlternationDepthCap = 3 };
        Assert.False(ov.IsEmpty);
        Assert.Equal(3, ov.Apply(WalkerParameters.Default).Recitation.OrnamentAlternationDepthCap);
        // An empty override leaves the base value standing.
        Assert.Equal(5, new WalkerParameterOverrides()
            .Apply(WalkerParameters.Default).Recitation.OrnamentAlternationDepthCap);
    }

    /// <summary>Deepest collapsed two-pitch alternation in the word — the corpus
    /// probe's own definition (adjacent equal degrees collapse to one sounding).</summary>
    private static int DeepestAlternation(System.Collections.Immutable.ImmutableArray<int> word)
    {
        var c = new System.Collections.Generic.List<int>();
        foreach (int d in word)
            if (c.Count == 0 || c[^1] != d) c.Add(d);
        int deepest = 0, i = 0;
        while (i + 2 < c.Count)
        {
            if (c[i + 2] != c[i] || c[i + 1] == c[i]) { i++; continue; }
            int x = c[i], y = c[i + 1];
            int j = i + 2;
            while (j + 1 < c.Count && c[j + 1] == (c[j] == x ? y : x)) j++;
            deepest = Math.Max(deepest, j - i + 1);
            i = j;
        }
        return deepest;
    }

    [Fact]
    public void RecitationWalks_UnderTheFreshDefault_NeverCyclePastDepth5()
    {
        // The amendment's obligation: over the calibration-sized sweep, no
        // recitation walk cycles two pitches past the corpus ceiling. (Below the
        // tenor the un-yielded period-2 bans already stop at shallower depth, so
        // the whole word is checkable.)
        for (int mode = 1; mode <= 8; mode++)
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var word = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Tenor, TextureState.SemiOrnate,
                    null, 10, new Random(seed));
                if (word.IsDefaultOrEmpty) continue;
                int deepest = DeepestAlternation(word);
                Assert.True(deepest <= 5,
                    $"mode {mode} seed {seed}: [{string.Join(",", word)}] cycles to depth {deepest}");
            }
        }
    }

    // ── The gate half: assembled corpus material honors the same ceiling ──
    //
    // The seed-666 finding: the depth-9 A-G oscillation (word ab605a7e) was NOT a
    // walker walk — its role annotation reads origin=CorpusFragment, and it holds a
    // non-tenor 67-67 repeat no walker rule admits. It was a CONCATENATED cento
    // supply whose slice-join cycled past anything a single corpus word does. The
    // walker alone cannot exceed depth 5 even uncapped (the 5-note mirror ban and
    // the framing grammar stop it — measured over 1,600 uncapped walks), so the cap
    // must bind at the authored-material gate, where such assemblies are judged.

    private static MelodicSegmentRequest RecitationRequest(
        MelodicSegmentKind kind = MelodicSegmentKind.Tenor)
        => new()
        {
            SegmentKind = kind,
            Behavior = MelodicSegmentBehaviorRegistry.ForKind(kind),
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            Hint = RealizationHint.Centonize,
            TargetDegreeCount = 8,
            Rng = new Random(1)
        };

    // Mode 1 (tenor degree 4): a stepwise tenor oscillation cycling to collapsed
    // depth 6 — clean under every other hard rule (steps only, no tritone).
    private static readonly System.Collections.Immutable.ImmutableArray<int> Depth6Cycling =
        [4, 3, 4, 3, 4, 3];

    [Fact]
    public void Gate_RejectsAssembledRecitationCycling_PastTheCap()
    {
        // Under the fresh Default (cap 5) the gate refuses the assembly; the
        // realization chain then falls through toward the walker, whose own
        // candidates honor the same knob.
        Assert.True(DefaultMelodicSegmentBehavior.ViolatesHardCentoGrammar(
            RecitationRequest(), Depth6Cycling));
    }

    [Fact]
    public void Gate_CapZero_AcceptsTheOldWorld()
    {
        // A pre-knob recipe rehydrates cap 0: the same assembly passes the gate
        // exactly as it did before the knob existed, so stored assets reproduce.
        using var scope = WalkerParameters.BeginScope(new WalkerParameters());
        Assert.False(DefaultMelodicSegmentBehavior.ViolatesHardCentoGrammar(
            RecitationRequest(), Depth6Cycling));
    }

    [Fact]
    public void Gate_CapsRecitationWordsOnly()
    {
        // A non-recitation word with the same cycling is not this knob's business
        // (cell words carry D280's own gate cap; other kinds stay as they were).
        Assert.False(DefaultMelodicSegmentBehavior.ViolatesHardCentoGrammar(
            RecitationRequest(MelodicSegmentKind.Cauda), Depth6Cycling));
    }

    [Fact]
    public void DepthHelper_ReadsTheSeed666WordAsNine()
    {
        // The audited word ab605a7e verbatim (pitches work as degrees for the
        // helper — it only compares values): collapsed A-G cycling of depth 9.
        System.Collections.Immutable.ImmutableArray<int> word =
            [69, 70, 69, 67, 69, 67, 67, 69, 67, 69, 67, 69, 70];
        Assert.Equal(9, StochasticWordGenerator.DeepestCollapsedTwoPitchAlternation(word));
    }
}
