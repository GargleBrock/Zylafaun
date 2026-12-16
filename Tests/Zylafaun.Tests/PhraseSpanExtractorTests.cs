using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services;

namespace Zylafaun.Tests;

/// <summary>
/// Step 2 of the first two-voice cantus-firmus piece (FIRST_COMPOSITION_PLAN.md):
/// reading contiguous phrase form-spans from a generator-backed CF asset via
/// note-level provenance. These tests bank the reconstruction that was proven
/// read-only against the real assets: exact tiling within a run, reprise (a phrase
/// node reused on more than one leaf), and rest gaps between runs.
/// </summary>
public class PhraseSpanExtractorTests
{
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    // ── A synthetic recipe + surface, so the test is deterministic and needs no
    //    on-disk asset. Three phrases, one word each; the surface plays them in the
    //    order P0 P1 P0 — a reprise of P0 — with a quarter-note rest gap between
    //    each run. ─────────────────────────────────────────────────────────────

    private static readonly Guid Word0 = Guid.Parse("00000000-0000-0000-0000-0000000000a0");
    private static readonly Guid Word1 = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid Word2 = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
    private static readonly Guid Phrase0 = Guid.Parse("00000000-0000-0000-0000-0000000000b0");
    private static readonly Guid Phrase1 = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly Guid Phrase2 = Guid.Parse("00000000-0000-0000-0000-0000000000b2");

    private static ChantTimelineNodeSnapshot Word(Guid id) =>
        new() { Kind = "Word", NodeId = id };

    private static ChantTimelineNodeSnapshot Phrase(Guid id, Guid word) =>
        new() { Kind = "Phrase", NodeId = id, Children = { Word(word) } };

    private static ChantGenerationRecipe ThreePhraseRecipe()
    {
        var suite = new ChantSuiteNodeSnapshot();
        // Unit wrapper to prove the walk descends through non-phrase levels.
        var unit = new ChantTimelineNodeSnapshot { Kind = "Unit" };
        unit.Children.Add(Phrase(Phrase0, Word0));
        unit.Children.Add(Phrase(Phrase1, Word1));
        unit.Children.Add(Phrase(Phrase2, Word2));
        suite.Children.Add(unit);
        return new ChantGenerationRecipe { Suite = suite };
    }

    /// <summary>Build one note carrying the given word provenance at an absolute position.</summary>
    private static ZyNote NoteFor(Guid wordId, ulong absStart, ulong len, int pitch)
    {
        var n = new ZyNote(startTime: absStart, duration: len, pitch: pitch,
                           channel: 0, sourceKind: EventSourceKind.Generated);
        n.AbsoluteStartTime = absStart;
        n.MetricChronons = len;
        n.ProgenitorLink = new ProgenitorLink(
            SchematicId: Guid.NewGuid(),
            SourceWordId: wordId.ToString("N"),   // provenance stores "N" form; extractor must normalize
            EntryIndex: 0,
            SegmentKind: default,
            PhraseComponent: default);
        return n;
    }

    /// <summary>
    /// Surface: P0 (2 notes) — gap — P1 (2 notes) — gap — P0 again (2 notes).
    /// The runs abut inside a phrase; a quarter-note rest separates the runs.
    /// </summary>
    private static MelodyAsset RepriseAsset()
    {
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);

        ulong t = 0;
        void Add(Guid word, int pitch) { bar.AddEvent(NoteFor(word, t, Q, pitch)); t += Q; }
        void Gap() { t += Q; }

        Add(Word0, 62); Add(Word0, 64);   // run 0: phrase 0
        Gap();
        Add(Word1, 65); Add(Word1, 64);   // run 1: phrase 1
        Gap();
        Add(Word0, 62); Add(Word0, 60);   // run 2: phrase 0 REPRISED

        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ResourceNameId = "test-reprise",
            TotalChronons = t,
            Recipe = ThreePhraseRecipe(),
        };
    }

    [Fact]
    public void Extract_ProducesOneLeafPerContiguousPhraseRun()
    {
        var leaves = PhraseSpanExtractor.Extract(RepriseAsset());
        Assert.Equal(3, leaves.Count);
        Assert.Equal(new[] { 0, 1, 2 }, leaves.Select(l => l.RunIndex).ToArray());
        Assert.All(leaves, l => Assert.Equal(2, l.NoteCount));
    }

    [Fact]
    public void Extract_ReprisesReuseTheSamePhraseNode()
    {
        var leaves = PhraseSpanExtractor.Extract(RepriseAsset());
        // Run 0 and run 2 are the SAME phrase node (P0), proving reprise is preserved
        // as node reuse — richer than a flat distinct-phrase list.
        Assert.Equal(leaves[0].PhraseNodeId, leaves[2].PhraseNodeId);
        Assert.Equal(Phrase0, leaves[0].PhraseNodeId);
        Assert.Equal(Phrase1, leaves[1].PhraseNodeId);
        Assert.NotEqual(leaves[0].PhraseNodeId, leaves[1].PhraseNodeId);
    }

    [Fact]
    public void Extract_LeafSpansCoverTheirRunsAndLeaveGapsBetween()
    {
        var leaves = PhraseSpanExtractor.Extract(RepriseAsset());

        // Each run spans exactly its two abutting quarter notes.
        Assert.Equal(new ChrononSpan(0, 2 * Q), leaves[0].Span);
        Assert.Equal(new ChrononSpan(3 * Q, 2 * Q), leaves[1].Span);
        Assert.Equal(new ChrononSpan(6 * Q, 2 * Q), leaves[2].Span);

        // Between runs there is a rest gap (the inter-phrase breath) — NOT contiguous.
        // This is the step-3 reconciliation risk made concrete: raw leaves do not abut.
        Assert.Equal(leaves[0].Span.End + Q, leaves[1].Span.Start);
        Assert.Equal(leaves[1].Span.End + Q, leaves[2].Span.Start);
    }

    [Fact]
    public void Extract_AmetricAsset_Throws()
    {
        var bar = new ChannelBar_Voice(0, 1);
        var asset = new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Ametric,
            RhythmApproach = RhythmApproach.Solesmes,
            ResourceNameId = "ametric",
            Recipe = ThreePhraseRecipe(),
        };
        Assert.Throws<NotSupportedException>(() => PhraseSpanExtractor.Extract(asset));
    }

    [Fact]
    public void Extract_NoRecipe_Throws()
    {
        var bar = new ChannelBar_Voice(0, 1);
        var asset = new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            RhythmApproach = RhythmApproach.PseudoMetric,
            ResourceNameId = "no-recipe",
            Recipe = null,
        };
        Assert.Throws<InvalidOperationException>(() => PhraseSpanExtractor.Extract(asset));
    }

    // ── There was an integration guard here that read the melody named '2' out of
    //    the user's LIVE store and pinned its musical shape (12 runs from 6 phrases
    //    with a reprise). REMOVED 2026-07-28 at his decision (ISS-115): he replaces
    //    the melodies in that store as ordinary work, so the pin turned red whenever
    //    he saved a different melody under that name — a red that means nothing
    //    teaches him to ignore red. The synthetic tests above assert the identical
    //    contract on a melody this file builds itself: one leaf per contiguous run
    //    (Extract_ProducesOneLeafPerContiguousPhraseRun), reprise as phrase-node
    //    reuse (Extract_ReprisesReuseTheSamePhraseNode), run tiling with rest gaps
    //    (Extract_LeafSpansCoverTheirRunsAndLeaveGapsBetween), and the exact
    //    partition to TotalChronons (the two StoreGuard tests below). Do not
    //    re-add a test that pins the content of the live store.

    // ── The live-store guard (ISS-112): store-backed tests obtain assets only
    //    through StoreCfTestSource, which must accept an exact partition and
    //    reject the shape that broke 23 tests — a stated total past the last
    //    note. Proven here against the synthetic asset. ────────────────────────

    [Fact]
    public void StoreGuard_AcceptsAnExactPartition()
    {
        Assert.True(StoreCfTestSource.IsWellFormedMetricCf(RepriseAsset()));
    }

    [Fact]
    public void StoreGuard_RejectsATotalPastTheLastNote()
    {
        var malformed = RepriseAsset() with { TotalChronons = RepriseAsset().TotalChronons + Q };
        Assert.False(StoreCfTestSource.IsWellFormedMetricCf(malformed));
    }
}
