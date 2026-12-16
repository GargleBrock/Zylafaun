using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// One inversion the keypad can ask for: how many notes the chord must have for the
    /// key to mean anything, which rotation it names, and the figured-bass figure the
    /// key's face shows.
    /// </summary>
    /// <param name="NoteCount">3 for a triad, 4 for a seventh chord.</param>
    /// <param name="Inversion">0 root position, 1 first inversion, and so on.</param>
    /// <param name="Name">What to call it when reporting.</param>
    /// <param name="FigureTop">The figure's upper numeral, e.g. "6".</param>
    /// <param name="FigureBottom">The figure's lower numeral, e.g. "4" — null for a
    /// one-numeral figure (the 6 chord, the 7 chord), which is drawn on one line.</param>
    public readonly record struct ChordInversionKey(
        int NoteCount, int Inversion, string Name, string FigureTop, string? FigureBottom);

    /// <summary>
    /// Where the inversions sit on the keypad — his instruction, 2026-08-15: "Place them in
    /// an orderly fashion on the number keys, starting with one" — and what their faces
    /// show, his amendment later the same day: "I want each inversion on a key," each key's
    /// face carrying the inversion's own FIGURED-BASS figure ("use as small a font as you
    /// need to get them to fit on the key"). Before the amendment the faces showed the bare
    /// digits 1–7, so asking for a 6 chord meant knowing that "2" is the key that makes one
    /// — he was typing a positional index instead of pressing a key that says what it does.
    ///
    /// <para>The order is the one in the table he sent: a triad's three positions first,
    /// then a seventh chord's four. Seven keys, and the number keys 8, 9 and 0 are left
    /// free. The FACE is the figure; the digit names below are only where the keys sit.</para>
    ///
    /// <list type="table">
    ///   <item><description>1 — triad, root position — face 5⁄3</description></item>
    ///   <item><description>2 — triad, first inversion — face 6</description></item>
    ///   <item><description>3 — triad, second inversion — face 6⁄4</description></item>
    ///   <item><description>4 — seventh chord, root position — face 7</description></item>
    ///   <item><description>5 — seventh chord, first inversion — face 6⁄5</description></item>
    ///   <item><description>6 — seventh chord, second inversion — face 4⁄3</description></item>
    ///   <item><description>7 — seventh chord, third inversion — face 4⁄2</description></item>
    /// </list>
    ///
    /// <para><b>A key that does not fit the chord in hand does nothing</b>, and says so
    /// rather than changing the chord into something else. Pressing 5 on a triad would be
    /// asking for a seventh chord's first inversion, and which seventh to add is not
    /// something an inversion key can answer — the quality keys decide that. This follows
    /// his limit: "we only will address the inversions for the standard triads and seventh
    /// chords", so a ninth or larger stack has no inversion key at all.</para>
    /// </summary>
    public static class ChordInversionKeys
    {
        private static readonly Dictionary<int, ChordInversionKey> ByNumberKey = new()
        {
            [1] = new ChordInversionKey(3, 0, "triad, root position (5–3)", "5", "3"),
            [2] = new ChordInversionKey(3, 1, "triad, first inversion (6)", "6", null),
            [3] = new ChordInversionKey(3, 2, "triad, second inversion (6–4)", "6", "4"),
            [4] = new ChordInversionKey(4, 0, "seventh chord, root position (7)", "7", null),
            [5] = new ChordInversionKey(4, 1, "seventh chord, first inversion (6–5)", "6", "5"),
            [6] = new ChordInversionKey(4, 2, "seventh chord, second inversion (4–3)", "4", "3"),
            [7] = new ChordInversionKey(4, 3, "seventh chord, third inversion (4–2)", "4", "2"),
        };

        /// <summary>The whole assignment, for anyone drawing or explaining the pad.</summary>
        public static IReadOnlyDictionary<int, ChordInversionKey> All =>
            new ReadOnlyDictionary<int, ChordInversionKey>(ByNumberKey);

        /// <summary>What number key <paramref name="numberKey"/> means, or null if none.</summary>
        public static ChordInversionKey? For(int numberKey)
            => ByNumberKey.TryGetValue(numberKey, out var entry) ? entry : null;

        /// <summary>
        /// The pitches of <paramref name="pitches"/> rearranged into the position named by
        /// <paramref name="numberKey"/>, or null when that key does not apply — with
        /// <paramref name="reason"/> saying why, in words fit to put on screen.
        /// </summary>
        public static IReadOnlyList<int>? TryInvert(
            IReadOnlyList<int> pitches, int numberKey, out string reason)
        {
            if (For(numberKey) is not { } wanted)
            {
                reason = $"The {numberKey} key carries no inversion.";
                return null;
            }

            int have = pitches?.Count ?? 0;
            if (have != wanted.NoteCount)
            {
                reason = have < 3
                    ? $"Build a chord first — {wanted.Name} needs {wanted.NoteCount} notes."
                    : $"This chord has {have} notes; {wanted.Name} needs {wanted.NoteCount}.";
                return null;
            }

            reason = wanted.Name;
            return ChordSuperposition.Invert(pitches!, wanted.Inversion);
        }
    }
}
