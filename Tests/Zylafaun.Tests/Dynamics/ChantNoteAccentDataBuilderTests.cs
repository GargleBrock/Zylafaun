using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Dynamics;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests.Dynamics;

/// <summary>
/// Tests for <see cref="ChantNoteAccentDataBuilder"/>. Verifies the per-note
/// fields are populated from a <see cref="ChantMelodyGenerator.ChantUnitResult"/>
/// and that modal pitches resolve to absolute diatonic indices matching
/// <see cref="Zylafaun.DataAnalytics.Analysis.VolpianoParser"/> conventions.
/// </summary>
public class ChantNoteAccentDataBuilderTests
{
    [Fact]
    public void RoundTrips_Minimal_Two_Word_Unit_With_All_Expected_Fields()
    {
        // Two words: first has 2 notes [degree 0, 2] (= D, F in mode 1),
        // second has 1 note [degree -1] (= C below D in mode 1).
        // Word boundaries respected; tonic on first word; final divisio on last note.
        var word1 = MakeWord("word1",
            degrees: [0, 2],
            flags: [
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume | ChantNoteFlags.AccentWord,
                ChantNoteFlags.StartOfNeume,
            ]);
        var word2 = MakeWord("word2",
            degrees: [-1],
            flags: [
                ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume | ChantNoteFlags.CadenceFinal,
            ]);

        var unit = new ChantMelodyGenerator.ChantUnitResult(
            Genre: ChantLevelKind.Antiphon,
            Label: "test-unit",
            Mode: 1,
            Words: [word1, word2],
            CantusSelection: null);

        var result = ChantNoteAccentDataBuilder.BuildForUnit(unit);

        // Three notes total, two word-spans.
        Assert.Equal(3, result.Flat.Length);
        Assert.Equal(2, result.Spans.Length);

        // Mode 1: ModalFinalPitch = 3 (D), ModalTenorPitch = 7 (A).
        Assert.All(result.Flat, d =>
        {
            Assert.Equal(3, d.ModalFinalPitch);
            Assert.Equal(7, d.ModalTenorPitch);
        });

        // Pitches: 3 + degree = absolute diatonic index.
        Assert.Equal(3, result.Flat[0].Pitch); // D
        Assert.Equal(5, result.Flat[1].Pitch); // F
        Assert.Equal(2, result.Flat[2].Pitch); // C

        // Word-1 structure: notes 0,1; both inherit tonic from AccentWord on first.
        Assert.True(result.Flat[0].IsFirstNoteOfWord);
        Assert.True(result.Flat[0].IsFirstNoteOfSyllable);
        Assert.True(result.Flat[0].IsFirstNoteOfPhrase); // single-phrase fallback
        Assert.True(result.Flat[0].IsTonicAccentSyllable);
        Assert.False(result.Flat[0].IsLastNoteOfSyllable);
        Assert.Equal(0, result.Flat[0].NeumePositionIndex);
        Assert.Equal(2, result.Flat[0].NeumeGroupSize);

        Assert.False(result.Flat[1].IsFirstNoteOfWord);
        Assert.False(result.Flat[1].IsFirstNoteOfSyllable);
        Assert.True(result.Flat[1].IsTonicAccentSyllable);   // propagated from syllable start
        Assert.True(result.Flat[1].IsLastNoteOfSyllable);
        Assert.True(result.Flat[1].IsAtWordBoundary);
        Assert.Equal(1, result.Flat[1].NeumePositionIndex);
        Assert.Equal(2, result.Flat[1].NeumeGroupSize);

        // Word-2 structure: single-note syllable, last of unit, major divisio.
        Assert.True(result.Flat[2].IsFirstNoteOfWord);
        Assert.True(result.Flat[2].IsFirstNoteOfSyllable);
        Assert.True(result.Flat[2].IsLastNoteOfSyllable);
        Assert.True(result.Flat[2].IsAtWordBoundary);
        Assert.True(result.Flat[2].IsAtPhraseBoundary);
        Assert.True(result.Flat[2].IsAtMajorDivisio);
        Assert.False(result.Flat[2].IsTonicAccentSyllable);  // word2 has no AccentWord flag
        Assert.Equal(0, result.Flat[2].NeumePositionIndex);
        Assert.Equal(1, result.Flat[2].NeumeGroupSize);

        // Spans align with word boundaries.
        Assert.Equal(word1.Schematic.SchematicId, result.Spans[0].SchematicId);
        Assert.Equal(0, result.Spans[0].StartIndex);
        Assert.Equal(2, result.Spans[0].Length);
        Assert.Equal(word2.Schematic.SchematicId, result.Spans[1].SchematicId);
        Assert.Equal(2, result.Spans[1].StartIndex);
        Assert.Equal(1, result.Spans[1].Length);
    }

    [Fact]
    public void Mode1_Maps_ModalFinal_To_DiatonicIndex3_And_ModalTenor_To_DiatonicIndex7()
    {
        // Minimal single-note unit in mode 1. Verifies the VolpianoParser join.
        var word = MakeWord("just-d",
            degrees: [0],
            flags: [ChantNoteFlags.StartOfWord | ChantNoteFlags.StartOfNeume]);
        var unit = new ChantMelodyGenerator.ChantUnitResult(
            Genre: ChantLevelKind.Antiphon,
            Label: "mode1-anchors",
            Mode: 1,
            Words: [word],
            CantusSelection: null);

        var result = ChantNoteAccentDataBuilder.BuildForUnit(unit);

        Assert.Single(result.Flat);
        Assert.Equal(3, result.Flat[0].ModalFinalPitch); // D
        Assert.Equal(7, result.Flat[0].ModalTenorPitch); // A
        Assert.Equal(3, result.Flat[0].Pitch);            // degree 0 + final 3 = D
    }

    private static ChantMelodyGenerator.WordSchematic MakeWord(
        string name,
        int[] degrees,
        ChantNoteFlags[] flags)
    {
        var schematic = new ChantSchematic
        {
            Degrees = [.. degrees],
            NoteFlags = [.. flags],
            Mode = 1,
            FinalisMidi = 62,
            Texture = TextureState.Ornate,
            SegmentKind = MelodicSegmentKind.Tenor,
        };
        return new ChantMelodyGenerator.WordSchematic(
            Segment: MelodicSegmentKind.Tenor,
            Name: name,
            Schematic: schematic);
    }
}
