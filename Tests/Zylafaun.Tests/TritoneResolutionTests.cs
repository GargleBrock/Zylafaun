using Xunit;
using Zylafaun.Services.Analysis.Harmony;

namespace Zylafaun.Tests
{
    /// <summary>ISS-240: the tritone's move into the next sonority, by his definitions of
    /// 2026-10-14. Sonorities are (pitch, part) pairs.</summary>
    public class TritoneResolutionTests
    {
        private const int E = 4, Bb = 10;

        [Fact]
        public void Bar7OfBeethovensFourthResolvesFully()
        {
            // E4 (two parts) Bb4 Db5 -> F4 (both) A4 C5, each part stepping.
            var cur = new[] { (64, 1), (64, 2), (70, 3), (73, 4) };
            var next = new[] { (65, 1), (65, 2), (69, 3), (72, 4) };
            var r = TritoneResolution.Classify(cur, next);
            Assert.Equal(TritoneResolutionKind.Full, r.Kind);
            Assert.Equal(E, r.LeadingTonePc);
        }

        [Fact]
        public void ArrivalsInOtherPartsArePartialTransferred()
        {
            // The violins' E leaps away; the flutes bring the F.
            var cur = new[] { (64, 1), (70, 2) };
            var next = new[] { (60, 1), (69, 2), (65, 3) };
            var r = TritoneResolution.Classify(cur, next);
            Assert.Equal(TritoneResolutionKind.PartialTransferred, r.Kind);
            Assert.Equal(E, r.LeadingTonePc);
        }

        [Fact]
        public void ContraryLeapsToAConsonanceArePartialWithoutALeadingTone()
        {
            // E4 down to C4, Bb4 up to C5: contrary, to an octave, no half-step rise.
            var cur = new[] { (64, 1), (70, 2) };
            var next = new[] { (60, 1), (72, 2) };
            var r = TritoneResolution.Classify(cur, next);
            Assert.Equal(TritoneResolutionKind.PartialContrary, r.Kind);
            Assert.Equal(-1, r.LeadingTonePc);
        }

        [Fact]
        public void ContraryMotionToAFourthDoesNotCount()
        {
            // E4 down to D4, Bb4 up to G5: a fourth (plus octaves) above D.
            var cur = new[] { (64, 1), (70, 2) };
            var next = new[] { (62, 1), (79, 2) };
            Assert.Equal(TritoneResolutionKind.Unresolved, TritoneResolution.Classify(cur, next).Kind);
        }

        [Fact]
        public void ObliqueMotionLeavesTheTritoneUnresolved()
        {
            // E rises to F but Bb holds.
            var cur = new[] { (64, 1), (70, 2) };
            var next = new[] { (65, 1), (70, 2) };
            Assert.Equal(TritoneResolutionKind.Unresolved, TritoneResolution.Classify(cur, next).Kind);
        }

        [Fact]
        public void NoTritoneIsNone()
        {
            var cur = new[] { (60, 1), (64, 2), (67, 3) };
            var next = new[] { (62, 1), (65, 2), (69, 3) };
            Assert.Equal(TritoneResolutionKind.None, TritoneResolution.Classify(cur, next).Kind);
        }

        [Fact]
        public void TheAugmentedFourthOpeningOutwardResolvesFully()
        {
            // Bb3 E4 -> A3 F4: the rising tone is E, the leading tone.
            var cur = new[] { (58, 1), (64, 2) };
            var next = new[] { (57, 1), (65, 2) };
            var r = TritoneResolution.Classify(cur, next);
            Assert.Equal(TritoneResolutionKind.Full, r.Kind);
            Assert.Equal(E, r.LeadingTonePc);
            Assert.NotEqual(Bb, r.LeadingTonePc);
        }
    }
}
