using System.Collections.Immutable;

namespace Zylafaun.Models.Collections
{
    /// <summary>
    /// Dual immutable collection storing both an ImmutableHashSet (for O(1) contains)
    /// and an ImmutableArray (for fast indexed/enumeration access).
    /// Writes acquire a short lock and update both representations. Readers are lock-free.
    /// Optimized for rare mutations and frequent lookups/enumeration.
    /// </summary>
    public sealed class DualImmutableCollection<T>
    {
        private sealed class Snapshot
        {
            public readonly ImmutableHashSet<T> Set;
            public readonly ImmutableArray<T> Array;
            public Snapshot(ImmutableHashSet<T> set, ImmutableArray<T> array)
            {
                Set = set;
                Array = array;
            }
        }

        private Snapshot _snapshot;
        private readonly object _sync = new();
        private readonly IEqualityComparer<T>? _comparer;

        public DualImmutableCollection(IEqualityComparer<T>? comparer = null)
        {
            _comparer = comparer;
            var set = comparer is null ? ImmutableHashSet<T>.Empty : ImmutableHashSet.Create<T>(comparer);
            var array = ImmutableArray<T>.Empty;
            _snapshot = new Snapshot(set, array);
        }

        /// <summary>
        /// Create a collection seeded from an initial sequence. Duplicates are removed (set semantics); order is not preserved.
        /// </summary>
        public DualImmutableCollection(IEnumerable<T> items, IEqualityComparer<T>? comparer = null)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            _comparer = comparer;
            var set = _comparer is null ? ImmutableHashSet.CreateRange(items) : ImmutableHashSet.CreateRange(_comparer, items);
            var array = ImmutableArray.CreateRange(set);
            _snapshot = new Snapshot(set, array);
        }

        public int Count => Volatile.Read(ref _snapshot).Array.Length;

        public bool Contains(T item) => Volatile.Read(ref _snapshot).Set.Contains(item);

        public ImmutableArray<T> AsArray() => Volatile.Read(ref _snapshot).Array;

        public ImmutableHashSet<T> AsSet() => Volatile.Read(ref _snapshot).Set;

        /// <summary>
        /// Adds the item if not present. Returns true when the collection changed.
        /// </summary>
        public bool Add(T item)
        {
            lock (_sync)
            {
                var current = _snapshot;
                var newSet = current.Set.Add(item);
                if (ReferenceEquals(newSet, current.Set)) return false; // no change

                var newArray = current.Array.Add(item);
                Volatile.Write(ref _snapshot, new Snapshot(newSet, newArray));
                return true;
            }
        }

        /// <summary>
        /// Removes the item if present. Returns true when the collection changed.
        /// </summary>
        public bool Remove(T item)
        {
            lock (_sync)
            {
                var current = _snapshot;
                var newSet = current.Set.Remove(item);
                if (ReferenceEquals(newSet, current.Set)) return false; // no change

                var newArray = current.Array.Remove(item);
                Volatile.Write(ref _snapshot, new Snapshot(newSet, newArray));
                return true;
            }
        }

        /// <summary>
        /// Replace all items with the provided sequence. Internally deduplicates via the set.
        /// </summary>
        public void ReplaceAll(IEnumerable<T> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            lock (_sync)
            {
                var newSet = _comparer is null ? ImmutableHashSet.CreateRange(items) : ImmutableHashSet.CreateRange(_comparer, items);
                var newArray = ImmutableArray.CreateRange(newSet);
                Volatile.Write(ref _snapshot, new Snapshot(newSet, newArray));
            }
        }

        /// <summary>
        /// Clears the collection.
        /// </summary>
        public void Clear()
        {
            lock (_sync)
            {
                var emptySet = _comparer is null ? ImmutableHashSet<T>.Empty : ImmutableHashSet.Create<T>(_comparer);
                Volatile.Write(ref _snapshot, new Snapshot(emptySet, ImmutableArray<T>.Empty));
            }
        }
    }
}


