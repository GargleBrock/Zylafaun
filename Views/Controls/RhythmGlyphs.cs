using System;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The note and rest glyphs, their spoken names, and the nine accent-level colors that
    /// every rhythm surface in the program draws with. It was private to
    /// the Rhythm Studio's percussion-line control until 2026-08-22, when the Cellular Rhythms tab
    /// needed the same glyphs for its cell plates: ruling D213 point 7 says a cell is drawn
    /// the way the percussion line already draws notes, which means these characters, this
    /// font and these colors, and one copy of them rather than two.
    ///
    /// <para>The characters are the Unicode musical symbols block (U+1D15D onward for
    /// notes, U+1D13B onward for rests). On Windows they render in Segoe UI Symbol; use
    /// <see cref="GlyphFontFamily"/> so nothing has to remember that.</para>
    /// </summary>
    public static class RhythmGlyphs
    {
        /// <summary>The one font on Windows carrying the musical symbols block.</summary>
        public static FontFamily GlyphFontFamily { get; } = new FontFamily("Segoe UI Symbol");

        /// <summary>The nine accent-level colors, level 0 through level 8 (0 is unused for notes).</summary>
        public static Brush[] LevelBrushes { get; } =
        {
            Frozen("#FF000000"), Frozen("#FF7805AD"), Frozen("#FF007CCF"),
            Frozen("#FF02B59A"), Frozen("#FF02BA1B"), Frozen("#FFAAFF00"),
            Frozen("#FFF8FF1F"), Frozen("#FFFF6B21"), Frozen("#FFFF0A43")
        };

        /// <summary>The brush for an accent level, clamped into range.</summary>
        public static Brush BrushForLevel(int level) => LevelBrushes[Math.Clamp(level, 0, 8)];

        public static Brush Frozen(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(color)!;
            brush.Freeze();
            return brush;
        }

        public static string NoteGlyph(int denominator) => denominator switch
        {
            1 => "\U0001D15D",
            2 => "\U0001D15E",
            4 => "\U0001D15F",
            8 => "\U0001D160",
            16 => "\U0001D161",
            32 => "\U0001D162",
            64 => "\U0001D163",
            _ => "\U0001D164",
        };

        public static string RestGlyph(int denominator) => denominator switch
        {
            1 => "\U0001D13B",
            2 => "\U0001D13C",
            4 => "\U0001D13D",
            8 => "\U0001D13E",
            16 => "\U0001D13F",
            32 => "\U0001D140",
            64 => "\U0001D141",
            _ => "\U0001D142",
        };

        /// <summary>
        /// The dots drawn after a note or rest glyph, one full stop per dot. Standard
        /// notation writes them this way and the count is what tells a dotted value from
        /// a double-dotted one on the line.
        /// </summary>
        public static string DotMarks(int dots) => dots > 0 ? new string('.', dots) : string.Empty;

        /// <summary>The dot count in words, for a tooltip.</summary>
        public static string DotName(int dots) => dots switch
        {
            1 => " (dotted)",
            2 => " (double-dotted)",
            _ => string.Empty
        };

        public static string ValueName(int denominator) => denominator switch
        {
            1 => "Whole",
            2 => "Half",
            4 => "Quarter",
            8 => "Eighth",
            _ => $"{denominator}th"
        };
    }
}
