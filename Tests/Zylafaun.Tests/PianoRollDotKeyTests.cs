using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The piano roll keypad's dot keys on a selected note or chord (D166 first
    /// amendment, 2026-10-30): the same dot key again takes the dots off; any other
    /// count is set, and the value and tuplet are kept.
    /// </summary>
    public class PianoRollDotKeyTests
    {
        [Fact]
        public void TheSameDotKeyAgain_TakesTheDotsOff_AnotherCountIsSet()
        {
            var dottedQuarter = new MetricLength(4, 1);
            var plain = PianoRollViewModel.ToggledDots(dottedQuarter, 1);
            Assert.Equal(4, plain.BaseNote);
            Assert.Equal(0, plain.Dots);

            Assert.Equal(1, PianoRollViewModel.ToggledDots(new MetricLength(4, 0), 1).Dots);
            Assert.Equal(2, PianoRollViewModel.ToggledDots(dottedQuarter, 2).Dots);
            Assert.Equal(0, PianoRollViewModel.ToggledDots(new MetricLength(8, 2), 2).Dots);
            Assert.Equal(1, PianoRollViewModel.ToggledDots(new MetricLength(8, 2), 1).Dots);
        }

        [Fact]
        public void TakingTheDotsOff_KeepsTheTuplet()
        {
            var dottedTripletEighth = new MetricLength(8, 1, 3, 2);
            var plain = PianoRollViewModel.ToggledDots(dottedTripletEighth, 1);
            Assert.Equal(0, plain.Dots);
            Assert.Equal(dottedTripletEighth.TupletDivisor, plain.TupletDivisor);
            Assert.Equal(dottedTripletEighth.TupletNotes, plain.TupletNotes);
        }
    }
}
