using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// Well-known <see cref="DataTagSet"/> keys for the load-bearing classifications. This is an OPEN set —
    /// any key may be used freely — but these particular tags drive behaviour, so their value types are
    /// known and fixed (the "reliable core"). See CONTEXT_META_MARKERS_DESIGN.md §3.
    /// </summary>
    public static class DataTagKeys
    {
        /// <summary>Value: <see cref="IReadingRole"/>. Drives per-mode consumption (composition reads notation).</summary>
        public const string Role = "role";

        /// <summary>Value: <see cref="IScoreVisibility"/>. Drives the MarkerLane triangle color.</summary>
        public const string ScoreVisibility = "score-visibility";

        /// <summary>Value: <see cref="OverlapPolicy"/>. Governs how two spans of a kind may coincide.</summary>
        public const string OverlapPolicy = "overlap-policy";
    }

    /// <summary>
    /// A general classification mechanism: a map from tag-name to an object value. The value is a full
    /// object (data + behaviour), never a bare scalar — so a "color-category" tag maps to a
    /// <see cref="IScoreVisibility"/> object that knows its meaning, not to the string "yellow".
    ///
    /// <para>Values may be <b>shared stateless singletons</b> (pure classifications — score-visibility,
    /// role, overlap policy — one instance referenced by all; cheap, serializes as an id) OR
    /// <b>per-instance owned</b> objects (instance-specific data; serializes by value). Both are supported.
    /// The set attaches to any host that wants open-ended, typed-on-retrieval metadata — markers,
    /// <see cref="ChronLine"/>s, notes, channels, tree nodes.</para>
    ///
    /// <para><b>Reliable core:</b> the map exposes values as <see cref="object"/>; consumers of load-bearing
    /// tags retrieve them through a known interface via <see cref="Get{T}"/>. Generalizes the existing
    /// <see cref="OverlapPolicy"/> pattern (a named aspect mapping to a shared, stateless, behavioural
    /// object) into an open set. See CONTEXT_META_MARKERS_DESIGN.md §3.</para>
    /// </summary>
    public sealed class DataTagSet
    {
        private readonly Dictionary<string, object> _tags = new(StringComparer.Ordinal);

        /// <summary>Attach (or replace) the object stored under <paramref name="key"/>.</summary>
        public void Set(string key, object value) => _tags[key] = value;

        /// <summary>True if a tag is present under <paramref name="key"/>.</summary>
        public bool Has(string key) => _tags.ContainsKey(key);

        /// <summary>Remove the tag under <paramref name="key"/>, if present. Returns whether one was removed.</summary>
        public bool Remove(string key) => _tags.Remove(key);

        /// <summary>
        /// Retrieve the tag under <paramref name="key"/> as <typeparamref name="T"/>, or null if absent or
        /// not that type. This is how a load-bearing tag is read through its known interface.
        /// </summary>
        public T? Get<T>(string key) where T : class
            => _tags.TryGetValue(key, out var v) ? v as T : null;

        /// <summary>Raw access to a tag value, or null if absent.</summary>
        public object? Get(string key) => _tags.TryGetValue(key, out var v) ? v : null;

        /// <summary>All tags, read-only.</summary>
        public IReadOnlyDictionary<string, object> All => _tags;
    }
}
