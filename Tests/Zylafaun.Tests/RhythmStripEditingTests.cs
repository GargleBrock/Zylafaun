using System;
using Xunit;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Tests;

/// <summary>
/// The pointer edits of a rhythm strip (D268): deleting box-selected events leaves
/// silence and moves nothing else; a dragged event is bounded by the events
/// surrounding it, cannot move past them, and cannot move them.
/// </summary>
public class RhythmStripEditingTests
{
    /// <summary>
    /// Four quarters on a sixteenth grid of one 4/4 measure: attacks at 0, 4, 8, 12,
    /// each with a written duration of four positions.
    /// </summary>
    private static (int[] Levels, int?[] Durations) FourQuarters()
    {
        var levels = new int[16];
        var durations = new int?[16];
        foreach (int p in new[] { 0, 4, 8, 12 })
        {
            levels[p] = 4;
            durations[p] = 4;
        }
        return (levels, durations);
    }

    [Fact]
    public void AttackPositions_ListsEveryAttackInOrder()
    {
        var (levels, _) = FourQuarters();
        Assert.Equal(new[] { 0, 4, 8, 12 }, RhythmStripEditing.AttackPositions(levels));
    }

    [Fact]
    public void MoveRange_RunsBetweenTheSurroundingAttacks()
    {
        var (levels, _) = FourQuarters();

        // The event on 8 may land anywhere from one past the attack at 4 to one
        // before the attack at 12 — never on either of them.
        Assert.Equal((5, 11), RhythmStripEditing.MoveRange(levels, 8)!.Value);
    }

    [Fact]
    public void MoveRange_AtTheEndsReachesTheStripEdges()
    {
        var (levels, _) = FourQuarters();

        // Nothing precedes the first event, so its window reaches the strip's start;
        // nothing follows the last, so its window reaches the strip's end.
        Assert.Equal((0, 3), RhythmStripEditing.MoveRange(levels, 0)!.Value);
        Assert.Equal((9, 15), RhythmStripEditing.MoveRange(levels, 12)!.Value);
    }

    [Fact]
    public void MoveRange_IsNullWhereThereIsNoEvent()
    {
        var (levels, _) = FourQuarters();
        Assert.Null(RhythmStripEditing.MoveRange(levels, 5));
    }

    [Fact]
    public void MoveEvent_CarriesLevelAndWrittenDurationAndMovesNothingElse()
    {
        var (levels, durations) = FourQuarters();

        Assert.True(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 9));

        Assert.Equal(0, levels[8]);
        Assert.Null(durations[8]);
        Assert.Equal(4, levels[9]);
        Assert.Equal(4, durations[9]);

        // The surrounding events stand exactly where they were, with the written
        // durations they had: a drag moves neither of them.
        Assert.Equal(4, levels[4]);
        Assert.Equal(4, durations[4]);
        Assert.Equal(4, levels[12]);
        Assert.Equal(4, durations[12]);
    }

    [Fact]
    public void MoveEvent_RefusesToLandOnOrPastASurroundingEvent()
    {
        var (levels, durations) = FourQuarters();

        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 12)); // onto the next
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 13)); // past it
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 4));  // onto the previous
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 3));  // past it

        // Nothing was written by any of the refusals.
        Assert.Equal(4, levels[8]);
        Assert.Equal(4, durations[8]);
    }

    [Fact]
    public void MoveEvent_RefusesAMoveToWhereItAlreadyIsAndAMoveOfNothing()
    {
        var (levels, durations) = FourQuarters();

        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 8));
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 5, to: 6));
    }

    [Fact]
    public void MoveEvent_KeepsTheAccentLevelItWasGiven()
    {
        var (levels, durations) = FourQuarters();
        levels[8] = 7; // set by hand with Shift + wheel

        Assert.True(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 10));
        Assert.Equal(7, levels[10]);
    }

    [Fact]
    public void DeleteEvents_LeavesSilenceAndMovesNothing()
    {
        var (levels, durations) = FourQuarters();

        Assert.True(RhythmStripEditing.DeleteEvents(levels, durations, new[] { 8 }));

        Assert.Equal(0, levels[8]);
        Assert.Null(durations[8]);

        // Every other event keeps the position it had — no gap is closed.
        Assert.Equal(new[] { 0, 4, 12 }, RhythmStripEditing.AttackPositions(levels));
        Assert.Equal(4, durations[12]);
    }

    [Fact]
    public void DeleteEvents_TakesSeveralAtOnceAndIgnoresPositionsHoldingNoEvent()
    {
        var (levels, durations) = FourQuarters();

        Assert.True(RhythmStripEditing.DeleteEvents(levels, durations, new[] { 0, 5, 12, 99 }));

        Assert.Equal(new[] { 4, 8 }, RhythmStripEditing.AttackPositions(levels));
    }

    [Fact]
    public void DeleteEvents_ReportsNoChangeWhenNothingSelectedHoldsAnEvent()
    {
        var (levels, durations) = FourQuarters();

        Assert.False(RhythmStripEditing.DeleteEvents(levels, durations, new[] { 1, 2, 3 }));
        Assert.Equal(new[] { 0, 4, 8, 12 }, RhythmStripEditing.AttackPositions(levels));
    }

    // ── Moving a selected group (D268 first amendment) ──

    [Fact]
    public void GroupMoveRange_IsBoundedByTheEventsOutsideTheGroup()
    {
        var (levels, _) = FourQuarters();

        // The middle pair, with the events on 0 and 12 outside it: the group may go
        // three positions earlier (4 and 8 reaching 1 and 5) or three later (7 and 11).
        Assert.Equal((-3, 3), RhythmStripEditing.GroupMoveRange(levels, new[] { 4, 8 })!.Value);
    }

    [Fact]
    public void GroupMoveRange_AnUnselectedEventBETWEENTwoSelectedOnesBindsTheGroup()
    {
        var (levels, _) = FourQuarters();

        // Selecting 0 and 8 leaves 4 and 12 outside. The event on 4 stops the group
        // moving later past 3, and the event on 0 is already at the strip's start, so
        // the group cannot move earlier at all.
        Assert.Equal((0, 3), RhythmStripEditing.GroupMoveRange(levels, new[] { 0, 8 })!.Value);
    }

    [Fact]
    public void GroupMoveRange_IsNullForAnEmptyGroupOrOneHoldingASilentPosition()
    {
        var (levels, _) = FourQuarters();

        Assert.Null(RhythmStripEditing.GroupMoveRange(levels, Array.Empty<int>()));
        Assert.Null(RhythmStripEditing.GroupMoveRange(levels, new[] { 4, 5 })); // 5 holds no event
    }

    [Fact]
    public void MoveEvents_ShiftsEveryMemberTheSameDistanceAndKeepsTheirSpacing()
    {
        var (levels, durations) = FourQuarters();
        levels[8] = 7; // a level set by hand, to check it travels

        Assert.True(RhythmStripEditing.MoveEvents(levels, durations, new[] { 4, 8 }, shift: 3));

        Assert.Equal(new[] { 0, 7, 11, 12 }, RhythmStripEditing.AttackPositions(levels));
        Assert.Equal(4, levels[7]);
        Assert.Equal(7, levels[11]);      // its own level, not the new position's stress
        Assert.Equal(4, durations[7]);
        Assert.Equal(4, durations[11]);

        // Their spacing is unchanged, and the events outside the group did not move.
        Assert.Equal(4, 11 - 7);
        Assert.Equal(4, levels[0]);
        Assert.Equal(4, levels[12]);
        Assert.Equal(4, durations[12]);
    }

    [Fact]
    public void MoveEvents_RefusesAShiftThatWouldPutAMemberOnAnEventOutsideTheGroup()
    {
        var (levels, durations) = FourQuarters();

        Assert.False(RhythmStripEditing.MoveEvents(levels, durations, new[] { 4, 8 }, shift: 4));
        Assert.False(RhythmStripEditing.MoveEvents(levels, durations, new[] { 4, 8 }, shift: -4));

        // Nothing was written by either refusal.
        Assert.Equal(new[] { 0, 4, 8, 12 }, RhythmStripEditing.AttackPositions(levels));
    }

    [Fact]
    public void MoveEvents_HandlesAGroupShiftedLessThanItsOwnSpacing()
    {
        // Two adjacent events shifted by one: the first lands on the position the
        // second is still standing on, so the members must be read out before any of
        // them is written.
        var levels = new int[16];
        var durations = new int?[16];
        levels[4] = 3; durations[4] = 1;
        levels[5] = 6; durations[5] = 1;

        Assert.True(RhythmStripEditing.MoveEvents(levels, durations, new[] { 4, 5 }, shift: 1));

        Assert.Equal(new[] { 5, 6 }, RhythmStripEditing.AttackPositions(levels));
        Assert.Equal(3, levels[5]);
        Assert.Equal(6, levels[6]);
    }

    [Fact]
    public void MoveEvents_OfOneMemberIsTheSameRuleAsMovingASingleEvent()
    {
        var (groupLevels, groupDurations) = FourQuarters();
        var (singleLevels, singleDurations) = FourQuarters();

        Assert.True(RhythmStripEditing.MoveEvents(groupLevels, groupDurations, new[] { 8 }, shift: 2));
        Assert.True(RhythmStripEditing.MoveEvent(singleLevels, singleDurations, from: 8, to: 10));

        Assert.Equal(singleLevels, groupLevels);
        Assert.Equal(singleDurations, groupDurations);
    }

    [Fact]
    public void MoveEvents_RefusesAShiftOfNothing()
    {
        var (levels, durations) = FourQuarters();
        Assert.False(RhythmStripEditing.MoveEvents(levels, durations, new[] { 4, 8 }, shift: 0));
    }

    [Fact]
    public void MoveEvent_BoundsComeFromEveryAttack_NotOnlyTheLoudOnes()
    {
        // A quiet event between two loud ones still stops a drag: the display filter
        // is deliberately not part of the rule, so an event hidden on screen cannot be
        // jumped over in the stored rhythm.
        var levels = new int[16];
        var durations = new int?[16];
        levels[0] = 8;
        levels[6] = 1;  // a level-1 event a raised filter would hide
        levels[12] = 8;

        // Nothing precedes the event on 0, so its window starts at the strip's start
        // and ends one before the quiet event on 6.
        Assert.Equal((0, 5), RhythmStripEditing.MoveRange(levels, 0)!.Value);
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 0, to: 8));
    }

    // ── The minimum gap (D270) ──

    [Fact]
    public void MoveRange_KeepsTheMinimumGapFromTheEventOnEitherSide()
    {
        var (levels, _) = FourQuarters();

        // With four positions demanded, the event on 8 may come no nearer than four
        // positions after the attack on 4 and four before the attack on 12.
        Assert.Equal((8, 8), RhythmStripEditing.MoveRange(levels, 8, minimumGap: 4)!.Value);
        Assert.Equal((6, 10), RhythmStripEditing.MoveRange(levels, 8, minimumGap: 2)!.Value);
    }

    [Fact]
    public void MoveRange_TheStripsOwnEndKeepsTheMinimumGapToo()
    {
        var (levels, _) = FourQuarters();

        // The last event sounds until the end of the strip, so the end binds it the
        // same way an event would: at a minimum of two positions it may reach 14, not 15.
        Assert.Equal((10, 14), RhythmStripEditing.MoveRange(levels, 12, minimumGap: 2)!.Value);
    }

    [Fact]
    public void MoveEvents_RefusesAShiftThatWouldLeaveAnEventShorterThanTheMinimum()
    {
        var (levels, durations) = FourQuarters();

        // 8 → 11 leaves one position before the attack on 12. Allowed under D268's own
        // rule, refused once the minimum is two.
        Assert.False(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 11, minimumGap: 2));
        Assert.Equal(new[] { 0, 4, 8, 12 }, RhythmStripEditing.AttackPositions(levels));

        Assert.True(RhythmStripEditing.MoveEvent(levels, durations, from: 8, to: 10, minimumGap: 2));
        Assert.Equal(new[] { 0, 4, 10, 12 }, RhythmStripEditing.AttackPositions(levels));
    }

    [Fact]
    public void GroupMoveRange_StandingStillIsAllowedWhereTheStripAlreadyBreaksTheMinimum()
    {
        // Two events one position apart — a rhythm made before the minimum was raised,
        // or loaded from a saved asset. The event on 4 is already closer to its
        // follower than four positions; it keeps its place rather than being refused.
        var levels = new int[16];
        levels[4] = 4;
        levels[5] = 4;

        var range = RhythmStripEditing.GroupMoveRange(levels, new[] { 4 }, minimumGap: 4)!.Value;
        Assert.True(range.Min <= 0 && range.Max >= 0);
        Assert.Equal(0, range.Max);   // it may not move later; the follower is already too near
    }
}
