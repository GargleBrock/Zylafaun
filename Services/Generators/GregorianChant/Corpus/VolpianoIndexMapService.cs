using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Windows;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Default implementation of <see cref="IVolpianoIndexMapService"/>.
    /// Caches per-entry maps in a process-wide <see cref="ConcurrentDictionary{TKey, TValue}"/>
    /// keyed by <see cref="CantusAnnotatedMelodyEntry.MelodyId"/>.
    /// <para>
    /// For shared cache reuse across consumers, use the <see cref="Instance"/>
    /// singleton accessor rather than constructing your own.
    /// </para>
    /// </summary>
    public sealed class VolpianoIndexMapService : IVolpianoIndexMapService
    {
        /// <summary>
        /// Process-wide shared instance with a shared cache.
        /// </summary>
        public static VolpianoIndexMapService Instance { get; } = new VolpianoIndexMapService();

        private readonly ConcurrentDictionary<string, CachedMap> _cache
            = new(StringComparer.Ordinal);

        // Tracks MelodyIds we've already slapped the user about so the dialog
        // doesn't fire repeatedly during a centonization run.
        private readonly ConcurrentDictionary<string, byte> _reportedCollisions
            = new(StringComparer.Ordinal);

        private readonly record struct CachedMap(string Raw, ImmutableArray<VolpianoPitchCharSpan> Spans);

        public ImmutableArray<VolpianoPitchCharSpan> GetPitchToCharSpanMap(CantusAnnotatedMelodyEntry entry)
        {
            if (entry is null) throw new ArgumentNullException(nameof(entry));

            string raw = entry.Raw ?? string.Empty;

            // If MelodyId is missing for some reason, fall through to lazy build without caching.
            if (string.IsNullOrEmpty(entry.MelodyId))
                return CantusMelodyParser.PitchCharSpans(raw);

            var cached = _cache.GetOrAdd(
                entry.MelodyId,
                static (_, state) => new CachedMap(state.raw, CantusMelodyParser.PitchCharSpans(state.raw)),
                (raw, entry.MelodyId));

            // Collision check: same MelodyId, different Raw. Per the corpus contract
            // this should not happen, but if it does we slap the user with a dialog
            // (once per offending MelodyId) and recompute against the new Raw rather
            // than serve a stale map.
            if (!string.Equals(cached.Raw, raw, StringComparison.Ordinal))
            {
                ReportCacheCollision(entry.MelodyId, cached.Raw, raw);
                var fresh = new CachedMap(raw, CantusMelodyParser.PitchCharSpans(raw));
                _cache[entry.MelodyId] = fresh;
                return fresh.Spans;
            }

            return cached.Spans;
        }

        private void ReportCacheCollision(string melodyId, string cachedRaw, string incomingRaw)
        {
            // Slap once per MelodyId per process lifetime.
            if (!_reportedCollisions.TryAdd(melodyId, 0))
                return;

            string message =
                $"VolpianoIndexMapService cache collision for MelodyId '{melodyId}'.\n\n" +
                $"Two CantusAnnotatedMelodyEntry instances share the same MelodyId but have different Raw Volpiano strings.\n\n" +
                $"Cached Raw:\n{cachedRaw}\n\n" +
                $"Incoming Raw:\n{incomingRaw}\n\n" +
                $"This violates the corpus contract that MelodyId is canonical. The cache will be refreshed against the incoming Raw.";

            System.Diagnostics.Debug.WriteLine($"[VolpianoIndexMapService] CACHE COLLISION melodyId={melodyId}");

            // Marshal to UI thread; if no Application is running (e.g. tests), fall
            // through to Debug.WriteLine only.
            var app = Application.Current;
            if (app == null) return;

            void ShowDialog()
            {
                try
                {
                    MessageBoxLite.Show(message, "Volpiano index-map cache collision", app.MainWindow);
                }
                catch
                {
                    // Last-ditch: never let the slap itself crash the caller.
                }
            }

            if (app.Dispatcher.CheckAccess())
                ShowDialog();
            else
                app.Dispatcher.BeginInvoke((Action)ShowDialog);
        }

        public VolpianoCharRange Convert(CantusAnnotatedMelodyEntry entry, PitchIndexRange pitchRange)
        {
            if (!TryConvert(entry, pitchRange, out var result))
                throw new ArgumentOutOfRangeException(
                    nameof(pitchRange),
                    $"PitchIndexRange {pitchRange} is invalid or out of bounds for melody '{entry?.MelodyId}'.");

            return result;
        }

        public bool TryConvert(CantusAnnotatedMelodyEntry entry, PitchIndexRange pitchRange, out VolpianoCharRange charRange)
        {
            charRange = default;
            if (entry is null) return false;
            if (!pitchRange.IsValid) return false;

            var map = GetPitchToCharSpanMap(entry);
            string raw = entry.Raw ?? string.Empty;

            // Bounds check: EndIndex may equal map.Length (half-open), but cannot exceed it.
            if (pitchRange.EndIndex > map.Length) return false;

            // Empty range: collapse to a degenerate char range at the corresponding position.
            if (pitchRange.Length == 0)
            {
                int charPos = pitchRange.StartIndex < map.Length
                    ? map[pitchRange.StartIndex].CharStart
                    : raw.Length;
                charRange = new VolpianoCharRange(charPos, charPos);
                return true;
            }

            // Leading dashes are already folded into CharStart of the first pitch;
            // trailing dashes are excluded from CharEnd of the last pitch.
            int start = map[pitchRange.StartIndex].CharStart;
            int end = map[pitchRange.EndIndex - 1].CharEnd;

            charRange = new VolpianoCharRange(start, end);
            return true;
        }
    }
}
