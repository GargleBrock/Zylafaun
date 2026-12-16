using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D294 hundred-and-fourth amendment (his "1, build it" 2026-11-29): THE PROFILE'S ORDINARY WORD
/// DRAWS ITS REACH FROM ITS FIRST NOTE. The word library's version 10 adds, per mode, the
/// antiphons' ordinary words by first note and number of notes with how far each reaches below and
/// above its first note; an ordinary word (the Body row) places its first note, draws its note
/// count, then its reach from that table, in place of the range from its length band's table.
/// Every other row, and every other register table, is version 9's.
/// </summary>
public class OrdinaryWordReachFirstTests
{
    private static WordMorphologyLibrary Read(int v) => WordMorphologyLibraryStore.Read(v).Library!;

    [Fact]
    public void Version10_AddsTheOrdinaryWordsReachTableOnly()
    {
        var v9 = Read(9);
        var v10 = Read(10);
        Assert.Equal(10, v10.Version);
        Assert.Equal(v9.Fingerprint, v10.Fingerprint);
        static string Json<T>(T x) => JsonSerializer.Serialize(x, WordMorphologyLibraryBuilder.FileJson);
        Assert.Equal(v9.Rows.Select(Json), v10.Rows.Select(Json));

        // the register is version 9's but for the new table
        Assert.All(v9.Register, t => Assert.True(t.OrdinaryWordReach.IsDefault));
        var without = v10.Register.Select(t => t with { OrdinaryWordReach = default }).ToImmutableArray();
        Assert.Equal(v9.RegisterFingerprint, WordMorphologyLibraryBuilder.RegisterFingerprintOf(without));
        Assert.Equal(Enumerable.Range(1, 8), v10.Register.Select(t => t.Mode));
        Assert.All(v10.Register, t =>
        {
            Assert.NotEmpty(t.OrdinaryWordReach);
            Assert.All(t.OrdinaryWordReach, c =>
            {
                Assert.InRange(c.Notes, 2, WordRegister.ReachNotesCap);
                Assert.True(c.Below >= 0 && c.Above >= 0 && c.Count > 0);
            });
        });
    }

    [Theory]
    // mode, the reciting tone in steps from the final, the antiphons' ordinary words of two notes
    // or more starting on the final that reach it or above (%, the folder, measured 2026-11-29)
    [InlineData(1, 4, 8.70)]
    [InlineData(7, 4, 7.28)]
    public void TheTable_IsTheAntiphonsOrdinaryWords(int mode, int recitingTone, double share)
    {
        var fromFinal = Read(10).Register.Single(t => t.Mode == mode).OrdinaryWordReach.Where(c => c.First == 0).ToList();
        double reaching = 100.0 * fromFinal.Where(c => c.Above >= recitingTone).Sum(c => c.Count) / fromFinal.Sum(c => c.Count);
        Assert.Equal(share, reaching, 2);
    }

    [Fact]
    public void TheReachesFromANote_AreAShareEach_InAscendingOrder()
    {
        var register = WordRegister.For(Read(10), 7)!;
        foreach (int notes in new[] { 2, 3, 5, 9, 14 })
        {
            var reaches = register.ReachesFrom(0, notes);
            Assert.NotEmpty(reaches);
            Assert.Equal(1.0, reaches.Sum(r => r.Weight), 9);
            Assert.Equal(reaches.Select(r => r.Reach).Order(), reaches.Select(r => r.Reach));
        }
        // a note no ordinary word of the antiphons starts on
        Assert.False(register.HasReachFrom(30));
        Assert.Empty(register.ReachesFrom(30, 3));
    }

    private static ProfileWordRequest Request(string kind, int mode, WordMorphologyLibrary lib, WordRegisterOptions? options = null)
    {
        var tables = WordMorphologyTables.Resolve(lib, kind, mode, ModalContract.Get(mode).TenorDegree)!;
        var register = WordRegister.For(lib, mode, options);
        return new ProfileWordRequest
        {
            Tables = tables,
            Context = HeldFillContext.For(mode, recitationWord: false) with { Register = register },
            PreviousNote = 0,
            JoinFromCorpus = true,
            Register = register,
        };
    }

    [Fact]
    public void OnlyAnOrdinaryWord_UnderVersion10_WithTheSwitchOn_DrawsItsReachFirst()
    {
        var v10 = Read(10);
        Assert.True(ProfileWordGenerator.DrawsReachFirst(Request("Body", 7, v10)));
        Assert.False(ProfileWordGenerator.DrawsReachFirst(Request("Initium", 7, v10)));
        Assert.False(ProfileWordGenerator.DrawsReachFirst(Request("Termination", 7, v10)));
        // version 9 holds no such table: the word is made as before
        Assert.False(ProfileWordGenerator.DrawsReachFirst(Request("Body", 7, Read(9))));
        // the switch off: as before
        var off = WordRegisterOptions.Default with { OrdinaryWordReachFirst = false };
        Assert.False(ProfileWordGenerator.DrawsReachFirst(Request("Body", 7, v10, off)));
    }

    /// <summary>Of the words made from <paramref name="request"/> that start on the final and have
    /// two notes or more, the share (%) reaching the reciting tone or above, and how many.</summary>
    private static (double Share, int Words) ClimbFromTheFinal(ProfileWordRequest request, int recitingTone)
    {
        int words = 0, climbing = 0;
        for (int seed = 1; seed <= 1500; seed++)
        {
            if (ProfileWordGenerator.Generate(request, new Random(seed)) is not { } w) continue;
            if (w.Degrees.Length < 2 || w.Degrees[0] != 0) continue;
            words++;
            if (w.Degrees.Max() >= recitingTone) climbing++;
        }
        return (words == 0 ? 0 : 100.0 * climbing / words, words);
    }

    [Fact]
    public void AnOrdinaryWordFromTheFinal_InMode7_ClimbsToTheRecitingToneAboutAsOftenAsTheAntiphons()
    {
        // the antiphons 7.3%; the Profile 30.2% before this amendment, 9.9% with it (720 suites)
        var v10 = Read(10);
        var on = ClimbFromTheFinal(Request("Body", 7, v10), 4);
        var off = ClimbFromTheFinal(Request("Body", 7, v10, WordRegisterOptions.Default with { OrdinaryWordReachFirst = false }), 4);
        Assert.True(on.Words >= 200 && off.Words >= 200, $"{on.Words} and {off.Words} words from the final");
        Assert.True(on.Share < 15, $"reach first: {on.Share:0.0}% of {on.Words} words climb to the reciting tone");
        Assert.True(off.Share > on.Share + 5, $"switch off {off.Share:0.0}%, on {on.Share:0.0}%");
    }

    [Fact]
    public void AnOrdinaryWord_KeepsTheReachItDrew()
    {
        // the fill is held to the drawn reach: every word made reach first lies inside the notes its
        // first note's table allows, and no ordinary word of the antiphons from the final reaches
        // further below it than the table holds
        var v10 = Read(10);
        var request = Request("Body", 7, v10);
        var reaches = request.Register!.ReachesFrom(0, 3).Select(r => r.Reach).ToHashSet();
        int checkedWords = 0;
        for (int seed = 1; seed <= 600; seed++)
        {
            if (ProfileWordGenerator.Generate(request with { NoteCount = 3 }, new Random(seed)) is not { } w) continue;
            if (w.Degrees[0] != 0) continue;
            checkedWords++;
            Assert.Contains((w.Degrees[0] - w.Degrees.Min(), w.Degrees.Max() - w.Degrees[0]), reaches);
        }
        Assert.True(checkedWords >= 100, $"{checkedWords} words checked");
    }

    private static List<int[]> OrdinaryWords(int mode, int antiphons)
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
                .Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty && w.Segment == MelodicSegmentKind.Body)
                .Select(w => w.Schematic.Degrees.ToArray()));
        }
        return words;
    }

    [Fact]
    public void ThePiecesOrdinaryWordsFromTheFinal_InMode7_SeldomClimbToTheRecitingTone()
    {
        var fromFinal = OrdinaryWords(7, 80).Where(w => w.Length >= 2 && w[0] == 0).ToList();
        Assert.True(fromFinal.Count >= 40, $"{fromFinal.Count} ordinary words from the final");
        double share = 100.0 * fromFinal.Count(w => w.Max() >= 4) / fromFinal.Count;
        Assert.True(share < 20, $"{share:0.0}% of {fromFinal.Count} ordinary words from the final climb to the reciting tone");
    }
}
