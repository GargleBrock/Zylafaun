using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

public class MergeTiedSegmentsTests
{
    /// <summary>
    /// Two segments with Right→Left tie of the same pitch should merge
    /// into a single note with combined duration.
    /// </summary>
    [Fact]
    public void TwoSegments_SamePitch_MergesIntoCombinedDuration()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        var seg1 = MakeNote(pitch: 60, start: 3 * Q, duration: Q, tie: TieFlags.Right);
        var seg2 = MakeNote(pitch: 60, start: 4 * Q, duration: Q, tie: TieFlags.Left);

        var result = ScheduledPlaybackService.MergeTiedSegments(new[] { seg1, seg2 });

        Assert.Single(result);
        Assert.Equal(2 * Q, result[0].MetricChronons);
        Assert.Equal(3 * Q, result[0].AbsoluteStartTime);
        // Tie flags should be cleared on merged note
        Assert.Equal(TieFlags.None, result[0].Tie);
    }

    /// <summary>
    /// Three segments (Right→Both→Left) merge into one note.
    /// </summary>
    [Fact]
    public void ThreeSegments_SamePitch_MergesIntoCombinedDuration()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        var seg1 = MakeNote(pitch: 65, start: 3 * Q, duration: Q, tie: TieFlags.Right);
        var seg2 = MakeNote(pitch: 65, start: W, duration: W, tie: TieFlags.Both);
        var seg3 = MakeNote(pitch: 65, start: 2 * W, duration: 3 * Q, tie: TieFlags.Left);

        var result = ScheduledPlaybackService.MergeTiedSegments(new[] { seg1, seg2, seg3 });

        Assert.Single(result);
        Assert.Equal(Q + W + 3 * Q, result[0].MetricChronons);
        Assert.Equal(3 * Q, result[0].AbsoluteStartTime);
    }

    /// <summary>
    /// Non-tied notes pass through unchanged.
    /// </summary>
    [Fact]
    public void NonTiedNotes_PassThrough()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        var n1 = MakeNote(pitch: 60, start: 0, duration: Q, tie: TieFlags.None);
        var n2 = MakeNote(pitch: 62, start: Q, duration: Q, tie: TieFlags.None);

        var result = ScheduledPlaybackService.MergeTiedSegments(new[] { n1, n2 });

        Assert.Equal(2, result.Count);
        Assert.Equal(Q, result[0].MetricChronons);
        Assert.Equal(Q, result[1].MetricChronons);
    }

    /// <summary>
    /// Different-pitch notes with tie flags should NOT merge.
    /// </summary>
    [Fact]
    public void DifferentPitch_DoesNotMerge()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        var seg1 = MakeNote(pitch: 60, start: 3 * Q, duration: Q, tie: TieFlags.Right);
        var seg2 = MakeNote(pitch: 62, start: 4 * Q, duration: Q, tie: TieFlags.Left);

        var result = ScheduledPlaybackService.MergeTiedSegments(new[] { seg1, seg2 });

        Assert.Equal(2, result.Count);
    }

    /// <summary>
    /// Verifies that the merged duration stands (the reported regression: a duration
    /// record's setter, removed 2026-11-05, used to write the segment's length back).
    /// </summary>
    [Fact]
    public void MergedDuration_NotDestroyedByDurationExMirror()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        var seg1 = MakeNote(pitch: 60, start: 3 * Q, duration: Q, tie: TieFlags.Right);
        var seg2 = MakeNote(pitch: 60, start: 4 * Q, duration: Q, tie: TieFlags.Left);

        var result = ScheduledPlaybackService.MergeTiedSegments(new[] { seg1, seg2 });

        // The merged note's Duration must be 2Q, not Q.
        Assert.Single(result);
        Assert.Equal(2 * Q, result[0].MetricChronons);
    }

    /// <summary>
    /// Simulates the dialog path: notes start without ties, then the tie marks are
    /// set on them (as EventPropertiesDialog does). Verifies that MergeTiedSegments
    /// sees the marks and merges correctly.
    /// </summary>
    [Fact]
    public void DialogSetTies_MergesCorrectly()
    {
        ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // Create two adjacent same-pitch notes WITHOUT ties initially
        var n1 = MakeNote(pitch: 60, start: 0, duration: Q, tie: TieFlags.None);
        var n2 = MakeNote(pitch: 60, start: Q, duration: Q, tie: TieFlags.None);

        // Sanity: without ties, no merging
        var before = ScheduledPlaybackService.MergeTiedSegments(new[] { n1, n2 });
        Assert.Equal(2, before.Count);

        // Now simulate dialog setting ties (same path as TieCheck_Changed)
        n1.Tie = TieFlags.Right;
        n2.Tie = TieFlags.Left;

        // Verify tie flags are visible
        Assert.Equal(TieFlags.Right, n1.Tie & TieFlags.Right);
        Assert.Equal(TieFlags.Left, n2.Tie & TieFlags.Left);

        // Now merge — should produce one note with 2Q duration
        var after = ScheduledPlaybackService.MergeTiedSegments(new[] { n1, n2 });
        Assert.Single(after);
        Assert.Equal(2 * Q, after[0].MetricChronons);
    }

    private static ZyNote MakeNote(int pitch, ulong start, ulong duration, TieFlags tie)
    {
        var note = new ZyNote(start, duration, pitch, velocity: 80, channel: 0, EventSourceKind.Generated)
        {
            AbsoluteStartTime = start
        };

        note.Tie = tie;   // as ApplyTie in the emitter does
        return note;
    }
}
