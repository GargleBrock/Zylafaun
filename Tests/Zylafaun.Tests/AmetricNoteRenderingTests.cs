using System.Collections.Generic;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D112 (2026-08-07): an a-metric note is rendered in the piano roll as any
/// other channel note — same drawing, same colours, same highlight — except that its
/// length is its true chronon duration. A-metric notes do not tie across a bar line
/// and are not cut at one; they run over it, and the bar line is a visual marker only.
///
/// Before this, the render loop matched only ZyNote / ZyRest / ZyArtifact. The
/// a-metric classes are SIBLING types deriving from ChannelEvent, not subclasses, so
/// every one of those checks silently excluded them and a-metric material — all
/// Solesmes and free-rhythm chant — was audible and exportable but drawn nowhere.
/// </summary>
public class AmetricNoteRenderingTests
{
    private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const ulong Half = Whole / 2;

    private static Dictionary<ChannelEvent, ulong> DisplayDurations(params ChannelEvent[] events)
        => (Dictionary<ChannelEvent, ulong>)typeof(NoteChannelLane)
            .GetMethod("BuildMonophonicDisplayDurations", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object?[] { events })!;

    [Fact]
    public void TheAmetricClassesAreNotSubclassesOfTheMetricOnes()
    {
        // This is the whole reason they were invisible, and it is worth pinning: if
        // someone later makes ZyAMNote derive from ZyNote, the metric editing paths
        // would silently start accepting a-metric notes and quantising them.
        Assert.False(typeof(ZyNote).IsAssignableFrom(typeof(ZyAMNote)));
        Assert.False(typeof(ZyRest).IsAssignableFrom(typeof(ZyAMRest)));
        Assert.False(typeof(ZyArtifact).IsAssignableFrom(typeof(ZyAMArtifact)));
    }

    [Fact]
    public void AnAmetricNoteGetsNoDisplayDurationSoItIsDrawnAtItsTrueLength()
    {
        // No entry in the table means the renderer falls back to MetricChronons —
        // which is what "they simply run over the bar line" requires.
        var am = new ZyAMNote(startTime: Half, duration: Whole, pitch: 62);
        am.AbsoluteStartTime = Half;

        var table = DisplayDurations(am);

        Assert.False(table.ContainsKey(am));
    }

    [Fact]
    public void AnAmetricNoteIsNotClippedByTheNoteThatFollowsIt()
    {
        // The monophonic clip rule shortens a metric note to its neighbour's onset.
        // An a-metric note is not subject to it: it is absent from the table entirely,
        // so nothing can shorten what it is drawn at.
        var first = new ZyAMNote(startTime: 0, duration: Whole, pitch: 60);
        first.AbsoluteStartTime = 0;
        var second = new ZyAMNote(startTime: Half, duration: Half, pitch: 64);
        second.AbsoluteStartTime = Half;

        var table = DisplayDurations(first, second);

        Assert.Empty(table);
    }

    [Fact]
    public void AMetricNoteInTheSameListIsStillClippedAndMerged()
    {
        // The a-metric exemption must not have turned the metric rule off. A metric
        // note whose neighbour starts before it ends is still clipped to that onset.
        var a = new ZyNote { MidiNoteNum = 60, AbsoluteStartTime = 0, MetricChronons = Whole, Channel = 0 };
        var b = new ZyNote { MidiNoteNum = 64, AbsoluteStartTime = Half, MetricChronons = Half, Channel = 0 };

        var table = DisplayDurations(a, b);

        Assert.Equal(Half, table[a]);
    }

    [Fact]
    public void AnAmetricNoteDoesNotDisturbTheMetricNotesAroundIt()
    {
        // Mixed list: the metric note is still processed normally even though an
        // a-metric note sits in the same sequence on the same channel.
        var metric = new ZyNote { MidiNoteNum = 60, AbsoluteStartTime = 0, MetricChronons = Half, Channel = 0 };
        var am = new ZyAMNote(startTime: Half, duration: Whole, pitch: 62, channel: 0);
        am.AbsoluteStartTime = Half;

        var table = DisplayDurations(metric, am);

        Assert.Equal(Half, table[metric]);
        Assert.False(table.ContainsKey(am));
    }

    [Fact]
    public void TwoAmetricNotesOfOnePitchMeetingAtABarLineAreCapped()
    {
        // The cap rule is written over DRAWN rectangles and reads no tie flag, so it
        // carries over unchanged: two rectangles of one pitch meeting at a line are
        // two notes, one rectangle running over it is one note. On an a-metric channel
        // that distinction is the only thing telling them apart, since there are no
        // ties to explain the join.
        var bars = new HashSet<ulong> { 0, Whole, Whole * 2 };
        var starts = new HashSet<(int, int, ulong)> { (0, 60, Half), (0, 60, Whole) };
        var ends = new HashSet<(int, int, ulong)> { (0, 60, Whole), (0, 60, Whole + Half) };

        var (leftOfFirst, rightOfFirst) = NoteChannelLane.UntiedBarLineEdges(
            0, 60, Half, Half, bars, starts, ends);

        Assert.False(leftOfFirst);
        Assert.True(rightOfFirst);
    }

    [Fact]
    public void OneAmetricNoteRunningOverABarLineIsNotCapped()
    {
        // It ends mid-bar, so neither edge sits on a line — nothing to disambiguate.
        var bars = new HashSet<ulong> { 0, Whole, Whole * 2 };
        var starts = new HashSet<(int, int, ulong)> { (0, 60, Half) };
        var ends = new HashSet<(int, int, ulong)> { (0, 60, Half + Whole) };

        var (left, right) = NoteChannelLane.UntiedBarLineEdges(
            0, 60, Half, Whole, bars, starts, ends);

        Assert.False(left);
        Assert.False(right);
    }
}
