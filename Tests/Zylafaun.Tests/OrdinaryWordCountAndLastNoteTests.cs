using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

namespace Zylafaun.Tests;

/// <summary>
/// D294 hundred-and-fifth amendment (his "1, build it" 2026-12-02, with D517's third amendment and
/// D512's first): THE PROFILE'S ORDINARY WORD DRAWS ITS NOTE COUNT BY ITS FIRST NOTE, AND WEIGHS ITS
/// LAST NOTE BY ITS FIRST NOTE, REACH AND NOTE COUNT, as the antiphons' ordinary words have them.
/// The word library's version 13 adds the two tables to each mode's register; every row and every
/// other register table is version 12's.
/// </summary>
public class OrdinaryWordCountAndLastNoteTests
{
    private static WordMorphologyLibrary Read(int v) => WordMorphologyLibraryStore.Read(v).Library!;

    [Fact]
    public void Version13_AddsTheOrdinaryWordsCountAndLastNoteTablesOnly()
    {
        var v12 = Read(12);
        var v13 = Read(13);
        Assert.Equal(13, v13.Version);
        Assert.Equal(v12.Fingerprint, v13.Fingerprint);
        static string Json<T>(T x) => JsonSerializer.Serialize(x, WordMorphologyLibraryBuilder.FileJson);
        Assert.Equal(v12.Rows.Select(Json), v13.Rows.Select(Json));
        Assert.All(v12.Register, t => Assert.True(t.OrdinaryWordNotes.IsDefault && t.OrdinaryWordLastNote.IsDefault));
        var without = v13.Register.Select(t => t with { OrdinaryWordNotes = default, OrdinaryWordLastNote = default }).ToImmutableArray();
        Assert.Equal(v12.RegisterFingerprint, WordMorphologyLibraryBuilder.RegisterFingerprintOf(without));
        Assert.All(v13.Register, t =>
        {
            Assert.NotEmpty(t.OrdinaryWordNotes);
            Assert.NotEmpty(t.OrdinaryWordLastNote);
            Assert.All(t.OrdinaryWordNotes, c => Assert.True(c.Notes >= 1 && c.Count > 0));
            Assert.All(t.OrdinaryWordLastNote, c =>
            {
                Assert.InRange(c.Notes, 2, WordRegister.ReachNotesCap);
                Assert.InRange(c.Last, c.First - c.Below, c.First + c.Above);
            });
            // the words of two notes or more are those the reach table counts
            Assert.Equal(t.OrdinaryWordReach.Sum(c => c.Count), t.OrdinaryWordLastNote.Sum(c => c.Count));
            Assert.Equal(t.OrdinaryWordReach.Sum(c => c.Count), t.OrdinaryWordNotes.Where(c => c.Notes >= 2).Sum(c => c.Count));
        });
    }

    private static double MeanNotesFrom(WordRegisterTables t, int first)
    {
        var from = t.OrdinaryWordNotes.Where(c => c.First == first).ToList();
        return from.Sum(c => c.Notes * c.Count) / from.Sum(c => c.Count);
    }

    [Fact]
    public void TheNoteCountsFromANote_AreAShareEach_InAscendingOrder_LeaningOnThatNotesWords()
    {
        var lib = Read(13);
        foreach (int mode in new[] { 1, 5, 7 })
        {
            var t = lib.Register.Single(x => x.Mode == mode);
            var register = WordRegister.For(lib, mode)!;
            Assert.True(register.NoteCountByFirstNote);
            foreach (int first in t.OrdinaryWordNotes.Select(c => c.First).Distinct())
            {
                var counts = register.NoteCountsFrom(first);
                Assert.Equal(1.0, counts.Sum(c => c.Value), 9);
                Assert.Equal(counts.Select(c => c.Key).Order(), counts.Select(c => c.Key));
                double words = t.OrdinaryWordNotes.Where(c => c.First == first).Sum(c => c.Count);
                if (words < 300) continue;
                double mean = counts.Sum(c => c.Key * c.Value);
                Assert.True(Math.Abs(mean - MeanNotesFrom(t, first)) < 0.1, $"mode {mode} from {first}: {mean:0.00} against {MeanNotesFrom(t, first):0.00}");
            }
        }
        // the antiphons' ordinary words are longer from some notes than from others: mode 5 (the
        // trial, 2026-11-29: a word starting on c held 4.1 notes, one starting on a 3.5)
        var m5 = lib.Register.Single(x => x.Mode == 5);
        Assert.True(MeanNotesFrom(m5, 4) > MeanNotesFrom(m5, 2) + 0.3, $"from c {MeanNotesFrom(m5, 4):0.00}, from a {MeanNotesFrom(m5, 2):0.00}");
    }

    [Fact]
    public void TheLastNoteShares_OfAFirstNoteReachAndLength_AddUpToOne()
    {
        var lib = Read(13);
        var register = WordRegister.For(lib, 6)!;
        Assert.True(register.LastNoteByReach);
        foreach (var (below, above, notes) in new[] { (0, 2, 3), (1, 1, 4), (0, 0, 2), (2, 3, 12) })
        {
            double sum = Enumerable.Range(-12, 25).Sum(e => register.LastNoteShare(0, below, above, notes, e));
            Assert.Equal(1.0, sum, 9);
        }
        Assert.Equal(0, register.LastNoteShare(30, 0, 1, 3, 30));
    }

    [Fact]
    public void BothDrawsNeedVersion13_AndEachHasItsSwitch()
    {
        Assert.False(WordRegister.For(Read(12), 1)!.NoteCountByFirstNote);
        Assert.False(WordRegister.For(Read(12), 1)!.LastNoteByReach);
        var off = WordRegisterOptions.Default with { OrdinaryWordNoteCountByFirstNote = false, OrdinaryWordLastNoteByReach = false };
        var r = WordRegister.For(Read(13), 1, off)!;
        Assert.False(r.NoteCountByFirstNote);
        Assert.False(r.LastNoteByReach);
        Assert.True(WordRegisterOptions.Default.OrdinaryWordNoteCountByFirstNote);
        Assert.True(WordRegisterOptions.Default.OrdinaryWordLastNoteByReach);
    }

    private static ProfileWordRequest Request(int mode, int previous, WordRegisterOptions? options = null)
    {
        var lib = Read(13);
        var tables = WordMorphologyTables.Resolve(lib, "Body", mode, ModalContract.Get(mode).TenorDegree)!;
        var register = WordRegister.For(lib, mode, options);
        return new ProfileWordRequest
        {
            Tables = tables,
            Context = HeldFillContext.For(mode, recitationWord: false) with { Register = register },
            PreviousNote = previous,
            JoinFromCorpus = true,
            Register = register,
        };
    }

    private static List<int[]> Words(ProfileWordRequest request, int count)
    {
        var words = new List<int[]>();
        for (int seed = 1; seed <= count; seed++)
            if (ProfileWordGenerator.Generate(request, new Random(seed)) is { } w) words.Add([.. w.Degrees]);
        return words;
    }

    [Fact]
    public void InMode5_AnOrdinaryWordFromC_IsAsLongAsTheAntiphons()
    {
        // the antiphons' ordinary words starting on c (4 steps above the final F); the Body row's
        // table, counted from the catalogue over every first note, made them shorter
        var t = Read(13).Register.Single(x => x.Mode == 5);
        double antiphons = MeanNotesFrom(t, 4);
        var on = Words(Request(5, 4), 1200).Where(w => w[0] == 4).ToList();
        var off = Words(Request(5, 4, WordRegisterOptions.Default with { OrdinaryWordNoteCountByFirstNote = false, OrdinaryWordLastNoteByReach = false }), 1200)
            .Where(w => w[0] == 4).ToList();
        Assert.True(on.Count >= 150 && off.Count >= 150, $"{on.Count} and {off.Count} words from c");
        double onMean = on.Average(w => w.Length), offMean = off.Average(w => w.Length);
        Assert.True(Math.Abs(onMean - antiphons) < Math.Abs(offMean - antiphons),
            $"antiphons {antiphons:0.00}, switches on {onMean:0.00}, off {offMean:0.00}");
        Assert.True(Math.Abs(onMean - antiphons) < 0.3, $"antiphons {antiphons:0.00}, switches on {onMean:0.00}");
    }

    [Fact]
    public void InMode6_AnOrdinaryWordFromTheFinal_EndsAsTheAntiphonsDo()
    {
        // the last notes of the antiphons' ordinary words of two notes or more starting on the final
        var t = Read(13).Register.Single(x => x.Mode == 6);
        var ant = t.OrdinaryWordLastNote.Where(c => c.First == 0).GroupBy(c => c.Last).ToDictionary(g => g.Key, g => g.Sum(c => c.Count));
        double antTotal = ant.Values.Sum();
        double Off(List<int[]> words)
        {
            var from = words.Where(w => w[0] == 0 && w.Length >= 2).ToList();
            var keys = ant.Keys.Union(from.Select(w => w[^1])).ToList();
            return 50.0 * keys.Sum(k => Math.Abs(ant.GetValueOrDefault(k) / antTotal - (double)from.Count(w => w[^1] == k) / from.Count));
        }
        var on = Words(Request(6, 0), 1200);
        var off = Words(Request(6, 0, WordRegisterOptions.Default with { OrdinaryWordLastNoteByReach = false }), 1200);
        Assert.True(on.Count(w => w[0] == 0 && w.Length >= 2) >= 150, "words from the final");
        Assert.True(Off(on) < Off(off), $"last notes off the antiphons' (points): switch on {Off(on):0.0}, off {Off(off):0.0}");
    }
}
