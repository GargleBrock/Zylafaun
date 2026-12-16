using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

/// <summary>
/// The tenor decoration grammar generalises the flex: plateau (reciting-tone) notes
/// become modally-licit neighbour figures at a supplied density (the unit's tenor
/// pitch-ornamentation slider), note-count neutral, deterministic, and licit by
/// construction (it only ever circles the tenor, which the melodic grammar permits).
/// </summary>
public class TenorDecorationGrammarTests
{
    // Mode 1 (Protus authentic): tenor = A (degree 4), floor = -1, ceiling = 7.
    private static ModalContract Mode1 => ModalContract.Get(1);

    // A high density so figures reliably appear at the test seeds/lengths.
    private const double Dense = 0.6;

    /// <summary>A 12-note recitation plateau sitting entirely on the mode-1 tenor.</summary>
    private static ImmutableArray<int> TenorPlateau(int length = 12)
        => Enumerable.Repeat(Mode1.TenorDegree, length).ToImmutableArray();

    [Fact]
    public void ZeroDensity_DoesNotDecorate()
    {
        var plateau = TenorPlateau();
        var result = TenorDecorationGrammar.Decorate(plateau, 0.0, Mode1, new Random(1));
        Assert.True(plateau.SequenceEqual(result));
    }

    [Fact]
    public void Decorate_IsNoteCountNeutral()
    {
        var plateau = TenorPlateau();
        var result = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(7));
        Assert.Equal(plateau.Length, result.Length);
    }

    [Fact]
    public void Decorate_IsDeterministic()
    {
        var plateau = TenorPlateau();
        var a = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(42));
        var b = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(42));
        Assert.True(a.SequenceEqual(b));
    }

    [Fact]
    public void Density_ProducesNeighbourFigures()
    {
        var plateau = TenorPlateau(16);
        var result = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(3));

        int tenor = Mode1.TenorDegree;
        Assert.False(plateau.SequenceEqual(result)); // at least one figure placed at this seed/length

        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] == tenor) continue;

            // Every decorated note is an immediate neighbour of the tenor,
            int delta = result[i] - tenor;
            Assert.True(delta == 1 || delta == -1, $"index {i} is not a tenor neighbour: {result[i]}");

            // is interior (never the opening or closing note),
            Assert.True(i > 0 && i < result.Length - 1, $"decorated boundary note at {i}");

            // and is flanked by the tenor so the figure returns to the reciting tone.
            Assert.Equal(tenor, result[i - 1]);
            Assert.Equal(tenor, result[i + 1]);
        }
    }

    [Fact]
    public void FullDensity_DecoratesEveryEligibleSpacedNote()
    {
        // At density 1.0 the per-note gate always passes, so on a pure plateau the
        // spacing rule alone governs: the interior odd indices (1,3,5,…) become
        // figures and the rest stay on the tenor. Deterministic regardless of rng.
        var plateau = TenorPlateau(10);
        var result = TenorDecorationGrammar.Decorate(plateau, 1.0, Mode1, new Random(123));
        int tenor = Mode1.TenorDegree;

        var decorated = Enumerable.Range(0, result.Length).Where(i => result[i] != tenor).ToArray();
        Assert.Equal(new[] { 1, 3, 5, 7 }, decorated);
    }

    [Fact]
    public void Decorations_AreNotAdjacent()
    {
        var plateau = TenorPlateau(20);
        var result = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(9));
        int tenor = Mode1.TenorDegree;

        int previousDecorated = -2;
        for (int i = 0; i < result.Length; i++)
        {
            if (result[i] == tenor) continue;
            Assert.True(i - previousDecorated >= 2, $"adjacent decorations at {previousDecorated} and {i}");
            previousDecorated = i;
        }
    }

    [Fact]
    public void Decorated_PlateauIsGrammarLicit()
    {
        // Tenor-centred circling is explicitly licit; the decorated plateau must not
        // trip the unlicensed-circling gate.
        var plateau = TenorPlateau(24);
        var result = TenorDecorationGrammar.Decorate(plateau, Dense, Mode1, new Random(11));
        Assert.False(MelodicGrammarAnalyzer.ContainsUnlicensedCircling(result, Mode1));
    }

    [Fact]
    public void ShortSequences_AreUnchanged()
    {
        var two = ImmutableArray.Create(Mode1.TenorDegree, Mode1.TenorDegree);
        Assert.True(two.SequenceEqual(TenorDecorationGrammar.Decorate(two, Dense, Mode1, new Random(1))));
    }

    [Fact]
    public void OnlyTenorFlankedNotes_AreEligible()
    {
        // A non-tenor interior note, and a tenor note NOT flanked by the tenor, are
        // both left alone — only a tenor between two tenors can become a figure.
        int tenor = Mode1.TenorDegree;
        var seq = ImmutableArray.Create(tenor, tenor - 2, tenor, tenor + 2, tenor, tenor);
        var result = TenorDecorationGrammar.Decorate(seq, Dense, Mode1, new Random(5));

        // Index 2 (tenor) is flanked by tenor-2 and tenor+2, so it is NOT eligible.
        Assert.Equal(tenor, result[2]);
        // The non-tenor notes are untouched.
        Assert.Equal(tenor - 2, result[1]);
        Assert.Equal(tenor + 2, result[3]);
    }
}
