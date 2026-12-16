using Xunit;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-196 (his request 2026-08-25, from the chant tab): the Chord at Cursor window
    /// names a lone note where a chord's name stands — letter, accidental, and the
    /// letter's octave, written with the chord names' own b and #.
    /// </summary>
    public class CursorChordSingleNoteTests
    {
        [Theory]
        [InlineData(60, 0, GrandStaffChordControl.SpelledAccidental.None, "C4")]
        [InlineData(58, 6, GrandStaffChordControl.SpelledAccidental.Flat, "Bb3")]
        [InlineData(66, 3, GrandStaffChordControl.SpelledAccidental.Sharp, "F#4")]
        [InlineData(59, 0, GrandStaffChordControl.SpelledAccidental.Flat, "Cb4")]   // the letter's octave
        [InlineData(72, 1, GrandStaffChordControl.SpelledAccidental.DoubleFlat, "D%5")]
        public void LoneNoteIsNamedByLetterAccidentalAndOctave(
            int midi, int letter, GrandStaffChordControl.SpelledAccidental accidental, string expected)
        {
            var note = new GrandStaffChordControl.SpelledChordNote(midi, letter, accidental);
            Assert.Equal(expected, CursorChordWindow.SingleNoteName(note));
        }
    }
}
