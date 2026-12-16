using System;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D458 third amendment (2026-11-06, his "2 To the 13th it is"): a whole note is
    /// 2^13 × 3^4 × 5^2 × 7 × 11 × 13 × 17 × 19 × 23 chronons, so every tuplet to 23 divides
    /// it exactly; a file counted in the former whole note (1,961,990,553,600) is rescaled
    /// exactly; and the conversions that multiply a chronon count stay exact far into a
    /// long piece, because they multiply in 128 bits.
    /// </summary>
    public class ChrononWholeNoteTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Former = ChrononTime.FORMER_CHRONONS_PER_WHOLE_NOTE;

        [Fact]
        public void TheWholeNote_IsTheRuledProduct()
        {
            Assert.Equal(8192UL * 81 * 25 * 7 * 11 * 13 * 17 * 19 * 23, W);
            Assert.Equal(123_361_433_395_200UL, W);
        }

        [Fact]
        public void EveryTupletTo23_DividesAWholeNote_AndA128th()
        {
            for (ulong n = 2; n <= 23; n++)
            {
                Assert.Equal(0UL, W % n);
                Assert.Equal(0UL, ChrononTime.CHRONONS_PER_128TH_NOTE % n);
            }
        }

        [Fact]
        public void EveryAllowedWrittenValue_RescalesExactly_FromTheFormerWholeNote()
        {
            foreach (var metric in Duration.AllowedWrittenValues)
            {
                ulong today = metric.GetDurationInChronons();
                UInt128 product = (UInt128)today * Former;
                Assert.Equal(UInt128.Zero, product % W);
                ulong former = (ulong)(product / W);
                Assert.Equal(today, ChrononTime.RescaleFromWholeNote1961990553600(former));
            }
        }

        [Fact]
        public void AMidiTickAt480Or960_RescalesExactly()
        {
            foreach (ulong ppq in new ulong[] { 480, 960 })
            {
                ulong formerTick = Former / 4 / ppq;
                Assert.Equal(0UL, Former / 4 % ppq);
                Assert.Equal(W / 4 / ppq, ChrononTime.RescaleFromWholeNote1961990553600(formerTick));
                Assert.Equal(W / 4 / ppq * 7_777, ChrononTime.RescaleFromWholeNote1961990553600(formerTick * 7_777));
            }
        }

        [Fact]
        public void AFormerWholeBar_RescalesToAWholeBar_FarIntoAPiece()
        {
            Assert.Equal(W, ChrononTime.RescaleFromWholeNote1961990553600(Former));
            Assert.Equal(10_000 * W, ChrononTime.RescaleFromWholeNote1961990553600(10_000 * Former));
        }

        [Fact]
        public void TickConversions_StayExact_TenThousandWholeNotesIn()
        {
            // A chronon position times a PPQ passes 64 bits at about 300 whole notes; the
            // conversions multiply in 128 bits.
            ulong position = 10_000 * W;
            Assert.Equal(10_000L * 4 * 480, ChrononTime.ChrononToMidiTicks(position, 480));
            Assert.Equal(position, ChrononTime.MidiTicksToChronon(10_000L * 4 * 480, 480));
        }
    }
}
