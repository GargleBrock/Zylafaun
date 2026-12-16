using System;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests;

public class ContrafactumCorpusIndexTests
{
    [Fact]
    public void Build_PopulatesBothLengthIndexes()
    {
        var index = ContrafactumCorpusIndex.Build(ChantCorpus.Instance);

        Assert.True(index.Length2KeyCount > 0, "Length-2 index must have at least one bucket.");
        Assert.True(index.Length3KeyCount > 0, "Length-3 index must have at least one bucket.");
        Assert.True(index.Length2EntryCount > 0, "Length-2 index must contain location entries.");
        Assert.True(index.Length3EntryCount > 0, "Length-3 index must contain location entries.");
    }

    [Fact]
    public void TryFind_RoundTripsKnownCorpusWindow()
    {
        var index = ContrafactumCorpusIndex.Build(ChantCorpus.Instance);
        var corpusNotes = ChantCorpus.Instance.Notes.Span;

        // Pick any melody with at least 3 notes and look up its leading
        // length-3 window. The index should report at least itself as a hit.
        ChantMelodyRef? probe = null;
        foreach (var m in ChantCorpus.Instance.Melodies.Values)
        {
            if (m.Length >= 3) { probe = m; break; }
        }
        Assert.NotNull(probe);
        var melody = probe!.Value;

        int d1 = corpusNotes[melody.Offset].Degree - 1;
        int d2 = corpusNotes[melody.Offset + 1].Degree - 1;
        int d3 = corpusNotes[melody.Offset + 2].Degree - 1;
        Span<int> pitches = stackalloc int[] { d1, d2, d3 };

        bool hit = index.TryFind(melody.Mode, pitches, new Random(0), out var location);
        Assert.True(hit, "Index must find a pitch substring that came from the corpus itself.");

        var window = index.ReadWindow(location, 3);
        Assert.Equal(3, window.Length);
        Assert.Equal(d1, window[0].Degree - 1);
        Assert.Equal(d2, window[1].Degree - 1);
        Assert.Equal(d3, window[2].Degree - 1);
    }

    [Fact]
    public void TryFind_AbsurdPitchTuple_MissesGracefully()
    {
        var index = ContrafactumCorpusIndex.Build(ChantCorpus.Instance);
        Span<int> pitches = stackalloc int[] { 99, 99 };

        bool hit = index.TryFind(mode: 1, pitches, new Random(0), out var location);
        Assert.False(hit);
        Assert.Equal(default, location);
    }

    [Fact]
    public void TryFind_UnsupportedLength_ReturnsFalse()
    {
        var index = ContrafactumCorpusIndex.Build(ChantCorpus.Instance);
        Span<int> tooShort = stackalloc int[] { 0 };
        Span<int> tooLong = stackalloc int[] { 0, 1, 2, 3 };

        Assert.False(index.TryFind(mode: 1, tooShort, new Random(0), out _));
        Assert.False(index.TryFind(mode: 1, tooLong, new Random(0), out _));
    }

    [Fact]
    public void Instance_ReturnsSameSingleton()
    {
        var a = ContrafactumCorpusIndex.Instance;
        var b = ContrafactumCorpusIndex.Instance;
        Assert.Same(a, b);
    }
}
