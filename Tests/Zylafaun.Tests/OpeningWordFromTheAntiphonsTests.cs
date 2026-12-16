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
/// D294 hundred-and-first amendment (his "1, build it" 2026-11-28): THE PROFILE'S OPENING WORD
/// FROM THE ANTIPHONS. The word library's version 8 counts the opening word's rows (Initium: its
/// note count, first and last notes, shapes and moves) from the Cantus Database folder's antiphons,
/// psalm-tone ending removed — as the register is counted — instead of the compiled-in catalogue,
/// whose opening words came mostly from Alleluias, Benedicamus and hymns and ran about twice the
/// antiphons' length. Every other row, and the register, is version 7's.
/// </summary>
public class OpeningWordFromTheAntiphonsTests
{
    private static WordMorphologyLibrary Read(int v) => WordMorphologyLibraryStore.Read(v).Library!;

    [Fact]
    public void Version8_ChangesTheOpeningWordsRowsOnly()
    {
        var v7 = Read(7);
        var v8 = Read(8);
        Assert.Equal(8, v8.Version);
        Assert.Contains(nameof(MelodicSegmentKind.Initium), WordMorphologyLibraryBuilder.KindsFromTheAntiphons);

        static string Json(WordMorphologyLibraryRow r) => JsonSerializer.Serialize(r, WordMorphologyLibraryBuilder.FileJson);
        static bool Kept(WordMorphologyLibraryRow r) => r.Kind != nameof(MelodicSegmentKind.Initium);
        Assert.Equal(v7.Rows.Where(Kept).Select(Json), v8.Rows.Where(Kept).Select(Json));
        Assert.Equal(v7.RegisterFingerprint, v8.RegisterFingerprint);
        Assert.Contains("antiphons", v8.CountedFrom);

        // one opening word for every antiphon the folder classifies: the modes add up to the whole
        var opening = v8.Rows.Where(r => r.Kind == nameof(MelodicSegmentKind.Initium)).ToList();
        Assert.Equal(Enumerable.Range(0, 9), opening.Select(r => r.Mode));
        Assert.Equal(opening.Single(r => r.Mode == 0).Units, opening.Where(r => r.Mode > 0).Sum(r => r.Units), 6);
        Assert.All(opening.Where(r => r.Mode > 0), r => Assert.True(r.Units >= 400, $"mode {r.Mode}: {r.Units} opening words"));
        // version 7's came from 552 catalogue melodies in all, mode 6 from ten
        Assert.True(v7.Rows.Single(r => r.Kind == nameof(MelodicSegmentKind.Initium) && r.Mode == 0).Units < 1000);
    }

    [Theory]
    // mode, the antiphons' mean opening word in notes (the folder, measured 2026-11-28)
    [InlineData(3, 5.94)]
    [InlineData(5, 5.21)]
    [InlineData(7, 4.93)]
    public void TheRowsMeanNoteCount_IsTheAntiphons(int mode, double antiphons)
    {
        var row = Read(8).Rows.Single(r => r.Kind == nameof(MelodicSegmentKind.Initium) && r.Mode == mode);
        double mean = row.NoteCount.Sum(c => c.Value * c.Weight) / row.NoteCount.Sum(c => c.Weight);
        Assert.Equal(antiphons, mean, 2);
    }

    private static List<int> OpeningWordLengths(int mode, int antiphons)
    {
        var lengths = new List<int>();
        for (int seed = 1; seed <= antiphons; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
            root.NodeSeed = seed * 7919 + mode;
            var words = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009))
                .SelectMany(u => u.Words)
                .Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty && w.Segment == MelodicSegmentKind.Initium)
                .ToList();
            lengths.AddRange(words.Select(w => w.Schematic.Degrees.Length));
        }
        return lengths;
    }

    [Theory]
    // mode, the antiphons' mean opening word; the Profile made 9.9, 10.4 and 11.6 notes with version 7
    [InlineData(3, 5.94)]
    [InlineData(5, 5.21)]
    [InlineData(7, 4.93)]
    public void TheProfilesOpeningWord_IsAboutAsLongAsTheAntiphons(int mode, double antiphons)
    {
        var lengths = OpeningWordLengths(mode, 40);
        Assert.True(lengths.Count >= 30, $"mode {mode}: {lengths.Count} opening words made");
        double mean = lengths.Average();
        Assert.True(mean < antiphons + 1.6, $"mode {mode}: opening words of {mean:0.00} notes, the antiphons' {antiphons}");
        // words of twelve notes or more: 2-5% of the antiphons' opening words, 28-43% with version 7
        Assert.True(lengths.Count(n => n >= 12) <= 0.15 * lengths.Count, $"mode {mode}: {lengths.Count(n => n >= 12)} of {lengths.Count} of 12+ notes");
    }
}
