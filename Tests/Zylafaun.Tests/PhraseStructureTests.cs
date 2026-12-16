using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Morphology-driven phrase structure (ISSUES.md). Phase 0 (library shape) +
/// Phase 1 (matcher). Transform-pipeline tests join here in Phase 2.
/// </summary>
public class PhraseStructureTests
{
    // ── Phase 0: library shape ───────────────────────────────────────────────

    [Fact]
    public void Library_SeedsOneRowPerPreset_WithSaneBands()
    {
        var rows = PhraseStructureLibrary.Rows;

        // Phase 4 (D232): the ten preset rows plus the corpus-measured
        // Benedicamus Domino row, which belongs to no preset (its baseline
        // carries Preset = Free and the BenedicamusDomino corpus tag).
        Assert.Equal(11, rows.Length);

        // Every preset except Free is represented exactly once; Free twice
        // (its own row plus the Benedicamus row).
        foreach (var preset in System.Enum.GetValues<MorphologyPresetKind>())
            Assert.Equal(preset == MorphologyPresetKind.Free ? 2 : 1,
                rows.Count(r => r.Baseline.Preset == preset));
        Assert.Equal(1, rows.Count(r =>
            r.Baseline.CorpusGenre == Services.Generators.GregorianChant.Corpus.CorpusGenreTag.BenedicamusDomino));

        Assert.All(rows, r =>
        {
            Assert.True(r.PhraseSequence.Length >= 2, "sequence must have ≥2 phrases");
            Assert.True(r.MinPhrases >= 2, "min band floor is 2");
            Assert.True(r.MaxPhrases >= r.MinPhrases, "max ≥ min");
            Assert.True(r.MaxPhrases >= r.PhraseSequence.Length, "base sequence must fit its own band");
        });
    }

    // ── Phase 1: matcher ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(MorphologyPresetKind.CompactModal)]
    [InlineData(MorphologyPresetKind.RecitationalAxis)]
    [InlineData(MorphologyPresetKind.OrnateFormulaChain)]
    [InlineData(MorphologyPresetKind.LongLinearContinuity)]
    [InlineData(MorphologyPresetKind.PatternedRepetition)]
    [InlineData(MorphologyPresetKind.ExtendedFormulaChain)]
    [InlineData(MorphologyPresetKind.ResponsorialRefrain)]
    [InlineData(MorphologyPresetKind.MelismaticRefrain)]
    [InlineData(MorphologyPresetKind.PairedAcclamation)]
    [InlineData(MorphologyPresetKind.Free)]
    public void Match_UnmodifiedPreset_PicksItsOwnRowAtDistanceZero(MorphologyPresetKind preset)
    {
        var profile = MorphologyPresetRegistry.Get(preset);

        var row = PhraseStructureMatcher.Match(profile, PhraseStructureLibrary.Rows);

        Assert.Equal(preset, row.Baseline.Preset);
        Assert.Equal(0.0, PhraseStructureMatcher.Distance(profile, row.Baseline));
    }

    [Fact]
    public void Match_DimensionsPushedTowardOrnate_FlipsToOrnateSoloisticRow()
    {
        // Start from Compact Arch but push the structural dimensions (incl. the
        // high-weight categorical ones) all the way to the dense/formulaic end,
        // keeping through-motion. The match must flip from the compact row to the
        // ornate soloistic row.
        var custom = MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal) with
        {
            Preset = MorphologyPresetKind.Free,
            Density = MelodicDensity.HighlyOrnate,
            Ornament = OrnamentLoad.High,
            Formula = FormulaDependence.Pervasive,
            Cadence = CadentialGoal.FormulaSpecific,
            Repetition = RepetitionBehavior.Through,
            Boundary = BoundaryScale.LargerSpan,
            Ambitus = AmbitusClass.Wide,
            Contour = ContourClass.FormulaChain
        };

        var row = PhraseStructureMatcher.Match(custom, PhraseStructureLibrary.Rows);

        Assert.Equal(MorphologyPresetKind.OrnateFormulaChain, row.Baseline.Preset);
    }

    [Fact]
    public void Match_OrnateButResponsorial_FlipsToResponsorialRefrainRow()
    {
        // The same ornate push but with a refrain-and-return repetition behavior
        // must land on the responsorial refrain row, not the soloistic one —
        // form/patterning is a first-class, distinguishing dimension.
        var custom = MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal) with
        {
            Preset = MorphologyPresetKind.Free,
            Density = MelodicDensity.Dense,
            Ornament = OrnamentLoad.High,
            Formula = FormulaDependence.Pervasive,
            Cadence = CadentialGoal.FormulaSpecific,
            Repetition = RepetitionBehavior.Responsorial,
            Boundary = BoundaryScale.LargerSpan,
            Ambitus = AmbitusClass.Wide,
            Contour = ContourClass.FormulaChain
        };

        var row = PhraseStructureMatcher.Match(custom, PhraseStructureLibrary.Rows);

        Assert.Equal(MorphologyPresetKind.ResponsorialRefrain, row.Baseline.Preset);
    }

    [Fact]
    public void Distance_IsZeroAndSymmetric_ForIdenticalProfiles()
    {
        var a = MorphologyPresetRegistry.Get(MorphologyPresetKind.PatternedRepetition);
        var b = MorphologyPresetRegistry.Get(MorphologyPresetKind.PatternedRepetition);

        Assert.Equal(0.0, PhraseStructureMatcher.Distance(a, b));

        var c = MorphologyPresetRegistry.Get(MorphologyPresetKind.RecitationalAxis);
        Assert.Equal(
            PhraseStructureMatcher.Distance(a, c),
            PhraseStructureMatcher.Distance(c, a));
        Assert.True(PhraseStructureMatcher.Distance(a, c) > 0.0);
    }

    // ── Phase 2: transform pipeline ──────────────────────────────────────────

    private static TemplateRow AntiphonRow =>
        PhraseStructureLibrary.Rows.First(r => r.Baseline.Preset == MorphologyPresetKind.CompactModal);

    /// <summary>
    /// A fixed fixture row (the pre-D232 hand-authored Compact Modal row) for the
    /// delta-mechanics tests below: they exercise the TRANSFORM's rules against a
    /// known baseline, so they must not drift when the live library rows are
    /// re-measured from the corpus (D232 made CompactModal's live baseline
    /// Formula = Pervasive and its sequence cadence-chained, which turned some
    /// of these deltas into Δ=0 no-ops against the live row).
    /// </summary>
    private static TemplateRow LegacyCompactRow { get; } = new()
    {
        PhraseSequence =
        [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],
        Baseline = MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal) with
        {
            Mode = Services.Generators.GregorianChant.Structure.Morphology.ModeBehavior.Polarized,
            Density = MelodicDensity.Moderate,
            Ornament = OrnamentLoad.Moderate,
            Formula = FormulaDependence.BoundaryFormulas,
            Repetition = RepetitionBehavior.Through
        },
        MinPhrases = 2,
        MaxPhrases = 5
    };

    private static TemplateRow GradualRow =>
        PhraseStructureLibrary.Rows.First(r => r.Baseline.Preset == MorphologyPresetKind.OrnateFormulaChain);

    [Theory]
    [InlineData(MorphologyPresetKind.CompactModal)]
    [InlineData(MorphologyPresetKind.RecitationalAxis)]
    [InlineData(MorphologyPresetKind.OrnateFormulaChain)]
    [InlineData(MorphologyPresetKind.LongLinearContinuity)]
    [InlineData(MorphologyPresetKind.PatternedRepetition)]
    [InlineData(MorphologyPresetKind.ExtendedFormulaChain)]
    [InlineData(MorphologyPresetKind.ResponsorialRefrain)]
    [InlineData(MorphologyPresetKind.MelismaticRefrain)]
    [InlineData(MorphologyPresetKind.PairedAcclamation)]
    [InlineData(MorphologyPresetKind.Free)]
    public void Transform_UnmodifiedPreset_ReturnsBaseSequenceUnchanged(MorphologyPresetKind preset)
    {
        var profile = MorphologyPresetRegistry.Get(preset);
        var row = PhraseStructureMatcher.Match(profile, PhraseStructureLibrary.Rows);

        var result = PhraseStructureTransform.Transform(row, profile);

        Assert.True(result.SequenceEqual(row.PhraseSequence), "Δ=0 must return the base sequence verbatim");
    }

    [Fact]
    public void Transform_RepetitionStrophic_AppendsStrophicRepeat()
    {
        var unit = AntiphonRow.Baseline with { Preset = MorphologyPresetKind.Free, Repetition = RepetitionBehavior.Strophic };

        var result = PhraseStructureTransform.Transform(AntiphonRow, unit);

        Assert.Equal(PhraseTypeKind.StrophicRepeat, result[^1]);
        Assert.Equal(AntiphonRow.PhraseSequence.Length + 1, result.Length);
    }

    [Fact]
    public void Transform_RecitationDominant_AddsRecitationPhrases_WithinBand()
    {
        var unit = LegacyCompactRow.Baseline with { Preset = MorphologyPresetKind.Free, Recitation = RecitationDependence.Dominant };

        var result = PhraseStructureTransform.Transform(LegacyCompactRow, unit);

        int recitations = result.Count(k => k == PhraseTypeKind.StableRecitation);
        Assert.True(recitations >= 2, "Dominant recitation should multiply the recitation phrase");
        Assert.InRange(result.Length, LegacyCompactRow.MinPhrases, LegacyCompactRow.MaxPhrases);
    }

    [Fact]
    public void Transform_DensityUp_InsertsMelisma()
    {
        var unit = AntiphonRow.Baseline with { Preset = MorphologyPresetKind.Free, Density = MelodicDensity.HighlyOrnate };

        var result = PhraseStructureTransform.Transform(AntiphonRow, unit);

        Assert.Contains(PhraseTypeKind.OpenMelisma, result);
        Assert.InRange(result.Length, AntiphonRow.MinPhrases, AntiphonRow.MaxPhrases);
    }

    [Fact]
    public void Transform_FormulaPervasive_SubstitutesFormulaicVariants()
    {
        var unit = LegacyCompactRow.Baseline with { Preset = MorphologyPresetKind.Free, Formula = FormulaDependence.Pervasive };

        var result = PhraseStructureTransform.Transform(LegacyCompactRow, unit);

        Assert.Equal(
            new[] { PhraseTypeKind.FormulaicInitium, PhraseTypeKind.FormulaicRecitation, PhraseTypeKind.FormulaicCadence },
            result);
    }

    [Fact]
    public void Transform_CadenceTenor_SubstitutesTerminalPhrase()
    {
        var unit = AntiphonRow.Baseline with { Preset = MorphologyPresetKind.Free, Cadence = CadentialGoal.Tenor };

        var result = PhraseStructureTransform.Transform(AntiphonRow, unit);

        Assert.Equal(PhraseTypeKind.HalfCadence, result[^1]);
    }

    [Fact]
    public void Transform_ExtremeAdds_RespectMaxBand()
    {
        var unit = AntiphonRow.Baseline with
        {
            Preset = MorphologyPresetKind.Free,
            Density = MelodicDensity.HighlyOrnate,
            Ornament = OrnamentLoad.Saturated,
            Recitation = RecitationDependence.Dominant,
            Repetition = RepetitionBehavior.Strophic
        };

        var result = PhraseStructureTransform.Transform(AntiphonRow, unit);

        Assert.True(result.Length <= AntiphonRow.MaxPhrases, "must not exceed the row's max band");
    }

    [Fact]
    public void Transform_ExtremeRemovals_PreserveAnchors_AndMinBand()
    {
        // Push a Gradual sharply toward sparse/plain; anchors (first Initial, last
        // Terminal) survive and the count never drops below the band floor.
        var unit = GradualRow.Baseline with
        {
            Preset = MorphologyPresetKind.Free,
            Density = MelodicDensity.Sparse,
            Ornament = OrnamentLoad.Low
        };

        var result = PhraseStructureTransform.Transform(GradualRow, unit);

        Assert.Equal(GradualRow.PhraseSequence[0], result[0]);                       // first anchor intact
        Assert.Equal(GradualRow.PhraseSequence[^1], result[^1]);                     // last anchor intact
        Assert.True(result.Length >= GradualRow.MinPhrases, "must not drop below the band floor");
        Assert.Equal(
            Zylafaun.Services.Generators.GregorianChant.Navigation.PhraseCategory.Initial,
            PhraseTypeRegistry.GetCategory(result[0]));
        Assert.Equal(
            Zylafaun.Services.Generators.GregorianChant.Navigation.PhraseCategory.Terminal,
            PhraseTypeRegistry.GetCategory(result[^1]));
    }

    // ── Phase 3: equivalence + gated integration ─────────────────────────────

    [Theory]
    [InlineData(MorphologyPresetKind.CompactModal)]
    [InlineData(MorphologyPresetKind.RecitationalAxis)]
    [InlineData(MorphologyPresetKind.OrnateFormulaChain)]
    [InlineData(MorphologyPresetKind.LongLinearContinuity)]
    [InlineData(MorphologyPresetKind.PatternedRepetition)]
    [InlineData(MorphologyPresetKind.Free)]
    public void Engine_ReproducesGenreTable_ForUnmodifiedPreset(MorphologyPresetKind preset)
    {
        // For an UNMEASURED preset the morphology path (match + Δ=0 transform)
        // must reproduce the legacy collapsed-kind genre-table sequence, so
        // flipping the switch on is behavior-preserving for those stock units.
        // For a CORPUS-MEASURED preset (D232: CompactModal, PatternedRepetition,
        // MelismaticRefrain) the divergence is deliberate — the engine must
        // instead reproduce the measured row's sequence verbatim (Δ=0 identity).
        var profile = MorphologyPresetRegistry.Get(preset);
        var row = PhraseStructureMatcher.Match(profile);
        var engine = PhraseStructureTransform.Transform(row, profile);

        bool corpusMeasured = preset is MorphologyPresetKind.CompactModal
            or MorphologyPresetKind.PatternedRepetition
            or MorphologyPresetKind.MelismaticRefrain;
        if (corpusMeasured)
        {
            Assert.True(engine.SequenceEqual(row.PhraseSequence),
                $"{preset}: engine sequence must equal the measured row sequence");
            return;
        }

        var legacyKind = new ChantUnitNode(profile).ChantLevelKind;
        var legacy = GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(legacyKind);
        Assert.True(engine.SequenceEqual(legacy),
            $"{preset}: engine sequence must equal the legacy genre-table sequence");
    }

    [Fact]
    public void FinishTree_TakesTheGenreTablesPhraseSkeleton()
    {
        // D463: the Morph. phrases box and its morphology-derived skeleton were dropped;
        // a unit's phrases come from the genre table — every kind but the antiphon, whose plan
        // is drawn from the corpus since D517 (AntiphonPlanTests).
        var vm = new StructuralTimelineViewModel();
        var unit = new ChantUnitNode(MorphologyPresetRegistry.Get(MorphologyPresetKind.PatternedRepetition)) { Mode = 1 };
        Assert.NotEqual(ChantLevelKind.Antiphon, unit.ChantLevelKind);
        vm.FinishTree(unit, new Random(0));
        var phrases = unit.Children.OfType<PhraseNode>().Select(p => p.PhraseTypeKind ?? default).ToArray();
        Assert.NotEmpty(phrases);
        Assert.Equal(GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(unit.ChantLevelKind), phrases);
    }
}
