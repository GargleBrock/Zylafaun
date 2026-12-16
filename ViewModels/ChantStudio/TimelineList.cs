using System.Collections;

namespace Zylafaun.ViewModels.ChantStudio;

/// <summary>
/// A doubly linked list for managing structural timeline nodes.
/// Order is implicit in the link structure. Position is derived at render time
/// by traversing from head and accumulating durations.
/// </summary>
public sealed class TimelineList : IEnumerable<ChantTimelineNode>
{
    /// <summary>
    /// First node in the list. Null if empty.
    /// </summary>
    public ChantTimelineNode? Head { get; private set; }

    /// <summary>
    /// Last node in the list. Null if empty.
    /// </summary>
    public ChantTimelineNode? Tail { get; private set; }

    /// <summary>
    /// Number of nodes in the list.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    /// Total extent of the timeline (sum of all node durations).
    /// This defines the 100% mark.
    /// </summary>
    public double TotalDuration
    {
        get
        {
            double total = 0;
            var current = Head;
            while (current != null)
            {
                total += current.Duration;
                current = current.Next;
            }
            return total;
        }
    }

    /// <summary>
    /// Raised when the list structure changes (insert, remove, reorder).
    /// </summary>
    public event EventHandler? StructureChanged;

    // ── Change chokepoint (Step 1 of the view-sync restructure) ─────────────
    // Every structural mutation and every node Duration write funnels through
    // NotifyStructureChanged. This block makes that funnel:
    //   • versioned   — Version increments on every committed change, so an
    //                   observer can cheaply tell "did anything change since I
    //                   last looked" without diffing.
    //   • batchable   — SuspendNotifications() coalesces a burst of mutations
    //                   (e.g. a whole subtree build) into ONE StructureChanged
    //                   at the end, instead of one per write.
    //   • re-entrancy-safe — a handler that mutates the list during the raise
    //                   does not re-enter synchronously; its change is drained
    //                   after the current raise, so no consumer ever rebuilds a
    //                   collection that is mid-enumeration.
    private int _suspendDepth;
    private bool _pendingNotification;
    private bool _raising;

    /// <summary>
    /// Monotonically increasing change counter. Bumped on every structural
    /// mutation and every node <see cref="ChantTimelineNode.Duration"/> change,
    /// even while notifications are suspended. Never reset.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Suspends <see cref="StructureChanged"/> until the returned scope is
    /// disposed. Mutations made inside the scope still bump <see cref="Version"/>,
    /// but at most one coalesced <see cref="StructureChanged"/> fires when the
    /// outermost scope closes (and only if something actually changed). Nestable.
    /// </summary>
    public IDisposable SuspendNotifications()
    {
        _suspendDepth++;
        return new NotificationScope(this);
    }

    private void ResumeNotifications()
    {
        if (_suspendDepth == 0)
            return;

        _suspendDepth--;
        if (_suspendDepth == 0 && _pendingNotification)
            Flush();
    }

    private void Flush()
    {
        // Re-entrant calls (a handler mutating the list) just leave
        // _pendingNotification set; the active loop below drains them.
        if (_raising)
            return;

        _raising = true;
        try
        {
            int guard = 0;
            do
            {
                _pendingNotification = false;
                StructureChanged?.Invoke(this, EventArgs.Empty);
            }
            while (_pendingNotification && ++guard < 16);
        }
        finally
        {
            _raising = false;
        }
    }

    private sealed class NotificationScope(TimelineList owner) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            owner.ResumeNotifications();
        }
    }

    /// <summary>
    /// Inserts a node at the beginning of the list.
    /// </summary>
    public void InsertFirst(ChantTimelineNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateNotInList(node);

        node.List = this;

        if (Head == null)
        {
            // Empty list
            Head = node;
            Tail = node;
            node.Previous = null;
            node.Next = null;
        }
        else
        {
            node.Previous = null;
            node.Next = Head;
            Head.Previous = node;
            Head = node;
        }

        Count++;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Inserts a node at the end of the list.
    /// </summary>
    public void InsertLast(ChantTimelineNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateNotInList(node);

        node.List = this;

        if (Tail == null)
        {
            // Empty list
            Head = node;
            Tail = node;
            node.Previous = null;
            node.Next = null;
        }
        else
        {
            node.Previous = Tail;
            node.Next = null;
            Tail.Next = node;
            Tail = node;
        }

        Count++;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Appends a node to the end of the list. Alias for InsertLast.
    /// </summary>
    public void Append(ChantTimelineNode node) => InsertLast(node);

    /// <summary>
    /// Inserts a node immediately after the specified reference node.
    /// </summary>
    public void InsertAfter(ChantTimelineNode reference, ChantTimelineNode newNode)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(newNode);
        ValidateInList(reference);
        ValidateNotInList(newNode);

        newNode.List = this;
        newNode.Previous = reference;
        newNode.Next = reference.Next;

        if (reference.Next != null)
        {
            reference.Next.Previous = newNode;
        }
        else
        {
            // reference was the tail
            Tail = newNode;
        }

        reference.Next = newNode;
        Count++;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Inserts a node immediately before the specified reference node.
    /// </summary>
    public void InsertBefore(ChantTimelineNode reference, ChantTimelineNode newNode)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(newNode);
        ValidateInList(reference);
        ValidateNotInList(newNode);

        newNode.List = this;
        newNode.Next = reference;
        newNode.Previous = reference.Previous;

        if (reference.Previous != null)
        {
            reference.Previous.Next = newNode;
        }
        else
        {
            // reference was the head
            Head = newNode;
        }

        reference.Previous = newNode;
        Count++;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Removes a node from the list.
    /// </summary>
    public void Remove(ChantTimelineNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateInList(node);

        if (node.Previous != null)
        {
            node.Previous.Next = node.Next;
        }
        else
        {
            // node was the head
            Head = node.Next;
        }

        if (node.Next != null)
        {
            node.Next.Previous = node.Previous;
        }
        else
        {
            // node was the tail
            Tail = node.Previous;
        }

        node.Previous = null;
        node.Next = null;
        node.List = null;
        Count--;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Replaces <paramref name="oldNode"/> with <paramref name="newNode"/> at the same
    /// position in the list, detaching <paramref name="oldNode"/>. Used to fill a hole in
    /// place: the new node takes the hole's slot (the caller copies the hole's Duration onto
    /// it) so surrounding material is consumed-in-place rather than pushed aside. Count is
    /// unchanged (one out, one in).
    /// </summary>
    public void Replace(ChantTimelineNode oldNode, ChantTimelineNode newNode)
    {
        ArgumentNullException.ThrowIfNull(oldNode);
        ArgumentNullException.ThrowIfNull(newNode);
        ValidateInList(oldNode);
        ValidateNotInList(newNode);

        newNode.List = this;
        newNode.Previous = oldNode.Previous;
        newNode.Next = oldNode.Next;

        if (oldNode.Previous != null)
            oldNode.Previous.Next = newNode;
        else
            Head = newNode;

        if (oldNode.Next != null)
            oldNode.Next.Previous = newNode;
        else
            Tail = newNode;

        oldNode.Previous = null;
        oldNode.Next = null;
        oldNode.List = null;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Swaps the positions of two adjacent nodes.
    /// </summary>
    public void SwapAdjacent(ChantTimelineNode first, ChantTimelineNode second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ValidateInList(first);
        ValidateInList(second);

        if (!ReferenceEquals(first.Next, second))
            throw new InvalidOperationException("Nodes must be adjacent (first.Next == second).");

        // Unlink second from its position
        var beforeFirst = first.Previous;
        var afterSecond = second.Next;

        // Swap the nodes
        second.Previous = beforeFirst;
        second.Next = first;
        first.Previous = second;
        first.Next = afterSecond;

        // Update external links
        if (beforeFirst != null)
        {
            beforeFirst.Next = second;
        }
        else
        {
            Head = second;
        }

        if (afterSecond != null)
        {
            afterSecond.Previous = first;
        }
        else
        {
            Tail = first;
        }

        NotifyStructureChanged();
    }

    /// <summary>
    /// Moves a node to a new position after the specified target.
    /// If target is null, moves to the beginning.
    /// </summary>
    public void MoveAfter(ChantTimelineNode node, ChantTimelineNode? target)
    {
        ArgumentNullException.ThrowIfNull(node);
        ValidateInList(node);

        if (target != null)
        {
            ValidateInList(target);
            if (ReferenceEquals(node, target) || ReferenceEquals(node.Previous, target))
                return; // Already in position
        }
        else if (node.IsHead)
        {
            return; // Already at the beginning
        }

        // Remove from current position (without triggering event)
        if (node.Previous != null)
            node.Previous.Next = node.Next;
        else
            Head = node.Next;

        if (node.Next != null)
            node.Next.Previous = node.Previous;
        else
            Tail = node.Previous;

        node.Previous = null;
        node.Next = null;

        // Insert at new position
        if (target == null)
        {
            // Move to head
            node.Next = Head;
            if (Head != null)
                Head.Previous = node;
            Head = node;
            if (Tail == null)
                Tail = node;
        }
        else
        {
            // Insert after target
            node.Previous = target;
            node.Next = target.Next;
            if (target.Next != null)
                target.Next.Previous = node;
            else
                Tail = node;
            target.Next = node;
        }

        NotifyStructureChanged();
    }

    /// <summary>
    /// Finds a node by its Id.
    /// </summary>
    public ChantTimelineNode? FindById(Guid id)
    {
        var current = Head;
        while (current != null)
        {
            if (current.Id == id)
                return current;
            current = current.Next;
        }
        return null;
    }

    /// <summary>
    /// Gets the node at the specified zero-based index.
    /// </summary>
    public ChantTimelineNode? GetAt(int index)
    {
        if (index < 0 || index >= Count)
            return null;

        var current = Head;
        for (int i = 0; i < index && current != null; i++)
        {
            current = current.Next;
        }
        return current;
    }

    /// <summary>
    /// Finds the node at a given cumulative duration offset from the start.
    /// Returns the node and the offset within that node.
    /// </summary>
    public (ChantTimelineNode? Node, double OffsetWithinNode) FindAtDuration(double durationOffset)
    {
        if (durationOffset < 0)
            return (null, 0);

        double accumulated = 0;
        var current = Head;

        while (current != null)
        {
            if (durationOffset < accumulated + current.Duration)
            {
                return (current, durationOffset - accumulated);
            }
            accumulated += current.Duration;
            current = current.Next;
        }

        // Beyond the end - return tail
        return (Tail, Tail?.Duration ?? 0);
    }

    /// <summary>
    /// Clears all nodes from the list.
    /// </summary>
    public void Clear()
    {
        var current = Head;
        while (current != null)
        {
            var next = current.Next;
            current.Previous = null;
            current.Next = null;
            current.List = null;
            current = next;
        }

        Head = null;
        Tail = null;
        Count = 0;
        NotifyStructureChanged();
    }

    /// <summary>
    /// Notifies subscribers that the structure has changed.
    /// Called internally by nodes when Duration changes.
    /// Bumps <see cref="Version"/> always; raises <see cref="StructureChanged"/>
    /// immediately unless notifications are suspended (then it is coalesced to a
    /// single raise when the outermost <see cref="SuspendNotifications"/> scope closes).
    /// </summary>
    internal void NotifyStructureChanged()
    {
        Version++;
        _pendingNotification = true;

        if (_suspendDepth > 0)
            return;

        Flush();
    }

    #region IEnumerable

    public IEnumerator<ChantTimelineNode> GetEnumerator()
    {
        var current = Head;
        while (current != null)
        {
            yield return current;
            current = current.Next;
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    #endregion

    #region Validation

    private void ValidateInList(ChantTimelineNode node)
    {
        if (!ReferenceEquals(node.List, this))
            throw new InvalidOperationException("Node does not belong to this list.");
    }

    private static void ValidateNotInList(ChantTimelineNode node)
    {
        if (node.List != null)
            throw new InvalidOperationException("Node already belongs to a list. Remove it first.");
    }

    #endregion
}
