using System.Threading;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 6c (forward-lookahead): coverage that the orchestrator threads the
/// next-word opening hint into word i, clears it for the final word of a
/// phrase, and never carries it across phrase boundaries. Mirrors the
/// authority/scoping pattern asserted by
/// <see cref="CentonizationPreviousTailWiringTests"/> for the previous-tail
/// signal.
/// </summary>
public class CentonizationNextWordHintWiringTests
{
    [Fact]
    public void Orchestrator_ThreadsNextWordOpeningHint_FromNextWordKindAnchor()
    {
        // Word 1 = Tenor (no special opening anchor on its own — irrelevant
        // to this test). Word 2 = Initium, whose category-default
        // PreferredOpeningAnchor is Finalis. So when projecting word 1, the
        // orchestrator should resolve Initium's anchor against mode 1 and
        // assign Finalis (degree 0) to word 1's NextWordOpeningHint.
        var w1 = MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 1);
        var w2 = MakeStochasticProjector(MelodicSegmentKind.Initium, seed: 2);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        var initiumBehavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Initium);
        Assert.Equal(MelodicAnchor.Finalis, initiumBehavior.PreferredOpeningAnchor);

        var expected = MelodicAnchorResolver.Resolve(
            initiumBehavior.PreferredOpeningAnchor,
            ModalContract.Get(1),
            previousTailDegree: null);
        Assert.NotNull(expected);
        Assert.Equal(expected, w1.NextWordOpeningHint);
    }

    [Fact]
    public void Orchestrator_LeavesNextWordOpeningHintNull_OnFinalWordOfPhrase()
    {
        // Two-word phrase. Word 2 is the final word, so its NextWordOpeningHint
        // must remain null after ProjectPhrase — there is no word 3 to peek at,
        // and the hint must never look past the phrase boundary.
        var w1 = MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 11);
        var w2 = MakeStochasticProjector(MelodicSegmentKind.Termination, seed: 12);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        Assert.Null(w2.NextWordOpeningHint);
    }

    [Fact]
    public void Orchestrator_DoesNotCarryNextWordOpeningHint_AcrossPhrases()
    {
        // First phrase ends with a hint potentially set on its non-final words.
        // The second phrase's only word is also the final word of its own
        // phrase, so its hint must be null — proving the hint is not a
        // process-global state that bleeds across ProjectPhrase calls.
        var phrase1 = new[]
        {
            MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 21),
            MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 22)
        };
        ChantPhraseOrchestrator.ProjectPhrase(phrase1, mode: 1);

        var phrase2First = MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 23);
        ChantPhraseOrchestrator.ProjectPhrase(new[] { phrase2First }, mode: 1);

        Assert.Null(phrase2First.NextWordOpeningHint);
    }

    [Fact]
    public void Orchestrator_LeavesNextWordOpeningHintNull_WhenNextKindAnchorIsNone()
    {
        // Most kinds (body / inflection / terminal / appendage by default)
        // have PreferredOpeningAnchor == None, so the resolver returns null
        // and the orchestrator must propagate that null through to the
        // previous word's hint slot — no "fallback" anchor is invented.
        var w1 = MakeStochasticProjector(MelodicSegmentKind.Tenor, seed: 31);
        var w2 = MakeStochasticProjector(MelodicSegmentKind.Body, seed: 32);

        var corpusBehavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Body);
        Assert.Equal(MelodicAnchor.None, corpusBehavior.PreferredOpeningAnchor);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { w1, w2 }, mode: 1);

        Assert.Null(w1.NextWordOpeningHint);
    }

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
