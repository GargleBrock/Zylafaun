using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// Step 3 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
/// the first real <see cref="Sheaf.Express"/> run. Confirms the CF's phrase runs
/// seat into a contiguous sheaf form-tree once the inter-phrase rest gaps are
/// absorbed into the leading edge of the following leaf (option (a)), and that raw
/// gapped runs would be rejected by contiguity validation (why the reconciliation
/// is needed).
/// </summary>
public class FormTreeBuilderTests
{
    private const ulong Q = 1000; // arbitrary chronon quantum for synthetic spans

    /// <summary>
    /// Synthetic phrase runs matching the real shape: contiguous within a run, a
    /// one-quantum rest gap BETWEEN runs, and the last run reaching totalLength.
    /// Runs: [0,2Q) — gap — [3Q,5Q) — gap — [6Q,8Q); total = 8Q.
    /// </summary>
    private static (IReadOnlyList<PhraseLeaf> leaves, ulong total) GappedRuns()
    {
        var p0 = Guid.Parse("00000000-0000-0000-0000-0000000000b0");
        var p1 = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
        var leaves = new List<PhraseLeaf>
        {
            new(p0, new ChrononSpan(0,      2 * Q), RunIndex: 0, NoteCount: 2),
            new(p1, new ChrononSpan(3 * Q,  2 * Q), RunIndex: 1, NoteCount: 2),
            new(p0, new ChrononSpan(6 * Q,  2 * Q), RunIndex: 2, NoteCount: 2), // reprise of p0
        };
        return (leaves, 8 * Q);
    }

    [Fact]
    public void Build_SeatsRunsAsContiguousChildrenSummingToRoot()
    {
        var (leaves, total) = GappedRuns();
        var tree = FormTreeBuilder.Build(leaves, total);

        Assert.Equal(total, tree.Root.Length);
        Assert.Equal(3, tree.Root.Children.Count);
        Assert.Equal(3, tree.Leaves.Count);

        // Express ran and the root validates: contiguous + sums to length.
        Assert.True(tree.Root.ValidateChildren());
    }

    [Fact]
    public void Build_AbsorbsInterPhraseGapsIntoLeadingEdge()
    {
        var (leaves, total) = GappedRuns();
        var tree = FormTreeBuilder.Build(leaves, total);

        var kids = tree.Root.Children.Cast<Sheaf>().OrderBy(c => c.Offset).ToList();

        // Leaf 0 starts at 0 and ends at its note-run end (2Q).
        Assert.Equal(0UL, kids[0].Offset);
        Assert.Equal(2 * Q, kids[0].Offset + kids[0].Length);

        // Leaf 1 begins where leaf 0 ended (2Q) — the gap [2Q,3Q) is absorbed as its
        // leading breath — and ends at its own note-run end (5Q).
        Assert.Equal(2 * Q, kids[1].Offset);
        Assert.Equal(5 * Q, kids[1].Offset + kids[1].Length);

        // Leaf 2 begins at 5Q (absorbs [5Q,6Q)) and ends at total.
        Assert.Equal(5 * Q, kids[2].Offset);
        Assert.Equal(total, kids[2].Offset + kids[2].Length);
    }

    [Fact]
    public void Build_PreservesReprise_SameLeafSpansPairWithSamePhrase()
    {
        var (leaves, total) = GappedRuns();
        var tree = FormTreeBuilder.Build(leaves, total);

        // Runs 0 and 2 are the same phrase node (reprise) — preserved through the tree.
        Assert.Equal(tree.Leaves[0].Leaf.PhraseNodeId, tree.Leaves[2].Leaf.PhraseNodeId);
        Assert.NotEqual(tree.Leaves[0].Leaf.PhraseNodeId, tree.Leaves[1].Leaf.PhraseNodeId);
    }

    [Fact]
    public void RawGappedRuns_WithoutAbsorption_FailContiguityValidation()
    {
        // Demonstrates WHY the reconciliation is needed: feeding the raw note spans
        // (with gaps) straight to Express(validateContiguity: true) throws.
        var (leaves, total) = GappedRuns();
        var root = new Sheaf { Name = "raw", Offset = 0, Length = total };
        var rawChildren = leaves.Select(l => new Sheaf
        {
            Name = "raw child",
            Offset = l.Span.Start,
            Length = l.Span.Duration,
        }).ToList();

        Assert.Throws<InvalidOperationException>(
            () => root.Express(rawChildren, validateContiguity: true));
    }

    [Fact]
    public void Build_RunsNotReachingTotal_Throws()
    {
        var (leaves, _) = GappedRuns();
        // Claim a longer total than the runs cover — the last run no longer reaches it.
        Assert.Throws<InvalidOperationException>(() => FormTreeBuilder.Build(leaves, 9 * Q));
    }

    // ── There was an integration guard here that ran this chain on the melody named
    //    '2' in the user's LIVE store and pinned its shape (12 contiguous leaves).
    //    REMOVED 2026-07-28 at his decision (ISS-115): he replaces the melodies in
    //    that store as ordinary work, so the pin turned red whenever he saved a
    //    different melody under that name. The synthetic tests above assert the
    //    identical contract on runs this file builds itself: contiguous children
    //    summing to the root (Build_SeatsRunsAsContiguousChildrenSummingToRoot),
    //    gap absorption into the leading edge (Build_AbsorbsInterPhraseGapsIntoLeadingEdge),
    //    reprise preservation (Build_PreservesReprise_SameLeafSpansPairWithSamePhrase),
    //    and the refusal when runs fall short of the total (Build_RunsNotReachingTotal_Throws).
    //    Do not re-add a test that pins the content of the live store.
}
