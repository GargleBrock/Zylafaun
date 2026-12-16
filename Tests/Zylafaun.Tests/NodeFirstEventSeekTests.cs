using System;
using System.Collections.Generic;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Covers <see cref="WordSurfaceSyncService.FirstEventTickForWordIds"/> — the
/// surface-ground-truth resolver behind "click a node, jump the cursor to the
/// first event in that node." The bug it replaces resolved a single "head word"
/// from tree-offset order and seeked to ITS first note, which lands on the wrong
/// event whenever a later-ordered descendant word owns the span's earliest note.
/// </summary>
public class NodeFirstEventSeekTests
{
    private static ZyNote Note(ulong absStart, string? wordId)
    {
        var n = new ZyNote { AbsoluteStartTime = absStart };
        if (wordId != null)
        {
            n.ProgenitorLink = new ProgenitorLink(
                Guid.NewGuid(), wordId, 0,
                MelodicSegmentKind.Tenor, PhraseComponentKind.StableRecitation);
        }
        return n;
    }

    [Fact]
    public void Returns_Earliest_Note_Across_All_Descendant_Words()
    {
        // Node spans words A and B. B sorts second, but owns the earliest note (100).
        var notes = new[]
        {
            Note(300, "wordA"),
            Note(100, "wordB"),
            Note(500, "wordA"),
        };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "wordA", "wordB" });

        Assert.Equal(100UL, tick);
    }

    [Fact]
    public void Ignores_Notes_Outside_The_Node()
    {
        // "wordC" is earliest overall but not part of the clicked node's id set.
        var notes = new[]
        {
            Note(50, "wordC"),
            Note(200, "wordA"),
        };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "wordA" });

        Assert.Equal(200UL, tick);
    }

    [Fact]
    public void Single_Word_Node_Seeks_To_That_Words_First_Note()
    {
        var notes = new[]
        {
            Note(400, "wordA"),
            Note(220, "wordA"),
            Note(900, "wordA"),
        };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "wordA" });

        Assert.Equal(220UL, tick);
    }

    [Fact]
    public void Matches_Ids_Case_Insensitively()
    {
        var notes = new[] { Note(700, "ABC123") };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "abc123" });

        Assert.Equal(700UL, tick);
    }

    [Fact]
    public void Returns_Null_When_No_Descendant_Word_Has_A_Surface_Note()
    {
        // Unrealized span: the node's words have no emitted notes.
        var notes = new[] { Note(100, "other") };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "wordA", "wordB" });

        Assert.Null(tick);
    }

    [Fact]
    public void Returns_Null_For_Empty_Inputs()
    {
        Assert.Null(WordSurfaceSyncService.FirstEventTickForWordIds(
            Array.Empty<ZyNote>(), new[] { "wordA" }));
        Assert.Null(WordSurfaceSyncService.FirstEventTickForWordIds(
            new[] { Note(1, "wordA") }, Array.Empty<string>()));
    }

    [Fact]
    public void Skips_Notes_Without_Provenance()
    {
        var notes = new[]
        {
            Note(100, null),      // unlinked note earlier in time — must be ignored
            Note(250, "wordA"),
        };

        var tick = WordSurfaceSyncService.FirstEventTickForWordIds(
            notes, new[] { "wordA" });

        Assert.Equal(250UL, tick);
    }

    // ── Reprise-aware occurrence seek (FirstEventTickForWordOccurrence) ──────
    // The whole piece is doubled in strophic/repeat assets, so a word appears as
    // two contiguous runs. Occurrence 0 must hit the first run's head, occurrence
    // 1 the second run's head — exactly, not a note short.

    private static ZyNote[] DoubledMelody()
    {
        // Two passes of [A A B], A and B reprised with the same ids.
        // run 1 of A: 0,10 ; run 1 of B: 20 ; run 2 of A: 100,110 ; run 2 of B: 120
        return new[]
        {
            Note(0,   "A"),
            Note(10,  "A"),
            Note(20,  "B"),
            Note(100, "A"),
            Note(110, "A"),
            Note(120, "B"),
        };
    }

    [Fact]
    public void Occurrence_Zero_Hits_First_Run_Head()
    {
        Assert.Equal(0UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "A", 0));
        Assert.Equal(20UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "B", 0));
    }

    [Fact]
    public void Occurrence_One_Hits_Second_Run_Head_Not_A_Note_Short()
    {
        // The reprise click: must land on 100 (second run's HEAD), never 110.
        Assert.Equal(100UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "A", 1));
        Assert.Equal(120UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "B", 1));
    }

    [Fact]
    public void Occurrence_Index_Is_Clamped_Into_Range()
    {
        // Tree says occurrence 5 but only 2 exist → clamp to the last real one.
        Assert.Equal(100UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "A", 5));
        Assert.Equal(0UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "A", -3));
    }

    [Fact]
    public void Occurrence_Returns_Null_For_Unknown_Word()
    {
        Assert.Null(WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), "ZZZ", 0));
        Assert.Null(WordSurfaceSyncService.FirstEventTickForWordOccurrence(DoubledMelody(), null, 0));
    }

    [Fact]
    public void Occurrence_Single_Run_Is_Just_Its_Head()
    {
        var notes = new[] { Note(500, "solo"), Note(560, "solo") };
        Assert.Equal(500UL, WordSurfaceSyncService.FirstEventTickForWordOccurrence(notes, "solo", 0));
    }
}
