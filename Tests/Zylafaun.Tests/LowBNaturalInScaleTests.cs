using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D236 third amendment (his "1, build it" 2026-11-25): in modes 1 and 2 the scale itself gives
/// the B below the final as B natural, so the word makers' tritone rules keep an F from it.
/// These tests set the process-ambient <see cref="ModalColorOptions.Current"/> (the scale reads
/// it), so they run in the serial ModalColorAmbient collection.
/// </summary>
[Collection("ModalColorAmbient")]
public class LowBNaturalInScaleTests
{
    private static T With<T>(ModalColorOptions options, Func<T> act)
    {
        var prior = ModalColorOptions.Current;
        try { ModalColorOptions.Current = options; return act(); }
        finally { ModalColorOptions.Current = prior; }
    }

    private static readonly ModalColorOptions Off = ModalColorOptions.Default with { LowBNaturalInScale = false };

    [Fact]
    public void SwitchOff_TheScaleHasOneBFlat_AsBefore()
    {
        Assert.Equal(-4, With(Off, () => ModalContract.Get(2).DegreeToSemitone(-2)));
        Assert.True(With(Off, () => ModalContract.Get(2).IsTritone(-2, 1)));   // B♭↔E
        Assert.False(With(Off, () => ModalContract.Get(2).IsTritone(-2, 2)));  // B♭↔F, a fifth
        Assert.Equal(-3, With(ModalColorOptions.Default, () => ModalContract.Get(2).DegreeToSemitone(-2)));
    }

    [Fact]
    public void WordPass_LowBWithNoRule_KeepsTheScalesNatural()
    {
        // Mode 2 "D C B C D" (0 -1 -2 -1 0): no flattening rule reaches the low B; the scale's own
        // colour stands — adjustment 0, sounding B natural (three semitones below the final).
        var degrees = ImmutableArray.Create(0, -1, -2, -1, 0);
        var c = ModalContract.Get(2);
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, ImmutableArray<ChantNoteFlags>.Empty, c, AccidentalInflectionPolicy.Contextual);
        int a = adj.IsDefaultOrEmpty ? 0 : adj[2];
        Assert.Equal(-3, c.DegreeToSemitone(-2) + a);
    }

    [Fact]
    public void LowBBesideTheFAbove_IsSungFlat_NeverAsATritone()
    {
        // Mode 2 "B | F" (-2 | 2) across two words: the word's own rules read only an F below a B,
        // so they leave this low B as the scale has it, natural; the pass across words finds the F
        // next to it and sings it flat: -1 from the scale's natural, a fifth below the F.
        var c = ModalContract.Get(2);
        var u = new ChantMelodyGenerator.ChantUnitResult(ChantLevelKind.Antiphon, "test", 2,
            [new ChantMelodyGenerator.WordSchematic(MelodicSegmentKind.Body, "w0",
                new ChantSchematic { Degrees = ImmutableArray.Create(0, -2), Mode = 2 }),
             new ChantMelodyGenerator.WordSchematic(MelodicSegmentKind.Body, "w1",
                new ChantSchematic { Degrees = ImmutableArray.Create(2, 0), Mode = 2 })], null);
        var list = new List<ChantMelodyGenerator.ChantUnitResult> { u };
        ContextualBColour.Apply(list, ModalColorOptions.Default);
        var a = list[0].Words[0].Schematic.SemitoneAdjustments;
        Assert.Equal(-1, a[1]);
        Assert.Equal(7, c.DegreeToSemitone(2) - (c.DegreeToSemitone(-2) + a[1]));
    }

    [Fact]
    public void SwitchOff_ContextualPass_RaisesTheLowBAsBefore()
    {
        // With the scale's single B-flat, the second amendment's natural low B is +1 again.
        var u = new ChantMelodyGenerator.ChantUnitResult(ChantLevelKind.Antiphon, "test", 1,
            [new ChantMelodyGenerator.WordSchematic(MelodicSegmentKind.Body, "w0",
                new ChantSchematic { Degrees = ImmutableArray.Create(-3, -2, -1, 0), Mode = 1 })], null);
        var list = new List<ChantMelodyGenerator.ChantUnitResult> { u };
        With(Off, () => { ContextualBColour.Apply(list, Off); return 0; });
        Assert.Equal(1, list[0].Words[0].Schematic.SemitoneAdjustments[1]);
    }

    /// <summary>Generated mode 2 antiphons, both word makers: every low B sounds either natural or,
    /// with an F nearer than any E within two notes, flat; never a B natural next to an F.</summary>
    [Theory]
    [InlineData(ChantWordMaker.Walker)]
    [InlineData(ChantWordMaker.Profile)]
    public void GeneratedMode2_NoLowBNaturalNextToAnF(ChantWordMaker maker)
    {
        var c = ModalContract.Get(2);
        int lowBs = 0;
        for (int seed = 1; seed <= 12; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = maker };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 2 };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + 2));
            foreach (var u in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009 + 2)))
            {
                var notes = new List<(int Deg, int Semis)>();
                foreach (var w in u.Words)
                {
                    if (w.IsRest || w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                    var a = w.Schematic.SemitoneAdjustments;
                    for (int k = 0; k < w.Schematic.Degrees.Length; k++)
                        notes.Add((w.Schematic.Degrees[k],
                            c.DegreeToSemitone(w.Schematic.Degrees[k]) + (!a.IsDefaultOrEmpty && k < a.Length ? a[k] : 0)));
                }
                for (int k = 0; k < notes.Count; k++)
                {
                    if (notes[k].Deg != -2) continue;
                    lowBs++;
                    Assert.True(notes[k].Semis is -3 or -4, $"seed {seed}: a low B neither B natural nor B-flat");
                    foreach (int j in new[] { k - 1, k + 1 })
                        if (j >= 0 && j < notes.Count)
                            Assert.False(Math.Abs(notes[j].Semis - notes[k].Semis) == 6,
                                $"{maker} seed {seed}: a tritone next to the low B");
                }
            }
        }
        Assert.True(lowBs > 0, $"{maker}: no low B in twelve mode 2 antiphons");
    }
}
