using System;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Guards the linchpin of ISS-075: a breath/cadence rest stamped with its word's
/// provenance must keep that link when cloned. The piano-roll display conversion
/// and the studio merge both clone every emitted rest; if <c>Clone()</c> drops the
/// <see cref="ProgenitorLink"/> (as it silently did before), the rest reaches the
/// rendered surface with no word and cannot resolve to its node — the stamp would
/// be invisible. Mirrors the long-standing guarantee on <see cref="ZyNote.Clone"/>.
/// </summary>
public class RestProgenitorLinkCloneTests
{
    private static ProgenitorLink WordLink(string wordId) => new ProgenitorLink(
        Guid.NewGuid(), wordId, EntryIndex: -1,
        MelodicSegmentKind.Termination, PhraseComponentKind.Cadential);

    [Fact]
    public void ZyRest_Clone_PreservesProgenitorLink()
    {
        var rest = new ZyRest(0UL, ChrononTime.CHRONONS_PER_EIGHTH_NOTE, 0, EventSourceKind.Generated)
        {
            ProgenitorLink = WordLink("wordA")
        };

        var clone = (ZyRest)rest.Clone();

        Assert.NotNull(clone.ProgenitorLink);
        Assert.Equal("wordA", clone.ProgenitorLink!.Value.SourceWordId);
        Assert.Equal(-1, clone.ProgenitorLink.Value.EntryIndex);
    }

    [Fact]
    public void ZyAMRest_Clone_PreservesProgenitorLink()
    {
        var rest = new ZyAMRest(0UL, ChrononTime.CHRONONS_PER_HALF_NOTE, 0)
        {
            ProgenitorLink = WordLink("wordB")
        };

        var clone = (ZyAMRest)rest.Clone();

        Assert.NotNull(clone.ProgenitorLink);
        Assert.Equal("wordB", clone.ProgenitorLink!.Value.SourceWordId);
        Assert.Equal(-1, clone.ProgenitorLink.Value.EntryIndex);
    }
}
