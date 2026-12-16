using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Orchestrator wiring for the Preparatio lead-in (ISS-074 follow-up). The
/// per-kind PreferredOpeningAnchor left a Preparatio before a Termination with a
/// NULL forward hint (terminal kinds publish no opening anchor), so it could not
/// prepare the cadence. The orchestrator now overlays a kind-aware lead-in target
/// for a Preparatio current word, and mirrors it onto the walker's join anchor.
/// </summary>
public class PreparationLeadInWiringTests
{
    [Fact]
    public void Preparatio_BeforeTermination_GetsMediantLeadIn_NotNull()
    {
        // The blind-spot case: [Preparatio, Termination] in one phrase. Word 1 must
        // now carry a non-null lead-in — the pre-cadential mediant — where before it
        // was null (Termination's PreferredOpeningAnchor is None).
        var prep = Make(MelodicSegmentKind.Preparatio, seed: 1);
        var term = Make(MelodicSegmentKind.Termination, seed: 2);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { prep, term }, mode: 1);

        Assert.Equal(ModalContract.Get(1).MediantDegree, prep.NextWordOpeningHint);
    }

    [Fact]
    public void Preparatio_BeforeRecitation_LeadsToTheTenor()
    {
        var prep = Make(MelodicSegmentKind.Preparatio, seed: 3);
        var tenor = Make(MelodicSegmentKind.Tenor, seed: 4);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { prep, tenor }, mode: 1);

        Assert.Equal(ModalContract.Get(1).TenorDegree, prep.NextWordOpeningHint);
    }

    [Fact]
    public void NonPreparatio_CurrentWord_IsUnaffected_TerminalSuccessorStaysNull()
    {
        // The lead-in is scoped to Preparatio. A Tenor before a Termination keeps the
        // legacy behavior: Termination's anchor is None, so the hint stays null (no
        // invented anchor) — the contract CentonizationNextWordHintWiringTests pins.
        var tenor = Make(MelodicSegmentKind.Tenor, seed: 5);
        var term = Make(MelodicSegmentKind.Termination, seed: 6);

        ChantPhraseOrchestrator.ProjectPhrase(new[] { tenor, term }, mode: 1);

        Assert.Null(tenor.NextWordOpeningHint);
    }

    private static ChantWordProjector Make(MelodicSegmentKind kind, int seed) => new()
    {
        SegmentKind = kind,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        Mode = 1,
        FinalisMidi = 62,
        Rng = new System.Random(seed)
    };
}
