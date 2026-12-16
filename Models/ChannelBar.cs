using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Models
{
    /// <summary>
    /// Abstract base class for all channel bar types.
    /// Represents a single bar/measure of events for a specific channel.
    /// Part of the hierarchical composition structure: Composition > Measure > ChannelBar > Events
    ///
    /// Storage (Tier 2, see Design, etc/TIER2_SINGLE_BAR_STRUCTURE_PLAN.md): ONE
    /// authoritative structure — a List kept in comparer order. Insert/remove are a
    /// binary search plus one contiguous move of references. Consumers read
    /// <see cref="Events"/> and re-render on the single coarse <see cref="EventsChanged"/>
    /// notification; there are no per-item collection notifications.
    /// </summary>
    public abstract class ChannelBar : INotifyPropertyChanged
    {
        #region Protected Fields

        protected string _barId;
        protected int _channelIndex;
        protected int _measureNumber;
        protected readonly List<ChannelEvent> _sortedEvents = new();
        protected IComparer<ChannelEvent> _eventComparer;

        protected bool _isMuted;
        protected bool _isSolo;

        private int _eventsChangedDeferDepth;
        private bool _eventsChangedPending;

        #endregion

        #region Public Properties

        /// <summary>
        /// Unique identifier for this channel bar
        /// </summary>
        public string BarId
        {
            get => _barId;
            set => SetProperty(ref _barId, value);
        }

        /// <summary>
        /// Fixed channel index assigned when the channel was created
        /// </summary>
        public int ChannelIndex
        {
            get => _channelIndex;
            protected set => SetProperty(ref _channelIndex, value);
        }

        /// <summary>
        /// Measure number this bar belongs to (1-based).
        /// While the bar is owned by a measure, the value is derived from that measure
        /// and can never go stale when measures are renumbered. The stored field serves
        /// only detached bars; the setter writes that fallback.
        /// </summary>
        public int MeasureNumber
        {
            get => OwningMeasure?.MeasureNumber ?? _measureNumber;
            set => SetProperty(ref _measureNumber, Math.Max(1, value));
        }

        /// <summary>
        /// The measure that currently contains this bar. Set by Measure.SetChannelBar /
        /// InitializeChannelBar. Parent identity is derived through this reference while
        /// it is set — see RULINGS.md A16.
        /// </summary>
        internal Measure? OwningMeasure { get; set; }

        /// <summary>
        /// The bar's events in time order (StartTime, then the comparer's tie-breaks).
        /// A zero-copy read view of the authoritative sorted list. This collection does
        /// NOT raise per-item change notifications — subscribe <see cref="EventsChanged"/>
        /// and re-read wholesale.
        /// </summary>
        public IReadOnlyList<ChannelEvent> Events => _sortedEvents;

        /// <summary>
        /// Raised once per completed mutating operation on this bar's events
        /// (add, remove, clear, bulk add, reposition). Batched operations raise it
        /// once at the end — see <see cref="DeferEventsChanged"/>.
        /// </summary>
        public event EventHandler? EventsChanged;

        /// <summary>
        /// Whether this channel bar is muted
        /// </summary>
        public bool IsMuted
        {
            get => _isMuted;
            set => SetProperty(ref _isMuted, value);
        }

        /// <summary>
        /// Whether this channel bar is soloed
        /// </summary>
        public bool IsSolo
        {
            get => _isSolo;
            set => SetProperty(ref _isSolo, value);
        }

        /// <summary>
        /// Number of events in this bar
        /// </summary>
        public int EventCount => _sortedEvents.Count;

        /// <summary>
        /// Gets the type of channel bar (Voice, Tempo, etc.)
        /// </summary>
        public abstract string ChannelBarType { get; }

        #endregion

        #region Constructors

        /// <summary>
        /// Protected constructor - only derived classes can instantiate
        /// </summary>
        protected ChannelBar(int channelIndex, int measureNumber)
        {
            _barId = Guid.NewGuid().ToString();
            _channelIndex = channelIndex;
            _measureNumber = measureNumber;
            _eventComparer = new ChannelEventComparer();
            _isMuted = false;
            _isSolo = false;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Adds an event to this channel bar — O(log n) search + one list insert.
        /// Derived classes can override to add type-specific validation
        /// </summary>
        public virtual void AddEvent(ChannelEvent channelEvent, Composition? composition = null)
        {
            EnsureStableEventId(channelEvent, composition);
            channelEvent.OwningBar = this;
            channelEvent.Channel = ChannelIndex;
            channelEvent.Composition = composition;
            InsertEventSorted(channelEvent);
        }

        /// <summary>
        /// Adds an event directly without triggering derived-class validation or
        /// temporal-exclusivity logic (ChannelBar_Voice.SubtractIncomingRangeFromExisting).
        /// Use this when importing pre-merged events that must not be truncated by overlap rules.
        /// </summary>
        public void AddEventDirect(ChannelEvent channelEvent)
        {
            EnsureStableEventId(channelEvent);
            channelEvent.OwningBar = this;
            channelEvent.Channel = ChannelIndex;
            InsertEventSorted(channelEvent);
        }

        /// <summary>
        /// Removes an event from this channel bar — O(log n) search + one list removal.
        /// </summary>
        public virtual bool RemoveEvent(ChannelEvent channelEvent)
        {
            int index = IndexOfEvent(channelEvent);
            if (index < 0)
                return false;

            _sortedEvents.RemoveAt(index);
            // Sync the detached event's fallback field to its last owned value
            // before releasing ownership, so its MeasureNumber stays readable.
            channelEvent.MeasureNumber = MeasureNumber;
            channelEvent.OwningBar = null;
            NotifyEventsChanged();
            return true;
        }

        /// <summary>
        /// Clears all events from this channel bar - O(n)
        /// </summary>
        public virtual void ClearEvents()
        {
            if (_sortedEvents.Count == 0)
                return;

            foreach (var evt in _sortedEvents)
            {
                evt.MeasureNumber = MeasureNumber;
                evt.OwningBar = null;
            }
            _sortedEvents.Clear();
            NotifyEventsChanged();
        }

        /// <summary>
        /// Gets events within a specific time range (start inclusive, end exclusive
        /// on StartTime) — O(log n) lower bound + one forward walk.
        /// </summary>
        public IEnumerable<ChannelEvent> GetEventsInRange(ulong startTime, ulong endTime)
        {
            int lo = 0, hi = _sortedEvents.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (_sortedEvents[mid].StartTime < startTime)
                    lo = mid + 1;
                else
                    hi = mid;
            }

            for (int i = lo; i < _sortedEvents.Count && _sortedEvents[i].StartTime < endTime; i++)
                yield return _sortedEvents[i];
        }

        /// <summary>
        /// Gets all events of a specific type
        /// </summary>
        public IEnumerable<T> GetEventsOfType<T>() where T : ChannelEvent
        {
            return _sortedEvents.OfType<T>();
        }

        /// <summary>
        /// Bulk add events: append everything, sort ONCE, notify ONCE.
        /// </summary>
        public virtual void AddEventsBulk(IEnumerable<ChannelEvent> events)
        {
            var present = new HashSet<long>(_sortedEvents.Count);
            foreach (var existing in _sortedEvents)
                present.Add(existing.SequenceId);

            bool added = false;
            foreach (var evt in events)
            {
                EnsureStableEventId(evt);
                evt.OwningBar = this;
                evt.Channel = ChannelIndex;
                if (present.Add(evt.SequenceId))
                {
                    _sortedEvents.Add(evt);
                    added = true;
                }
            }

            if (added)
            {
                _sortedEvents.Sort(_eventComparer);
                NotifyEventsChanged();
            }
        }

        /// <summary>
        /// Suppresses <see cref="EventsChanged"/> (and the companion property
        /// notifications) until the returned scope is disposed; if anything changed
        /// inside the scope, one notification fires at the end. Used by cascading
        /// operations (overlap subtraction, normalization, bulk import) so a single
        /// user action yields a single UI refresh.
        /// </summary>
        public IDisposable DeferEventsChanged() => new EventsChangedDeferral(this);

        /// <summary>
        /// Announces that an event ALREADY in this bar was changed in place, by a field that
        /// does not move it — a tie made or taken off (D431 second amendment, 2026-11-03) —
        /// so whatever watches the bar redraws, the notation tab among them. Adding and
        /// removing announce themselves; a change in place does not, and the notation tab
        /// then showed the tie only after some later edit happened to announce. Raises the
        /// same <see cref="EventsChanged"/>, deferred alike inside a
        /// <see cref="DeferEventsChanged"/> scope.
        /// </summary>
        public void AnnounceEventChangedInPlace() => NotifyEventsChanged();

        #endregion

        #region Internal Methods

        /// <summary>
        /// Re-seats <paramref name="channelEvent"/> at its correct sorted position
        /// after an in-place key change (StartTime). Called by the ChannelEvent
        /// StartTime setter while the event is owned; no-op if the event is not in
        /// this bar. This makes in-place time edits safe — under the previous
        /// SortedSet they silently corrupted the ordering.
        /// </summary>
        internal void RepositionEvent(ChannelEvent channelEvent)
        {
            // The key just changed, so the binary-search miss is EXPECTED here —
            // suppress the corruption log and locate by reference.
            int index = IndexOfEvent(channelEvent, logOnFallback: false);
            if (index < 0)
                return;

            _sortedEvents.RemoveAt(index);
            int newIndex = FindInsertionIndex(channelEvent);
            _sortedEvents.Insert(newIndex, channelEvent);
            if (newIndex != index)
                NotifyEventsChanged();
        }

        #endregion

        #region Protected Methods

        /// <summary>
        /// Inserts an already-owner-wired event at its sorted position. Returns false
        /// (and inserts nothing) when the same instance is already present.
        /// </summary>
        protected bool InsertEventSorted(ChannelEvent channelEvent)
        {
            int index = FindInsertionIndex(channelEvent);
            if (index < _sortedEvents.Count &&
                _eventComparer.Compare(_sortedEvents[index], channelEvent) == 0)
            {
                // Comparer 0 ⇔ same SequenceId ⇔ same instance: duplicate add.
                return false;
            }

            _sortedEvents.Insert(index, channelEvent);
            NotifyEventsChanged();
            return true;
        }

        /// <summary>
        /// Binary search for the sorted insertion position of <paramref name="newEvent"/>:
        /// the first index whose element does not sort before it (lower bound).
        /// </summary>
        protected int FindInsertionIndex(ChannelEvent newEvent)
        {
            int lo = 0, hi = _sortedEvents.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (_eventComparer.Compare(_sortedEvents[mid], newEvent) < 0)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        /// <summary>
        /// Index of the exact event instance, or -1. Binary search first (the comparer
        /// returns 0 only for the same instance); on a miss, a reference-equality scan —
        /// a fallback HIT there means the list order was corrupted by an in-place key
        /// mutation that bypassed RepositionEvent, so it is logged and self-healed.
        /// </summary>
        /// <summary>
        /// The place of this exact event in the bar's ordered events, or -1 — the halving
        /// search of <see cref="IndexOfEvent"/>. For an event's look-ahead and look-behind.
        /// </summary>
        internal int IndexOf(ChannelEvent channelEvent) => IndexOfEvent(channelEvent);

        protected int IndexOfEvent(ChannelEvent channelEvent, bool logOnFallback = true)
        {
            int lo = 0, hi = _sortedEvents.Count;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int cmp = _eventComparer.Compare(_sortedEvents[mid], channelEvent);
                if (cmp == 0) return mid;
                if (cmp < 0) lo = mid + 1;
                else hi = mid;
            }

            for (int i = 0; i < _sortedEvents.Count; i++)
            {
                if (ReferenceEquals(_sortedEvents[i], channelEvent))
                {
                    if (logOnFallback)
                    {
                        TraceLogger.LogInspectorEvent("ChannelBar",
                            $"Sorted order self-healed for event at chronon {channelEvent.StartTime} " +
                            $"(bar ch {ChannelIndex}, measure {MeasureNumber}): an in-place key change bypassed RepositionEvent.");
                    }
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Numbers an event entering this bar from the composition it goes into — the
        /// one passed, else this bar's own (D448 first amendment). A bar not yet in a
        /// composition numbers nothing; its events are numbered when first asked for
        /// their ID after the bar joins one.
        /// </summary>
        protected void EnsureStableEventId(ChannelEvent channelEvent, Composition? composition = null)
        {
            var target = composition ?? OwningMeasure?.Composition;
            if (target != null) channelEvent.TakeEventIdsFrom(target);
        }

        /// <summary>
        /// Raises the coarse change notification (EventsChanged + EventCount/Events
        /// property notifications), or marks it pending inside a DeferEventsChanged scope.
        /// </summary>
        protected void NotifyEventsChanged()
        {
            if (_eventsChangedDeferDepth > 0)
            {
                _eventsChangedPending = true;
                return;
            }

            OnPropertyChanged(nameof(EventCount));
            OnPropertyChanged(nameof(Events));
            EventsChanged?.Invoke(this, EventArgs.Empty);
        }

        private sealed class EventsChangedDeferral : IDisposable
        {
            private ChannelBar? _bar;

            public EventsChangedDeferral(ChannelBar bar)
            {
                _bar = bar;
                bar._eventsChangedDeferDepth++;
            }

            public void Dispose()
            {
                var bar = _bar;
                if (bar is null) return;
                _bar = null;

                if (--bar._eventsChangedDeferDepth == 0 && bar._eventsChangedPending)
                {
                    bar._eventsChangedPending = false;
                    bar.NotifyEventsChanged();
                }
            }
        }

        #endregion

        #region INotifyPropertyChanged Implementation

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion

        #region Overrides

        public override string ToString()
        {
            return $"{ChannelBarType} {ChannelIndex} - Measure {MeasureNumber}: {EventCount} events";
        }

        #endregion
    }

    /// <summary>
    /// Comparer defining the per-bar event order.
    /// </summary>
    internal class ChannelEventComparer : IComparer<ChannelEvent>
    {
        public int Compare(ChannelEvent? x, ChannelEvent? y)
        {
            if (x == null && y == null) return 0;
            if (x == null) return -1;
            if (y == null) return 1;

            // Sort by StartTime first
            int timeCompare = x.StartTime.CompareTo(y.StartTime);
            if (timeCompare != 0) return timeCompare;

            // Then by Channel
            int channelCompare = x.Channel.CompareTo(y.Channel);
            if (channelCompare != 0) return channelCompare;

            // Finally by SequenceId to ensure uniqueness. Deliberately NOT the EventId
            // string: an 8-byte compare instead of a 36-character ordinal compare, and
            // creation order is deterministic across runs where GUID order was random
            // (seed-reproducibility: tied events now always sort the same way).
            return x.SequenceId.CompareTo(y.SequenceId);
        }
    }
}
