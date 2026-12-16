using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Periodicity
{
    /// <summary>
    /// One attack of a rhythm: a duration (an integer count of lattice positions,
    /// ≥ 1 — what one position means in note values is the caller's mapping) and an
    /// accent value (≥ 0; 0 = unaccented). No pitch, no meter.
    /// </summary>
    public readonly record struct RhythmEvent(int Duration, int Accent)
    {
        public int Duration { get; init; } = Duration >= 1
            ? Duration
            : throw new ArgumentOutOfRangeException(nameof(Duration), "Every event duration must be ≥ 1 position.");

        public int Accent { get; init; } = Accent >= 0
            ? Accent
            : throw new ArgumentOutOfRangeException(nameof(Accent), "Accent must be ≥ 0 (0 = unaccented).");
    }

    /// <summary>
    /// An ordered sequence of <see cref="RhythmEvent"/>s — the value the transform
    /// pipeline passes along: each transform takes one of these and returns another.
    /// <see cref="IsCyclic"/> says whether the sequence is read as a repeating cycle
    /// (the last event's duration closes back onto the first) or as a one-way run.
    /// Immutable; <see cref="TotalDuration"/> is the sum of the event durations.
    /// </summary>
    public sealed class Rhythm
    {
        public Rhythm(IEnumerable<RhythmEvent> events, bool isCyclic, int leadInPositions = 0)
        {
            ArgumentNullException.ThrowIfNull(events);
            if (leadInPositions < 0)
                throw new ArgumentOutOfRangeException(nameof(leadInPositions), "The lead-in cannot be negative.");
            Events = events.ToArray();
            IsCyclic = isCyclic;
            LeadInPositions = leadInPositions;
        }

        public IReadOnlyList<RhythmEvent> Events { get; }

        public bool IsCyclic { get; }

        /// <summary>
        /// Silent lattice positions BEFORE the first attack: the rhythm starts this many
        /// positions after the grid start. 0 for every rhythm until a displace step
        /// (metric displacement, D224's leading-rest reading) raises it. Rendering,
        /// playback and the duration constraints all count it; the event list does not —
        /// an event is an attack, and silence at the front is nobody's attack.
        /// </summary>
        public int LeadInPositions { get; }

        public int TotalDuration => Events.Sum(e => e.Duration);

        /// <summary>The span the rhythm occupies: the lead-in plus every event duration.</summary>
        public int OccupiedSpan => LeadInPositions + TotalDuration;

        public static Rhythm Empty { get; } = new(Array.Empty<RhythmEvent>(), isCyclic: false);

        /// <summary>
        /// The seed resultant: an interference pattern read as a cyclic rhythm.
        /// Each onset becomes one event whose duration is the count of positions to
        /// the next onset and whose accent is that onset's coincidence count. The
        /// final event closes the cycle — its duration runs from the last onset to
        /// the end of the span and on to the first onset of the next repeat, so the
        /// durations always sum to <see cref="PeriodicityPattern.Span"/> (a phase
        /// offset before the first onset is carried by the final event, not lost).
        /// A pattern with no onsets yields <see cref="Empty"/>.
        /// </summary>
        public static Rhythm FromPeriodicityPattern(PeriodicityPattern pattern) =>
            FromPeriodicityPattern(pattern, accents: null);

        /// <summary>
        /// As <see cref="FromPeriodicityPattern(PeriodicityPattern)"/>, but with the
        /// accent of each event supplied by <paramref name="accents"/> (one value per
        /// onset, in onset order) instead of the coincidence count. Pass null to take
        /// the coincidence counts. The recipe layer uses this to offer accent sources
        /// other than coincidence depth — per-clock weight sums, or no accents at all.
        /// </summary>
        public static Rhythm FromPeriodicityPattern(PeriodicityPattern pattern, IReadOnlyList<int>? accents)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            if (accents != null && accents.Count != pattern.Onsets.Count)
                throw new ArgumentException(
                    "When accents are supplied there must be exactly one per onset.", nameof(accents));
            if (pattern.Onsets.Count == 0) return Empty;

            var events = new RhythmEvent[pattern.Onsets.Count];
            for (int i = 0; i < pattern.Onsets.Count; i++)
            {
                int duration = i + 1 < pattern.Onsets.Count
                    ? pattern.Onsets[i + 1] - pattern.Onsets[i]
                    : pattern.Span - pattern.Onsets[i] + pattern.Onsets[0];
                events[i] = new RhythmEvent(duration, accents?[i] ?? pattern.Coincidence[i]);
            }

            return new Rhythm(events, isCyclic: true);
        }
    }
}
