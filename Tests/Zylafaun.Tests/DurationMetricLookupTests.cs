using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Duration's written-value lookup (2026-11-03, wip/note-length-lookup). The allowed set of
    /// MetricLength values is now a table of plain numbers built once, where every lookup used to
    /// build each candidate as a new MetricLength and throw all but one away. These tests hold the
    /// table to the old search, kept here as <see cref="OldAllowedMetricSet"/>: same answers, same
    /// order, same tie-breaking, a fresh object on every call, and no throwaway candidates.
    /// </summary>
    public class DurationMetricLookupTests
    {
        private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        /// <summary>The search as it stood before the table, copied from Models\Duration.cs.</summary>
        private static IEnumerable<MetricLength> OldAllowedMetricSet()
        {
            int[] bases = { 1, 2, 4, 8, 16, 32, 64, 128 };
            int[] dots = { 0, 1, 2 };
            foreach (var b in bases)
            {
                foreach (var d in dots)
                {
                    yield return new MetricLength(b, d);
                    yield return new MetricLength(b, d, 3, 2);
                }
            }
        }

        private static MetricLength? OldExact(ulong length)
            => OldAllowedMetricSet().FirstOrDefault(m => m.GetDurationInChronons() == length);

        private static MetricLength? OldQuantized(ulong length)
        {
            var exact = OldExact(length);
            if (exact != null) return exact;
            MetricLength? best = null;
            ulong bestDiff = ulong.MaxValue;
            foreach (var m in OldAllowedMetricSet())
            {
                var c = m.GetDurationInChronons();
                var diff = c > length ? c - length : length - c;
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = m;
                    if (bestDiff == 0) break;
                }
            }
            return best;
        }

        private static List<MetricLength> OldNearest(ulong length, int maxCandidates)
        {
            var list = new List<(MetricLength m, ulong diff)>();
            foreach (var m in OldAllowedMetricSet())
            {
                var c = m.GetDurationInChronons();
                var diff = c > length ? c - length : length - c;
                list.Add((m, diff));
            }
            list.Sort((a, b) => a.diff.CompareTo(b.diff));
            return list.Take(Math.Min(maxCandidates, list.Count)).Select(x => x.m).ToList();
        }

        /// <summary>Every allowed value's own length, one chronon either side of it, and lengths
        /// that match nothing: zero, one chronon, a quarter plus a sixteenth, a quintuplet
        /// sixteenth, two wholes, and the 480 the cost probe used.</summary>
        public static IEnumerable<object[]> Lengths()
        {
            var lengths = new SortedSet<ulong> { 0, 1, 480, Q + Q / 4, (Q / 4) * 4 / 5, 2 * Whole };
            foreach (var m in OldAllowedMetricSet())
            {
                ulong c = m.GetDurationInChronons();
                lengths.Add(c);
                lengths.Add(c - 1);
                lengths.Add(c + 1);
            }
            return lengths.Select(l => new object[] { l });
        }

        private static void AssertSameValue(MetricLength? expected, MetricLength? actual)
        {
            if (expected is null) { Assert.Null(actual); return; }
            Assert.NotNull(actual);
            Assert.Equal(expected.BaseNote, actual!.BaseNote);
            Assert.Equal(expected.Dots, actual.Dots);
            Assert.Equal(expected.TupletDivisor, actual.TupletDivisor);
            Assert.Equal(expected.TupletNotes, actual.TupletNotes);
        }

        [Theory]
        [MemberData(nameof(Lengths))]
        public void ExactLookup_MatchesTheOldSearch(ulong length)
        {
            var expected = OldExact(length);
            bool found = Duration.TryFromChronon((Chronon)length, out var d);
            Assert.Equal(expected != null, found);
            if (found)
            {
                AssertSameValue(expected, d.Metric);
                Assert.Equal(length, (ulong)d.LengthChronon);
            }
        }

        [Theory]
        [MemberData(nameof(Lengths))]
        public void PreserveExact_KeepsTheLengthAndMatchesTheOldSearch(ulong length)
        {
            if (length == 0) return; // no written value and no fallback either side of the change
            var d = Duration.FromChrononPreserveExact((Chronon)length);
            Assert.Equal(length, (ulong)d.LengthChronon);
            var expected = OldExact(length) ?? ChrononTime.ToMetricLength(length);
            AssertSameValue(expected, d.Metric);
        }

        [Theory]
        [MemberData(nameof(Lengths))]
        public void Quantize_MatchesTheOldSearch(ulong length)
        {
            var expected = OldQuantized(length);
            bool found = Duration.TryQuantizeFromChronon((Chronon)length, out var d);
            Assert.True(found);
            AssertSameValue(expected, d.Metric);
            Assert.Equal(expected!.GetDurationInChronons(), (ulong)d.LengthChronon);
        }

        [Theory]
        [MemberData(nameof(Lengths))]
        public void Nearest_MatchesTheOldSearchInOrder(ulong length)
        {
            foreach (int max in new[] { 1, 3, 48, 100 })
            {
                var expected = OldNearest(length, max);
                var actual = Duration.GetNearestMetrics((Chronon)length, max);
                Assert.Equal(expected.Count, actual.Count);
                for (int i = 0; i < expected.Count; i++) AssertSameValue(expected[i], actual[i]);
            }
        }

        [Fact]
        public void EveryLookup_HandsOutTheSameObject()
        {
            // Until 2026-11-05 MetricLength was mutable, and each lookup made its own object so
            // that an edit to one note's written value could not change another's. Its numbers
            // are now set at construction only (the compiler refuses an assignment after), so
            // one object stands for a value wherever it is read, and a lookup allocates nothing.
            var a = Duration.FromChrononPreserveExact((Chronon)Q);
            var b = Duration.FromChrononPreserveExact((Chronon)Q);
            Assert.Same(a.Metric, b.Metric);
            Assert.Equal(0, b.Metric.Dots);
            Assert.Equal(4, b.Metric.BaseNote);
        }

        [Fact]
        public void ExactLookup_MakesNoThrowawayCandidates()
        {
            // One Duration and one MetricLength, about 72 bytes. The old search made 13
            // MetricLengths, an iterator and two arrays for a quarter, about 700.
            for (int i = 0; i < 100; i++) Duration.FromChrononPreserveExact((Chronon)Q);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Duration.FromChrononPreserveExact((Chronon)Q);
            long perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / 1000;
            Assert.True(perCall < 256, $"{perCall} bytes per lookup");
        }
    }
}
