using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Chords;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D381 (2026-10-19): reading a chord's pitches back as a standard triad or seventh
    /// chord, for the keypad's chord name and lit keys during Edit Chord.
    /// </summary>
    public class ChordRecognitionTests
    {
        [Fact]
        public void RootPositionMajorTriad()
        {
            var read = ChordRecognition.Recognize(new[] { 60, 64, 67 });
            Assert.NotNull(read);
            Assert.Equal(0, read!.RootPitchClass);
            Assert.Equal(0, read.Inversion);
            Assert.Equal("major triad", read.QualityName);
            Assert.Equal(new[] { TriadQuality.Major }, read.Presses);
            Assert.Equal("C major triad\nroot position (5/3)", ChordRecognition.DisplayName(read, null));
        }

        [Fact]
        public void FirstInversionMinorTriadWithDoubling()
        {
            // C E A C: A minor with C in the bass.
            var read = ChordRecognition.Recognize(new[] { 48, 52, 57, 60 });
            Assert.NotNull(read);
            Assert.Equal(9, read!.RootPitchClass);
            Assert.Equal(1, read.Inversion);
            Assert.Equal("minor triad", read.QualityName);
            Assert.Equal(57, read.RootMidiNoteNum);
        }

        [Fact]
        public void DominantSeventhThirdInversion()
        {
            // F G B D: G7 with the seventh in the bass.
            var read = ChordRecognition.Recognize(new[] { 53, 55, 59, 62 });
            Assert.NotNull(read);
            Assert.Equal(7, read!.RootPitchClass);
            Assert.Equal(3, read.Inversion);
            Assert.Equal("dominant seventh", read.QualityName);
            // Superposition: plus, then divide (C E G B♭ from C is plus, divide).
            Assert.Equal(new[] { TriadQuality.Major, TriadQuality.Diminished }, read.Presses);
        }

        [Fact]
        public void FlatRootIsSpelledByTheKey()
        {
            // E♭ G B♭ in E♭ major.
            var read = ChordRecognition.Recognize(new[] { 63, 67, 70 });
            Assert.NotNull(read);
            string name = ChordRecognition.DisplayName(read!, new KeySignature(3, "major"));
            Assert.StartsWith("E♭ major triad", name);
        }

        [Theory]
        [InlineData(new[] { 60, 62, 67 })]        // C D G: a second in the stack
        [InlineData(new[] { 60, 67 })]            // two pitch classes
        [InlineData(new[] { 60, 64, 67, 70, 74 })] // a ninth
        [InlineData(new[] { 60, 64, 67, 69 })]    // C E G A: an added sixth, read as A minor seventh
        public void NonStandardOrOtherReading(int[] pitches)
        {
            var read = ChordRecognition.Recognize(pitches);
            if (pitches.Length == 4 && pitches[3] == 69)
            {
                // C E G A is the pitch-class set of A minor seventh, in first inversion.
                Assert.NotNull(read);
                Assert.Equal("minor seventh", read!.QualityName);
                Assert.Equal(1, read.Inversion);
                return;
            }
            Assert.Null(read);
        }
    }
}
