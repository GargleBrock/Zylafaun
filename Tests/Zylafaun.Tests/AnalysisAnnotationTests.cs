using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C90 (2026-09-06): the generic analysis annotation — provenance plus
/// ordered label-and-value text lines on a note, written by analysis tools and
/// displayed verbatim. Pinned here: element-wise value equality (the C50
/// lesson — a list field must not compare by reference), the file round trip
/// through the composition serializer, and that a note without the record
/// stays without it.
/// </summary>
public class AnalysisAnnotationTests : IDisposable
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private readonly string _dir;

    public AnalysisAnnotationTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ZylafaunTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static AnalysisAnnotation Record() => new(
        "harmonic-cogency round one (test)",
        new List<AnalysisLine>
        {
            new("Sounding root", "Eb maj, root in the bass; read from complete triad"),
            new("Revelation", "8.7 bits (prospect surprisal 11.0, retrospect 2.3)"),
        });

    [Fact]
    public void ValueEquality_IsElementWise_OverSeparatelyBuiltLines()
    {
        Assert.Equal(Record(), Record());
        Assert.Equal(Record().GetHashCode(), Record().GetHashCode());

        var differs = new AnalysisAnnotation(
            "harmonic-cogency round one (test)",
            new List<AnalysisLine>
            {
                new("Sounding root", "Eb maj, root in the bass; read from complete triad"),
                new("Revelation", "0.1 bits (prospect surprisal 2.0, retrospect 1.9)"),
            });
        Assert.NotEqual(Record(), differs);
    }

    [Fact]
    public void SaveThenLoad_RestoresProvenanceAndLinesInOrder()
    {
        var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
        int voice = comp.ChannelMetadata.Values.First(c => c.IsSurface).ChannelIndex;

        var annotated = new ZyNote(
            startTime: 0, duration: Q, pitch: 63, velocity: 80, channel: voice,
            sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = 0,
            MetricChronons = Q,
            AnalysisAnnotation = Record(),
        };
        var bare = new ZyNote(
            startTime: Q, duration: Q, pitch: 65, velocity: 80, channel: voice,
            sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = Q,
            MetricChronons = Q,
        };
        var bar = comp.Measures[0].GetChannelBar(voice)!;
        bar.AddEvent(annotated, comp);
        bar.AddEvent(bare, comp);

        string? path = new AuditCompositionFileStore(_dir).Save(comp, "cogency test");
        Assert.NotNull(path);

        var (loaded, _) = CompositionFileService.Load(path!);
        var notes = loaded.Measures.SelectMany(m => m.GetAllEvents())
            .OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        var restored = notes.First(n => n.MidiNoteNum == 63).AnalysisAnnotation;
        Assert.NotNull(restored);
        Assert.Equal(Record(), restored);

        Assert.Null(notes.First(n => n.MidiNoteNum == 65).AnalysisAnnotation);
    }
}
