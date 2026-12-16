using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

public class MediatioPromotionServiceTests
{
    private static ChantWordProjector W(MelodicSegmentKind kind, int? endAnchor = null)
        => new()
        {
            SegmentKind = kind,
            EndAnchorDegree = endAnchor,
        };

    [Fact]
    public void Promote_NoCandidates_ReturnsMinusOne_AndLeavesAllRolesAtDefault()
    {
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Tenor),
            W(MelodicSegmentKind.Body),
        };

        int idx = new MediatioPromotionService().PromoteMediatio(words);

        Assert.Equal(-1, idx);
        foreach (var w in words)
            Assert.Equal(CadentialEventRole.InternalCadentialEvent, w.CadentialRole);
    }

    [Fact]
    public void Promote_SingleMediatioCandidate_PromotesIt()
    {
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Body),
            W(MelodicSegmentKind.Mediatio, endAnchor: 4),  // tenor arrival
            W(MelodicSegmentKind.Body),
            W(MelodicSegmentKind.Body),
        };

        int idx = new MediatioPromotionService().PromoteMediatio(words);

        Assert.Equal(2, idx);
        Assert.Equal(CadentialEventRole.Mediatio, words[2].CadentialRole);
    }

    [Fact]
    public void Promote_TwoMediatios_BothKeepTheirRole_AndOtherMedialShapesAreDemoted()
    {
        // D532: every Mediatio-kind word is a Mediatio, wherever it stands (before, at most
        // one per phrase won a scored contest and the other was demoted). A Flexa in the same
        // phrase does not compete and is demoted to a local cadence.
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Mediatio, endAnchor: 4),
            W(MelodicSegmentKind.Flexa),
            W(MelodicSegmentKind.Mediatio, endAnchor: 4),
            W(MelodicSegmentKind.Body),
        };

        int idx = new MediatioPromotionService().PromoteMediatio(words);

        Assert.Equal(3, idx);
        Assert.Equal(CadentialEventRole.Mediatio, words[1].CadentialRole);
        Assert.Equal(CadentialEventRole.Mediatio, words[3].CadentialRole);
        Assert.Equal(CadentialEventRole.InternalCadentialEvent, words[2].CadentialRole);
        Assert.Equal(InternalCadentialKind.LocalCadence, words[2].InternalCadentialKind);
    }

    [Fact]
    public void Promote_EveryClosingWord_IsATerminatio_WhereverItStands()
    {
        // D532: a closing word inside the phrase is a Terminatio too (before, only the last
        // one was; the others got no cell and missed the final).
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Termination, endAnchor: 0),
            W(MelodicSegmentKind.Body),
            W(MelodicSegmentKind.Termination, endAnchor: 0),
        };

        new MediatioPromotionService().PromoteMediatio(words);

        Assert.Equal(CadentialEventRole.Terminatio, words[1].CadentialRole);
        Assert.Equal(CadentialEventRole.Terminatio, words[3].CadentialRole);
    }

    [Fact]
    public void Promote_TerminalShape_TaggedAsTerminatio_AndExcludedFromMediatioCompetition()
    {
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Mediatio, endAnchor: 4),
            W(MelodicSegmentKind.Termination, endAnchor: 0),
        };

        new MediatioPromotionService().PromoteMediatio(words);

        Assert.Equal(CadentialEventRole.Terminatio, words[2].CadentialRole);
        Assert.Equal(CadentialEventRole.Mediatio, words[1].CadentialRole);
    }

    [Fact]
    public void Promote_ScoreBelowThreshold_NoMediatioPromoted()
    {
        // Only candidate is a Preparatio at the very end with no continuation:
        // ductus weight is low (0.2 * 0.35 = 0.07), continuation evidence is 0
        // (no words after it), placement is also weak. With a high threshold
        // we force "no Mediatio" outcome.
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Initium),
            W(MelodicSegmentKind.Body),
            W(MelodicSegmentKind.Preparatio),
        };

        var svc = new MediatioPromotionService { PromotionThreshold = 0.95 };
        int idx = svc.PromoteMediatio(words);

        Assert.Equal(-1, idx);
        foreach (var w in words)
            Assert.NotEqual(CadentialEventRole.Mediatio, w.CadentialRole);
        Assert.Equal(CadentialEventRole.InternalCadentialEvent, words[2].CadentialRole);
        Assert.Equal(InternalCadentialKind.LocalCadence, words[2].InternalCadentialKind);
    }

    [Fact]
    public void Promote_NearTie_StillProducesSingleWinner()
    {
        // In a phrase with no Mediatio-kind word, two near-equal other medial shapes still
        // resolve to exactly one Mediatio role (D532 keeps the contest for them). The
        // runner-up diagnostic is logged via TraceLogger (not asserted here).
        var words = new List<ChantWordProjector>
        {
            W(MelodicSegmentKind.Flexa, endAnchor: 4),
            W(MelodicSegmentKind.Body),
            W(MelodicSegmentKind.Flexa, endAnchor: 4),
            W(MelodicSegmentKind.Body),
        };

        new MediatioPromotionService().PromoteMediatio(words, phraseLabel: "near-tie-test");

        int mediatioCount = 0;
        foreach (var w in words)
            if (w.CadentialRole == CadentialEventRole.Mediatio) mediatioCount++;
        Assert.Equal(1, mediatioCount);
    }
}
