using System;
using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;
using DuctusType = Zylafaun.Services.Generators.GregorianChant.Ductus.Ductus;

namespace Zylafaun.Tests.Ductus;

/// <summary>
/// Phase 2 tests: α/β realization dispatch helpers (D375: two ways only, a stored γ
/// read as centonization). These tests deliberately avoid depending on the generated
/// Cantus corpus so they remain green in minimal builds.
/// </summary>
public class DuctusPhase2DispatchTests
{
    // ──────────────────────────────────────────────────────────
    // RealizationVector.Normalize / PureAlpha
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Normalize_AllZero_ReturnsPureAlpha()
    {
        var v = RealizationVector.Normalize(0, 0, 0);
        Assert.Equal(1.0, v.Alpha, 6);
        Assert.Equal(0.0, v.Beta, 6);
    }

    [Fact]
    public void Normalize_ClampsNegativesAndScalesToUnit()
    {
        var v = RealizationVector.Normalize(-1.0, 2.0, 2.0);
        Assert.Equal(0.0, v.Alpha, 6);
        Assert.Equal(1.0, v.Beta, 6);
    }

    [Fact]
    public void Normalize_ReadsAStoredGammaAsCentonization()
    {
        // D375 item 4: (β + γ) over the sum is the centonization share.
        var v = RealizationVector.Normalize(0.5, 0.2, 0.3);
        Assert.Equal(0.5, v.Alpha, 6);
        Assert.Equal(0.5, v.Beta, 6);
    }

    // ──────────────────────────────────────────────────────────
    // RealizationVector.Resolve: deepest non-zero ancestor wins
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Resolve_AllAncestorsZero_FallsBackToPureAlpha()
    {
        var suite = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon);
        var phrase = new PhraseNode(PhraseComponentKind.Cadential);
        var word = new WordNode(MelodicSegmentKind.Initium);
        var v = RealizationVector.Resolve(suite, unit, phrase, word);
        Assert.Equal(1.0, v.Alpha, 6);
        Assert.Equal(0.0, v.Beta, 6);
    }

    [Fact]
    public void Resolve_DeepestNonZeroOverridesShallower()
    {
        var suite = new ChantSuiteNode { RealizationBeta = 1.0 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { RealizationBeta = 1.0 };
        var phrase = new PhraseNode(PhraseComponentKind.Cadential); // all zero, no override
        var word = new WordNode(MelodicSegmentKind.Initium) { RealizationAlpha = 1.0 };
        var v = RealizationVector.Resolve(suite, unit, phrase, word);
        Assert.Equal(1.0, v.Alpha, 6);
        Assert.Equal(0.0, v.Beta, 6);
    }

    [Fact]
    public void Resolve_PhraseNonZero_OverridesUnit_WhenWordIsZero()
    {
        var suite = new ChantSuiteNode();
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { RealizationAlpha = 1.0 };
        var phrase = new PhraseNode(PhraseComponentKind.Cadential) { RealizationBeta = 1.0 };
        var word = new WordNode(MelodicSegmentKind.Initium);
        var v = RealizationVector.Resolve(suite, unit, phrase, word);
        Assert.Equal(0.0, v.Alpha, 6);
        Assert.Equal(1.0, v.Beta, 6);
    }

    // ──────────────────────────────────────────────────────────
    // RealizationVector.Sample
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Sample_PureAlpha_AlwaysReturnsAlpha()
    {
        var rng = new Random(123);
        var v = RealizationVector.PureAlpha;
        for (int i = 0; i < 50; i++)
            Assert.Equal(RealizationPath.Alpha, v.Sample(rng));
    }

    [Fact]
    public void Sample_AcrossMixedVector_HitsBothPathsOverManyDraws()
    {
        var rng = new Random(42);
        var v = RealizationVector.Normalize(1, 1, 1);
        var hits = new HashSet<RealizationPath>();
        for (int i = 0; i < 500; i++)
            hits.Add(v.Sample(rng));
        Assert.Equal(new HashSet<RealizationPath> { RealizationPath.Alpha, RealizationPath.Beta }, hits);
    }

    // ──────────────────────────────────────────────────────────
    // MelodicSegmentToFunctionalKindMapping
    // ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MelodicSegmentKind.Initium, CantusFunctionalKind.Incipit)]
    [InlineData(MelodicSegmentKind.Tenor, CantusFunctionalKind.Mediation)]
    [InlineData(MelodicSegmentKind.Termination, CantusFunctionalKind.Termination)]
    [InlineData(MelodicSegmentKind.Cauda, CantusFunctionalKind.Melisma)]
    public void Map_ProducesExpectedFunctionalKind(MelodicSegmentKind segment, CantusFunctionalKind expected)
    {
        Assert.Equal(expected, MelodicSegmentToFunctionalKindMapping.Map(segment));
    }

    [Fact]
    public void Map_InventioSegment_ThrowsNotSupported()
    {
        Assert.Throws<NotSupportedException>(
            () => MelodicSegmentToFunctionalKindMapping.Map(MelodicSegmentKind.Inventio));
    }

    // ──────────────────────────────────────────────────────────
    // DefaultDuctusSelector.SelectWithModeRelaxation
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void SelectWithModeRelaxation_FallsBackToCrossMode_WhenInModeIsEmpty()
    {
        // Build a tiny library where mode 2 has nothing for Tenor, so β must borrow
        // from another mode. Mode 1 carries one candidate.
        var modeOneTenor = new DuctusType
        {
            Id = "mode1_tenor_test",
            Name = "test",
            ModeNumber = 1,
            ModalFunction = ModalFunction.Tenor,
            Offsets = new[] { 0 },
            Target = DiatonicPitch.A,
            EvidenceClass = EvidenceClass.SourceAttested,
            Weight = 1.0f,
        };
        var modeOne = new Mode
        {
            Number = 1,
            Final = DiatonicPitch.D,
            Tenor = DiatonicPitch.A,
            TenorDuctus = new[] { modeOneTenor },
        };
        var modeTwo = new Mode
        {
            Number = 2,
            Final = DiatonicPitch.D,
            Tenor = DiatonicPitch.F,
        };
        var library = new DuctusLibrary(new[] { modeOne, modeTwo });

        var selector = new DefaultDuctusSelector(library, seed: 7);
        var picked = selector.SelectWithModeRelaxation(2, ModalFunction.Tenor, genre: null, EvidenceWeights.Mixed);
        Assert.Equal("mode1_tenor_test", picked.Id);
    }

    [Fact]
    public void SelectWithModeRelaxation_Throws_WhenNoCandidateExistsInAnyMode()
    {
        var modeOne = new Mode
        {
            Number = 1,
            Final = DiatonicPitch.D,
            Tenor = DiatonicPitch.A,
        };
        var library = new DuctusLibrary(new[] { modeOne });
        var selector = new DefaultDuctusSelector(library, seed: 1);
        Assert.Throws<InvalidOperationException>(() =>
            selector.SelectWithModeRelaxation(1, ModalFunction.Tenor, genre: null, EvidenceWeights.Mixed));
    }
}
