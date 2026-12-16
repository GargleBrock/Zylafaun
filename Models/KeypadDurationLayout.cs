namespace Zylafaun.Models
{
    /// <summary>
    /// The one arrangement of duration values on the keypad, the glyph each is drawn
    /// with, and the articulation marks that share the keypad's remaining keys.
    /// Ruling D115 (2026-08-08), extended the same day to the Rhythm Studio
    /// on his word: "the rhythm studio keypad should share the same layout with the
    /// exception that undefined regions or artifacts are not an option."
    ///
    /// The shorter the value, the further down and to the right:
    ///
    ///     1 whole   2 half        3 sixty-fourth
    ///     4 quarter 5 tuplet      6 thirty-second
    ///     8 eighth  9 sixteenth
    ///
    /// It lives here, in the model, rather than in either keypad's own code because
    /// BOTH keypads draw it — the piano roll's and the Rhythm Studio's. Each had its
    /// own copy of the glyph table until this file; two copies of one layout is a
    /// layout that will drift the first time only one of them is edited.
    ///
    /// What differs between the two hosts is which PALETTES they offer and what a key
    /// does when pressed, not where the values sit. The piano roll offers Notes,
    /// Rests/Artifacts, Articulations, Chords and MIDI; the Rhythm Studio offers
    /// Notes and Rests only — artifacts are not a thing it writes.
    /// </summary>
    public static class KeypadDurationLayout
    {
        /// <summary>One key of the layout: where it sits, what is drawn on it, what it means.</summary>
        public readonly record struct DurationKey(KeypadKey Key, string Glyph, int BaseNote);

        /// <summary>
        /// How an articulation mark is put on its key.
        ///
        /// <see cref="ArticulationShape.FontGlyph"/> uses the Unicode character in
        /// <see cref="ArticulationKey.Glyph"/>. That is right for the two he approved —
        /// tenuto and fermata — and wrong for the other four: the font draws those in
        /// the BELOW-the-note orientation, so they came out upside down, and being
        /// zero-width combining marks they could be neither enlarged nor centred
        /// without vanishing (his report, 2026-08-08: "rendered too small, upside down
        /// and they are not centered. The tenuto and fermata are correct. Leave them as
        /// is.")
        ///
        /// The other four are DRAWN, as shapes, which is what buys the size, the
        /// orientation and the centring the font would not give.
        /// </summary>
        public enum ArticulationShape
        {
            FontGlyph,
            Staccato,
            Staccatissimo,
            MarcatoStaccato,
            MezzoStaccato,
        }

        /// <summary>One articulation key: where it sits, how it is drawn, what it is called.</summary>
        public readonly record struct ArticulationKey(
            KeypadKey Key, string Glyph, string Name, ArticulationShape Shape);

        /// <summary>
        /// The fermata, the one mark that stays on the piano roll's Notes page (D431). It is
        /// declared before <see cref="Articulations"/>, which lists it, because static fields
        /// are set in the order they are written.
        /// </summary>
        public static readonly ArticulationKey Fermata =
            new(KeypadKey.Enter, "\U0001D110", "Fermata", ArticulationShape.FontGlyph);

        /// <summary>
        /// The articulation marks, on the keys he named (2026-08-08): "Fermata; Enter
        /// key. Staccato; 7 key (home key). Staccatissimo; clear or lock key.
        /// Marcato Staccato; the Divide (/) Key."
        ///
        /// Standard notation marks from Unicode Musical Symbols. They are COMBINING
        /// characters, so they draw as the mark alone with no note head under them —
        /// which is what is wanted on a key that means the articulation, not a note.
        /// They render correctly bare; composed onto a space they come out as
        /// missing-character boxes, so never write one after a space.
        ///
        /// His first list gave the plus key to both Tenuto and Mezzo-Staccato; asked
        /// which, he settled it (2026-08-08): "Tenuto goes on the + key. Mezzo Staccato
        /// goes on the * Key." Mezzo-staccato is the loure, U+1D182 — the tenuto line
        /// with the staccato dot, which is what that articulation is.
        ///
        /// The piano roll shows them on two pages since D431 (2026-11-03): the fermata on
        /// the Notes page, the rest on the Articulations page — "Except for the
        /// fermata, leave that one on the notes page." Their keys did not change.
        /// </summary>
        public static readonly ArticulationKey[] Articulations =
        {
            // Approved as they stand — leave these two alone.
            new(KeypadKey.Add,      "\U0001D17D", "Tenuto",           ArticulationShape.FontGlyph),
            Fermata,
            // Drawn, not typed.
            new(KeypadKey.Num7,     "\U0001D17C", "Staccato",         ArticulationShape.Staccato),
            new(KeypadKey.NumLock,  "\U0001D17E", "Staccatissimo",    ArticulationShape.Staccatissimo),
            new(KeypadKey.Divide,   "\U0001D180", "Marcato staccato", ArticulationShape.MarcatoStaccato),
            new(KeypadKey.Multiply, "\U0001D182", "Mezzo-staccato",   ArticulationShape.MezzoStaccato),
        };

        /// <summary>
        /// One tie key: where it sits, the SVG file it is drawn from, what it is called, and
        /// which side of the selected note it ties — <see cref="TieFlags.Left"/> to the note
        /// just before it, <see cref="TieFlags.Right"/> to the note just after (D431 second
        /// amendment).
        /// </summary>
        public readonly record struct TieKey(KeypadKey Key, string GlyphFile, string Name, TieFlags Side);

        /// <summary>
        /// The tie keys of the piano roll's Notes page, on two of the keys D431 emptied
        /// there, drawn from his own files (D431 first amendment, 2026-11-03): "On the
        /// keypad 7 key place the glyph TieRight.svg on it. On the keypad Num Lock key
        /// place the glyph TieLeft.svg on it." TieRight draws a note whose tie runs on to
        /// the right, TieLeft one whose tie comes in from the left; the names are read
        /// from the drawings. What they do is his second amendment: TieLeft ties the
        /// selected note to the same-pitch note just before it, TieRight to the one just
        /// after it.
        /// </summary>
        public static readonly TieKey[] Ties =
        {
            new(KeypadKey.Num7,    "Resources/Btn pngs/TieRight.svg", "Tie to the following note",   TieFlags.Right),
            new(KeypadKey.NumLock, "Resources/Btn pngs/TieLeft.svg",  "Tie from the preceding note", TieFlags.Left),
        };

        /// <summary>Note heads, in Unicode Musical Symbols.</summary>
        public static readonly DurationKey[] Notes =
        {
            new(KeypadKey.Num1, "\U0001D15D", 1),    // whole
            new(KeypadKey.Num2, "\U0001D15E", 2),    // half
            new(KeypadKey.Num4, "♩",     4),    // quarter
            new(KeypadKey.Num8, "♪",     8),    // eighth
            new(KeypadKey.Num9, "\U0001D161", 16),   // sixteenth
            new(KeypadKey.Num6, "\U0001D162", 32),   // thirty-second
            new(KeypadKey.Num3, "\U0001D163", 64),   // sixty-fourth
        };

        /// <summary>
        /// Standard notation rests, on the SAME keys as the note heads. His ruling:
        /// "Both rests and artifacts should be drawn as standard music notation rests" —
        /// so where a host has an artifacts palette it draws these too, in purple.
        /// </summary>
        public static readonly DurationKey[] Rests =
        {
            new(KeypadKey.Num1, "\U0001D13B", 1),    // whole rest
            new(KeypadKey.Num2, "\U0001D13C", 2),    // half rest
            new(KeypadKey.Num4, "\U0001D13D", 4),    // quarter rest
            new(KeypadKey.Num8, "\U0001D13E", 8),    // eighth rest
            new(KeypadKey.Num9, "\U0001D13F", 16),   // sixteenth rest
            new(KeypadKey.Num6, "\U0001D140", 32),   // thirty-second rest
            new(KeypadKey.Num3, "\U0001D141", 64),   // sixty-fourth rest
        };

        /// <summary>
        /// The ARTIFACT keys, which share the rests palette with the rests themselves
        /// (his ruling 2026-08-08). They sit on the keys the rests leave free, and are
        /// drawn as the same standard notation rests in the artifact purple — that being
        /// what an artifact is drawn as, by his earlier ruling.
        ///
        /// The order he gave them in runs the opposite way to the rests: the shortest
        /// value on the key nearest the numbers and the longest furthest out. The keys
        /// are his, named one by one: "64th on 5, 32nd on 7, 16th on numlock, 8th on /,
        /// 1/4 on *, 1/2 on +, whole on =".
        /// </summary>
        public static readonly DurationKey[] Artifacts =
        {
            new(KeypadKey.Num5,     "\U0001D141", 64),   // sixty-fourth
            new(KeypadKey.Num7,     "\U0001D140", 32),   // thirty-second
            new(KeypadKey.NumLock,  "\U0001D13F", 16),   // sixteenth
            new(KeypadKey.Divide,   "\U0001D13E", 8),    // eighth
            new(KeypadKey.Multiply, "\U0001D13D", 4),    // quarter
            new(KeypadKey.Add,      "\U0001D13C", 2),    // half
            new(KeypadKey.Enter,    "\U0001D13B", 1),    // whole
        };

        /// <summary>The note glyph for a duration, or an empty string if it is not on the layout.</summary>
        public static string NoteGlyph(int baseNote) => GlyphOf(Notes, baseNote);

        /// <summary>The rest glyph for a duration, or an empty string if it is not on the layout.</summary>
        public static string RestGlyph(int baseNote) => GlyphOf(Rests, baseNote);

        private static string GlyphOf(DurationKey[] table, int baseNote)
        {
            foreach (DurationKey entry in table)
                if (entry.BaseNote == baseNote) return entry.Glyph;
            return string.Empty;
        }
    }
}
