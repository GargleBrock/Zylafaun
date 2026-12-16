using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Covers the repercussion dial as a centonization search-and-assembly criterion
/// (2026-06-18): the dial becomes <see cref="CentoSelectionContext.DesiredTenorShare"/>
/// so a recitation slot is filled by authentic material whose reciting-tone fraction
/// matches the dial — and, when no single fragment covers a long recitation, by a
/// concatenation of fragments that spends the dial's tenor-note budget across the pieces.
/// </summary>
public class RepercussionCentoSearchTests : IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    private const int Mode = 1;                       // Dorian; tenor = degree 4 (A above D).
    private static int Tenor => ModalContract.Get(Mode).TenorDegree;

    /// <summary>Source returning an explicit fragment list verbatim for every bucket query.</summary>
    private sealed class ListFragmentSource(IReadOnlyList<CentoFragment> fragments) : ICentoFragmentSource
    {
        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind) => fragments;
    }

    private static CentoFragment Frag(string id, params int[] degrees) => new(
        Mode: Mode,
        Kind: CantusFunctionalKind.Mediation,
        Id: id,
        Label: id,
        Degrees: degrees.ToImmutableArray(),
        Volpiano: string.Empty,
        LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
        SourceMelodyId: string.Empty,
        SourcePitchRange: default,
            FlatClasses: ImmutableArray.Create(new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[degrees.Length]));

    private static double ShareOf(ImmutableArray<int> degrees)
        => degrees.IsDefaultOrEmpty ? 0.0 : (double)degrees.Count(d => d == Tenor) / degrees.Length;

    // ── A bucket bigger than the picker's top-K window, half all-tenor (share 1.0),
    //    half no-tenor (share 0.0), every fragment the same length so only the
    //    tenor-share penalty can separate them. With ≤ TopK candidates the picker
    //    keeps them all and samples uniformly, so the discriminating power only
    //    appears once the bucket exceeds the window — hence 13 of each. The two
    //    classes are INTERLEAVED so that when penalties tie (no signal) the picker's
    //    stable top-K cut still spans both classes — see the control test. ──
    private static ListFragmentSource SplitShareBucket()
    {
        var list = new List<CentoFragment>();
        for (int i = 0; i < 13; i++)
        {
            list.Add(Frag($"hi{i}", Tenor, Tenor, Tenor, Tenor)); // share 1.0
            list.Add(Frag($"lo{i}", 0, 1, 2, 1));                 // share 0.0
        }
        return new ListFragmentSource(list);
    }

    [Fact]
    public void Pick_HighDesiredTenorShare_SelectsRecitingFragments()
    {
        var picker = new CentoFragmentPicker(SplitShareBucket());
        var ctx = new CentoSelectionContext(TargetLength: 4, DesiredTenorShare: 1.0);

        for (int seed = 0; seed < 60; seed++)
        {
            var f = picker.Pick(Mode, CantusFunctionalKind.Mediation, ctx, new Random(seed));
            Assert.NotNull(f);
            Assert.Equal(1.0, ShareOf(f!.Degrees));
        }
    }

    [Fact]
    public void Pick_LowDesiredTenorShare_SelectsTravellingFragments()
    {
        var picker = new CentoFragmentPicker(SplitShareBucket());
        var ctx = new CentoSelectionContext(TargetLength: 4, DesiredTenorShare: 0.0);

        for (int seed = 0; seed < 60; seed++)
        {
            var f = picker.Pick(Mode, CantusFunctionalKind.Mediation, ctx, new Random(seed));
            Assert.NotNull(f);
            Assert.Equal(0.0, ShareOf(f!.Degrees));
        }
    }

    [Fact]
    public void Pick_NoTenorShareSignal_DrawsFromBothShareClasses()
    {
        // Control: without the signal the penalty is identical for every fragment, so the
        // picker's uniform sampling must surface BOTH share classes across seeds — proving
        // the discrimination in the two tests above is the tenor-share term, not the fixture.
        var picker = new CentoFragmentPicker(SplitShareBucket());
        var ctx = new CentoSelectionContext(TargetLength: 4); // no DesiredTenorShare

        var shares = new HashSet<double>();
        for (int seed = 0; seed < 60; seed++)
        {
            var f = picker.Pick(Mode, CantusFunctionalKind.Mediation, ctx, new Random(seed));
            shares.Add(ShareOf(f!.Degrees));
        }

        Assert.Contains(1.0, shares);
        Assert.Contains(0.0, shares);
    }

    // ── Concatenation fallback (Stage 3) ─────────────────────────────────────
    // All fragments hover on/under the tenor (legal recitation motion) so the
    // assembled word survives the gesture-gate without a re-walk. The hover uses
    // THREE pitches: a two-pitch-only bucket concatenates into collapsed
    // T/T-1 cycling past depth 5, which the D279 second amendment's corpus
    // ceiling now rejects at the gate (the seed-666 assembly artifact) — that
    // rejection is its own test in WalkerOrnamentAlternationCapTests.
    private static ListFragmentSource ShortHoverBucket()
        => new(new[] { Frag("a", Tenor, Tenor, Tenor - 1, Tenor), Frag("b", Tenor - 1, Tenor - 2, Tenor, Tenor) });

    private static ChantWordProjector RecitationProjector(MelodicSegmentKind kind, ICentoFragmentSource src, int target, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Centonize,
        Mode = Mode,
        FinalisMidi = 62,
        TargetDegreeCount = target,
        FragmentPicker = new CentoFragmentPicker(src),
        Rng = new Random(seed)
    };

    [Fact]
    public void Recitation_LongTarget_ConcatenatesBeyondAnySingleFragment()
    {
        // Tenor (Sustained) word, target 10, fragments only 4 notes long → the single pick
        // is materially short, so the assembly should splice several fragments together and
        // exceed the longest single fragment.
        bool sawConcatenated = false;
        for (int seed = 0; seed < 12; seed++)
        {
            var w = RecitationProjector(MelodicSegmentKind.Tenor, ShortHoverBucket(), target: 10, seed: seed);
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: Mode);

            Assert.NotNull(w.Output);
            if (w.Output!.Degrees.Length > 4)
                sawConcatenated = true;
        }

        Assert.True(sawConcatenated,
            "A long recitation target with only short fragments should assemble a concatenated cento longer than any single fragment.");
    }

    [Fact]
    public void Recitation_ShortTarget_StaysSingleFragment()
    {
        // Target 4 is below the concatenation floor; the common short-recitation path must
        // remain a single 4-note fragment.
        for (int seed = 0; seed < 12; seed++)
        {
            var w = RecitationProjector(MelodicSegmentKind.Tenor, ShortHoverBucket(), target: 4, seed: seed);
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: Mode);

            Assert.NotNull(w.Output);
            Assert.Equal(4, w.Output!.Degrees.Length);
        }
    }

    [Fact]
    public void NonRecitation_LongTarget_DoesNotConcatenate()
    {
        // An Opening (non-Sustained, non-cadential) word with the same long target must NOT
        // concatenate — the assembly is gated to recitation — so it stays a single fragment.
        for (int seed = 0; seed < 12; seed++)
        {
            var w = RecitationProjector(MelodicSegmentKind.Initium, ShortHoverBucket(), target: 10, seed: seed);
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: Mode);

            Assert.NotNull(w.Output);
            Assert.Equal(4, w.Output!.Degrees.Length);
        }
    }
}
