using System.Collections.Concurrent;

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Minimal authoritative registry for resolving resources by kind/id/version.
    /// </summary>
    public sealed class ResourceRegistry
    {
        private readonly ConcurrentDictionary<(ResourceKind Kind, string Id), SortedList<int, object>> _store =
            new();

        /// <summary>
        /// Raised after every <see cref="Register"/>. The registry is handed out
        /// whole by <c>Composition.Resources</c>, so callers write into it
        /// directly — the 12 Tone Row Studio saving a row into the composition,
        /// the Asset Explorer registering a meter — without passing through any
        /// Composition method. Without this event those writes would leave the
        /// composition's unsaved-changes flag untouched, and a local asset added
        /// in a studio is exactly the case that must set it (his statement
        /// 2026-08-30: the studios cannot save to disk, so the composition's own
        /// save is what stores a local asset).
        /// </summary>
        public event EventHandler? Changed;

        public void Register(ResourceKind kind, string id, int version, object payload)
        {
            var key = (kind, id);
            var versions = _store.GetOrAdd(key, _ => new SortedList<int, object>());
            versions[version] = payload;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public bool TryResolve(ResourceRef reference, out object? payload)
        {
            payload = null;
            var key = (reference.Kind, reference.Id);
            if (!_store.TryGetValue(key, out var versions) || versions.Count == 0)
                return false;

            if (reference.Version.HasValue)
            {
                return versions.TryGetValue(reference.Version.Value, out payload);
            }

            if (reference.FollowLatest)
            {
                int latestKey = versions.Keys[^1];
                payload = versions[latestKey];
                return true;
            }

            return false;
        }

        public IReadOnlyList<int> GetVersions(ResourceKind kind, string id)
        {
            var key = (kind, id);
            if (_store.TryGetValue(key, out var versions))
            {
                // Materialize to an array to satisfy IReadOnlyList<int>
                return versions.Keys.ToArray();
            }
            return Array.Empty<int>();
        }

        public IEnumerable<(ResourceKind Kind, string Id, int Version, object Payload)> EnumerateAll()
        {
            foreach (var entry in _store)
            {
                var key = entry.Key;
                var versions = entry.Value;
                foreach (var v in versions)
                {
                    yield return (key.Kind, key.Id, v.Key, v.Value);
                }
            }
        }
    }
}