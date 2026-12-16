using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

/// <summary>
/// D543: the cursor dragged across the notes sounds a chain of tied notes as the one note
/// it is written as — one attack, at the start of its first part, and one release, at the
/// end of its last part. His report 2026-11-22: "when the cursor is dragged across a tied
/// note boundary, the tied note sounds, which should not happen."
/// </summary>
public class CursorDragAuditionTests
{
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    [Fact]
    public void ATiedPair_IsAttackedOnceAtItsStart_AndTheMeetingOfItsPartsSoundsNothing()
    {
        // A quarter tied to a half: the parts meet at 2Q, the chain ends at 4Q.
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(60, start: Q, length: Q, TieFlags.Right),
            Note(60, start: 2 * Q, length: 2 * Q, TieFlags.Left),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();

        var overTheStart = CursorDragAudition.StepsCrossed(joined, Q - 20, Q + 20, held);
        var attack = Assert.Single(overTheStart);
        Assert.True(attack.IsAttack);
        Assert.Equal(60, attack.Pitch);
        Assert.Equal((long)Q, attack.Start);

        // The cursor crosses the place where the two tied parts meet: nothing at all.
        var overTheMeeting = CursorDragAudition.StepsCrossed(joined, 2 * Q - 20, 2 * Q + 20, held);
        Assert.Empty(overTheMeeting);
        Assert.Single(held);   // the one note is still sounding

        var overTheEnd = CursorDragAudition.StepsCrossed(joined, 4 * Q - 20, 4 * Q + 20, held);
        var release = Assert.Single(overTheEnd);
        Assert.False(release.IsAttack);
        Assert.Equal(60, release.Pitch);
        Assert.Empty(held);
    }

    [Fact]
    public void TwoSeparateNotesOfOnePitchMeeting_SoundTwice()
    {
        // The same two notes NOT tied: the second is struck where they meet.
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(60, start: Q, length: Q, TieFlags.None),
            Note(60, start: 2 * Q, length: 2 * Q, TieFlags.None),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();

        var all = Drag(joined, held, from: 0, to: 5 * Q, move: Q / 7.0);

        Assert.Equal(2, all.Count(s => s.IsAttack));
        Assert.Equal(2, all.Count(s => !s.IsAttack));
    }

    [Fact]
    public void AChainOfThreeTiedParts_DraggedOverInSmallMoves_HasOneAttackAndOneRelease()
    {
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(65, start: 3 * Q, length: Q, TieFlags.Right),
            Note(65, start: 4 * Q, length: 4 * Q, TieFlags.Both),
            Note(65, start: 8 * Q, length: 3 * Q, TieFlags.Left),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();

        var all = Drag(joined, held, from: 0, to: 12 * Q, move: Q / 7.0);

        Assert.Equal(2, all.Count);
        Assert.True(all[0].IsAttack);
        Assert.Equal((long)(3 * Q), all[0].Start);
        Assert.False(all[1].IsAttack);
    }

    [Fact]
    public void ADragBegunInsideATiedNote_SoundsNothing()
    {
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(60, start: Q, length: Q, TieFlags.Right),
            Note(60, start: 2 * Q, length: 2 * Q, TieFlags.Left),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();

        // From just before the meeting of the parts to past the chain's end: the note's
        // only attack is at Q, behind the cursor, so nothing is struck and nothing released.
        var all = Drag(joined, held, from: 2 * Q - 10, to: 5 * Q, move: Q / 7.0);

        Assert.Empty(all);
    }

    [Fact]
    public void AnotherVoicesNoteStartingWhereTheTiedPartsMeet_IsTheOnlyAttackThere()
    {
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(60, start: Q, length: Q, TieFlags.Right, channel: 0),
            Note(60, start: 2 * Q, length: 2 * Q, TieFlags.Left, channel: 0),
            Note(67, start: 2 * Q, length: Q, TieFlags.None, channel: 1),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();
        CursorDragAudition.StepsCrossed(joined, Q - 20, Q + 20, held);   // the tied note begins

        var overTheMeeting = CursorDragAudition.StepsCrossed(joined, 2 * Q - 20, 2 * Q + 20, held);

        var attack = Assert.Single(overTheMeeting);
        Assert.True(attack.IsAttack);
        Assert.Equal(67, attack.Pitch);
        Assert.Equal(1, attack.Channel);
    }

    [Fact]
    public void TheCursorMovingEarlierOverATiedNote_AttacksNothing()
    {
        var joined = CursorDragAudition.JoinTiedNotes(new[]
        {
            Note(60, start: Q, length: Q, TieFlags.Right),
            Note(60, start: 2 * Q, length: 2 * Q, TieFlags.Left),
        });
        var held = new HashSet<(int Channel, int Pitch, long Start)>();

        var all = new List<CursorDragAudition.Step>();
        for (double at = 5 * Q; at > 0; at -= Q / 7.0)
            all.AddRange(CursorDragAudition.StepsCrossed(joined, at, System.Math.Max(0, at - Q / 7.0), held));

        Assert.Empty(all);
    }

    /// <summary>The cursor moved later in time from <paramref name="from"/> to
    /// <paramref name="to"/>, <paramref name="move"/> chronons at a time, as a drag
    /// reaches the view: one call per move.</summary>
    private static List<CursorDragAudition.Step> Drag(
        List<ZyNote> joined, HashSet<(int Channel, int Pitch, long Start)> held,
        double from, double to, double move)
    {
        var all = new List<CursorDragAudition.Step>();
        for (double at = from; at < to; at += move)
            all.AddRange(CursorDragAudition.StepsCrossed(joined, at, System.Math.Min(to, at + move), held));
        return all;
    }

    private static ZyNote Note(int pitch, ulong start, ulong length, TieFlags tie, int channel = 0)
    {
        var note = new ZyNote(start, length, pitch, velocity: 80, channel: channel, EventSourceKind.Generated)
        {
            AbsoluteStartTime = start
        };
        note.Tie = tie;
        return note;
    }
}
