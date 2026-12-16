using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Notation;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D398 (2026-10-24): the bar-signatures window's data — a key's spelling as sharps
    /// or flats, where they stand under each clef, and which signatures are new in a
    /// measure.
    /// </summary>
    public class BarSignaturesTests
    {
        [Theory]
        [InlineData(0, "Major", 0)]
        [InlineData(7, "Major", 1)]
        [InlineData(2, "Major", 2)]
        [InlineData(5, "Major", -1)]
        [InlineData(10, "Major", -2)]
        [InlineData(6, "Major", -6)]
        [InlineData(9, "Minor", 0)]
        [InlineData(4, "Minor", 1)]
        [InlineData(9, "HarmonicMinor", 0)]
        [InlineData(2, "Dorian", 0)]
        [InlineData(3, "Dorian", -5)]
        [InlineData(4, "Phrygian", 0)]
        [InlineData(4, "PhrygianDominant", 0)]
        [InlineData(5, "Lydian", 0)]
        [InlineData(7, "Mixolydian", 0)]
        [InlineData(11, "Locrian", 0)]
        [InlineData(11, "Lydian", 6)]
        [InlineData(10, "Locrian", -7)]
        [InlineData(1, "Locrian", 2)]
        public void Fifths_FromTonicAndMode(int tonic, string mode, int expected)
            => Assert.Equal(expected, KeySignatureSpelling.Fifths(new KeySignature(tonic, mode)));

        [Fact]
        public void StaffPositions_FollowTheClef()
        {
            Assert.Equal(new[] { 8, 5, 9 }, KeySignatureSpelling.StaffPositions(3, ClefType.TrebleG));
            Assert.Equal(new[] { 4, 7, 3, 6 }, KeySignatureSpelling.StaffPositions(-4, ClefType.TrebleG));
            Assert.Equal(new[] { 6, 3, 7, 4, 1, 5, 2 }, KeySignatureSpelling.StaffPositions(7, ClefType.BassF));
            Assert.Equal(new[] { 2, 5 }, KeySignatureSpelling.StaffPositions(-2, ClefType.BassF));
            Assert.Equal(new[] { 7, 4, 8 }, KeySignatureSpelling.StaffPositions(3, ClefType.AltoC));
            Assert.Equal(new[] { 2, 6, 3, 7 }, KeySignatureSpelling.StaffPositions(4, ClefType.TenorC));
            Assert.Equal(new[] { 5, 8, 4 }, KeySignatureSpelling.StaffPositions(-3, ClefType.TenorC));
            Assert.Equal(KeySignatureSpelling.StaffPositions(5, ClefType.TrebleG),
                KeySignatureSpelling.StaffPositions(5, ClefType.TrebleG_OctaveDown));
            Assert.Empty(KeySignatureSpelling.StaffPositions(0, ClefType.TrebleG));
            Assert.Empty(KeySignatureSpelling.StaffPositions(3, ClefType.Percussion));
        }

        [Fact]
        public void Build_FlagsTheSignaturesNewInEachMeasure()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var m = comp.Measures;

            // F major on the master channel from the start; D major on channel 1 from measure 2.
            comp.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(5, "Major")));
            MarkerPlacement.PlaceMarker(m, m[1].StartTime, new ZyKeySignature(new KeySignature(2, "Major")), 1);

            // Measure 3 in 3/4, measure 4 back in 4/4.
            string meterId = comp.RegisterMeter(new ZyMeter(new TimeSignature(3, 4)));
            Assert.True(comp.AssignMeterToMeasure(3, meterId));

            var bar1 = BarSignatures.Build(comp, m[0]);
            Assert.Equal(new[] { 1, 2 }, bar1.Select(l => l.ChannelIndex).ToArray());
            Assert.All(bar1, l =>
            {
                Assert.Equal(-1, l.KeyFifths);
                Assert.True(l.KeyIsNew);
                Assert.Equal(new TimeSignature(4, 4), l.Time);
                Assert.True(l.TimeIsNew);
            });

            var bar2 = BarSignatures.Build(comp, m[1]);
            Assert.Equal(2, bar2[0].KeyFifths);
            Assert.True(bar2[0].KeyIsNew);
            Assert.Equal(-1, bar2[1].KeyFifths);
            Assert.False(bar2[1].KeyIsNew);
            Assert.All(bar2, l => Assert.False(l.TimeIsNew));

            var bar3 = BarSignatures.Build(comp, m[2]);
            Assert.Equal(2, bar3[0].KeyFifths);
            Assert.False(bar3[0].KeyIsNew);
            Assert.All(bar3, l =>
            {
                Assert.Equal(new TimeSignature(3, 4), l.Time);
                Assert.True(l.TimeIsNew);
            });

            var bar4 = BarSignatures.Build(comp, m[3]);
            Assert.All(bar4, l =>
            {
                Assert.Equal(new TimeSignature(4, 4), l.Time);
                Assert.True(l.TimeIsNew);
            });
        }

        [Fact]
        public void Build_WithoutAKeyMarker_HasNoKey()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            var lanes = BarSignatures.Build(comp, comp.Measures[1]);
            var lane = Assert.Single(lanes);
            Assert.Null(lane.Key);
            Assert.Equal(0, lane.KeyFifths);
            Assert.False(lane.KeyIsNew);
            Assert.False(lane.TimeIsNew);
        }

        [Fact]
        public void Build_KeepsTheRequestedChannelOrder()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 1);
            var lanes = BarSignatures.Build(comp, comp.Measures[0], new[] { 3, 1, 99 });
            Assert.Equal(new[] { 3, 1 }, lanes.Select(l => l.ChannelIndex).ToArray());
        }

        [Fact]
        public void ResolveClef_MarkerThenMetadataThenDefault()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);
            var m = comp.Measures;
            MarkerPlacement.PlaceMarker(m, 0, new ZyClef(ClefType.BassF), 1);
            comp.GetChannelMetadata(2)!.Parameters["Clef"] = "Alto";

            var lanes = BarSignatures.Build(comp, m[1]);
            Assert.Equal(ClefType.BassF, lanes[0].Clef);
            Assert.Equal(ClefType.AltoC, lanes[1].Clef);
            // Nothing names the third channel's clef: since D552 the program chooses it by
            // common practice, and the default channel is named "Tenor" (the treble clef with
            // an 8 under it, as a tenor part is printed today).
            Assert.Equal(comp.GetChannelMetadata(lanes[2].ChannelIndex)!.Name == "Tenor"
                ? ClefType.TrebleG_OctaveDown : ClefType.TrebleG, lanes[2].Clef);
        }
    }
}
