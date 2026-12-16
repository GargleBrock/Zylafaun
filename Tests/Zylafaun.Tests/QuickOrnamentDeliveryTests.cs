using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Quick ornament delivery (D280 second amendment, 2026-09-04; his 3a ruling: the
/// corpus value sets the default, a knob serves expression). A fired elaboration
/// figure draws quick delivery with probability
/// <see cref="CellElaborationParameters.QuickDeliveryShare"/> (corpus proxy 0.394:
/// figures wholly inside one syllable). A quick figure's inserted tones are held
/// at the eighth-note value in the rhythm pass and their surplus time goes to the
/// tone the figure decorates — the word total is preserved exactly.
/// </summary>
public class QuickOrnamentDeliveryTests
{
    private static readonly ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private static readonly ulong Quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    // ── The duration pass itself ───────────────────────────────────────────

    [Fact]
    public void QuickTones_DropToTheEighth_SurplusGoesToTheDecoratedTone()
    {
        // [authored, quick, quick, authored-final]: both quick tones give their
        // surplus to the first following non-quick note — the decorated tone.
        ulong[] durations = [Quarter, Quarter, Quarter, Quarter + Eighth];
        ulong total = durations.Aggregate(0UL, (a, d) => a + d);

        SchematicProcessor.ApplyQuickOrnamentDelivery(
            durations, [false, true, true, false], structuralIndex: null);

        Assert.Equal(Quarter, durations[0]);
        Assert.Equal(Eighth, durations[1]);
        Assert.Equal(Eighth, durations[2]);
        Assert.Equal(Quarter + Eighth + 2 * (Quarter - Eighth), durations[3]);
        Assert.Equal(total, durations.Aggregate(0UL, (a, d) => a + d));
    }

    [Fact]
    public void UnderPseudoMetric_AFigureBeforeTheWordsLastNote_HandsItNothing()
    {
        // D530: [authored, quick, quick, authored-last] — the decorated tone is the word's last
        // note, so the figure keeps its drawn lengths and the last note is not lengthened.
        ulong[] durations = [Quarter, Quarter, Quarter, Quarter + Eighth];
        SchematicProcessor.ApplyQuickOrnamentDelivery(
            durations, [false, true, true, false], structuralIndex: null, lastNoteTakesNoSurplus: true);
        Assert.Equal(new[] { Quarter, Quarter, Quarter, Quarter + Eighth }, durations);

        // A figure decorating a note before the last is delivered quick as before.
        ulong[] inner = [Quarter, Quarter, Quarter, Quarter];
        SchematicProcessor.ApplyQuickOrnamentDelivery(
            inner, [true, false, false, false], structuralIndex: null, lastNoteTakesNoSurplus: true);
        Assert.Equal(new[] { Eighth, Quarter + (Quarter - Eighth), Quarter, Quarter }, inner);
    }

    [Fact]
    public void QuickToneAlreadyAtTheEighth_IsUntouched()
    {
        ulong[] durations = [Quarter, Eighth, Quarter];
        SchematicProcessor.ApplyQuickOrnamentDelivery(
            durations, [false, true, false], structuralIndex: null);
        Assert.Equal(new[] { Quarter, Eighth, Quarter }, durations);
    }

    [Fact]
    public void EmptyMask_LeavesEveryDurationAlone()
    {
        ulong[] durations = [Quarter, Quarter];
        SchematicProcessor.ApplyQuickOrnamentDelivery(
            durations, ImmutableArray<bool>.Empty, structuralIndex: null);
        Assert.Equal(new[] { Quarter, Quarter }, durations);
    }

    [Fact]
    public void StructuralIndexMap_TranslatesExpandedSoundings()
    {
        // A repercussion expansion doubled structural note 0: the durations array
        // holds soundings [0,0,1,2] of a 3-note structure whose quick mask marks
        // structural note 1 (the single ornament tone).
        ulong[] durations = [Quarter, Quarter, Quarter, Quarter];
        int[] structuralIndex = [0, 0, 1, 2];

        SchematicProcessor.ApplyQuickOrnamentDelivery(
            durations, [false, true, false], structuralIndex);

        Assert.Equal(Quarter, durations[0]);
        Assert.Equal(Quarter, durations[1]);
        Assert.Equal(Eighth, durations[2]);
        Assert.Equal(Quarter + (Quarter - Eighth), durations[3]);
    }

    // ── The mark travels on the role record ────────────────────────────────

    [Fact]
    public void RoleRecord_CarriesTheQuickDeliveryBit_AndOldRecordsReadFalse()
    {
        var quick = ChantNoteRole.Make(
            origin: ChantNoteOrigin.ElaborationInserted, isQuickDeliveryOrnament: true);
        var paced = ChantNoteRole.Make(
            origin: ChantNoteOrigin.ElaborationInserted);

        var quickView = ChantNoteRole.Read(quick);
        var pacedView = ChantNoteRole.Read(paced);
        Assert.True(quickView!.Value.IsQuickDeliveryOrnament);
        Assert.False(pacedView!.Value.IsQuickDeliveryOrnament);
        // The bit shares B5 with the origin nibble and the repercussion bit —
        // neither may bleed.
        Assert.Equal(ChantNoteOrigin.ElaborationInserted, quickView.Value.Origin);
        Assert.False(quickView.Value.IsRepercussionRepetition);
    }

    [Fact]
    public void SchematicProcessor_MintsTheQuickBit_FromTheSchematicMask()
    {
        var schematic = new ChantSchematic
        {
            Degrees = [4, 3, 2, 1, 0],
            NoteFlags =
            [
                ChantNoteFlags.StartOfWord, ChantNoteFlags.None, ChantNoteFlags.None,
                ChantNoteFlags.None, ChantNoteFlags.CadenceFinal
            ],
            Mode = 1,
            FinalisMidi = 62,
            SupplyRoute = ChantNoteOrigin.StochasticWalker,
            CellRegionStart = 2,
            CadentialRole = CadentialEventRole.Terminatio,
            NoteOrigins =
            [
                ChantNoteOrigin.StochasticWalker, ChantNoteOrigin.StochasticWalker,
                ChantNoteOrigin.AuthoredCell, ChantNoteOrigin.ElaborationInserted,
                ChantNoteOrigin.AuthoredCell
            ],
            OrnamentQuickDelivery = [false, false, false, true, false]
        };

        var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
        processor.Process(schematic);
        Assert.NotNull(processor.Output);
        var entries = processor.Output!.Entries;
        Assert.Equal(5, entries.Length);

        for (int i = 0; i < entries.Length; i++)
        {
            var view = ChantNoteRole.Read(entries[i].Role);
            Assert.NotNull(view);
            Assert.Equal(i == 3, view!.Value.IsQuickDeliveryOrnament);
        }
    }

    // ── The engine writes the mask per the drawn delivery ──────────────────

    private static ChantSchematic? ProjectDirectCadence(int seed)
    {
        var set = CellCatalogProvider.Default.Catalog.First(s =>
            s.Mode == 1 && s.Function == CellFunction.PhraseFinal
            && s.TargetRole == CellTargetRole.ModeFinal);
        var cell = set.Cells.First(c => !c.FinalRelative.IsDefaultOrEmpty);
        var placement = CellPlacement.FromResolved(
            new CellSlotRequest(set.Mode, set.Function, set.TargetRole), cell);
        var request = new ChantWordProjectionRequest(
            SegmentKind: MelodicSegmentKind.Termination,
            CadentialRole: CadentialEventRole.Terminatio,
            InternalCadentialKind: InternalCadentialKind.Unspecified,
            Texture: TextureState.SemiOrnate,
            Hint: RealizationHint.Stochastic,
            CentoReference: null,
            Mode: 1,
            FinalisMidi: 62,
            TargetDegreeCount: 0,
            EndAnchorDegree: null,
            FragmentPicker: null,
            Rng: new Random(seed),
            ObligationState: null,
            FormulaMemory: null,
            FormulaRoleId: null,
            PreviousTailDegree: ModalContract.Get(1).TenorDegree,
            NextWordOpeningHint: null,
            InflectionPolicy: null,
            PlannedCellPlacement: placement);
        return ChantWordProjectionEngine.Project(request);
    }

    [Fact]
    public void QuickShareOne_MarksExactlyTheInsertedTones()
    {
        using var scope = CellElaborationParameters.BeginScope(1.0, 4, 1, 0.56, 1.0);
        bool sawElaborated = false;
        for (int seed = 0; seed < 60 && !sawElaborated; seed++)
        {
            var schematic = ProjectDirectCadence(seed);
            if (schematic is null || schematic.NoteOrigins.IsDefaultOrEmpty)
                continue; // already-figured word, or the gate dropped every draw

            sawElaborated = true;
            Assert.Equal(schematic.Degrees.Length, schematic.OrnamentQuickDelivery.Length);
            for (int i = 0; i < schematic.Degrees.Length; i++)
                Assert.Equal(
                    schematic.NoteOrigins[i] == ChantNoteOrigin.ElaborationInserted,
                    schematic.OrnamentQuickDelivery[i]);
        }
        Assert.True(sawElaborated,
            "no seed shipped an elaboration at share 1.0 over 60 draws");
    }

    [Fact]
    public void QuickShareZero_ElaboratedWordCarriesNoMask_TheSyllablePacedWorld()
    {
        using var scope = CellElaborationParameters.BeginScope(1.0, 4, 1, 0.56, 0.0);
        bool sawElaborated = false;
        for (int seed = 0; seed < 60 && !sawElaborated; seed++)
        {
            var schematic = ProjectDirectCadence(seed);
            if (schematic is null || schematic.NoteOrigins.IsDefaultOrEmpty)
                continue;

            sawElaborated = true;
            Assert.True(schematic.OrnamentQuickDelivery.IsDefaultOrEmpty,
                "quick share 0 must leave every figure syllable-paced (empty mask)");
        }
        Assert.True(sawElaborated,
            "no seed shipped an elaboration at share 1.0 over 60 draws");
    }
}
