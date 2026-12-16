using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 6c (end-anchor): coverage of the four-step priority chain that
/// produces <see cref="CentoSelectionContext.DesiredClosingDegree"/>:
///   (1) per-call <see cref="ChantWordProjector.EndAnchorDegree"/> override,
///   (2) kind-level <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/>
///       resolved against the modal contract,
///   (3) <see cref="ChantWordProjector.NextWordOpeningHint"/> (forward lookahead),
///   (4) unset (legacy length-only picker overload).
/// </summary>
public class CentonizationEndAnchorWiringTests : System.IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    private sealed class ClosingFragmentSource : ICentoFragmentSource
    {
        public System.Collections.Generic.IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            // Many equal-length fragments differing only in their closing
            // degree. The picker's top-K (12) window only filters meaningfully
            // when there are more candidates than K, so we emit enough at each
            // closing degree to push the bias signal above sampling noise.
            // Step-oscillation around each closing (c+1 ↔ c), so every fragment is
            // walker-grammatical and the picker's closing-bias is what's under test — not
            // grammar. The old [2,c,2,c] shape made the close-5 fragment two consecutive
            // fourths (2↔5), which the authored gate now (correctly) rejects as angular.
            int[] closings = { 0, 3, 5 };
            for (int rep = 0; rep < 8; rep++)
                foreach (var c in closings)
                    yield return MakeFragment($"close-{c}-{rep}", mode, kind, c + 1, c, c + 1, c);
        }

        private static CentoFragment MakeFragment(string id, int mode, CantusFunctionalKind kind, params int[] degrees) => new(
            Mode: mode,
            Kind: kind,
            Id: id,
            Label: id,
            Degrees: degrees.ToImmutableArray(),
            Volpiano: string.Empty,
            LeadingDashCounts: ImmutableArray.Create(new byte[degrees.Length]),
            SourceMelodyId: string.Empty,
            SourcePitchRange: default,
            FlatClasses: ImmutableArray.Create(new Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference.StoredFlatClass[degrees.Length]));
    }

    [Fact]
    public void TerminalKind_PreferredClosingAnchor_IsFinalis()
    {
        // Terminal category default closing anchor is Finalis (degree 0).
        var terminationBehavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Termination);
        Assert.Equal(MelodicAnchor.Finalis, terminationBehavior.PreferredClosingAnchor);

        var resolved = MelodicAnchorResolver.Resolve(
            terminationBehavior.PreferredClosingAnchor,
            ModalContract.Get(1),
            previousTailDegree: null);
        Assert.Equal(0, resolved);
    }

    [Fact]
    public void NonTerminalKinds_PreferredClosingAnchor_DefaultNone()
    {
        // Body / sustained / opening / appendage kinds have no closing anchor —
        // they should not bias the picker's closing-degree ranking. Inflection
        // kinds (Mediatio, Flexa, Preparatio) are excluded from this assertion
        // because the registry deliberately assigns them a soft Tenor-based
        // closing anchor per the Inflection-category defaults — see
        // MelodicSegmentBehaviorRegistry.CreateBehavior's PreferredClosingAnchor
        // switch and the surrounding doc comment.
        Assert.Equal(MelodicAnchor.None,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Body).PreferredClosingAnchor);
        Assert.Equal(MelodicAnchor.None,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Tenor).PreferredClosingAnchor);
        Assert.Equal(MelodicAnchor.None,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Initium).PreferredClosingAnchor);
        Assert.Equal(MelodicAnchor.None,
            MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Cauda).PreferredClosingAnchor);
    }

    [Fact]
    public void InflectionWord_KindClosingAnchor_DrivesPickerToCloseOnTenorMinusOne()
    {
        // Single Flexa word, no per-call override, no next-word hint (it's the
        // only word in the phrase). Flexa's kind-level PreferredClosingAnchor
        // = TenorMinusOne; in mode 1 the tenor is degree 4, so the resolved
        // anchor is degree 3. The picker should steer the chosen fragment to
        // close on degree 3 the majority of the time. We sample many seeds
        // because CentoFragmentPicker takes top-K then uniformly samples
        // within the window — a single seed cannot prove anchor influence,
        // but the distribution of closings can.
        //
        // Termination cannot be used here (or in the override / lookahead
        // companion tests): MelodicSegmentToCellSlot.TryMap returns a
        // resolved cell slot for terminal kinds, so the cell layer intercepts
        // before the centonization picker is ever reached. Flexa maps to
        // null, so the picker is the realization path under test.
        int closeOnThree = 0, closeOnOther = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var picker = new CentoFragmentPicker(new ClosingFragmentSource());
            var w = MakeCentonizingProjector(MelodicSegmentKind.Flexa, picker, seed);
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: 1);
            Assert.NotNull(w.Output);
            if (w.Output!.Degrees[^1] == 3) closeOnThree++; else closeOnOther++;
        }

        // Without anchor influence, closings would be uniform across the 3
        // candidates (~33% on degree 3). With the anchor lowering the penalty
        // of close-3 to zero, a strong majority must close on TenorMinusOne.
        Assert.True(closeOnThree > closeOnOther,
            $"Kind-level TenorMinusOne anchor should bias closings toward 3; got close-3={closeOnThree}, other={closeOnOther}.");
    }

    [Fact]
    public void EndAnchorDegree_Override_TakesPriorityOverKindAnchor()
    {
        // Flexa kind has PreferredClosingAnchor = TenorMinusOne (resolves to
        // degree 3 in mode 1). The per-call EndAnchorDegree = 5 must override
        // and bias the picker toward closing on 5, not 3. Asserted
        // statistically across many seeds (see
        // InflectionWord_KindClosingAnchor for rationale). Flexa is used
        // because its slot mapping is null — Termination would be intercepted
        // by the cell layer before the picker runs.
        int closeOnFive = 0, closeOnThree = 0, closeOnOther = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var picker = new CentoFragmentPicker(new ClosingFragmentSource());
            var w = MakeCentonizingProjector(MelodicSegmentKind.Flexa, picker, seed);
            w.EndAnchorDegree = 5;
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: 1);
            Assert.NotNull(w.Output);
            int last = w.Output!.Degrees[^1];
            if (last == 5) closeOnFive++;
            else if (last == 3) closeOnThree++;
            else closeOnOther++;
        }

        // Override drives the bias toward 5; closings on 3 should NOT dominate
        // (which is what would happen if the kind anchor still won) and
        // closings on 5 should be the plurality.
        Assert.True(closeOnFive > closeOnThree,
            $"Per-call EndAnchorDegree=5 should override kind-level TenorMinusOne anchor; " +
            $"got close-5={closeOnFive}, close-3={closeOnThree}, other={closeOnOther}.");
    }

    [Fact]
    public void KindClosingAnchor_TakesPriorityOverNextWordOpeningHint()
    {
        // Word 1 = Flexa (closing anchor TenorMinusOne = 3 in mode 1).
        // Word 2 = Opening (opening anchor Finalis = 0 in mode 1).
        // The kind anchor must take priority over the forward-lookahead hint:
        // closings on 3 should dominate, not closings on 0 (which is where
        // the lookahead would steer the picker if it won).
        //
        // Opening is used as word 2 instead of Tenor: Tenor's opening anchor
        // (degree 4) is equidistant from candidates 3 and 5 in the
        // ClosingFragmentSource, so a lookahead win would be indistinguishable
        // from a kind-anchor win. Opening's anchor (degree 0) cleanly
        // separates the two outcomes. Word 1 uses Flexa rather than
        // Termination so the cell layer does not intercept.
        int closeOnThree = 0, closeOnZero = 0, closeOnOther = 0;
        int? observedHint = null;
        for (int seed = 0; seed < 60; seed++)
        {
            var picker = new CentoFragmentPicker(new ClosingFragmentSource());
            var w1 = MakeCentonizingProjector(MelodicSegmentKind.Flexa, picker, seed);
            var w2 = MakeStochasticProjector(MelodicSegmentKind.Initium, seed + 1000);
            ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);
            observedHint ??= w1.NextWordOpeningHint;
            Assert.NotNull(w1.Output);
            int last = w1.Output!.Degrees[^1];
            if (last == 3) closeOnThree++;
            else if (last == 0) closeOnZero++;
            else closeOnOther++;
        }

        // Sanity: the lookahead hint really did flow through.
        Assert.Equal(0, observedHint);

        // If the hint had won, close-0 (the lookahead target) would dominate.
        // Since the kind anchor wins, close-3 must dominate instead.
        Assert.True(closeOnThree > closeOnZero,
            $"Kind anchor (TenorMinusOne=3) should win over lookahead hint (Finalis=0); " +
            $"got close-3={closeOnThree}, close-0={closeOnZero}, other={closeOnOther}.");
    }

    [Fact]
    public void NoAnchorAndNoHint_PhraseFinalWord_GetsNoMedialClosureAnchor()
    {
        // D532 (2026-11-19): the medial-closure fallback (2026-06-10, made binding by ISS-106
        // on 2026-07-11) is retired. A phrase-final word with no cadential role in its phrase,
        // no per-call anchor, no kind-level closing anchor and no lookahead is no longer landed
        // on the tenor or the mediant: the corpus's phrases mostly end on an ordinary word, on
        // the final 29.4% of the time and the reciting tone 16.1%. The word is made as any
        // other (an authored fragment may close where it closes).
        var picker = new CentoFragmentPicker(new ClosingFragmentSource());
        var w = MakeCentonizingProjector(MelodicSegmentKind.Body, picker, seed: 701);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w }, mode: 1);

        Assert.Null(w.PreviousTailDegree);
        Assert.Null(w.NextWordOpeningHint);
        Assert.Null(w.EndAnchorDegree);
        Assert.False(w.EndAnchorIsMedialLanding);
        Assert.NotNull(w.Output);
    }

    private static ChantWordProjector MakeCentonizingProjector(MelodicSegmentKind kind, CentoFragmentPicker picker, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Centonize,
        Mode = 1,
        FinalisMidi = 62,
        TargetDegreeCount = 4,
        FragmentPicker = picker,
        Rng = new System.Random(seed)
    };

    private static ChantWordProjector MakeStochasticProjector(MelodicSegmentKind kind, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        Mode = 1,
        FinalisMidi = 62,
        Rng = new System.Random(seed)
    };
}
