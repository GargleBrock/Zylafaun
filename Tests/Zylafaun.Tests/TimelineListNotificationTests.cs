using System;
using Xunit;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Step 1 of the view-sync restructure: <see cref="TimelineList"/> is the single
/// change chokepoint. These pin the contract every downstream view relies on —
/// a monotonic <see cref="TimelineList.Version"/>, burst coalescing via
/// <see cref="TimelineList.SuspendNotifications"/>, and re-entrancy safety — so the
/// fragile ad-hoc suppression flags can be retired without silently changing behavior.
/// </summary>
public class TimelineListNotificationTests
{
    private static WordNode NewNode() => new(MelodicSegmentKind.Initium, 1.0);

    private static (TimelineList list, Func<int> count) WithCounter()
    {
        var list = new TimelineList();
        int fired = 0;
        list.StructureChanged += (_, _) => fired++;
        return (list, () => fired);
    }

    [Fact]
    public void Version_StartsAtZero_AndIncrementsOnEachMutation()
    {
        var list = new TimelineList();
        Assert.Equal(0, list.Version);

        list.Append(NewNode());
        Assert.Equal(1, list.Version);

        var n = NewNode();
        list.Append(n);
        Assert.Equal(2, list.Version);

        list.Remove(n);
        Assert.Equal(3, list.Version);

        list.Clear();
        Assert.Equal(4, list.Version);
    }

    [Fact]
    public void Version_IncrementsOnDurationChange_ForNodeInList()
    {
        var list = new TimelineList();
        var n = NewNode();
        list.Append(n);
        int after = list.Version;

        n.Duration = 5.0; // node is in the list -> routes through the chokepoint
        Assert.Equal(after + 1, list.Version);

        // A no-op write (same value) must not bump the version.
        n.Duration = 5.0;
        Assert.Equal(after + 1, list.Version);
    }

    [Fact]
    public void EveryMutation_FiresExactlyOneEvent_WhenNotSuspended()
    {
        var (list, count) = WithCounter();

        list.Append(NewNode());
        list.Append(NewNode());
        var n = NewNode();
        list.Append(n);
        list.Remove(n);

        Assert.Equal(4, count());
    }

    [Fact]
    public void SuspendNotifications_CoalescesBurst_IntoSingleEvent()
    {
        var (list, count) = WithCounter();

        using (list.SuspendNotifications())
        {
            list.Append(NewNode());
            list.Append(NewNode());
            list.Append(NewNode());
            Assert.Equal(0, count()); // nothing fires while suspended
        }

        Assert.Equal(1, count()); // exactly one coalesced event on close
    }

    [Fact]
    public void SuspendNotifications_StillBumpsVersion_PerChange()
    {
        var list = new TimelineList();
        int start = list.Version;

        using (list.SuspendNotifications())
        {
            list.Append(NewNode());
            list.Append(NewNode());
        }

        // Version reflects every change (2), even though only one event fired.
        Assert.Equal(start + 2, list.Version);
    }

    [Fact]
    public void NestedScopes_OnlyOutermostCloseFires()
    {
        var (list, count) = WithCounter();

        var outer = list.SuspendNotifications();
        var inner = list.SuspendNotifications();

        list.Append(NewNode());
        inner.Dispose();
        Assert.Equal(0, count()); // inner close does not fire

        list.Append(NewNode());
        outer.Dispose();
        Assert.Equal(1, count()); // outermost close fires once for the whole batch
    }

    [Fact]
    public void EmptyScope_FiresNoEvent()
    {
        var (list, count) = WithCounter();

        using (list.SuspendNotifications())
        {
            // no mutations
        }

        Assert.Equal(0, count());
    }

    [Fact]
    public void Reentrancy_HandlerMutatingList_DoesNotRecurse_AndDrains()
    {
        var list = new TimelineList();
        list.Append(NewNode());

        int fired = 0;
        var extra = NewNode();
        bool mutatedOnce = false;
        int maxDepthObserved = 0;
        int depth = 0;

        list.StructureChanged += (_, _) =>
        {
            depth++;
            maxDepthObserved = Math.Max(maxDepthObserved, depth);
            fired++;
            if (!mutatedOnce)
            {
                mutatedOnce = true;
                // Mutating from inside the handler must NOT re-enter the handler
                // synchronously; the change is drained after the current raise.
                list.Append(extra);
            }
            depth--;
        };

        list.Append(NewNode()); // triggers the handler, which appends once more

        Assert.Equal(1, maxDepthObserved); // never re-entered synchronously
        Assert.Equal(2, fired);            // initial raise + one drained raise
        Assert.Contains(extra, list);      // the re-entrant mutation took effect
    }

    [Fact]
    public void Version_IsMonotonic_AcrossSuspendCycles()
    {
        var list = new TimelineList();

        list.Append(NewNode());
        int v1 = list.Version;

        using (list.SuspendNotifications())
            list.Append(NewNode());
        int v2 = list.Version;

        list.Append(NewNode());
        int v3 = list.Version;

        Assert.True(v2 > v1 && v3 > v2);
    }
}
