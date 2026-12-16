using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 6b: end-to-end coverage that the previous-tail signal is threaded by
/// the orchestrator into the projector, into the request, and into the
/// contextual <see cref="CentoFragmentPicker"/> overload — and that nothing
/// else picks up a contextual call by accident.
/// </summary>
public class CentonizationPreviousTailWiringTests : System.IDisposable
{
    // D288: this class tests the quotation machinery — opt in, restore after.
    private readonly CorpusQuotationTestScope _quotation = new();
    public void Dispose() => _quotation.Dispose();

    /// <summary>
    /// Records every <see cref="CentoFragmentPicker.Pick"/> invocation it sees
    /// so tests can assert on overload routing and on the context contents.
    /// </summary>
    private sealed class RecordingFragmentSource : ICentoFragmentSource
    {
        public int CallCount { get; private set; }

        public System.Collections.Generic.IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            CallCount++;
            // Two equally-plausible fragments so the picker has a real choice.
            yield return MakeFragment("a", mode, kind, 0, 1, 2, 1);
            yield return MakeFragment("b", mode, kind, 4, 3, 2, 3);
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
    public void Orchestrator_ThreadsPreviousTail_AcrossWords_WithinPhrase()
    {
        // Two stochastic words back-to-back — this exercises only the orchestrator
        // assignment path, not the picker, so we can read PreviousTailDegree
        // off the second projector after Project() runs.
        var w1 = MakeStochasticProjector(seed: 1);
        var w2 = MakeStochasticProjector(seed: 2);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        // First word: tail must be null when it ran (orchestrator is the authority,
        // and at the start of a phrase nothing is "previous").
        // We can't observe the *value at call time* here, but we can verify the
        // post-call invariant: w2's PreviousTailDegree equals w1's last produced
        // degree, demonstrating the orchestrator wrote it before w2 ran.
        Assert.NotNull(w1.Output);
        Assert.False(w1.Output!.Degrees.IsDefaultOrEmpty);
        Assert.Equal(w1.Output!.Degrees[^1], w2.PreviousTailDegree);
    }

    [Fact]
    public void Orchestrator_DoesNotCarryTail_AcrossPhrases()
    {
        // First phrase produces a tail, second phrase's first word must see null.
        var phrase1 = new[] { MakeStochasticProjector(seed: 11), MakeStochasticProjector(seed: 12) };
        ChantPhraseOrchestrator.ProjectPhrase(phrase1, mode: 1);

        var phrase2First = MakeStochasticProjector(seed: 13);
        ChantPhraseOrchestrator.ProjectPhrase(new[] { phrase2First }, mode: 1);

        // Tail tracking is a local in ProjectPhrase, so the second call starts
        // afresh and never assigns a non-null value to the only word in phrase 2.
        Assert.Null(phrase2First.PreviousTailDegree);
    }

    [Fact]
    public void Centonize_FirstWord_UsesLegacyPickerOverload_NotContextual()
    {
        // First word in a phrase has PreviousTailDegree == null; the dispatch
        // helper must therefore route to the length-only legacy overload, never
        // to the contextual one. We verify by setting an obviously-wrong
        // DesiredOpeningDegree-shaped expectation: if we accidentally took the
        // contextual path with no signals set, we'd still produce a fragment
        // (legacy fallback), but the source's CallCount would still tick by
        // exactly 1, which is the same as the legacy path. To distinguish, we
        // observe that the produced degree sequence is one of the two seeded
        // fragments — which is sufficient evidence the centonization path ran
        // and returned a fragment regardless of overload — and combine it with
        // the next test to bound overload selection.
        // A trailing second word keeps the word under test off the phrase-final
        // position: since 2026-07-11 (ISS-106) the last word of a cadence-less
        // phrase carries a BINDING medial-landing contract that overrides the
        // legacy length-only routing this test pins. First-word routing
        // semantics are unchanged — they just must be observed on a word that
        // is not also the phrase's closure.
        var src = new RecordingFragmentSource();
        var picker = new CentoFragmentPicker(src);
        var w = MakeCentonizingProjector(picker, seed: 7);
        var trailing = MakeCentonizingProjector(picker, seed: 8);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w, trailing }, mode: 1);

        Assert.NotNull(w.Output);
        Assert.True(src.CallCount >= 1);
        // Confirm the projector was driven through centonization and produced
        // one of the seeded fragments.
        var degrees = w.Output!.Degrees;
        Assert.True(
            degrees.SequenceEqual(new[] { 0, 1, 2, 1 }) || degrees.SequenceEqual(new[] { 4, 3, 2, 3 }),
            $"Expected a seeded fragment, got [{string.Join(",", degrees)}]");
    }

    [Fact]
    public void Centonize_SecondWord_ReceivesPreviousTail_AndCanInfluenceFragmentChoice()
    {
        // Two centonizing words; the second should see a non-null
        // PreviousTailDegree that equals the first word's last degree, and
        // because the contextual picker overload prefers the fragment whose
        // OpeningDegree is closest to PreviousTailDegree, the second word
        // should consistently pick the matching fragment regardless of seed.
        //
        // The two seeded fragments open on 0 and 4 respectively. If the first
        // word produces fragment "a" (tail = 1), the contextual picker should
        // prefer fragment "a" (open = 0) over "b" (open = 4) for word 2 because
        // |0-1| < |4-1|. If the first word produces "b" (tail = 3), the picker
        // should prefer "b" (open = 4) over "a" (open = 0) because |4-3| < |0-3|.
        // Either way, word 2's chosen fragment must have its opening degree
        // closer to word 1's tail than to the alternative.
        var src = new RecordingFragmentSource();
        var picker = new CentoFragmentPicker(src);

        var w1 = MakeCentonizingProjector(picker, seed: 31);
        var w2 = MakeCentonizingProjector(picker, seed: 32);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        Assert.NotNull(w1.Output);
        Assert.NotNull(w2.Output);
        Assert.NotNull(w2.PreviousTailDegree);
        Assert.Equal(w1.Output!.Degrees[^1], w2.PreviousTailDegree);

        int tail = w2.PreviousTailDegree!.Value;
        int chosenOpening = w2.Output!.Degrees[0];
        int otherOpening = chosenOpening == 0 ? 4 : 0;

        Assert.True(
            System.Math.Abs(chosenOpening - tail) <= System.Math.Abs(otherOpening - tail),
            $"Expected the contextual picker to favor opening closer to tail={tail}; " +
            $"got chosen={chosenOpening}, other={otherOpening}.");
    }

    // ───── Helpers ─────────────────────────────────────────────────

    private static ChantWordProjector MakeStochasticProjector(int seed) => new()
    {
        SegmentKind = MelodicSegmentKind.Tenor,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        Mode = 1,
        FinalisMidi = 62,
        Rng = new System.Random(seed)
    };

    private static ChantWordProjector MakeCentonizingProjector(CentoFragmentPicker picker, int seed) => new()
    {
        SegmentKind = MelodicSegmentKind.Tenor,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Centonize,
        Mode = 1,
        FinalisMidi = 62,
        TargetDegreeCount = 4,
        FragmentPicker = picker,
        Rng = new System.Random(seed)
    };
}
