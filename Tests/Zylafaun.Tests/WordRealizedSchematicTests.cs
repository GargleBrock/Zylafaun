using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-066: the Word Editor reads <see cref="WordNode.RealizedSchematic"/> — the
/// schematic the piano-roll surface was ACTUALLY emitted from — instead of the
/// mutable <see cref="WordNode.LastSchematic"/>, which the eager draft rebuild
/// re-projects without re-emitting the surface. These tests pin the capture rule:
/// a real write updates RealizedSchematic; a write made inside a
/// <see cref="ChantDraftScope"/> updates LastSchematic but leaves RealizedSchematic
/// frozen to the last real emission, so the editor cannot drift from what plays.
/// </summary>
public class WordRealizedSchematicTests
{
    private static ChantSchematic Schematic(params int[] degrees) =>
        new() { Degrees = degrees.ToImmutableArray() };

    [Fact]
    public void RealWrite_CapturesRealizedSchematic()
    {
        var word = new WordNode(MelodicSegmentKind.Tenor);

        var real = Schematic(3, 3, 4);
        word.LastSchematic = real;

        Assert.NotNull(word.RealizedSchematic);
        Assert.Equal(new[] { 3, 3, 4 }, word.RealizedSchematic!.Degrees);
        // The setter stamps SourceWordId, so compare by content (Degrees + id).
        Assert.Equal(word.LastSchematic!.SchematicId, word.RealizedSchematic!.SchematicId);
    }

    [Fact]
    public void DraftWrite_DoesNotOverwriteRealizedSchematic()
    {
        var word = new WordNode(MelodicSegmentKind.Tenor);

        // Real emission / load: captured as the realized artifact.
        var real = Schematic(3, 3, 4);
        word.LastSchematic = real;
        var realizedId = word.RealizedSchematic!.SchematicId;

        // Eager draft re-projection mutates LastSchematic but must NOT touch the
        // realized artifact — this is exactly the divergence ISS-066 fixes.
        using (ChantDraftScope.Enter())
        {
            word.LastSchematic = Schematic(3, 4, 3, 3, 4); // different degrees + fresh id
        }

        // LastSchematic drifted...
        Assert.Equal(new[] { 3, 4, 3, 3, 4 }, word.LastSchematic!.Degrees);
        // ...but RealizedSchematic stayed pinned to the real emission.
        Assert.Equal(new[] { 3, 3, 4 }, word.RealizedSchematic!.Degrees);
        Assert.Equal(realizedId, word.RealizedSchematic!.SchematicId);
        Assert.NotEqual(word.LastSchematic!.SchematicId, word.RealizedSchematic!.SchematicId);
    }

    [Fact]
    public void RealWriteAfterDraft_RecapturesRealizedSchematic()
    {
        var word = new WordNode(MelodicSegmentKind.Tenor);
        word.LastSchematic = Schematic(3, 3, 4);

        using (ChantDraftScope.Enter())
            word.LastSchematic = Schematic(9, 9, 9);

        // A subsequent real write (e.g. a real Save/regenerate or hand-edit) re-pins
        // the realized artifact to the new truth.
        var newReal = Schematic(4, 2, 1, 0);
        word.LastSchematic = newReal;

        Assert.Equal(new[] { 4, 2, 1, 0 }, word.RealizedSchematic!.Degrees);
        Assert.Equal(word.LastSchematic!.SchematicId, word.RealizedSchematic!.SchematicId);
    }

    [Fact]
    public void DraftScope_IsNotActive_OutsideEnter()
    {
        Assert.False(ChantDraftScope.IsActive);
        using (ChantDraftScope.Enter())
        {
            Assert.True(ChantDraftScope.IsActive);
            using (ChantDraftScope.Enter())
                Assert.True(ChantDraftScope.IsActive); // nestable
            Assert.True(ChantDraftScope.IsActive);
        }
        Assert.False(ChantDraftScope.IsActive);
    }
}
