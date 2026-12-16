using System;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The letter a mode is shown by (D408, 2026-10-25): the initial of the mode's base
    /// name, with a subscript A for authentic or P for plagal, drawn where a staff would show
    /// its key signature, before the time signature. D Dorian and Hypodorian, P Phrygian and
    /// Hypophrygian, L Lydian and Hypolydian, M Mixolydian and Hypomixolydian — the eight
    /// Gregorian modes — and, for polyphony only, A Aeolian and Hypoaeolian, I Ionian and
    /// Hypoionian (D408 eighth amendment, 2026-12-11, his "yes, give them the letters A and I").
    /// Locrian belongs to a future facility for defining new modes (ISS-248) and takes no
    /// letter; Major and Minor are keys. The mode's letter is set in the Aboensis font (D408 first amendment,
    /// 2026-10-26), a fifteenth-century Swedish book hand shipped in Resources\Fonts. Since
    /// the second amendment (2026-10-27) the letter fills the staff; since the third
    /// amendment (2026-10-27) the subscript is set in a plain, easy-to-read font; since the
    /// tenth (2026-12-12) the whole mark, descender and subscript included, stands inside the
    /// staff (<see cref="MarkHeightStaffSpaces"/>).
    /// <para>
    /// D408 sixth amendment (2026-11-22, his words: "Combining the function of clef and mode
    /// was another mistake, the mode glyphs should be strictly used in place of key
    /// signatures, and they are placed on the standard staves [we] already have"): the
    /// letter stands only where the key signature stands, after the staff's own clef sign,
    /// which is drawn as it is. The letter carries no clef: the second amendment's G and F
    /// superscripts, the fourth amendment's reading of every staff as the treble clef with
    /// its octave number, and the fifth amendment's octave offset are withdrawn, and so is
    /// D414 twenty-third amendment's substitution of the C clefs under the letter.
    /// </para>
    /// </summary>
    public static class ChantModeLetter
    {
        /// <summary>The font family the mode's letter is drawn in, and the shipped file it comes from.</summary>
        public const string FontFamily = "Aboensis";
        public const string FontFileName = "Aboensis-Regular.otf";

        /// <summary>
        /// The font the subscript is drawn in (D408 third amendment): small, it must be easy
        /// to read, so it takes the system's plain sans-serif.
        /// </summary>
        public const string ScriptFontFamily = "Segoe UI";

        /// <summary>The capital height, in em, of both fonts (Aboensis-Regular 1.0 and Segoe UI).</summary>
        public const double CapHeightEm = 0.7;

        /// <summary>
        /// The room the whole mark is drawn in, in staff spaces, centred on the staff (D408
        /// tenth amendment, 2026-12-12, his "Make the modal key signatures small enough to fit
        /// within the staff"): a tenth of a space is left inside the top line and inside the
        /// bottom line. Until then the letter's capital height filled the staff (second
        /// amendment), and the Aboensis capitals' long descenders (P, M and I reach half an em
        /// and more below their baseline) and the subscript hung below the bottom line.
        /// </summary>
        public const double MarkHeightStaffSpaces = 3.8;

        /// <summary>The subscript's size in staff spaces (its em).</summary>
        public const double SubscriptSizeStaffSpaces = 1.75;

        // Each letter's ink above and below its baseline, in em, read from Aboensis-Regular.otf
        // 1.0 (the black box of the glyph).
        private static (double Above, double Below) InkEm(string letter) => letter switch
        {
            "D" => (0.824, 0.127),
            "P" => (0.540, 0.572),
            "L" => (0.796, 0.071),
            "M" => (0.472, 0.566),
            "A" => (0.704, 0.128),
            "I" => (0.729, 0.325),
            _ => (CapHeightEm, 0.0)
        };

        /// <summary>
        /// The letter's size in staff spaces (the font's em): the size at which its whole ink,
        /// from its highest stroke to the foot of its descender, is
        /// <see cref="MarkHeightStaffSpaces"/> tall. Each letter has its own, since a piece
        /// shows one mode on all its staves.
        /// </summary>
        public static double LetterSizeStaffSpaces(string letter)
        {
            var (above, below) = InkEm(letter);
            return MarkHeightStaffSpaces / (above + below);
        }

        /// <summary>How far the letter's baseline stands above the bottom staff line, in staff
        /// spaces: its descender's depth and the tenth of a space left inside the line.</summary>
        public static double LetterBaselineAboveBottomLineStaffSpaces(string letter)
            => (4.0 - MarkHeightStaffSpaces) / 2 + InkEm(letter).Below * LetterSizeStaffSpaces(letter);

        /// <summary>How far the subscript's baseline stands above the bottom staff line, in
        /// staff spaces: the subscript stands inside the staff, on the letter's lower right.</summary>
        public const double SubscriptBaselineAboveBottomLineStaffSpaces = (4.0 - MarkHeightStaffSpaces) / 2;

        /// <summary>The mark a mode's signature draws: its letter and the subscript A or P.</summary>
        public static ChantModeMark For(LetteredModeSignature mode)
            => new(LetterOf(mode.BaseName)!, mode.Ambitus == ModeAmbitus.Plagal ? "P" : "A");

        /// <summary>The initial of a lettered mode's base name; null for any other mode name.</summary>
        public static string? LetterOf(string? mode) => mode switch
        {
            "Dorian" => "D",
            "Phrygian" => "P",
            "Lydian" => "L",
            "Mixolydian" => "M",
            "Aeolian" => "A",
            "Ionian" => "I",
            _ => null
        };

        // The mode letters' advance widths in em, and the left overhang of a letter whose
        // stroke runs left of its origin (M's swash), read from Aboensis-Regular.otf 1.0.
        private static double LetterAdvanceEm(char c) => c switch
        {
            'D' => 0.896,
            'P' => 0.709,
            'L' => 0.661,
            'M' => 0.935,
            'A' => 0.661,
            'I' => 0.614,
            _ => 0.9
        };

        // The subscript's characters' advance widths in em, read from Segoe UI.
        private static double ScriptAdvanceEm(char c) => c switch
        {
            'A' => 0.645,
            'P' => 0.560,
            _ => 0.7
        };

        private static double AdvanceEm(string text, Func<char, double> advance)
        {
            double sum = 0;
            foreach (char c in text) sum += advance(c);
            return sum;
        }

        /// <summary>How far a letter's stroke runs left of its origin, in em (M's swash 0.3).</summary>
        public static double LeftOverhangEm(string glyph) => glyph == "M" ? 0.300 : 0.0;

        /// <summary>The width the mark needs on the staff, in staff spaces: the letter with its
        /// overhang, then the subscript.</summary>
        public static double WidthStaffSpaces(ChantModeMark mark)
            => (LeftOverhangEm(mark.Letter) + AdvanceEm(mark.Letter, LetterAdvanceEm)) * LetterSizeStaffSpaces(mark.Letter)
               + AdvanceEm(mark.Subscript, ScriptAdvanceEm) * SubscriptSizeStaffSpaces;

        /// <summary>The width the placeholder signature must give the mark: all of it, since
        /// the clef sign keeps its own room (D408 sixth amendment).</summary>
        public static double PlaceholderWidthStaffSpaces(ChantModeMark mark) => WidthStaffSpaces(mark);
    }

    /// <summary>
    /// A mode's mark: the letter of its base name and the subscript A or P, drawn in
    /// the key signature's place after the staff's own clef (D408 sixth amendment; the
    /// superscript naming the clef is withdrawn).
    /// </summary>
    public sealed record ChantModeMark(string Letter, string Subscript);
}
