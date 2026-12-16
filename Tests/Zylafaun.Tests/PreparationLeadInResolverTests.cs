using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Unit coverage for <see cref="PreparationLeadInResolver"/> (ISS-074 follow-up):
/// a Preparatio's forward target is derived from the KIND of the word that
/// follows it, so it genuinely prepares whatever comes next — and, crucially, it
/// resolves a target even when the next kind is a Termination (the blind spot the
/// per-kind PreferredOpeningAnchor left null).
/// </summary>
public class PreparationLeadInResolverTests
{
    private static readonly ModalContract Mode1 = ModalContract.Get(1);

    [Fact]
    public void Terminal_Successor_TargetsThePreCadentialMediant()
    {
        // The canonical pairing the old per-kind anchor could not see: a Preparatio
        // before a Termination now aims at the mediant, poised above the final.
        Assert.Equal(Mode1.MediantDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Termination, Mode1));
        Assert.Equal(Mode1.MediantDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.FinalisLandingClosure, Mode1));
    }

    [Fact]
    public void RecitationAndBodyAndInflection_Successors_TargetTheTenor()
    {
        Assert.Equal(Mode1.TenorDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Tenor, Mode1));
        Assert.Equal(Mode1.TenorDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Body, Mode1));
        Assert.Equal(Mode1.TenorDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Mediatio, Mode1));
    }

    [Fact]
    public void Opening_Successor_TargetsTheFinalis()
    {
        Assert.Equal(Mode1.FinalisDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Initium, Mode1));
    }

    [Fact]
    public void Appendage_Successor_TreatedLikeATerminal()
    {
        // A Cauda after a Preparatio sits past the cadence; preparing it like a
        // terminal (deliver to the mediant) keeps the Preparatio out of the final.
        Assert.Equal(Mode1.MediantDegree,
            PreparationLeadInResolver.Resolve(MelodicSegmentKind.Cauda, Mode1));
    }
}
