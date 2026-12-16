using System.Collections.Immutable;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

/// <summary>
/// The unified modal-color pass (D236). The raising cases are carried over from
/// the retired AccidentalInflectionPassTests; the mode-8 case is deliberately
/// inverted (D236(3) flipped Tetrardus to baked B-natural, so the old raise is
/// now a no-op) and the flattening, precedence, and stored-color cases are new.
/// </summary>
public class ModalColorPassTests
{
    private static ImmutableArray<ChantNoteFlags> Flags(int count, params (int index, ChantNoteFlags flag)[] overrides)
    {
        var arr = new ChantNoteFlags[count];
        foreach (var (i, f) in overrides) arr[i] = f;
        return [.. arr];
    }

    [Theory]
    [InlineData(1, AccidentalInflectionPolicy.Contextual)]
    [InlineData(2, AccidentalInflectionPolicy.Contextual)]
    [InlineData(3, AccidentalInflectionPolicy.Contextual)]
    [InlineData(4, AccidentalInflectionPolicy.Contextual)]
    [InlineData(5, AccidentalInflectionPolicy.Contextual)]
    [InlineData(6, AccidentalInflectionPolicy.Contextual)]
    [InlineData(7, AccidentalInflectionPolicy.Contextual)]
    [InlineData(8, AccidentalInflectionPolicy.Contextual)]
    [InlineData(9, AccidentalInflectionPolicy.Contextual)]
    [InlineData(0, AccidentalInflectionPolicy.None)]
    [InlineData(10, AccidentalInflectionPolicy.None)]
    public void DefaultPolicyForMode_ContextualForEveryChurchMode(int mode, AccidentalInflectionPolicy expected)
    {
        // D236 widened the default from {1,2,7,8}: the flattening side matters
        // most in exactly the baked-natural modes the old pass skipped.
        Assert.Equal(expected, ModalColorPass.DefaultPolicyForMode(mode));
    }

    [Fact]
    public void NoneOrEmpty_ReturnsEmpty()
    {
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [4, 5, 6];
        Assert.Empty(ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.None));
        Assert.Empty(ModalColorPass.ComputeSemitoneAdjustments(
            [], [], c, AccidentalInflectionPolicy.Contextual));
    }

    // ── Raising side (carried over from the retired pass) ────────────────

    [Fact]
    public void Contextual_Mode1_UpperNeighbor_RaisesBFlat()
    {
        // Mode 1 (D finalis): degrees C(6)-B♭(5)-C(6). No F in the window, so
        // no flattening figure competes; the raise stands as before.
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [6, 5, 6];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);

        Assert.Equal(3, adj.Length);
        Assert.Equal(0, adj[0]);
        Assert.Equal(1, adj[1]);
        Assert.Equal(0, adj[2]);
    }

    [Fact]
    public void CadentialOnly_Mode1_UpperNeighborNotApplied()
    {
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [6, 5, 6];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.CadentialOnly);
        // Pure upper-neighbor with no cadence flag must not raise under CadentialOnly.
        Assert.Empty(adj);
    }

    [Fact]
    public void Contextual_Mode1_CadentialLeadingTone_RaisesBFlat()
    {
        // Mode 1: ascending A(4) – B♭(5) – C(6) where the C is a CadenceFinal.
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [4, 5, 6];
        var flags = Flags(3, (2, ChantNoteFlags.CadenceFinal));
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, flags, c, AccidentalInflectionPolicy.Contextual);

        Assert.Equal(1, adj[1]);
    }

    [Fact]
    public void Contextual_Mode1_AscendingWithoutCadence_NotInflected()
    {
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [4, 5, 6];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Empty(adj);
    }

    [Fact]
    public void Contextual_Mode8_UpperNeighbor_IsNowANoOp()
    {
        // D236(3): Tetrardus bakes B-natural, so the old mode-8 raise on
        // C(3)-B(2)-C(3) asks for the color the scale already has. The retired
        // pass returned +1 here; the unified pass correctly returns nothing.
        var c = ModalContract.Get(8);
        ImmutableArray<int> degrees = [3, 2, 3];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Empty(adj);
    }

    [Fact]
    public void Contextual_Mode5_LydianRaise_NowOffered()
    {
        // Mode 5 (F finalis): C(4)-B♭(3)-C(4) with no F in the window. The old
        // pass excluded Tritus; D236(1) offers the historical Lydian B♮ here.
        var c = ModalContract.Get(5);
        ImmutableArray<int> degrees = [4, 3, 4];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Equal(1, adj[1]);
    }

    // ── Flattening side (D233 rules on generated lines, D235(4)) ─────────

    [Fact]
    public void Mode4_TritoneLeap_FlattensB()
    {
        // Mode 4 (E finalis): F(1) leaping to B(4) — the direct tritone.
        // Deuterus bakes B-natural, so the flat decision renders as −1.
        var c = ModalContract.Get(4);
        ImmutableArray<int> degrees = [1, 4];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);

        Assert.Equal(2, adj.Length);
        Assert.Equal(0, adj[0]);
        Assert.Equal(-1, adj[1]);
    }

    [Fact]
    public void Mode7_OutlinedTritone_FlattensB()
    {
        // Mode 7 (G finalis, baked B♮ since D236): subfinal F(−1) within the
        // window of a B(2) — the outlined tritone flattens it.
        var c = ModalContract.Get(7);
        ImmutableArray<int> degrees = [-1, 1, 2, 1];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);

        Assert.Equal(-1, adj[2]);
    }

    [Fact]
    public void Mode9_TritoneLeap_FlattensB_AcrossNegativeDegrees()
    {
        // Mode 9 (A finalis): F(−2) leaping to B(1). Exercises the letter
        // arithmetic on negative pitch indices.
        var c = ModalContract.Get(9);
        ImmutableArray<int> degrees = [-2, 1];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);

        Assert.Equal(-1, adj[1]);
    }

    [Fact]
    public void Mode1_FlatDecision_MatchesBakedColor_NoAdjustment()
    {
        // Mode 1 bakes B♭. A tritone figure that wants the flat asks for what
        // the scale already renders — no adjustment, empty result.
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [2, 5]; // F(2) leaping to B(5)
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Empty(adj);
    }

    // ── Precedence (D236(2)) ─────────────────────────────────────────────

    [Fact]
    public void Collision_FlattenOutranksRaise_ByDefault()
    {
        // Mode 5: F(0) … C(4)-B(3)-C(4). The upper-neighbor figure wants the
        // Lydian raise; the outlined tritone (the F in the window) wants the
        // flat. Necessity outranks ornament: the flat wins, which in a
        // baked-B♭ mode means no adjustment at all.
        var c = ModalContract.Get(5);
        ImmutableArray<int> degrees = [0, 4, 3, 4];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Empty(adj);
    }

    [Fact]
    public void Collision_KnobFlipped_RaiseWins()
    {
        var c = ModalContract.Get(5);
        ImmutableArray<int> degrees = [0, 4, 3, 4];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual,
            options: ModalColorOptions.Default with { FlattenOutranksRaise = false });
        Assert.Equal(1, adj[2]);
    }

    // ── Stored corpus color (D235(1)/D236(4)) ────────────────────────────

    [Fact]
    public void StoredMarkedFlat_FlattensBTheFiguresCannotSee()
    {
        // Mode 4: G(2)-B(4)-G(2) — no figure fires, prior is negative, so the
        // rules alone leave the B undecided (baked natural stands). A stored
        // transcriber mark is Strong-tier testimony: the B flats.
        var c = ModalContract.Get(4);
        ImmutableArray<int> degrees = [2, 4, 2];

        var bare = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual);
        Assert.Empty(bare);

        ImmutableArray<StoredFlatClass> stored =
            [StoredFlatClass.None, StoredFlatClass.MarkedFlat, StoredFlatClass.None];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual, stored);
        Assert.Equal(-1, adj[1]);
    }

    [Fact]
    public void StoredInferredFlat_HasEqualStanding()
    {
        // D235(3): inferred = marked for consumers.
        var c = ModalContract.Get(4);
        ImmutableArray<int> degrees = [2, 4, 2];
        ImmutableArray<StoredFlatClass> stored =
            [StoredFlatClass.None, StoredFlatClass.InferredFlat, StoredFlatClass.None];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual, stored);
        Assert.Equal(-1, adj[1]);
    }

    [Fact]
    public void StoredUndecided_IsNotBNatural()
    {
        // An Undecided stored class testifies nothing — the mode's baked color
        // stands, exactly as with no stored color at all.
        var c = ModalContract.Get(4);
        ImmutableArray<int> degrees = [2, 4, 2];
        ImmutableArray<StoredFlatClass> stored =
            [StoredFlatClass.None, StoredFlatClass.Undecided, StoredFlatClass.None];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual, stored);
        Assert.Empty(adj);
    }

    [Fact]
    public void StoredColor_LengthMismatch_IsDropped()
    {
        // Misaligned evidence is absent evidence, never wrong evidence.
        var c = ModalContract.Get(4);
        ImmutableArray<int> degrees = [2, 4, 2];
        ImmutableArray<StoredFlatClass> stored = [StoredFlatClass.MarkedFlat];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual, stored);
        Assert.Empty(adj);
    }

    [Fact]
    public void StoredFlat_OnBakedFlatMode_NoAdjustment()
    {
        // Mode 1 already renders B♭; stored testimony for the flat changes nothing.
        var c = ModalContract.Get(1);
        ImmutableArray<int> degrees = [4, 5, 4];
        ImmutableArray<StoredFlatClass> stored =
            [StoredFlatClass.None, StoredFlatClass.MarkedFlat, StoredFlatClass.None];
        var adj = ModalColorPass.ComputeSemitoneAdjustments(
            degrees, [], c, AccidentalInflectionPolicy.Contextual, stored);
        Assert.Empty(adj);
    }
}
