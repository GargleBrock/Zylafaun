using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for <see cref="MelodicSegmentToCellSlot"/>. This mapping is the
/// policy seam between the structural word-kind vocabulary and the cell layer;
/// regressing it would silently route cadential intent to the wrong cells (or
/// to no cells at all), so each covered kind is pinned individually.
/// </summary>
public class MelodicSegmentToCellSlotTests
{
    [Fact]
    public void Mediatio_Maps_To_Mediatio_Tenor()
    {
        var slot = MelodicSegmentToCellSlot.TryMap(MelodicSegmentKind.Mediatio, mode: 1);

        Assert.NotNull(slot);
        Assert.Equal(1, slot!.Mode);
        Assert.Equal(CellFunction.Mediatio, slot.Function);
        Assert.Equal(CellTargetRole.Tenor, slot.TargetRole);
    }

    [Fact]
    public void Preparatio_Maps_To_Preparatio_Tenor()
    {
        // Preparatio is intentionally uncovered in the built-in catalog; the
        // mapping still hands the planner a valid request so callers receive a
        // structured Missing rather than a silent null.
        var slot = MelodicSegmentToCellSlot.TryMap(MelodicSegmentKind.Preparatio, mode: 3);

        Assert.NotNull(slot);
        Assert.Equal(CellFunction.Preparatio, slot!.Function);
        Assert.Equal(CellTargetRole.Tenor, slot.TargetRole);
    }

    [Theory]
    [InlineData(MelodicSegmentKind.Termination)]
    [InlineData(MelodicSegmentKind.FinalisLandingClosure)]
    [InlineData(MelodicSegmentKind.EmphaticFinalisLandingClosure)]
    public void TerminalKinds_Map_To_PhraseFinal_ModeFinal(MelodicSegmentKind kind)
    {
        var slot = MelodicSegmentToCellSlot.TryMap(kind, mode: 5);

        Assert.NotNull(slot);
        Assert.Equal(5, slot!.Mode);
        Assert.Equal(CellFunction.PhraseFinal, slot.Function);
        Assert.Equal(CellTargetRole.ModeFinal, slot.TargetRole);
    }

    [Theory]
    // Openings, body, inflections that are NOT cadential cells, appendages,
    // and the free / generative kinds must all opt out of the cell layer so
    // they continue down the existing centonize / corpus / stochastic path.
    [InlineData(MelodicSegmentKind.Initium)]
    [InlineData(MelodicSegmentKind.HighOpening)]
    [InlineData(MelodicSegmentKind.Tenor)]
    [InlineData(MelodicSegmentKind.Body)]
    [InlineData(MelodicSegmentKind.WideBody)]
    [InlineData(MelodicSegmentKind.Flexa)]
    [InlineData(MelodicSegmentKind.InternalMelisma)]
    [InlineData(MelodicSegmentKind.ConjunctiveClosure)]
    [InlineData(MelodicSegmentKind.SoftDescentClosure)]
    [InlineData(MelodicSegmentKind.Cauda)]
    [InlineData(MelodicSegmentKind.TerminalMelismaAppendage)]
    [InlineData(MelodicSegmentKind.CadentialExtension)]
    [InlineData(MelodicSegmentKind.Inventio)]
    [InlineData(MelodicSegmentKind.Transitus)]
    public void NonCellKinds_Return_Null(MelodicSegmentKind kind)
    {
        var slot = MelodicSegmentToCellSlot.TryMap(kind, mode: 1);

        Assert.Null(slot);
    }

    // ═══════════════════════════════════════════════════════════════
    // Role-aware overload (2026-06-10, asset "Analysis 03"): the promoted
    // CadentialRole outranks the raw kind.
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(MelodicSegmentKind.Preparatio)]
    [InlineData(MelodicSegmentKind.Mediatio)]
    public void MediatioRole_UpgradesCellBearingKinds_ToTheMediatioCell(MelodicSegmentKind kind)
    {
        // For kinds that opted into the cell layer, the promoted role wins:
        // a promoted Preparatio previously requested the catalog-empty
        // Preparatio slot and free-walked.
        var slot = MelodicSegmentToCellSlot.TryMap(
            kind, mode: 1, role: Services.Generators.GregorianChant.Cadence.CadentialEventRole.Mediatio);

        Assert.NotNull(slot);
        Assert.Equal(CellFunction.Mediatio, slot!.Function);
        Assert.Equal(CellTargetRole.Tenor, slot.TargetRole);
    }

    [Fact]
    public void MediatioRole_DoesNotDragNonCellKinds_IntoTheCellLayer()
    {
        // A promoted Flexa is the phrase's principal medial articulation, but
        // its realization contract is the flex (tenor−1 via its kind-level
        // closing anchor) — NOT the full mediation formula. Kinds that map to
        // null keep mapping to null whatever their role.
        var slot = MelodicSegmentToCellSlot.TryMap(
            MelodicSegmentKind.Flexa, mode: 1,
            role: Services.Generators.GregorianChant.Cadence.CadentialEventRole.Mediatio);

        Assert.Null(slot);
    }

    [Fact]
    public void NonMediatioRoles_FallBackToTheKindMapping()
    {
        var terminatio = MelodicSegmentToCellSlot.TryMap(
            MelodicSegmentKind.Termination, mode: 1,
            role: Services.Generators.GregorianChant.Cadence.CadentialEventRole.Terminatio);
        Assert.Equal(CellFunction.PhraseFinal, terminatio!.Function);

        var demoted = MelodicSegmentToCellSlot.TryMap(
            MelodicSegmentKind.Preparatio, mode: 1,
            role: Services.Generators.GregorianChant.Cadence.CadentialEventRole.InternalCadentialEvent);
        Assert.Equal(CellFunction.Preparatio, demoted!.Function);
    }
}
