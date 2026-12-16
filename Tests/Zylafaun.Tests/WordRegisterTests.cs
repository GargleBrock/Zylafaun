using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.NoteRoles;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D294 ninety-seventh amendment (his "1, build it" 2026-11-25): the profile's words keep the
/// register the antiphons sing — how far a word reaches below and above its first note, and the
/// move into it from the previous word's last note — and in mode 2 they may go above the A, up
/// to the D; since the ninety-ninth (2026-11-26), in modes 4, 6 and 8 too, up to the octave
/// above the final. The walker is left as it was.
/// </summary>
public class WordRegisterTests
{
    private static WordMorphologyLibrary Newest()
    {
        int v = WordMorphologyLibraryStore.NewestVersion()!.Value;
        return WordMorphologyLibraryStore.Read(v).Library!;
    }

    [Fact]
    public void TheNewestLibrary_HasARegisterForEveryMode_ItsWordTablesThoseOfVersion4()
    {
        var lib = Newest();
        Assert.True(lib.Version >= 5);
        Assert.Equal(Enumerable.Range(1, 8), lib.Register.Select(r => r.Mode));
        Assert.All(lib.Register, r =>
        {
            Assert.NotEmpty(r.ReachBelow);
            Assert.NotEmpty(r.ReachAbove);
            Assert.NotEmpty(r.JoinFrom);
        });
        var v4 = WordMorphologyLibraryStore.Read(4).Library!;
        if (lib.Version is 5 or 6 or 7) Assert.Equal(v4.Fingerprint, lib.Fingerprint);
        Assert.True(v4.Register.IsEmpty);
    }

    // ── D294 ninety-eighth amendment (his "1, build it" 2026-11-25): each move inside a profile
    //    word as the antiphons' words move on from the note it leaves ──

    [Fact]
    public void Version6_HasTheMovesFromEachNote_ForEveryMode_Version5None()
    {
        var lib = Newest();
        Assert.True(lib.Version >= 6);
        Assert.All(lib.Register, r => Assert.False(r.MoveFrom.IsDefaultOrEmpty, $"mode {r.Mode}"));
        var v5 = WordMorphologyLibraryStore.Read(5).Library!;
        Assert.All(v5.Register, r => Assert.True(r.MoveFrom.IsDefaultOrEmpty));
        // version 5 makes no move weight: the factor is 1 for every move
        var reg5 = WordRegister.For(v5, 1, WordRegisterOptions.Default)!;
        Assert.Equal(1.0, reg5.MoveFactor(1, 0));
    }

    [Fact]
    public void Mode1_AnEIsSeldomRepeated_AndAnFStepsDownToIt()
    {
        var reg = WordRegister.For(Newest(), 1, WordRegisterOptions.Default)!;
        // E (one step above the final D) repeated, against D repeated and F repeated
        Assert.True(reg.MoveFactor(1, 0) < 0.5, $"E E {reg.MoveFactor(1, 0):0.00}");
        Assert.True(reg.MoveFactor(1, 0) < reg.MoveFactor(0, 0) / 4, $"E E {reg.MoveFactor(1, 0):0.00}, D D {reg.MoveFactor(0, 0):0.00}");
        Assert.True(reg.MoveFactor(1, 0) < reg.MoveFactor(2, 0) / 4, $"E E {reg.MoveFactor(1, 0):0.00}, F F {reg.MoveFactor(2, 0):0.00}");
        // from E the line goes on down to D more than it goes on from any note
        Assert.True(reg.MoveFactor(1, -1) > 1, $"E D {reg.MoveFactor(1, -1):0.00}");
        Assert.Equal(1.0, reg.MoveFactor(1, 9)); // wider than a fifth
    }

    [Fact]
    public void MoveByStartingNote_Off_MakesNoMoveWeight()
    {
        var off = WordRegisterOptions.Default with { MoveByStartingNote = false };
        var reg = WordRegister.For(Newest(), 1, off)!;
        Assert.Equal(1.0, reg.MoveFactor(1, 0));
        var allOff = off with { ReachBelowByFirstNote = false, ReachAboveByFirstNote = false, JoinByPreviousNote = false, OrdinaryWordReachFirst = false };
        Assert.Null(WordRegister.For(Newest(), 1, allOff));
    }

    [Fact]
    public void Mode1_TheProfileSeldomRepeatsAnE()
    {
        long es = 0, repeated = 0;
        for (int seed = 1; seed <= 24; seed++)
            foreach (var u in Generate(ChantWordMaker.Profile, 1, seed))
                foreach (var w in u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
                {
                    if (w.Schematic.SupplyRoute != ChantNoteOrigin.WordProfile) continue;
                    var d = w.Schematic.Degrees;
                    for (int i = 0; i < d.Length; i++)
                    {
                        if (d[i] != 1) continue;
                        es++;
                        if (i + 1 < d.Length && d[i + 1] == 1) repeated++;
                    }
                }
        Assert.True(es > 0, "no E in 24 mode 1 profile antiphons");
        // the antiphons repeat an E 2.4% of the time; the profile did 11% before the amendment
        Assert.True(repeated < 0.07 * es, $"{repeated} of {es} E's repeated inside a profile word");
    }

    [Fact]
    public void Mode2_AWordFromC_ReachingBelowIt_IsKeptLessOften_ThanOneStayingAbove()
    {
        var reg = WordRegister.For(Newest(), 2, WordRegisterOptions.Default)!;
        // C D E D C (no reach below the first note) against C B C (one step below it).
        double stays = reg.KeepChance([-1, 0, 1, 0, -1]);
        double dips = reg.KeepChance([-1, -2, -1]);
        Assert.True(dips < stays / 3, $"dips {dips:0.000} stays {stays:0.000}");
        Assert.Equal(1.0, reg.KeepChance([-1]));
    }

    [Fact]
    public void Mode2_FromC_AStepDownIntoTheNextWord_WeighsLessThanFromF()
    {
        var reg = WordRegister.For(Newest(), 2, WordRegisterOptions.Default)!;
        Assert.True(reg.JoinFactor(-1, -1) < 1);
        Assert.True(reg.JoinFactor(-1, -1) < reg.JoinFactor(2, -1));
        Assert.Equal(1.0, reg.JoinFactor(-1, 9)); // wider than the table
    }

    [Fact]
    public void SwitchesOff_NoRegister_AndEachPlagalModeKeepsItsOwnTop()
    {
        var off = WordRegisterOptions.Default with { ReachBelowByFirstNote = false, ReachAboveByFirstNote = false, JoinByPreviousNote = false, MoveByStartingNote = false, OrdinaryWordReachFirst = false };
        Assert.Null(WordRegister.For(Newest(), 2, off));
        var ownTop = WordRegisterOptions.Default with { PlagalHighestNote = null };
        foreach (int mode in new[] { 2, 4, 6, 8 })
        {
            // ninety-seventh (mode 2) and ninety-ninth (modes 4, 6, 8): the octave above the final
            Assert.Equal(7, WordRegisterOptions.Default.HighestNote(mode));
            Assert.Equal(4, ownTop.HighestNote(mode)); // the mode's own top, a fifth above the final
        }
        foreach (int mode in new[] { 1, 3, 5, 7 })
            Assert.Equal(7, WordRegisterOptions.Default.HighestNote(mode)); // the authentic modes' own top
    }

    // ── D294 ninety-ninth amendment (his "Implement number 1." 2026-11-26): in modes 4, 6 and 8 the
    //    profile's words may go above the mode's own top, up to the octave above the final ──

    [Theory]
    [InlineData(4)] // Hypophrygian: above the b, up to the e
    [InlineData(6)] // Hypolydian: above the c, up to the f
    [InlineData(8)] // Hypomixolydian: above the d, up to the g
    public void PlagalMode_TheProfileGoesAboveItsOwnTop_NeverAboveTheOctave_AndTheWalkerStaysAtIt(int mode)
    {
        int aboveOwnTop = 0, profileWords = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            foreach (var u in Generate(ChantWordMaker.Profile, mode, seed))
                foreach (var w in u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
                {
                    if (w.Schematic.SupplyRoute != ChantNoteOrigin.WordProfile) continue;
                    profileWords++;
                    Assert.All(w.Schematic.Degrees, d => Assert.True(d <= 7, $"mode {mode} seed {seed}: a profile note above the octave"));
                    if (w.Schematic.Degrees.Any(d => d > 4)) aboveOwnTop++;
                }
            foreach (var u in Generate(ChantWordMaker.Walker, mode, seed))
                foreach (var w in u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
                    Assert.All(w.Schematic.Degrees, d => Assert.True(d <= 4, $"mode {mode} seed {seed}: a walker note above the mode's own top"));
        }
        Assert.True(profileWords > 0, $"mode {mode}: no profile word was made");
        Assert.True(aboveOwnTop > 0, $"no profile word in 40 mode {mode} antiphons went above the mode's own top");
    }

    private static List<ChantMelodyGenerator.ChantUnitResult> Generate(ChantWordMaker maker, int mode, int seed)
    {
        var root = new ChantSuiteNode { WordMaker = maker };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
        root.Children.Add(unit);
        new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
        return ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009 + mode)).ToList();
    }

    [Fact]
    public void Mode2_TheProfileGoesAboveTheA_NeverAboveTheD_AndTheWalkerStaysAtTheA()
    {
        int aboveA = 0, profileWords = 0;
        for (int seed = 1; seed <= 24; seed++)
        {
            foreach (var u in Generate(ChantWordMaker.Profile, 2, seed))
                foreach (var w in u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
                {
                    if (w.Schematic.SupplyRoute != ChantNoteOrigin.WordProfile) continue;
                    profileWords++;
                    Assert.All(w.Schematic.Degrees, d => Assert.True(d <= 7, $"seed {seed}: a profile note above the D"));
                    if (w.Schematic.Degrees.Any(d => d > 4)) aboveA++;
                }
            foreach (var u in Generate(ChantWordMaker.Walker, 2, seed))
                foreach (var w in u.Words.Where(w => !w.IsRest && !w.Schematic.Degrees.IsDefaultOrEmpty))
                    Assert.All(w.Schematic.Degrees, d => Assert.True(d <= 4, $"seed {seed}: a walker note above the A"));
        }
        Assert.True(profileWords > 0, "no profile word was made");
        Assert.True(aboveA > 0, "no profile word in 24 mode 2 antiphons went above the A");
    }
}
