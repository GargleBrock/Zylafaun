using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// The merged-grid tie re-splicing (seed-666 audit, 2026-09-04). Each unit's
/// emission is bar-split and tied on its own PRIVATE grid; the merge places
/// units mid-bar on the merged grid, so those splits used to survive at
/// positions that are barlines of nothing (an eighth tied to an eighth inside
/// one measure where a plain quarter belongs) while notes genuinely crossing a
/// merged barline sat unsplit. The merge now fuses each tie chain back into its
/// logical note (<see cref="SchematicSurfaceEmitter.FuseTiedNoteChains"/>) and
/// re-derives the splitting against the merged grid
/// (<see cref="SchematicSurfaceEmitter.ComposeBarGridPieces"/>).
/// </summary>
public class MergedBarTieResplicingTests
{
    private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE; // whole note; bar width in 4/4
    private const ulong E = W / 8;

    private static ZyNote Note(ulong absStart, ulong dur, int pitch, TieFlags tie)
    {
        var n = new ZyNote(
            startTime: (long)absStart, duration: (long)dur, pitch: pitch,
            velocity: 64, channel: 0, sourceKind: EventSourceKind.Generated);
        n.AbsoluteStartTime = absStart;
        SchematicSurfaceEmitter.ApplyTie(n, tie);
        return n;
    }

    private static List<(ulong AbsStart, ulong Duration, ChannelEvent Source)> Entries(
        params ZyNote[] notes)
    {
        var list = new List<(ulong, ulong, ChannelEvent)>(notes.Length);
        foreach (var n in notes)
            list.Add((n.AbsoluteStartTime, n.MetricChronons ?? 0UL, n));
        return list;
    }

    // ───────────────────────── fusion ─────────────────────────

    [Fact]
    public void Fuse_TiedPair_BecomesOneLogicalNote()
    {
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(0, E, 62, TieFlags.Right),
            Note(E, E, 62, TieFlags.Left)));

        Assert.Single(fused);
        Assert.Equal(0UL, fused[0].AbsStart);
        Assert.Equal(2 * E, fused[0].Duration);
    }

    [Fact]
    public void Fuse_ThreeSegmentChain_BecomesOneLogicalNote()
    {
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(0, E, 62, TieFlags.Right),
            Note(E, W, 62, TieFlags.Both),
            Note(E + W, E, 62, TieFlags.Left)));

        Assert.Single(fused);
        Assert.Equal(W + 2 * E, fused[0].Duration);
    }

    [Fact]
    public void Fuse_UntiedRepeatedAttacks_StaySeparate()
    {
        // A repercussion run: same pitch, contiguous, NO ties — never fused.
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(0, E, 67, TieFlags.None),
            Note(E, E, 67, TieFlags.None),
            Note(2 * E, E, 67, TieFlags.None)));

        Assert.Equal(3, fused.Count);
    }

    [Fact]
    public void Fuse_ClosedChainThenNewChain_SamePitch_StaysTwoNotes()
    {
        // Chain A (Right,Left) immediately followed by chain B (Right,Left) on the
        // same pitch: A's close must not swallow B's members.
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(0, E, 62, TieFlags.Right),
            Note(E, E, 62, TieFlags.Left),
            Note(2 * E, E, 62, TieFlags.Right),
            Note(3 * E, E, 62, TieFlags.Left)));

        Assert.Equal(2, fused.Count);
        Assert.Equal(2 * E, fused[0].Duration);
        Assert.Equal(2 * E, fused[1].Duration);
    }

    [Fact]
    public void Fuse_DifferentPitches_NeverFused()
    {
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(0, E, 62, TieFlags.Right),
            Note(E, E, 64, TieFlags.Left)));

        Assert.Equal(2, fused.Count);
    }

    // ───────────────────────── re-splitting ─────────────────────────

    [Fact]
    public void Compose_SingleGlyphWithinBar_OnePiece_NoTie()
    {
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(2 * E, 2 * E, W);
        var p = Assert.Single(pieces);
        Assert.Equal(2 * E, p.Duration);
        Assert.Equal(TieFlags.None, p.Tie);
        Assert.False(p.IsExtensionValue);
    }

    [Fact]
    public void Compose_FusedStalePair_WithinBar_IsOnePlainQuarter()
    {
        // The seed-666 defect: an eighth tied to an eighth inside one measure.
        // Fused (quarter) and re-composed, it is ONE untied quarter note.
        var fused = SchematicSurfaceEmitter.FuseTiedNoteChains(Entries(
            Note(2 * E, E, 60, TieFlags.Right),
            Note(3 * E, E, 60, TieFlags.Left)));
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(
            fused[0].AbsStart, fused[0].Duration, W);

        var p = Assert.Single(pieces);
        Assert.Equal(2 * E, p.Duration);
        Assert.Equal(TieFlags.None, p.Tie);
    }

    [Fact]
    public void Compose_ExtensionValue_KeepsRuledBaseTailForm()
    {
        // ISS-105: quarter + sixteenth is, lexicographically, TWO tied notes.
        ulong dur = W / 4 + W / 16;
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(0, dur, W);

        Assert.Equal(2, pieces.Count);
        Assert.Equal(W / 4, pieces[0].Duration);
        Assert.Equal(TieFlags.Right, pieces[0].Tie);
        Assert.True(pieces[0].IsExtensionValue);
        Assert.Equal(W / 16, pieces[1].Duration);
        Assert.Equal(TieFlags.Left, pieces[1].Tie);
        Assert.True(pieces[1].IsExtensionValue);
    }

    [Fact]
    public void Compose_FiveEighthsWithinBar_SplitsHalfPlusEighth()
    {
        // No single written form: half tied to eighth, largest glyph first.
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(0, 5 * E, W);

        Assert.Equal(2, pieces.Count);
        Assert.Equal(4 * E, pieces[0].Duration);
        Assert.Equal(TieFlags.Right, pieces[0].Tie);
        Assert.Equal(E, pieces[1].Duration);
        Assert.Equal(TieFlags.Left, pieces[1].Tie);
    }

    [Fact]
    public void Compose_BarlineCrossing_SplitsAtTheRealBarline()
    {
        // Dotted quarter starting an eighth before the barline: eighth in the
        // first bar tied to a quarter in the second.
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(7 * E, 3 * E, W);

        Assert.Equal(2, pieces.Count);
        Assert.Equal(7 * E, pieces[0].AbsStart);
        Assert.Equal(E, pieces[0].Duration);
        Assert.Equal(TieFlags.Right, pieces[0].Tie);
        Assert.Equal(W, pieces[1].AbsStart);
        Assert.Equal(2 * E, pieces[1].Duration);
        Assert.Equal(TieFlags.Left, pieces[1].Tie);
    }

    [Fact]
    public void Compose_ExtensionValueAcrossBarline_ComposesBothSplits()
    {
        // Quarter+sixteenth whose struck base straddles the barline: the base
        // splits at the barline (eighth | eighth) and the tail follows, one
        // chain R→B→L, every piece still marked as extension-value.
        ulong start = 7 * E;
        ulong dur = W / 4 + W / 16;
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(start, dur, W);

        Assert.Equal(3, pieces.Count);
        Assert.Equal(E, pieces[0].Duration);
        Assert.Equal(TieFlags.Right, pieces[0].Tie);
        Assert.Equal(E, pieces[1].Duration);
        Assert.Equal(TieFlags.Both, pieces[1].Tie);
        Assert.Equal(W / 16, pieces[2].Duration);
        Assert.Equal(TieFlags.Left, pieces[2].Tie);
        Assert.All(pieces, p => Assert.True(p.IsExtensionValue));
    }

    [Fact]
    public void Compose_PiecesAlwaysCoverTheExactSpan()
    {
        // Duration is never altered, whatever the split — sweep odd spans.
        for (ulong dur = E / 4; dur <= 2 * W; dur += E / 4)
        {
            for (ulong start = 0; start < W; start += 3 * E)
            {
                ulong sum = 0;
                ulong pos = start;
                foreach (var p in SchematicSurfaceEmitter.ComposeBarGridPieces(start, dur, W))
                {
                    Assert.Equal(pos, p.AbsStart);
                    sum += p.Duration;
                    pos += p.Duration;
                }
                Assert.Equal(dur, sum);
            }
        }
    }

    [Fact]
    public void Compose_WholeNoteMidBar_NeverCarriesAWithinBarTie()
    {
        // The m20 final: a whole note starting ON a merged barline must be one
        // whole note, not dotted-quarter + five-eighths.
        var pieces = SchematicSurfaceEmitter.ComposeBarGridPieces(19 * W, W, W);
        var p = Assert.Single(pieces);
        Assert.Equal(W, p.Duration);
        Assert.Equal(TieFlags.None, p.Tie);
    }
}
