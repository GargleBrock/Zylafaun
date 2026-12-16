using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;
using AtBarLineStyle = AlphaTab.Model.BarLineStyle;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D400 (2026-10-24): a page of the Notation tab that ends just before a new time or
    /// key signature closes with a courtesy bar carrying it; the bar must fit on the
    /// page's last line, else the page is cut one bar earlier.
    /// </summary>
    public class CourtesySignatureTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        // A measure reads its meter through its composition, so the bars are a composition's.
        // Its two voice channels are 1 and 2.
        private static readonly int[] Voices = { 1, 2 };

        private static List<Measure> Bars(params (int num, int den)[] meters)
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: meters.Length);
            for (int i = 0; i < meters.Length; i++)
            {
                var sig = new TimeSignature(meters[i].num, meters[i].den);
                if (!sig.Equals(new TimeSignature(4, 4)))
                    comp.ChangeMeter(i + 1, sig, throughNextChange: false);
                foreach (int ch in Voices)
                    comp.Measures[i].GetChannelBar(ch)!.AddEvent(new ZyNote(0UL, Q, 60 + ch * 7, 80, ch), comp);
            }
            return comp.Measures.ToList();
        }

        [Fact]
        public void NeedsCourtesy_OnATimeChange_OrAKeyChangeOnAnyChannel()
        {
            var bars = Bars((4, 4), (4, 4), (3, 4));
            var channels = Voices;
            Assert.False(CompositionToAlphaTab.NeedsCourtesy(bars[0], bars[1], channels, null));
            Assert.True(CompositionToAlphaTab.NeedsCourtesy(bars[1], bars[2], channels, null));

            // Channel 2 goes to two sharps at bar 2; channel 1 stays in C.
            StaffLetterMap Letters(int ch, Measure m) => ch == 2 && m.MeasureNumber >= 2
                ? StaffLetterMap.FromSignature(2) : StaffLetterMap.CMajor;
            Assert.True(CompositionToAlphaTab.NeedsCourtesy(bars[0], bars[1], channels, Letters));
            Assert.False(CompositionToAlphaTab.NeedsCourtesy(bars[0], bars[1], new[] { 1 }, Letters));

            // A key read in another mode with the same accidentals draws nothing new.
            StaffLetterMap Relative(int ch, Measure m) => m.MeasureNumber >= 2
                ? StaffLetterMap.FromSignature(0, isMinor: true) : StaffLetterMap.CMajor;
            Assert.False(CompositionToAlphaTab.NeedsCourtesy(bars[0], bars[1], channels, Relative));
        }

        [Fact]
        public void Build_WithCourtesy_AppendsAnEmptyBarWithTheNextSignatures_AndNoClosingBarLine()
        {
            var bars = Bars((4, 4), (4, 4), (3, 4));
            StaffLetterMap Letters(int ch, Measure m) => m.MeasureNumber >= 3
                ? StaffLetterMap.FromSignature(-3) : StaffLetterMap.CMajor;
            var map = new NotationBuildMap();

            var score = CompositionToAlphaTab.Build(bars.Take(2).ToList(), Voices, "", null, map, Letters, bars[2]);

            Assert.Equal(3, score.MasterBars.Count);
            Assert.Equal(3, score.MasterBars[2].TimeSignatureNumerator);
            Assert.Equal(4, score.MasterBars[2].TimeSignatureDenominator);
            foreach (var track in score.Tracks)
            {
                var staffBars = track.Staves[0].Bars;
                Assert.Equal(3, staffBars.Count);
                var courtesy = staffBars[2];
                Assert.Equal(-3, (int)courtesy.KeySignature);
                Assert.Equal(AtBarLineStyle.None, courtesy.BarLineRight);
                var beat = Assert.Single(courtesy.Voices[0].Beats);
                Assert.True(beat.IsEmpty);
                Assert.Empty(beat.Notes);
                Assert.Equal(0, (int)staffBars[1].KeySignature);
            }
            Assert.Equal(4, map.Count);   // only the real bars' notes are mapped
        }

        [Fact]
        public void Build_WithoutCourtesy_IsUnchanged()
        {
            var bars = Bars((4, 4), (4, 4));
            var score = CompositionToAlphaTab.Build(bars, Voices);
            Assert.Equal(2, score.MasterBars.Count);
            Assert.All(score.Tracks, t => Assert.Equal(2, t.Staves[0].Bars.Count));
        }

        [Fact]
        public void CourtesyFits_OnlyWhenTheBarSharesTheLastLine_AndTheLineFits()
        {
            // Two lines: bars 0-3, then bars 4-6 with the courtesy bar (index 7) beside bar 6.
            var fits = new[] { new ScoutedSystem(0, 3, 100), new ScoutedSystem(4, 7, 200) };
            Assert.True(NotationPageMap.CourtesyFits(fits, 7, 250));
            Assert.False(NotationPageMap.CourtesyFits(fits, 7, 150));   // the last line is below the page

            // The courtesy bar wrapped onto a line of its own.
            var wrapped = new[] { new ScoutedSystem(0, 3, 100), new ScoutedSystem(4, 6, 200), new ScoutedSystem(7, 7, 300) };
            Assert.False(NotationPageMap.CourtesyFits(wrapped, 7, 1000));

            // A page of one line is taken whole.
            var single = new[] { new ScoutedSystem(0, 2, 500) };
            Assert.True(NotationPageMap.CourtesyFits(single, 2, 100));
        }
    }
}
