using System;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-076: the single rule that "a level's terminating rest belongs to its terminal word."
/// <see cref="ProgenitorLink.ForTrailingRest"/> takes the preceding note's link and marks it
/// as a rest (<c>EntryIndex = -1</c>) while preserving word/schematic/segment/phrase. Both the
/// emitter (at generation) and the merge/load gap-fill (on re-materialization) rely on this one
/// definition, so a re-stamped gap reproduces the original emission stamp exactly.
/// </summary>
public class ProgenitorLinkForTrailingRestTests
{
    [Fact]
    public void ForTrailingRest_KeepsWordButMarksAsRest()
    {
        var schematicId = Guid.NewGuid();
        var noteLink = new ProgenitorLink(schematicId, "wordA", EntryIndex: 5,
            MelodicSegmentKind.Termination, PhraseComponentKind.Cadential);

        var restLink = ProgenitorLink.ForTrailingRest(noteLink);

        Assert.NotNull(restLink);
        Assert.Equal(-1, restLink!.Value.EntryIndex);                 // marked "a rest, not a degree"
        Assert.Equal("wordA", restLink.Value.SourceWordId);           // same owning word
        Assert.Equal(schematicId, restLink.Value.SchematicId);
        Assert.Equal(MelodicSegmentKind.Termination, restLink.Value.SegmentKind);
        Assert.Equal(PhraseComponentKind.Cadential, restLink.Value.PhraseComponent);
    }

    [Fact]
    public void ForTrailingRest_Null_WhenNoPrecedingNote()
    {
        // A leading silence with no note before it has no word to belong to.
        Assert.Null(ProgenitorLink.ForTrailingRest(null));
    }
}
