using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D382 first amendment (2026-10-19): the keypad's palettes and their letters —
    /// N Notes, R Rests/Artifacts, A Articulations (D431; A was the Artifacts page's
    /// until D380 first amendment removed it the same day, 2026-11-03), C Chords, M MIDI
    /// record — one table read by the keyboard and by the title bar's mode buttons.
    /// </summary>
    public class KeypadShortcutTests
    {
        [Theory]
        [InlineData(KeypadKey.FuncN, "N")]
        [InlineData(KeypadKey.FuncR, "R")]
        [InlineData(KeypadKey.FuncA, "A")]
        [InlineData(KeypadKey.FuncH, "C")]
        [InlineData(KeypadKey.FuncM, "M")]
        [InlineData(KeypadKey.FuncP, "P")]   // D555
        public void Every_palette_key_has_its_letter(KeypadKey key, string letter)
            => Assert.Equal(letter, KeypadShortcut.LetterOf(key));

        [Fact]
        public void A_key_that_is_not_a_palette_has_no_letter()
            => Assert.Equal(string.Empty, KeypadShortcut.LetterOf(KeypadKey.Num5));
    }
}
