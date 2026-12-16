using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for the determinate root-ChronLine algorithm (RootChronLineDerivation): the root line
    /// interval in a meter-region is the LCM of the active bar lengths — a chronon that is a barline in
    /// every voice at once. Monometric music is the degenerate case (root line = barline); no meter is
    /// ever promoted to "master".
    /// </summary>
    public class RootChronLineDerivationTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        private static IReadOnlyList<(ulong, ulong)> Timeline(params (ulong Start, ulong BarLength)[] entries)
            => entries;

        // ─────────── exact bar arithmetic ───────────

        [Fact]
        public void BarLength_StandardSignatures_Exact()
        {
            Assert.Equal(4 * Q, RootChronLineDerivation.BarLengthChronons(new TimeSignature(4, 4)));
            Assert.Equal(3 * Q, RootChronLineDerivation.BarLengthChronons(new TimeSignature(3, 4)));
            Assert.Equal(7 * E, RootChronLineDerivation.BarLengthChronons(new TimeSignature(7, 8)));
            Assert.Equal(6 * E, RootChronLineDerivation.BarLengthChronons(new TimeSignature(6, 8)));
            Assert.Equal(5 * Q, RootChronLineDerivation.BarLengthChronons(new TimeSignature(5, 4)));
        }

        [Fact]
        public void BarLength_InvalidSignature_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => RootChronLineDerivation.BarLengthChronons(new TimeSignature(0, 4)));
            Assert.Throws<ArgumentOutOfRangeException>(() => RootChronLineDerivation.BarLengthChronons(new TimeSignature(4, 0)));
        }

        [Fact]
        public void GcdLcm_Basics()
        {
            Assert.Equal(4UL, RootChronLineDerivation.Gcd(12, 8));
            Assert.Equal(12UL, RootChronLineDerivation.Gcd(12, 0));
            Assert.Equal(24UL, RootChronLineDerivation.Lcm(12, 8));
            Assert.Equal(56UL, RootChronLineDerivation.Lcm(8, 7));
        }

        [Fact]
        public void Lcm_Overflow_ThrowsInsteadOfWrapping()
        {
            // Two large coprime values whose product exceeds ulong.MaxValue must throw, never wrap.
            Assert.Throws<OverflowException>(() => RootChronLineDerivation.Lcm(ulong.MaxValue - 1, ulong.MaxValue - 2));
        }

        // ─────────── synchronization interval (the worked examples) ───────────

        [Fact]
        public void SyncInterval_Monometric_IsTheBarLength()
        {
            Assert.Equal(4 * Q, RootChronLineDerivation.SyncIntervalChronons(new[] { new TimeSignature(4, 4) }));
        }

        [Fact]
        public void SyncInterval_ThreeFour_Against_FourFour_IsTwelveQuarters()
        {
            var interval = RootChronLineDerivation.SyncIntervalChronons(
                new[] { new TimeSignature(3, 4), new TimeSignature(4, 4) });
            Assert.Equal(12 * Q, interval);
        }

        [Fact]
        public void SyncInterval_FourFour_Against_SevenEight_IsFiftySixEighths()
        {
            var interval = RootChronLineDerivation.SyncIntervalChronons(
                new[] { new TimeSignature(4, 4), new TimeSignature(7, 8) });
            Assert.Equal(56 * E, interval); // 7 bars of 4/4 = 8 bars of 7/8 = 7 whole notes
            Assert.Equal(7 * W, interval);
        }

        [Fact]
        public void SyncInterval_DuplicateMeters_CollapseToOne()
        {
            var interval = RootChronLineDerivation.SyncIntervalChronons(
                new[] { new TimeSignature(4, 4), new TimeSignature(4, 4), new TimeSignature(4, 4) });
            Assert.Equal(4 * Q, interval);
        }

        // ─────────── region segmentation ───────────

        [Fact]
        public void SegmentRegions_MeterChange_SplitsAtTheChangeChronon()
        {
            // One voice: 4/4 for two bars, then 3/4.
            var regions = RootChronLineDerivation.SegmentRegions(
                new[] { Timeline((0, 4 * Q), (8 * Q, 3 * Q)) },
                endChronon: 14 * Q);

            Assert.Equal(2, regions.Count);
            Assert.Equal(0UL, regions[0].StartChronon);
            Assert.Equal(8 * Q, regions[0].EndChronon);
            Assert.Equal(new[] { 4 * Q }, regions[0].BarLengths);
            Assert.Equal(8 * Q, regions[1].StartChronon);
            Assert.Equal(14 * Q, regions[1].EndChronon);
            Assert.Equal(new[] { 3 * Q }, regions[1].BarLengths);
        }

        [Fact]
        public void SegmentRegions_TwoVoices_BoundaryAtEitherVoicesChange()
        {
            // Voice A stays in 4/4; voice B switches from 4/4 to 7/8 at chronon 16Q.
            var regions = RootChronLineDerivation.SegmentRegions(
                new[]
                {
                    Timeline((0, 4 * Q)),
                    Timeline((0, 4 * Q), (16 * Q, 7 * E))
                },
                endChronon: 44 * Q);

            Assert.Equal(2, regions.Count);
            Assert.Equal(new[] { 4 * Q }, regions[0].BarLengths);              // monometric span
            Assert.Equal(new[] { 7 * E, 8 * E }, regions[1].BarLengths);       // polymetric span, sorted
        }

        [Fact]
        public void SegmentRegions_UnsortedTimeline_Throws()
        {
            Assert.Throws<ArgumentException>(() => RootChronLineDerivation.SegmentRegions(
                new[] { Timeline((8 * Q, 3 * Q), (0, 4 * Q)) }, endChronon: 12 * Q));
        }

        // ─────────── root-line derivation ───────────

        [Fact]
        public void Derive_Monometric_RootLineOnEveryBarline()
        {
            // Four bars of 4/4: the degenerate case — root lines coincide with the barlines.
            var lines = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 4 * Q)) }, endChronon: 16 * Q, rootChannelIndex: 0);

            Assert.Equal(new ulong[] { 0, 4 * Q, 8 * Q, 12 * Q }, lines.Select(l => l.StartTime).ToArray());
            Assert.All(lines, l => Assert.Equal(4 * Q, l.SyncIntervalChronons));
        }

        [Fact]
        public void Derive_ThreeFour_Against_FourFour_LinesEveryTwelveQuarters()
        {
            var lines = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 3 * Q)), Timeline((0, 4 * Q)) },
                endChronon: 36 * Q, rootChannelIndex: 0);

            Assert.Equal(new[] { 0UL, 12 * Q, 24 * Q }, lines.Select(l => l.StartTime).ToArray());
        }

        [Fact]
        public void Derive_LcmExceedsRegion_OnlyRegionBoundariesRemain()
        {
            // 5/4 + 7/8 + 3/4 → LCM = 210 eighths; region is only 20 quarters (40 eighths) long.
            // No interior coincidence exists, so the region start is the only line — determinate, no fudging.
            var lines = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 5 * Q)), Timeline((0, 7 * E)), Timeline((0, 3 * Q)) },
                endChronon: 20 * Q, rootChannelIndex: 0);

            var single = Assert.Single(lines);
            Assert.Equal(0UL, single.StartTime);
            Assert.Equal(210 * E, single.SyncIntervalChronons);
        }

        [Fact]
        public void Derive_RegionBoundary_EmittedOnceAsNextRegionStart()
        {
            // Meter change at 8Q: the boundary line belongs to the second region's n = 0 — no duplicate.
            var lines = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 4 * Q), (8 * Q, 3 * Q)) },
                endChronon: 14 * Q, rootChannelIndex: 0);

            Assert.Equal(new[] { 0UL, 4 * Q, 8 * Q, 11 * Q }, lines.Select(l => l.StartTime).ToArray());
            Assert.Equal(lines.Count, lines.Select(l => l.StartTime).Distinct().Count());
        }

        [Fact]
        public void Derive_VoiceOrder_DoesNotMatter()
        {
            var forward = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 3 * Q)), Timeline((0, 4 * Q)), Timeline((0, 7 * E)) },
                endChronon: 200 * Q, rootChannelIndex: 0);
            var reversed = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 7 * E)), Timeline((0, 4 * Q)), Timeline((0, 3 * Q)) },
                endChronon: 200 * Q, rootChannelIndex: 0);

            Assert.Equal(forward.Select(l => l.StartTime), reversed.Select(l => l.StartTime));
            Assert.Equal(forward.Select(l => l.SyncIntervalChronons), reversed.Select(l => l.SyncIntervalChronons));
        }

        [Fact]
        public void Derive_Classification_DerivedMetaRootScoped()
        {
            var line = RootChronLineDerivation.DeriveRootLines(
                new[] { Timeline((0, 4 * Q)) }, endChronon: 4 * Q, rootChannelIndex: 3).Single();

            Assert.Equal(ChronOrigin.Derived, line.Origin);
            Assert.Equal(ChronLevel.Measure, line.Level);
            Assert.Equal(3, line.Channel);
            Assert.Equal(line.StartTime, line.AbsoluteStartTime);
            Assert.Same(ReadingRole.Meta, line.Role);
            Assert.False(line.Visibility!.IsScoreVisible);
            Assert.Equal(ScoreColor.MetaSkyBlue, line.Visibility.Color);
        }

        [Fact]
        public void Derive_FromMeasures_MonometricModel_LinesOnBarlines()
        {
            // Today's document shape: contiguous measures, meter read from Measure.Duration.
            // Two bars of 4/4 then two of 3/4.
            var measures = new List<Measure>();
            ulong t = 0;
            foreach (var duration in new[] { 4 * Q, 4 * Q, 3 * Q, 3 * Q })
            {
                var m = new Measure(measures.Count + 1, channelCount: 1) { StartTime = t, Duration = duration };
                measures.Add(m);
                t += duration;
            }

            var lines = RootChronLineDerivation.DeriveRootLines(measures, rootChannelIndex: 0);

            Assert.Equal(new[] { 0UL, 4 * Q, 8 * Q, 11 * Q }, lines.Select(l => l.StartTime).ToArray());
        }

        [Fact]
        public void Derive_FromEmptyMeasureList_ReturnsNoLines()
        {
            Assert.Empty(RootChronLineDerivation.DeriveRootLines(new List<Measure>(), rootChannelIndex: 0));
        }
    }
}
