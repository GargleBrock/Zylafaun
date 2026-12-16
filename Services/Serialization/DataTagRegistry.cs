using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Serialization
{
    /// <summary>
    /// The CLOSED registry that writes a <see cref="DataTagSet"/> to a composition file and reads it
    /// back (ruling D137, 2026-08-10: closed registry chosen over an open one).
    ///
    /// <para>A DataTagSet maps a tag name to an OBJECT, not to a number or a string, so it cannot be
    /// serialized generically. This registry names every tag key the file format knows and, for each,
    /// the fixed set of values it may hold. Every registered value is one of the shared stateless
    /// singletons (<see cref="ReadingRole"/>, <see cref="ScoreVisibility"/>, <see cref="OverlapPolicy"/>),
    /// so a value is written as its identifier and read back as the very same instance — reference
    /// equality survives the round trip, which is what the load-bearing tags are compared by.</para>
    ///
    /// <para><b>Closed means refused, and refused OUT LOUD.</b> A tag key that is not registered, or a
    /// value that is not one of the registered instances, is not written; an identifier in a file that
    /// is not registered is not restored. Every one of those three cases writes one Inspector line
    /// naming the key, so a tag can never be dropped in silence. That is the property the closed
    /// registry was chosen for: adding a tag kind costs code here, and nothing is ever lost quietly.</para>
    ///
    /// <para>Widening is additive and safe in both directions: a new key or identifier added here is
    /// read by a later build and refused-with-a-line by an earlier one, and neither disturbs any other
    /// tag in the same set.</para>
    /// </summary>
    public static class DataTagRegistry
    {
        /// <summary>Inspector log category for every refusal this registry reports.</summary>
        private const string LogCategory = "Annotation";

        /// <summary>
        /// The registered keys, each with the value instances it may carry. Identifiers are part of the
        /// SAVED FORMAT — never rename one, only append.
        /// </summary>
        private static readonly Dictionary<string, IReadOnlyList<(string Id, object Value)>> _byKey =
            new(StringComparer.Ordinal)
            {
                [DataTagKeys.Role] =
                [
                    ("notation", ReadingRole.Notation),
                    ("structurally-expressive", ReadingRole.StructurallyExpressive),
                    ("meta", ReadingRole.Meta),
                ],
                [DataTagKeys.ScoreVisibility] =
                [
                    ("score-visible", ScoreVisibility.ScoreVisible),
                    ("meta", ScoreVisibility.Meta),
                ],
                [DataTagKeys.OverlapPolicy] =
                [
                    ("nestable", OverlapPolicy.Nestable),
                    ("overlapping", OverlapPolicy.Overlapping),
                    ("exclusive", OverlapPolicy.Exclusive),
                ],
            };

        /// <summary>The tag keys this build can store. Ordinal-comparison set.</summary>
        public static IReadOnlyCollection<string> RegisteredKeys => _byKey.Keys;

        /// <summary>
        /// The identifier for <paramref name="value"/> under <paramref name="key"/>, or null when the key
        /// is not registered or the value is not one of its registered instances. Silent — the callers
        /// below do the reporting, so a caller that is merely asking is not logged.
        /// </summary>
        public static string? IdFor(string key, object? value)
        {
            if (value is null || !_byKey.TryGetValue(key, out var entries))
                return null;

            foreach (var (id, registered) in entries)
                if (ReferenceEquals(registered, value))
                    return id;

            return null;
        }

        /// <summary>
        /// The value instance registered under <paramref name="key"/> for <paramref name="id"/>, or null
        /// when either is unregistered.
        /// </summary>
        public static object? ValueFor(string key, string? id)
        {
            if (id is null || !_byKey.TryGetValue(key, out var entries))
                return null;

            foreach (var (registered, value) in entries)
                if (string.Equals(registered, id, StringComparison.Ordinal))
                    return value;

            return null;
        }

        /// <summary>
        /// Converts a tag set to the key→identifier map the DTO stores, or null when nothing in it is
        /// storable (the overwhelmingly common case — most ChronLines carry no tags at all, and a null
        /// keeps the property out of the written JSON entirely).
        /// </summary>
        /// <param name="tags">The set to write.</param>
        /// <param name="context">
        /// What is being written, named in any refusal line — e.g. "ZyResponsorialSection @ 3840".
        /// </param>
        public static Dictionary<string, string>? ToDto(DataTagSet? tags, string context)
        {
            if (tags is null || tags.All.Count == 0)
                return null;

            Dictionary<string, string>? dto = null;

            foreach (var (key, value) in tags.All)
            {
                var id = IdFor(key, value);
                if (id is null)
                {
                    TraceLogger.LogInspectorEvent(
                        LogCategory,
                        $"Tag '{key}' on {context} is not in the closed registry and was not saved.");
                    continue;
                }

                dto ??= new Dictionary<string, string>(StringComparer.Ordinal);
                dto[key] = id;
            }

            return dto;
        }

        /// <summary>
        /// Restores the stored key→identifier map onto <paramref name="tags"/>, leaving any tag the
        /// host's own constructor already set in place when the file names no value for it. An
        /// unregistered key or identifier is refused with one Inspector line.
        /// </summary>
        /// <param name="tags">The set to fill — the host ChronLine's own, already constructed.</param>
        /// <param name="stored">The map read from the file; null or empty restores nothing.</param>
        /// <param name="context">What is being read, named in any refusal line.</param>
        public static void Restore(DataTagSet tags, IReadOnlyDictionary<string, string>? stored, string context)
        {
            if (tags is null) throw new ArgumentNullException(nameof(tags));
            if (stored is null || stored.Count == 0)
                return;

            foreach (var (key, id) in stored)
            {
                var value = ValueFor(key, id);
                if (value is null)
                {
                    TraceLogger.LogInspectorEvent(
                        LogCategory,
                        $"Tag '{key}' = '{id}' on {context} is not in the closed registry and was not restored.");
                    continue;
                }

                tags.Set(key, value);
            }
        }
    }
}
