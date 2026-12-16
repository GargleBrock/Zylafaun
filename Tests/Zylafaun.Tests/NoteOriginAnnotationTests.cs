using System;
using System.Collections.Generic;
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
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D282 (2026-09-04, his 3b "A"): every generated note carries an annotation
/// explaining its provenance and role, and an elaboration-inserted ornament tone
/// must never read as an authored cell tone. The overlay
/// (<see cref="ChantSchematic.NoteOrigins"/>) refines the two-region
/// SupplyRoute + CellRegionStart derivation only where a word's notes came from
/// more than two sources; empty means the regions are exact.
/// </summary>
public class NoteOriginAnnotationTests
{
    // ── The elaborated cell word marks its inserted tones ──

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
    public void ElaboratedCellWord_MarksInsertedTones_AuthoredTonesKeepTheirOrigin()
    {
        using var scope = CellElaborationParameters.BeginScope(1.0, 2, 1, 0.56, 0.394);
        bool sawElaborated = false;
        for (int seed = 0; seed < 40 && !sawElaborated; seed++)
        {
            var schematic = ProjectDirectCadence(seed);
            if (schematic is null || schematic.NoteOrigins.IsDefaultOrEmpty)
                continue; // this seed's elaboration was dropped by the gate

            sawElaborated = true;
            Assert.Equal(schematic.Degrees.Length, schematic.NoteOrigins.Length);
            Assert.Contains(ChantNoteOrigin.ElaborationInserted, schematic.NoteOrigins);
            Assert.Contains(ChantNoteOrigin.AuthoredCell, schematic.NoteOrigins);
            // The cell's opening (the splice-join target) and its cadential
            // landing are authored tones — the elaborator never touches them.
            Assert.Equal(ChantNoteOrigin.AuthoredCell,
                schematic.NoteOrigins[schematic.CellRegionStart]);
            Assert.Equal(ChantNoteOrigin.AuthoredCell, schematic.NoteOrigins[^1]);
        }
        Assert.True(sawElaborated,
            "no seed shipped an elaboration at amount 1.0 over 40 draws");
    }

    [Fact]
    public void PlainCellWord_CarriesNoOverlay()
    {
        using var scope = CellElaborationParameters.BeginScope(0.0, 2, 1, 0.5, 0.0);
        var schematic = ProjectDirectCadence(seed: 3);
        Assert.NotNull(schematic);
        Assert.True(schematic!.NoteOrigins.IsDefaultOrEmpty,
            "an unelaborated word must keep the exact two-region derivation (empty overlay)");
    }

    // ── The processor honors the overlay ──

    [Fact]
    public void SchematicProcessor_HonorsThePerNoteOverlay()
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
            ]
        };

        var processor = new SchematicProcessor { Length = 3840, TargetChannel = 0 };
        processor.Process(schematic);
        Assert.NotNull(processor.Output);
        var entries = processor.Output!.Entries;
        Assert.Equal(5, entries.Length);

        ChantNoteOrigin OriginOf(int i)
        {
            var view = ChantNoteRole.Read(entries[i].Role);
            Assert.NotNull(view);
            return view!.Value.Origin;
        }

        Assert.Equal(ChantNoteOrigin.StochasticWalker, OriginOf(1));
        Assert.Equal(ChantNoteOrigin.AuthoredCell, OriginOf(2));
        Assert.Equal(ChantNoteOrigin.ElaborationInserted, OriginOf(3));
        Assert.Equal(ChantNoteOrigin.AuthoredCell, OriginOf(4));
    }

    // ── Every emitted note carries a chant annotation with a known origin ──

    private static ChantUnitNode BuildUnit(ChantLevelKind genre, int mode)
    {
        var unit = new ChantUnitNode(genre) { Mode = mode };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var seg in new[]
        {
            MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor,
            MelodicSegmentKind.Mediatio, MelodicSegmentKind.Termination
        })
            phrase.Children.Add(new WordNode(seg));
        unit.Children.Add(phrase);
        return unit;
    }

    [Fact]
    public void EveryEmittedNote_CarriesAChantRoleWithAKnownOrigin()
    {
        // The D282 guarantee itself, over a generation that exercises the word
        // kinds and supply routes: every surface note reads back as a chant role
        // record whose origin is a named route — never Unknown.
        var root = new ChantSuiteNode();
        root.Children.Add(BuildUnit(ChantLevelKind.Antiphon, mode: 1));
        root.Children.Add(BuildUnit(ChantLevelKind.Responsory, mode: 3));
        root.Children.Add(BuildUnit(ChantLevelKind.Hymn, mode: 7));

        var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(666));
        Assert.NotEmpty(results);
        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(
            results, RhythmApproach.PseudoMetric, "d281-audit");
        Assert.NotEmpty(emissions);

        int notes = 0;
        foreach (var emission in emissions)
            foreach (var bar in emission.Bars)
                foreach (var evt in bar.Events)
                {
                    if (evt is not ZyNote note) continue;
                    notes++;
                    var view = ChantNoteRole.Read(note.Role);
                    Assert.True(view is not null,
                        $"a note at {note.AbsoluteStartTime} carries no chant role record");
                    Assert.True(view!.Value.Origin != ChantNoteOrigin.Unknown,
                        $"a note at {note.AbsoluteStartTime} has Unknown origin");
                }
        Assert.True(notes > 20, $"too few notes emitted to judge (n={notes})");
    }
}
