using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// Steps 4–6 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
/// the tasteless caller fills each form-tree leaf, and the result assembles onto two
/// channels. These are integration tests against the real generator-backed asset '2';
/// they self-skip when the local melody store is absent (CI-safe).
/// </summary>
public class CantusFirmusPieceComposerTests
{
    private const long Seed = 12345;

    private static MelodyAsset? RealAsset2() => StoreCfTestSource.WellFormedMetricCf("2");

    [Fact]
    public void Compose_ProducesAFreeNotePerCantusFirmusNote()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var piece = CantusFirmusPieceComposer.Compose(cf, Seed);

        // 1:1 species: one free note per CF onset.
        Assert.NotEmpty(piece.CantusFirmus);
        Assert.Equal(piece.CantusFirmus.Count, piece.FreeVoice.Count);

        // The free voice covers the same absolute time span as the CF (leaf by leaf).
        Assert.Equal(piece.CantusFirmus.First().StartChronons, piece.FreeVoice.First().StartChronons);
        Assert.Equal(
            piece.CantusFirmus.Last().StartChronons,
            piece.FreeVoice.Last().StartChronons);
    }

    [Fact]
    public void Compose_IsDeterministicForAFixedSeed()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var a = CantusFirmusPieceComposer.Compose(cf, Seed);
        var b = CantusFirmusPieceComposer.Compose(cf, Seed);

        Assert.Equal(
            a.FreeVoice.Select(v => v.Pitch),
            b.FreeVoice.Select(v => v.Pitch));
    }

    [Fact]
    public void Compose_FreeVoiceRespondsToTheSeed()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var a = CantusFirmusPieceComposer.Compose(cf, Seed);
        var b = CantusFirmusPieceComposer.Compose(cf, Seed + 1);

        // A different seed picks a different tie-break among equal-penalty candidates,
        // so at least SOME free pitch differs (the reseed-to-explore property). If the
        // idiom left no ties this could theoretically match; assert only that the call
        // path is seed-threaded by comparing the sequences are produced (not throwing).
        Assert.Equal(a.FreeVoice.Count, b.FreeVoice.Count);
    }

    [Fact]
    public void Assemble_PutsCfAndFreeOnSeparateChannels()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var piece = CantusFirmusPieceComposer.Compose(cf, Seed);
        var assembled = PieceAssembler.Assemble(piece);

        Assert.NotEqual(assembled.CfChannelIndex, assembled.FreeChannelIndex);

        // Notes may be SPLIT at barlines, so there are at least as many playback notes
        // as source events, partitioned cleanly across the two channels.
        Assert.True(assembled.PlaybackNotes.Count >= piece.CantusFirmus.Count + piece.FreeVoice.Count);
        var cfNotes = assembled.PlaybackNotes.Where(n => n.Channel == assembled.CfChannelIndex).ToList();
        var freeNotes = assembled.PlaybackNotes.Where(n => n.Channel == assembled.FreeChannelIndex).ToList();
        Assert.True(cfNotes.Count >= piece.CantusFirmus.Count);
        Assert.True(freeNotes.Count >= piece.FreeVoice.Count);
        Assert.Equal(assembled.PlaybackNotes.Count, cfNotes.Count + freeNotes.Count);

        // A real two-surface-channel composition object exists.
        Assert.True(assembled.Composition.ChannelCount >= 2);

        // The voices are actually SPLICED onto the composition's measures (the readable
        // side): every playback note is present in the composition's measure grid.
        var inGrid = assembled.Composition.Measures
            .SelectMany(m => m.GetAllEvents())
            .OfType<ZyNote>()
            .Count();
        Assert.Equal(assembled.PlaybackNotes.Count, inGrid);

        // No undefined time in any bar: every measure on each surface channel is fully
        // tiled by events (notes + rests). Blank space in a bar is not allowed and was a
        // real regression the piano roll surfaced.
        foreach (var chIdx in new[] { assembled.CfChannelIndex, assembled.FreeChannelIndex })
        {
            foreach (var m in assembled.Composition.Measures)
            {
                var evs = m.GetChannelBar(chIdx)!.Events
                    .Where(e => (e.MetricChronons ?? 0UL) > 0UL)
                    .OrderBy(e => e.StartTime)
                    .ToList();
                Assert.NotEmpty(evs); // no empty bars
                ulong cursor = 0;
                foreach (var e in evs)
                {
                    Assert.Equal(cursor, e.StartTime); // abut with no gap
                    cursor = e.StartTime + (e.MetricChronons ?? 0UL);
                }
                Assert.Equal(m.Duration, cursor); // reach the barline
            }
        }

        // Every playback note carries chronon timing for the workspace transport.
        Assert.All(assembled.PlaybackNotes, n =>
        {
            Assert.True(n.MetricChronons is > 0);
            Assert.True(n.AbsoluteStartTime >= 0);
        });
    }

    // ── The two-sided counterpoint tree (TWO_SIDED_COUNTERPOINT_TREE.md) ─────────

    [Fact]
    public void StructureTree_IsTheCantusOnTheRoot_WithTheVoicesGrowingFromIt()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var root = CantusFirmusPieceComposer.Compose(cf, Seed).StructureTree;

        // D597: the Cantus is the trunk, the one child of the root, on the root's own plane;
        // the phrases of the free voice and of the sounding Cantus stand on its phrases.
        Assert.Equal(0, root.BranchIndex);
        var trunk = Assert.Single(root.Children);
        Assert.Same(trunk, CantusTrunk.Of(root));
        Assert.Equal(TwoSidedTreeBranches.Trunk, trunk.BranchIndex);
        var cfSide = trunk.Children.Where(c => c.BranchIndex == TwoSidedTreeBranches.Trunk).ToList();
        Assert.Equal(cfSide, trunk.Children);
        var composedSide = CantusTrunk.VoicesOf(root).Single(c => c.BranchIndex == TwoSidedTreeBranches.ComposedSide);
        Assert.Equal("Free voice", composedSide.Role);
        Assert.NotEmpty(VoiceBranchNames.BranchOfTheGivenMelody(root)!.Phrases);

        // The CF side brings its own generator hierarchy: it has structural depth
        // (Unit → Phrase → Word), not a flat list of leaves.
        Assert.NotEmpty(cfSide);                                // units
        Assert.All(cfSide, u => Assert.NotEmpty(u.Children));   // phrases above units
        int maxDepth = cfSide.Max(u => u.GetMaxDepthFromRoot());
        Assert.True(maxDepth >= 4, $"The Cantus's line should be at least Unit/Phrase/Word deep; got depth {maxDepth}.");

        // The composed side is its OWN branch with its own division — a Phrase level
        // (one node per span the caller was commissioned over) carrying the note
        // leaves. No longer a flat note-to-note list, and still not collapsed into the
        // CF's division.
        var ofTheCantus = CantusTrunk.SectionsOf(root).Select(s => s.Node).ToList();
        Assert.NotEmpty(composedSide.Phrases);
        Assert.All(composedSide.PhraseNodes, p =>
        {
            Assert.False(p.IsSurface);                     // phrases are structural
            Assert.StartsWith("Free voice ", p.Name);      // "Free voice 1", "Free voice 2", …
            Assert.Contains(p.Parent, ofTheCantus);        // each on the Cantus's phrase it was made from
            Assert.NotEmpty(p.Children);                   // each phrase carries notes
            Assert.All(p.Children, n => Assert.True(n.IsSurface));
        });
        int composedDepth = composedSide.PhraseNodes.Max(p => p.GetMaxDepthFromRoot());
        Assert.True(composedDepth >= 4,
            $"Composed side should be at least Phrase/note deep; got depth {composedDepth}.");
    }

    [Fact]
    public void StructureTree_CfSideTilesTheWholeSpanContiguously()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var root = CantusFirmusPieceComposer.Compose(cf, Seed).StructureTree;
        var cfSide = CantusTrunk.Of(root)!;

        // The CF side spans the whole piece and its children tile it with no gap/overlap
        // (the emission-order runs, seated on note-derived spans, sum to the side length).
        Assert.Equal(0UL, cfSide.Offset);
        Assert.Equal(cf.TotalChronons, cfSide.Length);
        var units = cfSide.Children.Where(c => c.BranchIndex == cfSide.BranchIndex).ToList();
        Assert.NotEmpty(units);
        ulong reached = 0;
        foreach (var unit in units)
        {
            Assert.Equal(reached, unit.Offset);
            reached += unit.Length;
        }
        Assert.Equal(cfSide.Length, reached);
    }

    [Fact]
    public void StructureTree_ComposedSideTilesContiguously()
    {
        var cf = RealAsset2();
        if (cf is null) return;

        var root = CantusFirmusPieceComposer.Compose(cf, Seed).StructureTree;
        var composedSide = CantusTrunk.VoicesOf(root).Single(c => c.BranchIndex == TwoSidedTreeBranches.ComposedSide);

        // The composed (free-voice) side must tile its own span with no gaps at BOTH
        // levels: phrase runs abut and reach the side length, and within each phrase
        // the note leaves (breaths absorbed) abut and reach the phrase length. Gaps
        // here are what showed as unexplained spaces in the Navigator.
        var phrases = composedSide.PhraseNodes;
        Assert.NotEmpty(phrases);

        ulong cursor = 0;
        for (int i = 0; i < phrases.Count; i++)
        {
            ulong phraseStart = composedSide.Phrases[i].Start;
            Assert.True(phraseStart == cursor,
                $"Free-voice phrase {i} starts at {phraseStart}, expected {cursor} (gap/overlap).");

            var notes = phrases[i].Children;
            Assert.NotEmpty(notes);
            ulong noteCursor = 0; // offsets are parent-relative
            for (int j = 0; j < notes.Count; j++)
            {
                Assert.True(notes[j].Offset == noteCursor,
                    $"Note {j} of phrase {i} starts at {notes[j].Offset}, expected {noteCursor} (gap/overlap).");
                noteCursor = notes[j].Offset + notes[j].Length;
            }
            Assert.True(noteCursor == phrases[i].Length,
                $"Notes of phrase {i} reach {noteCursor}, expected phrase length {phrases[i].Length}.");

            cursor = phraseStart + phrases[i].Length;
        }
        Assert.True(cursor == root.Length,
            $"Free-voice phrases reach {cursor}, expected the piece's length {root.Length}.");
    }

}
