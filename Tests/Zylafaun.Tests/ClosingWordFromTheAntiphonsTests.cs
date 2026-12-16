using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D294 hundred-and-second amendment (his "1, build it" 2026-11-28): THE PROFILE'S CLOSING WORD
/// FROM THE ANTIPHONS. The word library's version 9 counts the closing word's rows (Termination:
/// its note count, first and last notes, shapes, moves, and its Gregorian three-note closing
/// figures) from the Cantus Database folder's antiphons, psalm-tone ending removed, as version 8
/// counts the opening word's; every other row, and the register, is version 8's.
/// </summary>
public class ClosingWordFromTheAntiphonsTests
{
    private static WordMorphologyLibrary Read(int v) => WordMorphologyLibraryStore.Read(v).Library!;

    [Fact]
    public void Version9_ChangesTheClosingWordsRowsOnly()
    {
        var v8 = Read(8);
        var v9 = Read(9);
        Assert.Equal(9, v9.Version);
        Assert.Equal(
            new[] { nameof(MelodicSegmentKind.Initium), nameof(MelodicSegmentKind.Termination) },
            WordMorphologyLibraryBuilder.KindsFromTheAntiphons.Order(StringComparer.Ordinal).ToArray());

        static string Json(WordMorphologyLibraryRow r) => JsonSerializer.Serialize(r, WordMorphologyLibraryBuilder.FileJson);
        static bool Kept(WordMorphologyLibraryRow r) => r.Kind != nameof(MelodicSegmentKind.Termination);
        Assert.Equal(v8.Rows.Where(Kept).Select(Json), v9.Rows.Where(Kept).Select(Json));
        Assert.Equal(v8.RegisterFingerprint, v9.RegisterFingerprint);
        Assert.Contains("closing word", v9.CountedFrom);

        // one closing word for every antiphon the folder classifies, as many as opening words
        var closing = v9.Rows.Where(r => r.Kind == nameof(MelodicSegmentKind.Termination)).ToList();
        var opening = v9.Rows.Where(r => r.Kind == nameof(MelodicSegmentKind.Initium)).ToList();
        Assert.Equal(Enumerable.Range(0, 9), closing.Select(r => r.Mode));
        Assert.Equal(opening.Select(r => r.Units), closing.Select(r => r.Units));
        Assert.True(v8.Rows.Single(r => r.Kind == nameof(MelodicSegmentKind.Termination) && r.Mode == 0).Units < 1000);

        // the closing figures: three notes landing on the final, in every mode, counted from the final
        foreach (var row in closing.Where(r => r.Mode > 0))
        {
            Assert.NotEmpty(row.Figures);
            Assert.Equal("final", row.FiguresCountedFrom);
            Assert.All(row.Figures, f => { Assert.Equal(3, f.Degrees.Length); Assert.Equal(0, f.Degrees[^1]); });
        }
        Assert.Empty(closing.Single(r => r.Mode == 0).Figures);
    }

    [Theory]
    // mode, the antiphons' mean closing word in notes (the folder, measured 2026-11-28)
    [InlineData(2, 4.47)]
    [InlineData(7, 3.57)]
    public void TheRowsMeanNoteCount_IsTheAntiphons(int mode, double antiphons)
    {
        var row = Read(9).Rows.Single(r => r.Kind == nameof(MelodicSegmentKind.Termination) && r.Mode == mode);
        double mean = row.NoteCount.Sum(c => c.Value * c.Weight) / row.NoteCount.Sum(c => c.Weight);
        Assert.Equal(antiphons, mean, 2);
    }

    private static List<int[]> ClosingWords(int mode, int antiphons)
    {
        var words = new List<int[]>();
        for (int seed = 1; seed <= antiphons; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            words.AddRange(ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .SelectMany(u => u.Words)
                .Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty && w.Segment == MelodicSegmentKind.Termination)
                .Select(w => w.Schematic.Degrees.ToArray()));
        }
        return words;
    }

    [Fact]
    public void TheProfilesClosingWord_InMode7_IsAboutAsLongAsTheAntiphons_AndRepeatsAsOften()
    {
        // the antiphons: 3.62 notes, a quarter of its notes repeat the note before (25.1%);
        // version 8's Profile: 4.61 notes, 17.9% (measured 2026-11-28, 720 antiphons)
        var words = ClosingWords(7, 60);
        Assert.True(words.Count >= 60, $"{words.Count} closing words made");
        Assert.All(words, w => Assert.Equal(0, w[^1])); // every closing word lands on the final
        double notes = words.Average(w => w.Length);
        double repeats = 100.0 * words.Sum(w => w.Zip(w.Skip(1)).Count(p => p.First == p.Second)) / words.Sum(w => w.Length);
        Assert.True(notes < 4.3, $"closing words of {notes:0.00} notes");
        Assert.True(repeats > 20, $"{repeats:0.0}% of the closing words' notes repeat the note before");
    }
}
