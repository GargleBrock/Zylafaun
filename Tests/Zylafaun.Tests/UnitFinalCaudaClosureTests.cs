using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D277 (2026-09-03): a unit-final Cauda closes ON the finalis, and the unit's
/// last note carries the final lengthening (CadenceFinal) regardless of what
/// kind of word it belongs to. Covers the pitch side (the finalis landing
/// anchor and its no-tenor-fallback snap) and the duration side (the
/// unit-final cadence stamp reaching flag-less words).
/// </summary>
public class UnitFinalCaudaClosureTests
{
    // ── Duration side: the unit-final stamp ─────────────────────────────

    [Fact]
    public void ApplyPhraseBoundaryCadence_StampsUnitFinal_WhenSchematicHasNoFlags()
    {
        // A free-walked word can reach the emitter with no NoteFlags at all.
        // The unit-final stamp must build the array and land CadenceFinal on
        // the last note anyway (D277: the last note is lengthened regardless).
        var schematic = new ChantSchematic
        {
            Degrees = [4, 2, 1, 0],
            NoteFlags = default,
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Cauda
        };

        var stamped = ChantMelodyGenerator.ApplyPhraseBoundaryCadence(
            schematic, isLastWordOfPhrase: true, isLastWordOfUnit: true);

        Assert.Equal(schematic.Degrees.Length, stamped.NoteFlags.Length);
        Assert.True((stamped.NoteFlags[^1] & ChantNoteFlags.CadenceFinal) != 0,
            "The unit's last note must carry CadenceFinal even when the word arrived flag-less.");
    }

    [Fact]
    public void ApplyPhraseBoundaryCadence_RestSchematic_ReturnsUnchanged()
    {
        var rest = new ChantSchematic
        {
            Degrees = default,
            NoteFlags = default,
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.SemiOrnate,
            SegmentKind = MelodicSegmentKind.Cauda
        };

        var stamped = ChantMelodyGenerator.ApplyPhraseBoundaryCadence(
            rest, isLastWordOfPhrase: true, isLastWordOfUnit: true);

        Assert.True(stamped.NoteFlags.IsDefaultOrEmpty);
    }

    // ── Pitch side: the finalis landing has no tenor/mediant fallback ───

    [Fact]
    public void LicitLandingDegrees_TenorAnchor_AdmitsMediantSecondary()
    {
        var contract = ModalContract.Get(1);
        var (primary, secondary) = DefaultMelodicSegmentBehavior.LicitLandingDegrees(
            contract.TenorDegree, contract);
        Assert.Equal(contract.TenorDegree, primary);
        Assert.Equal(contract.MediantDegree, secondary);
    }

    [Fact]
    public void LicitLandingDegrees_FinalisAnchor_AdmitsOnlyItself()
    {
        var contract = ModalContract.Get(1);
        var (primary, secondary) = DefaultMelodicSegmentBehavior.LicitLandingDegrees(
            contract.FinalisDegree, contract);
        Assert.Equal(contract.FinalisDegree, primary);
        Assert.Null(secondary);
    }

    [Fact]
    public void SnapMedialLanding_FinalisAnchor_SnapsAdjacentEndingOntoFinal()
    {
        var request = FinalisLandingRequest();
        // Ends two steps above the final — within the snap's reach, legal join.
        var degrees = DefaultMelodicSegmentBehavior.SnapMedialLanding(
            request, [4, 3, 1, 2]);
        Assert.Equal(0, degrees[^1]);
    }

    [Fact]
    public void SnapMedialLanding_FinalisAnchor_DoesNotFallBackToTenor()
    {
        var request = FinalisLandingRequest();
        // Ends ON the tenor (degree 4, mode 1): under the finalis anchor the
        // tenor is NOT licit, so the snap must neither accept it nor move to
        // it — the ending is left for the re-walk/escape machinery.
        var degrees = DefaultMelodicSegmentBehavior.SnapMedialLanding(
            request, [4, 5, 4, 4]);
        Assert.Equal(4, degrees[^1]); // unchanged — 4 is beyond the bounded snap
    }

    private static MelodicSegmentRequest FinalisLandingRequest() => new()
    {
        SegmentKind = MelodicSegmentKind.Cauda,
        Behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Cauda),
        Mode = 1,
        FinalisMidi = 62,
        Texture = TextureState.SemiOrnate,
        Hint = RealizationHint.Stochastic,
        TargetDegreeCount = 4,
        Rng = new Random(7),
        EndAnchorDegree = 0,
        EndAnchorIsMedialLanding = true
    };

    // ── End to end: a trailing Cauda phrase closes the unit on the final ─

    [Fact]
    public void GenerateMelodies_TrailingCaudaPhrase_ClosesOnFinal()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var root = new ChantSuiteNode();
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };

            var opening = new PhraseNode(PhraseComponentKind.Intonation);
            opening.Children.Add(new WordNode(MelodicSegmentKind.Initium));
            opening.Children.Add(new WordNode(MelodicSegmentKind.Tenor));

            var cadence = new PhraseNode(PhraseComponentKind.Cadential);
            cadence.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
            cadence.Children.Add(new WordNode(MelodicSegmentKind.Termination));

            var tail = new PhraseNode(PhraseComponentKind.Elaborative);
            tail.Children.Add(new WordNode(MelodicSegmentKind.Cauda));

            unit.Children.Add(opening);
            unit.Children.Add(cadence);
            unit.Children.Add(tail);
            root.Children.Add(unit);

            var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed));

            Assert.Single(results);
            var lastWord = results[0].Words[^1];
            Assert.Equal(MelodicSegmentKind.Cauda, lastWord.Segment);
            Assert.False(lastWord.Schematic.Degrees.IsDefaultOrEmpty, $"seed {seed}: empty cauda");
            Assert.True(lastWord.Schematic.Degrees[^1] == 0,
                $"seed {seed}: unit-final Cauda closes on degree {lastWord.Schematic.Degrees[^1]}, not the final (0).");
        }
    }
}
