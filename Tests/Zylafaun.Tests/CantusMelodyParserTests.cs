using System;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    public class CantusMelodyParserTests
    {
        [Fact]
        public void Parse_ExpandsMultiLetterChunks()
        {
            // Mode 1 (D-final): 'd' = volpiano index 3 = offset 0 from final.
            // CantusMelodyParser produces ABSOLUTE scale-degree offsets from the
            // modal final, not inter-note deltas.  For "1--cde--f" with mode 1:
            //   c=2, d=3, e=4, f=5  →  offsets: -1, 0, 1, 2
            var e = CantusMelodyParser.Parse("x", 1, "1--cde--f");
            Assert.Equal(4, e.RelativeSteps.Length);
            Assert.Equal(-1, e.RelativeSteps[0]);
            Assert.Equal(0, e.RelativeSteps[1]);
            Assert.Equal(1, e.RelativeSteps[2]);
            Assert.Equal(2, e.RelativeSteps[3]);
        }

        [Fact]
        public void Parse_IgnoresTrailingLabelText()
        {
            var raws = new[]
            {
                "d--cd--d---ff--d--d--5Mode:&nbsp;1Cantus",
                "d--cd--d---ff--d--d--Mode:&nbsp;1Cantus",
                "d--cd--d---ff--d--d--&nbsp;1Cantus",
            };

            foreach (var raw in raws)
            {
                var entry = CantusMelodyParser.Parse("test", 1, raw);

                // Ensure we didn't pick up extra letters from trailing labels/entities.
                Assert.DoesNotContain(entry.RelativeSteps, s => Math.Abs(s) > 7);
            }
        }

        [Fact]
        public void Parse_AllowsModeZero_AsUnknown()
        {
            var e = CantusMelodyParser.Parse("x", 0, "1--cde--f");
            Assert.Equal(0, e.Mode);
            Assert.Equal(4, e.RelativeSteps.Length);
        }

        [Fact]
        public void ModalPitchMapper_MapsDegreesByMode_NotChromaticSemitones()
        {
            var degrees = ImmutableArray.Create(0, 1, 2, 3, 4, 5, 6, 7);

            var dorian = ModalPitchMapper.DegreesToMidiPitches(1, degrees, finalMidiPitch: 62);     // D4
            var phrygian = ModalPitchMapper.DegreesToMidiPitches(3, degrees, finalMidiPitch: 62);  // D4

            Assert.Equal(62, dorian[0]);
            Assert.Equal(62, phrygian[0]);

            // First step differs: Dorian: +2 (whole step), Phrygian: +1 (half step)
            Assert.Equal(64, dorian[1]);
            Assert.Equal(63, phrygian[1]);

            // Octave at degree 7
            Assert.Equal(74, dorian[7]);
            Assert.Equal(74, phrygian[7]);
        }
    }
}
