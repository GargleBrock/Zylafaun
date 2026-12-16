using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling D141: every note that is part of a soggetto is marked as such, by a
// two-byte theme ID (the D124 role record's 16-bit figure index) pointing into
// the composition's FROZEN theme table — the figure vocabulary persisted in
// admission order, each row carrying its kind. The leader is tagged too: the
// followed-closely sounding chant's statement tones are stamped at piece
// construction (the followers were already stamped at engine emission).
// ─────────────────────────────────────────────────────────────────────────────
public class ThemeTableTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long H = checked((long)ChrononTime.CHRONONS_PER_HALF_NOTE);

    private static MelodicFigure Soggetto(int phrase, int firstGiven, params int[] contour) =>
        new($"P{phrase + 1} soggetto", FigureKind.Soggetto, phrase,
            contour, Enumerable.Repeat(W, contour.Length + 1).ToList(), firstGiven);

    private static MelodicFigure HeadCell(int phrase, int firstGiven, params int[] contour) =>
        new($"P{phrase + 1} head cell", FigureKind.HeadCell, phrase,
            contour, Enumerable.Repeat(W, contour.Length + 1).ToList(), firstGiven);

    [Fact]
    public void ThemeTableOf_MapsTheVocabularyInOrder_KindsIdentified()
    {
        var vocabulary = new FigureVocabulary(
            new List<MelodicFigure>
            {
                Soggetto(phrase: 0, firstGiven: 0, 1, 1, -1),
                HeadCell(phrase: 0, firstGiven: 0, 1, 1),
                Soggetto(phrase: 1, firstGiven: 9, -1, 2),
            },
            HeadFigureIndex: 0);

        var table = MultiVoiceComposer.ThemeTableOf(vocabulary)!;

        // Row index IS the theme ID — same order, no remapping; each row
        // records its own kind (his D141 condition: each type identified
        // as such, so categories of thematic material can be searched).
        Assert.Equal(3, table.Count);
        Assert.Equal("P1 soggetto", table[0].Name);
        Assert.Equal((byte)FigureKind.Soggetto, table[0].Kind);
        Assert.Equal(0, table[0].Phrase);
        Assert.Equal(new[] { 1, 1, -1 }, table[0].DegreeContour);
        Assert.Equal(0, table[0].FirstGivenIndex);
        Assert.Equal((byte)FigureKind.HeadCell, table[1].Kind);
        Assert.Equal((byte)FigureKind.Soggetto, table[2].Kind);
        Assert.Equal(9, table[2].FirstGivenIndex);
        Assert.Equal(1, table[2].Phrase);
    }

    [Fact]
    public void ThemeTableOf_NullOrEmptyVocabulary_YieldsNull()
    {
        Assert.Null(MultiVoiceComposer.ThemeTableOf(null));
        Assert.Null(MultiVoiceComposer.ThemeTableOf(
            new FigureVocabulary(new List<MelodicFigure>(), HeadFigureIndex: -1)));
    }

    [Fact]
    public void TagLeaderStatements_StampsTheSoggettoSpans_AndNothingElse()
    {
        // Six chant tones; the phrase soggetto is three tones starting at
        // given 1. Cells are NOT statement spans — only the soggetto's own
        // derivation span is the leader's statement (D141.5a: member = the
        // statement tones, not the whole entry span).
        var cf = new List<VoiceEvent>
        {
            new(0, W, 62), new(W, W, 64), new(2 * W, W, 65),
            new(3 * W, W, 64), new(4 * W, W, 62), new(5 * W, W, 60),
        };
        var vocabulary = new FigureVocabulary(
            new List<MelodicFigure>
            {
                HeadCell(phrase: 0, firstGiven: 1, 1),
                Soggetto(phrase: 0, firstGiven: 1, 1, -1),
            },
            HeadFigureIndex: 1);

        var tagged = MultiVoiceComposer.TagLeaderStatements(cf, vocabulary);

        // Givens 1..3 carry the soggetto's theme ID (row 1); the rest are
        // untouched — including given 0, inside the head cell's span.
        foreach (int g in new[] { 1, 2, 3 })
        {
            var view = CounterpointNoteRole.Read(tagged[g].Role);
            Assert.NotNull(view);
            Assert.Equal(FigureKind.Soggetto, view!.Value.Figure);
            Assert.Equal(1, view.Value.FigureIndex);
        }
        foreach (int g in new[] { 0, 4, 5 })
            Assert.True(tagged[g].Role.IsUntagged);

        // Nothing but the role moved: times, pitches, provenance identical.
        Assert.Equal(cf.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch, e.Provenance)),
            tagged.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch, e.Provenance)));
    }

    [Fact]
    public void TagLeaderStatements_NeverOverwritesAnExistingRole()
    {
        // A note already carrying a role record keeps it — a future chant-
        // vocabulary record is never silently replaced by the leader stamp.
        var existing = CounterpointNoteRole.Make(dissonance: DissonanceRole.PassingTone);
        var cf = new List<VoiceEvent>
        {
            new(0, W, 62), new(W, W, 64, Role: existing), new(2 * W, W, 65),
        };
        var vocabulary = new FigureVocabulary(
            new List<MelodicFigure> { Soggetto(phrase: 0, firstGiven: 0, 1, 1) },
            HeadFigureIndex: 0);

        var tagged = MultiVoiceComposer.TagLeaderStatements(cf, vocabulary);

        Assert.Equal(existing, tagged[1].Role);
        var view = CounterpointNoteRole.Read(tagged[0].Role);
        Assert.Equal(FigureKind.Soggetto, view!.Value.Figure);
        Assert.Equal(FigureKind.Soggetto, CounterpointNoteRole.Read(tagged[2].Role)!.Value.Figure);
    }

    [Fact]
    public void CompositionRoundTrip_CarriesTheThemeTable()
    {
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1)
        {
            Title = "theme table roundtrip",
            ThemeTable = new List<ThemeTableEntry>
            {
                new("P1 soggetto", (byte)FigureKind.Soggetto, 0,
                    new List<int> { 1, 1, -1 }, new List<long> { W, W, H, W }, 0),
                new("P1 head cell", (byte)FigureKind.HeadCell, 0,
                    new List<int> { 1, 1 }, new List<long> { W, W, H }, 0),
            },
        };

        var dto = CompositionMapper.ToDto(comp);
        Assert.NotNull(dto.ThemeTable);
        Assert.Equal(2, dto.ThemeTable!.Count);
        Assert.Equal("P1 soggetto", dto.ThemeTable[0].Name);
        Assert.Equal((byte)FigureKind.Soggetto, dto.ThemeTable[0].Kind);

        var back = CompositionMapper.FromDto(dto);
        Assert.NotNull(back.ThemeTable);
        Assert.Equal(2, back.ThemeTable!.Count);
        for (int i = 0; i < 2; i++)
        {
            Assert.Equal(comp.ThemeTable[i].Name, back.ThemeTable[i].Name);
            Assert.Equal(comp.ThemeTable[i].Kind, back.ThemeTable[i].Kind);
            Assert.Equal(comp.ThemeTable[i].Phrase, back.ThemeTable[i].Phrase);
            Assert.Equal(comp.ThemeTable[i].DegreeContour, back.ThemeTable[i].DegreeContour);
            Assert.Equal(comp.ThemeTable[i].CanonicalDurations, back.ThemeTable[i].CanonicalDurations);
            Assert.Equal(comp.ThemeTable[i].FirstGivenIndex, back.ThemeTable[i].FirstGivenIndex);
        }
    }

    [Fact]
    public void CompositionWithoutThemes_WritesNoTable_AndLegacyLoadsNull()
    {
        var dto = CompositionMapper.ToDto(
            new Composition(surfaceChannelCount: 1, initialMeasureCount: 1));
        Assert.Null(dto.ThemeTable);

        var back = CompositionMapper.FromDto(dto);
        Assert.Null(back.ThemeTable);
    }

    [Fact]
    public void AssembledPiece_EmbedsTheThemeTableOnTheComposition()
    {
        var cf = new List<VoiceEvent> { new(0, W, 62), new(W, W, 64) };
        var table = new List<ThemeTableEntry>
        {
            new("P1 soggetto", (byte)FigureKind.Soggetto, 0,
                new List<int> { 1 }, new List<long> { W, W }, 0),
        };
        var piece = new MultiVoicePiece(
            cf,
            new List<ComposedVoice>(),
            new ModeContext(
                Finalis: 62,
                PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
                AllowFicta: true),
            new DeepStructureNode(),
            new List<InterVoiceStrain>(),
            ThemeTable: table);

        var assembled = PieceAssembler.Assemble(piece, "theme table embed probe");

        Assert.Same(table, assembled.Composition.ThemeTable);
    }
}
