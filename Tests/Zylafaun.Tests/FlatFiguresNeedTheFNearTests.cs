using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D236 fourth amendment (his "1, build it" 2026-12-11, after his audit of "A1"): in modes 3, 4, 7
/// and 8 a figure of the flattening rules makes a B flat only with the F a tritone from B natural
/// within two notes (<see cref="ModalColorOptions.FlatFiguresNeedTheFNear"/>); in every mode B's on
/// one pitch with one or two notes between them are decided together
/// (<see cref="ModalColorOptions.BsTwoNotesApartAgree"/>). Degrees are steps above the final: in
/// mode 7 (final G) E = -2, F = -1, A = 1, B = 2, c = 3, d = 4, f = 6; in mode 3 (final E) F = 1,
/// G = 2, A = 3, B = 4; in mode 1 (final D) A, = -3, B, = -2; in mode 5 (final F) G = 1, A = 2,
/// B = 3.
/// </summary>
public class FlatFiguresNeedTheFNearTests
{
    private static readonly ModalColorOptions On = ModalColorOptions.Default;
    private static readonly ModalColorOptions FiguresOff = ModalColorOptions.Default with { FlatFiguresNeedTheFNear = false };

    /// <summary>The word pass's adjustments for one word under the given options.</summary>
    private static int[] Pass(int mode, int[] degrees, ModalColorOptions options, ImmutableArray<StoredFlatClass> stored = default)
    {
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            ImmutableArray.Create(degrees), ImmutableArray<ChantNoteFlags>.Empty, ModalContract.Get(mode),
            ModalColorPass.DefaultPolicyForMode(mode), stored, options);
        return adj.IsDefaultOrEmpty ? new int[degrees.Length] : adj.ToArray();
    }

    // ---- The figures need the F near (modes 3, 4, 7, 8).

    [Fact]
    public void Mode7_HisA1Word_BothBsNatural()
    {
        // "D C A B A G B A": the lone B above A had been flat with no F anywhere near.
        int[] word = [4, 3, 1, 2, 1, 0, 2, 1];
        Assert.Equal(new int[8], Pass(7, word, On));
        // With the switch off, the lone B above A is flat as before.
        Assert.Equal(-1, Pass(7, word, FiguresOff)[3]);
    }

    [Fact]
    public void Mode7_TheFAFourthBelowThreeNotesBack_NoLongerFlattens()
    {
        // "F G A B A": the outlined tritone and the lone B above A, the F three notes back.
        int[] word = [-1, 0, 1, 2, 1];
        Assert.Equal(0, Pass(7, word, On)[3]);
        Assert.Equal(-1, Pass(7, word, FiguresOff)[3]);
    }

    [Fact]
    public void Mode7_TheFTwoNotesBack_StillFlat()
    {
        // "F A B A": the F a fourth below, two notes back.
        Assert.Equal(-1, Pass(7, [-1, 1, 2, 1], On)[2]);
    }

    [Fact]
    public void Mode7_TheLeapFromF_StillFlat()
    {
        // "B F": the direct tritone leap.
        Assert.Equal(-1, Pass(7, [2, -1], On)[0]);
    }

    [Fact]
    public void Mode7_TheFAFifthAboveTwoNotesOn_KeepsTheLoneBFlat()
    {
        // "A B A f": the lone B above A, the f a fifth above it two notes on.
        Assert.Equal(-1, Pass(7, [1, 2, 1, 6], On)[1]);
    }

    [Fact]
    public void Mode3_LoneBAboveA_Natural()
    {
        // "G A B A G" in mode 3.
        int[] word = [2, 3, 4, 3, 2];
        Assert.Equal(0, Pass(3, word, On)[2]);
        Assert.Equal(-1, Pass(3, word, FiguresOff)[2]);
    }

    [Fact]
    public void Mode1_NotTouched_TheLowLoneBStaysFlat()
    {
        // Mode 1 "A, B, A," below the final: the scale's low B is natural (D236 third amendment)
        // and the lone figure makes it flat; the fourth amendment is for modes 3, 4, 7, 8 only.
        Assert.Equal(-1, Pass(1, [-3, -2, -3], On)[1]);
    }

    [Fact]
    public void Mode7_StoredCorpusColour_StillMakesItFlat()
    {
        // "G A B A G" with the B carried from the corpus marked flat.
        ImmutableArray<StoredFlatClass> stored =
            [StoredFlatClass.None, StoredFlatClass.None, StoredFlatClass.MarkedFlat, StoredFlatClass.None, StoredFlatClass.None];
        Assert.Equal(-1, Pass(7, [0, 1, 2, 1, 0], On, stored)[2]);
    }

    // ---- B's one or two notes apart agree (every mode).

    private static ChantMelodyGenerator.ChantUnitResult Unit(int mode, int[] degrees, int[] adjust)
        => new(ChantLevelKind.Antiphon, "test", mode,
            [new ChantMelodyGenerator.WordSchematic(MelodicSegmentKind.Body, "w0",
                new ChantSchematic
                {
                    Degrees = ImmutableArray.Create(degrees),
                    Mode = mode,
                    SemitoneAdjustments = ImmutableArray.Create(adjust)
                })],
            null);

    private static int[] Contextual(ChantMelodyGenerator.ChantUnitResult u, ModalColorOptions options)
    {
        var list = new List<ChantMelodyGenerator.ChantUnitResult> { u };
        ContextualBColour.Apply(list, options);
        var a = list[0].Words[0].Schematic.SemitoneAdjustments;
        return a.IsDefaultOrEmpty ? new int[list[0].Words[0].Schematic.Degrees.Length] : a.ToArray();
    }

    [Fact]
    public void Mode7_BsTwoNotesApart_Agree()
    {
        // "A B A G B A", the first B flat from its word's pass, nothing near: the group takes the
        // first B's colour.
        int[] word = [1, 2, 1, 0, 2, 1];
        int[] adj = [0, -1, 0, 0, 0, 0];
        var on = Contextual(Unit(7, word, adj), On);
        Assert.Equal(-1, on[1]);
        Assert.Equal(-1, on[4]);
        var off = Contextual(Unit(7, word, adj), On with { BsTwoNotesApartAgree = false });
        Assert.Equal(-1, off[1]);
        Assert.Equal(0, off[4]);
    }

    [Fact]
    public void Mode5_BsTwoNotesApart_Agree()
    {
        // Mode 5 "B A G B", the first B natural (+1 from the scale's B-flat), nothing near.
        var on = Contextual(Unit(5, [3, 2, 1, 3], [1, 0, 0, 0]), On);
        Assert.Equal(1, on[0]);
        Assert.Equal(1, on[3]);
    }

    [Fact]
    public void Mode7_BsThreeNotesApart_DecidedApart()
    {
        // "B A G A B": three notes between, so each B keeps its own colour.
        var on = Contextual(Unit(7, [2, 1, 0, 1, 2], [-1, 0, 0, 0, 0]), On);
        Assert.Equal(-1, on[0]);
        Assert.Equal(0, on[4]);
    }
}
