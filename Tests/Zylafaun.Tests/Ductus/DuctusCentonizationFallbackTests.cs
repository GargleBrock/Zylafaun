using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;
using StructureNs = Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests.Ductus;

/// <summary>
/// Verifies the no-ductus → centonization routing added to
/// <see cref="DuctusMelodyGenerator"/>. Segment kinds without a ductus role
/// (Preparatio, Inventio, Transitus, …) must bypass the ductus selector and
/// be realized through the centonization behavior; the resulting word must
/// still produce a non-empty schematic and carry the segment-derived
/// <see cref="PhraseComponentKind"/> rather than the legacy
/// <see cref="PhraseComponentKind.Intonation"/> default.
/// </summary>
public class DuctusCentonizationFallbackTests
{
    // ──────────────────────────────────────────────────────────
    // Eligibility table
    // ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MelodicSegmentKind.Preparatio)]
    [InlineData(MelodicSegmentKind.Inventio)]
    [InlineData(MelodicSegmentKind.Transitus)]
    public void IsDuctusEligible_Returns_False_For_NoDuctus_Kinds(MelodicSegmentKind kind)
    {
        Assert.False(MelodicSegmentMapping.IsDuctusEligible(kind));
    }

    [Theory]
    [InlineData(MelodicSegmentKind.Initium)]
    [InlineData(MelodicSegmentKind.Tenor)]
    [InlineData(MelodicSegmentKind.Termination)]
    public void IsDuctusEligible_Returns_True_For_Ductus_Kinds(MelodicSegmentKind kind)
    {
        Assert.True(MelodicSegmentMapping.IsDuctusEligible(kind));
    }

    // ──────────────────────────────────────────────────────────
    // Phrase-component derivation (catches Defect A regressions)
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Preparatio_Maps_To_Transitional_Not_Cadential()
    {
        // Preparatio leads INTO the next word — it must not be marked Cadential.
        Assert.Equal(
            PhraseComponentKind.Transitional,
            MelodicSegmentToPhraseComponent.Map(MelodicSegmentKind.Preparatio));
    }

    [Fact]
    public void WordNode_Constructor_Derives_PhraseComponent_From_Segment()
    {
        var word = new WordNode(MelodicSegmentKind.Preparatio);
        Assert.Equal(PhraseComponentKind.Transitional, word.PhraseComponent);
    }

    // ──────────────────────────────────────────────────────────
    // End-to-end Ductus pipeline routing (catches Defect C regressions)
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// A Mode 1 antiphon containing a single Preparatio word must NOT crash and
    /// must NOT silently drop the word. The fallback runs the centonization
    /// behavior (which degrades to its stochastic path when no embedded corpus
    /// is available in the test build) and emits a non-empty schematic stamped
    /// with the segment-derived phrase component.
    /// </summary>
    [Fact]
    public void DuctusPipeline_NoDuctus_Segment_Routes_To_Centonization_Fallback()
    {
        var prior = DuctusPipelineSwitch.Active;
        try
        {
            DuctusPipelineSwitch.Active = true;

            var root = new ChantSuiteNode();
            var unit = new ChantUnitNode(StructureNs.ChantLevelKind.Antiphon)
            {
                Mode = 1,
            };
            var phrase = new PhraseNode(PhraseComponentKind.StableRecitation);
            var word = new WordNode(MelodicSegmentKind.Preparatio);
            phrase.Children.Add(word);
            unit.Children.Add(phrase);
            root.Children.Add(unit);

            var results = ChantMelodyGenerator.GenerateMelodies(
                root,
                fragmentPicker: null!,
                rng: new Random(123),
                cancellationToken: default);

            Assert.Single(results);
            var unitResult = results[0];
            // The Preparatio word must not be silently dropped.
            Assert.Single(unitResult.Words);

            var schematic = unitResult.Words[0].Schematic;
            Assert.False(schematic.Degrees.IsDefaultOrEmpty);

            // Provenance: the word's phrase component must reflect Preparatio's
            // transitional role, not the legacy Intonation default.
            Assert.Equal(PhraseComponentKind.Transitional, schematic.PhraseComponent);

            // Sanity: the realized degrees stay inside the modal ambitus the
            // fallback clamps against.
            foreach (var deg in schematic.Degrees)
                Assert.InRange(deg, -7, 14);
        }
        finally
        {
            DuctusPipelineSwitch.Active = prior;
        }
    }
}
