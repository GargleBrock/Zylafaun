using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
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
/// D236 first amendment (2026-11-23): a B's colour by the E or F near it, across word boundaries;
/// B's on one pitch that follow one another agree. Degrees are steps above the final: in mode 3
/// (final E) F = 1, G = 2, A = 3, B = 4, c = 5, e = 7; in mode 1 (final D) E = 1, F = 2, A = 4,
/// B = 5, c = 6, e = 8.
/// </summary>
public class ContextualBColourTests
{
    private static ChantMelodyGenerator.ChantUnitResult Unit(int mode, params (int[] Degrees, int[]? Adjust)[] words)
        => new(ChantLevelKind.Antiphon, "test", mode,
            words.Select((w, i) => new ChantMelodyGenerator.WordSchematic(
                MelodicSegmentKind.Body, $"w{i}",
                new ChantSchematic
                {
                    Degrees = ImmutableArray.Create(w.Degrees),
                    Mode = mode,
                    SemitoneAdjustments = w.Adjust is null ? ImmutableArray<int>.Empty : ImmutableArray.Create(w.Adjust)
                })).ToList(),
            null);

    /// <summary>The semitone adjustment of one note (0 when the word has none).</summary>
    private static int Adj(ChantMelodyGenerator.ChantUnitResult u, int word, int note)
    {
        var a = u.Words[word].Schematic.SemitoneAdjustments;
        return a.IsDefaultOrEmpty ? 0 : a[note];
    }

    private static List<ChantMelodyGenerator.ChantUnitResult> Run(params ChantMelodyGenerator.ChantUnitResult[] units)
    {
        var list = units.ToList();
        ContextualBColour.Apply(list, ModalColorOptions.Default);
        return list;
    }

    [Fact]
    public void Mode3_HisBar111_BFlatThenBNaturalAcrossWords_BothNatural_ForTheEAbove()
    {
        // "G A B-flat | B c e": the word's own pass flattened the first B; the e above the second
        // B (a tritone from B-flat) is two notes away and no F is near.
        var u = Run(Unit(3, (new[] { 2, 3, 4 }, new[] { 0, 0, -1 }), (new[] { 4, 5, 7 }, null)))[0];
        Assert.Equal(0, Adj(u, 0, 2));
        Assert.Equal(0, Adj(u, 1, 0));
    }

    [Fact]
    public void Mode3_FNearInTheNextWord_Flat()
    {
        // "c B | F G": the F a fourth below the B begins the next word.
        var u = Run(Unit(3, (new[] { 5, 4 }, null), (new[] { 1, 2 }, null)))[0];
        Assert.Equal(-1, Adj(u, 0, 1));
    }

    [Fact]
    public void Mode1_BesideAnEAbove_Natural_InABFlatMode()
    {
        // "A B c e" in mode 1, whose own B is B-flat: the e two notes on keeps the B natural.
        var u = Run(Unit(1, (new[] { 4, 5, 6, 8 }, null)))[0];
        Assert.Equal(1, Adj(u, 0, 1));
    }

    [Fact]
    public void Mode1_FNear_Flat_EvenWhereTheWordPassRaisedIt()
    {
        // "F A B A" in mode 1: the F two notes back makes the B flat (mode 1's own B, adjustment
        // 0), though the word's own pass had raised it (+1).
        var u = Run(Unit(1, (new[] { 2, 4, 5, 4 }, new[] { 0, 0, 1, 0 })))[0];
        Assert.Equal(0, Adj(u, 0, 2));
        // "F G A B A": the F three notes back is out of the two-note reach; with the second
        // amendment off the raise stands ...
        var v = new List<ChantMelodyGenerator.ChantUnitResult> { Unit(1, (new[] { 2, 3, 4, 5, 4 }, new[] { 0, 0, 0, 1, 0 })) };
        ContextualBColour.Apply(v, ModalColorOptions.Default with { BWithNeitherNearByLine = false });
        Assert.Equal(1, Adj(v[0], 0, 3));
        // ... and with it on (D236 second amendment) the F three notes back makes it flat.
        var w = Run(Unit(1, (new[] { 2, 3, 4, 5, 4 }, new[] { 0, 0, 0, 1, 0 })))[0];
        Assert.Equal(0, Adj(w, 0, 3));
    }

    // ---- D236 second amendment (2026-11-24), modes 1 and 2.

    [Fact]
    public void Mode1_LowB_Natural()
    {
        // "A B C D" below and up to the final (degrees -3 -2 -1 0): no E or F near; the word's own
        // pass had flattened the low B (-1); it is natural (0: since the third amendment the
        // scale's own low B is natural).
        var u = Run(Unit(1, (new[] { -3, -2, -1, 0 }, new[] { 0, -1, 0, 0 })))[0];
        Assert.Equal(0, Adj(u, 0, 1));
    }

    [Fact]
    public void Mode2_LowB_WithTheFNear_IsFlat()
    {
        // "B D F" (degrees -2 0 2): the F a fifth above the low B is one note away; natural would
        // sing a tritone against it, so it is flat (-1 from the scale's natural low B).
        var u = Run(Unit(2, (new[] { -2, 0, 2 }, null)))[0];
        Assert.Equal(-1, Adj(u, 0, 0));
    }

    [Fact]
    public void Mode1_LowAndUpperB_EachReadAgainstItsOwnRegister()
    {
        // Mode 1 "B, C D ... G A B c": the low B natural is adjustment 0 (the scale's colour
        // below the final); the upper B with the line going above it is natural too, +1 from
        // the scale's B-flat above the final.
        var u = Run(Unit(1, (new[] { -2, -1, 0 }, null), (new[] { 3, 4, 5, 6 }, null)))[0];
        Assert.Equal(0, Adj(u, 0, 0));
        Assert.Equal(1, Adj(u, 1, 2));
    }

    [Fact]
    public void Mode1_UpperB_TheTopOfTheLine_Flat()
    {
        // "G A B A G": nothing higher within three notes, no E or F: flat, though the word's
        // own pass had raised it.
        var u = Run(Unit(1, (new[] { 3, 4, 5, 4, 3 }, new[] { 0, 0, 1, 0, 0 })))[0];
        Assert.Equal(0, Adj(u, 0, 2));
    }

    [Fact]
    public void Mode1_UpperB_TheLineGoesAbove_Natural()
    {
        // "G A B c d": the line goes above the B: natural.
        var u = Run(Unit(1, (new[] { 3, 4, 5, 6, 7 }, null)))[0];
        Assert.Equal(1, Adj(u, 0, 2));
    }

    [Fact]
    public void Mode1_UpperB_TheEThreeNotesAway_Natural_ThoughTheBIsTheTop()
    {
        // "E G A B A": the E a fifth below, three notes back, decides before the shape.
        var u = Run(Unit(1, (new[] { 1, 3, 4, 5, 4 }, null)))[0];
        Assert.Equal(1, Adj(u, 0, 3));
    }

    [Fact]
    public void Mode1_BsOneNoteApart_DecidedTogether()
    {
        // "G A B A B G A c": the first B alone would be the top of its line (flat), the second
        // has the c three notes on (natural); decided together, both natural.
        var u = Run(Unit(1, (new[] { 3, 4, 5, 4, 5, 3, 4, 6 }, null)))[0];
        Assert.Equal(1, Adj(u, 0, 2));
        Assert.Equal(1, Adj(u, 0, 4));
        // With that switch off, and the fourth amendment's (B's one or two notes apart agree in
        // every mode) off too, they differ.
        var v = new List<ChantMelodyGenerator.ChantUnitResult> { Unit(1, (new[] { 3, 4, 5, 4, 5, 3, 4, 6 }, null)) };
        ContextualBColour.Apply(v, ModalColorOptions.Default with { BsOneNoteApartAgree = false, BsTwoNotesApartAgree = false });
        Assert.Equal(0, Adj(v[0], 0, 2));
        Assert.Equal(1, Adj(v[0], 0, 4));
    }

    [Fact]
    public void Mode3_TheSecondAmendmentDoesNotApply()
    {
        // Mode 3 "G A B A G" (degrees 2 3 4 3 2), flattened by the word's own pass: the shape rule
        // is for modes 1 and 2 only, so the word's colour stands.
        var u = Run(Unit(3, (new[] { 2, 3, 4, 3, 2 }, new[] { 0, 0, -1, 0, 0 })))[0];
        Assert.Equal(-1, Adj(u, 0, 2));
    }

    [Fact]
    public void SecondAmendmentSwitchesOff_Mode1KeepsTheScalesColours()
    {
        // The second amendment's switches off: nothing near, so each B keeps the scale's own
        // colour — natural below the final (third amendment), B-flat above it.
        var off = ModalColorOptions.Default with { LowBNatural = false, BWithNeitherNearByLine = false, BsOneNoteApartAgree = false };
        var v = new List<ChantMelodyGenerator.ChantUnitResult>
        {
            Unit(1, (new[] { -3, -2, -1, 0 }, null)),
            Unit(1, (new[] { 3, 4, 5, 6, 7 }, null))
        };
        ContextualBColour.Apply(v, off);
        Assert.Equal(0, Adj(v[0], 0, 1));
        Assert.Equal(0, Adj(v[1], 0, 2));
    }

    [Fact]
    public void BothNear_TheNearerDecides()
    {
        // Mode 3 "F A B E": F two notes back, the E below one note on: natural, though the
        // word's own pass had flattened it.
        var u = Run(Unit(3, (new[] { 1, 3, 4, 0 }, new[] { 0, 0, -1, 0 })))[0];
        Assert.Equal(0, Adj(u, 0, 2));
        // Mode 3 "A e B F": the e above one note before, the F one note after: equally near, so
        // the word's own colour stands (flat here).
        var v = Run(Unit(3, (new[] { 3, 7, 4, 1 }, new[] { 0, 0, -1, 0 })))[0];
        Assert.Equal(-1, Adj(v, 0, 2));
    }

    [Fact]
    public void RunOfBs_AcrossWords_TakesItsFirstBColour_WhenNothingIsNear()
    {
        // Mode 3 "A B | B A": no E or F near; the first B natural, the second flattened by its
        // word's pass: both natural.
        var u = Run(Unit(3, (new[] { 3, 4 }, null), (new[] { 4, 3 }, new[] { -1, 0 })))[0];
        Assert.Equal(0, Adj(u, 0, 1));
        Assert.Equal(0, Adj(u, 1, 0));
    }

    [Fact]
    public void RunOfBs_ReadsTheContextAroundTheWholeRun()
    {
        // Mode 3 "c B | B G F": the F is three notes from the first B but two from the run's end.
        var u = Run(Unit(3, (new[] { 5, 4 }, null), (new[] { 4, 2, 1 }, null)))[0];
        Assert.Equal(-1, Adj(u, 0, 1));
        Assert.Equal(-1, Adj(u, 1, 0));
    }

    [Fact]
    public void OtherNotesAndDegrees_Untouched()
    {
        var u = Run(Unit(3, (new[] { 2, 3, 4 }, new[] { 0, 0, -1 }), (new[] { 4, 5, 7 }, null)))[0];
        Assert.Equal(new[] { 2, 3, 4 }, u.Words[0].Schematic.Degrees.ToArray());
        Assert.Equal(new[] { 4, 5, 7 }, u.Words[1].Schematic.Degrees.ToArray());
        Assert.Equal(0, Adj(u, 0, 0));
        Assert.Equal(0, Adj(u, 1, 2));
    }

    [Fact]
    public void SwitchedOff_ColoursStandAsTheWordPassLeftThem()
    {
        var list = new List<ChantMelodyGenerator.ChantUnitResult>
        {
            Unit(3, (new[] { 2, 3, 4 }, new[] { 0, 0, -1 }), (new[] { 4, 5, 7 }, null))
        };
        ContextualBColour.Apply(list, ModalColorOptions.Default with { DecideBByNearbyEOrF = false });
        Assert.Equal(-1, Adj(list[0], 0, 2));
        Assert.Equal(0, Adj(list[0], 1, 0));
    }

    /// <summary>
    /// Generated antiphons in all eight modes (Walker): no B-flat beside a B natural on the same
    /// pitch; no B-flat whose nearest tritone partner within two notes is an E; no B natural whose
    /// nearest is an F.
    /// </summary>
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)]
    public void GeneratedAntiphons_BColoursFollowTheNearbyEOrF(int mode)
    {
        int finalLetter = mode is 1 or 2 ? 1 : mode is 3 or 4 ? 2 : mode is 5 or 6 ? 3 : 4; // C=0 D=1 E=2 F=3 G=4
        // The scale's own B: flat in 5 and 6, and in 1 and 2 above the final (D236 third
        // amendment: natural below it).
        bool BakedFlat(int deg) => mode is 5 or 6 || (mode is 1 or 2 && deg >= 0);
        int bs = 0;
        for (int seed = 1; seed <= 12; seed++)
        {
            var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Walker };
            var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode };
            root.Children.Add(unit);
            new StructuralTimelineViewModel().FinishTree(unit, new Random(seed * 31 + mode));
            var results = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 1009 + mode));
            foreach (var u in results)
            {
                var seq = new List<(int Deg, bool? Flat)>();
                foreach (var w in u.Words)
                {
                    if (w.IsRest || w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                    var d = w.Schematic.Degrees;
                    var a = w.Schematic.SemitoneAdjustments;
                    for (int k = 0; k < d.Length; k++)
                    {
                        bool isB = (((finalLetter + d[k]) % 7) + 7) % 7 == 6;
                        int adj = !a.IsDefaultOrEmpty && k < a.Length ? a[k] : 0;
                        seq.Add((d[k], isB ? (BakedFlat(d[k]) ? adj == 0 : adj < 0) : null));
                    }
                }
                bool modes12 = mode is 1 or 2;
                for (int k = 0; k < seq.Count; k++)
                {
                    if (seq[k].Flat is not bool flat) continue;
                    bs++;
                    if (k + 1 < seq.Count && seq[k + 1].Deg == seq[k].Deg)
                        Assert.Equal(flat, seq[k + 1].Flat);
                    // Second amendment: in modes 1 and 2 B's one note apart agree too; fourth
                    // amendment: in every mode B's one or two notes apart agree.
                    if (k + 2 < seq.Count && seq[k + 2].Deg == seq[k].Deg)
                        Assert.True(flat == seq[k + 2].Flat, $"mode {mode} seed {seed}: a B-flat and a B natural one note apart");
                    if (k + 3 < seq.Count && seq[k + 3].Deg == seq[k].Deg)
                        Assert.True(flat == seq[k + 3].Flat, $"mode {mode} seed {seed}: a B-flat and a B natural two notes apart");
                    // Nearest tritone partner within two notes, if any, decides — unless this B is
                    // in a group of B's on one pitch with up to two notes between them, whose
                    // context is read around the whole group.
                    bool inRun = false;
                    for (int g = 1; g <= 3; g++)
                        inRun |= (k - g >= 0 && seq[k - g].Deg == seq[k].Deg) || (k + g < seq.Count && seq[k + g].Deg == seq[k].Deg);
                    if (inRun) continue;
                    int nearF = int.MaxValue, nearE = int.MaxValue;
                    for (int j = Math.Max(0, k - 2); j <= Math.Min(seq.Count - 1, k + 2); j++)
                    {
                        if (j == k) continue;
                        int dd = seq[j].Deg - seq[k].Deg;
                        if (dd == -3 || dd == 4) nearF = Math.Min(nearF, Math.Abs(j - k));
                        if (dd == -4 || dd == 3) nearE = Math.Min(nearE, Math.Abs(j - k));
                    }
                    if (nearE < nearF) Assert.False(flat, $"mode {mode} seed {seed}: a B-flat with an E nearer than any F");
                    if (nearF < nearE) Assert.True(flat, $"mode {mode} seed {seed}: a B natural with an F nearer than any E");
                    // Second amendment: in modes 1 and 2 a B below the final is natural unless the F is nearer.
                    if (modes12 && seq[k].Deg < 0 && !(nearF < nearE)) Assert.False(flat, $"mode {mode} seed {seed}: a B-flat below the final");
                }
            }
        }
        Assert.True(bs > 0, $"mode {mode}: no B was generated in twelve antiphons");
    }
}
