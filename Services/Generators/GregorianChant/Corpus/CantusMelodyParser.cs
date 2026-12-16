using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Analysis;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Parser for Cantus Index melody strings as seen on https://cantusindex.org/melodies-list.
    /// 
    /// Volpiano encoding (per cantusindex.org):
    /// - '8' = Gamma (G below low A, index -2)
    /// - '9' = Low A (index -1)
    /// - 'a'=A, 'b'=B, 'c'=C, 'd'=D, 'e'=E, 'f'=F, 'g'=G (indices 0-6)
    /// - 'h'=A' (index 7)
    /// - 'i' is SKIPPED in Volpiano notation (see B-flat encoding below)
    /// - 'j'=B', 'k'=C'', 'l'=D'', 'm'=E'', 'n'=F'', 'o'=G'', 'p'=A''', etc. (indices 8-17)
    /// - Uppercase letters = Liquescent variants of same pitch as lowercase
    /// 
    /// B-flat vs B-natural encoding distinction:
    /// - 'ij' (contiguous) = B-flat (musica ficta, B-molle). The 'i' acts as a flat modifier.
    /// - 'j' alone (not preceded by 'i') = B-natural (musica recta, B-durum).
    /// This distinction is meaningful: Modes 1-2 (Dorian) typically use 'ij' for diatonic B-flat,
    /// while Modes 7-8 (Mixolydian) use standalone 'j' for B-natural.
    /// Since ISS-188 the flat signs ARE parsed: 'i'/'y'/'z' arm a flat that reaches to
    /// the end of its staff line (D575; or a clef-signature flat) read back through <see cref="FlattedNoteIndices"/>;
    /// they still emit no note of their own, so degree offsets are unchanged.
    /// 
    /// Dash semantics (two distinct uses):
    /// - In schematics (mmel entries): Single dash '-' separates atomic pitch tokens.
    ///   Contiguous letters within a dash-bounded segment form a single conceptual unit.
    /// - In full chants: '--' = syllable/word break, '---' = phrase break.
    ///   Contiguous letters represent melismas (multiple notes on one syllable).
    /// 
    /// Semantics:
    /// - Hyphen runs are treated as separators.
    /// - Letter runs like "cd" are expanded to successive pitches: c then d.
    /// - Case is ignored (C treated as c) for liquescent handling.
    /// - Digits 0-7 (D295): interior ones (pitch content follows) are division
    ///   marks read as word separators; a trailing one ends the melody.
    /// - Except the digit 7 (D295 first amendment, 2026-11-30): 7, 77 and 777 mark
    ///   where the manuscript's staff line, page or column ends (the Cantus Database's
    ///   Volpiano Protocols), not a division of the melody; an interior one ends no word
    ///   and no syllable (the dashes around it say where the word ends), only the reach
    ///   of an in-line flat.
    /// 
    /// Output is an array of absolute scale degree offsets from the modal final:
    /// - Mode 1-2: Final = D = Volpiano 'd' (index 3), so offset 0 = D
    /// - Mode 3-4: Final = E = Volpiano 'e' (index 4), so offset 0 = E
    /// - Mode 5-6: Final = F = Volpiano 'f' (index 5), so offset 0 = F
    /// - Mode 7-8: Final = G = Volpiano 'g' (index 6), so offset 0 = G
    /// Each element represents the scale degree offset of that note from the final.
    /// </summary>
    public static class CantusMelodyParser
    {
        /// <summary>
        /// Maps mode number (1-8) to the final's absolute pitch index in Volpiano.
        /// Volpiano: a=A, b=B, c=C, d=D, e=E, f=F, g=G, h=A', (i skipped), j=B', k=C'', ...
        /// Modes 1-2: Final = D = 'd' = index 3
        /// Modes 3-4: Final = E = 'e' = index 4
        /// Modes 5-6: Final = F = 'f' = index 5
        /// Modes 7-8: Final = G = 'g' = index 6
        /// </summary>
        private static int GetFinalPitchIndex(int mode)
        {
            return mode switch
            {
                1 or 2 => 3,  // D = Volpiano 'd'
                3 or 4 => 4,  // E = Volpiano 'e'
                5 or 6 => 5,  // F = Volpiano 'f'
                7 or 8 => 6,  // G = Volpiano 'g'
                _ => 3        // Default to D for unknown modes
            };
        }

        public static CantusMelodyEntry Parse(string melodyId, int mode, string raw, string genre = "")
        {
            if (string.IsNullOrWhiteSpace(melodyId)) throw new ArgumentException("melodyId required", nameof(melodyId));
            if (mode != 0 && (mode < 1 || mode > 8)) throw new ArgumentOutOfRangeException(nameof(mode));
            if (string.IsNullOrWhiteSpace(raw)) throw new ArgumentException("raw required", nameof(raw));

            var pitches = ExpandToPitchIndices(raw).ToList();
            var finalIndex = GetFinalPitchIndex(mode);
            var offsets = ToOffsetsFromFinal(pitches, finalIndex);

            return new CantusMelodyEntry(melodyId, genre ?? "", mode, raw, offsets);
        }

        /// <summary>One emitted note: its absolute Volpiano pitch index, whether a written flat
        /// governs it, how many dashes stood between it and the note before (after the
        /// division-mark rewrite, so a word separator reads as three or more), and its place
        /// in the ORIGINAL string: <paramref name="CharStart"/> at the first character of that
        /// dash run (the glyph itself when there is none), <paramref name="CharEnd"/> one past
        /// the glyph.</summary>
        public readonly record struct VolpianoNote(int PitchIndex, bool IsFlat, int DashesBefore = 0, int CharStart = 0, int CharEnd = 0);

        /// <summary>
        /// Where each emitted note stands in the ORIGINAL Volpiano string, by the same walk
        /// that emits the notes (D465 third amendment, ISS-253 Step 3: one walk only — this
        /// replaced <c>VolpianoParser.BuildPitchToCharSpanMap</c>, a second walk that had
        /// drifted: it mapped no note after a "1.." clef, stopped at the first interior barline
        /// and lost a dash run before a flat sign). Index-aligned with the parsed degrees.
        /// <see cref="VolpianoPitchCharSpan.CharStart"/> is the first character of the dash
        /// run before the note (the glyph itself when none: the clef's dashes belong to no
        /// note), <see cref="VolpianoPitchCharSpan.CharEnd"/> one past the glyph, so a slice
        /// from one note's start to a later note's end carries its flat signs and division
        /// marks; <see cref="VolpianoPitchCharSpan.LeadingDashes"/> is the run the walk counted
        /// (a division mark three, ".." one, a flat sign inside the run not breaking it).
        /// </summary>
        public static ImmutableArray<VolpianoPitchCharSpan> PitchCharSpans(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ImmutableArray<VolpianoPitchCharSpan>.Empty;
            var result = ImmutableArray.CreateBuilder<VolpianoPitchCharSpan>();
            foreach (var note in WalkNotes(raw))
                result.Add(new VolpianoPitchCharSpan(note.CharStart, note.CharEnd, note.DashesBefore));
            return result.ToImmutable();
        }

        /// <summary>The emitted notes' absolute Volpiano pitch indices (a = 0, '8' = −2, '9' = −1,
        /// j = 8 …), by the shared walk. <see cref="CantusPitchExtractor"/> reads this.</summary>
        public static IReadOnlyList<int> PitchIndices(string raw)
            => string.IsNullOrWhiteSpace(raw) ? Array.Empty<int>() : ExpandToPitchIndices(raw).ToList();

        /// <summary>
        /// The syllable each emitted note belongs to, as the Volpiano's dash runs give it:
        /// a run of two or more dashes before a note begins a new syllable (one dash joins
        /// neumes inside a syllable; three dashes, or a division mark, also end a word).
        /// Index-aligned with the parsed degrees; the first syllable is 0. Serves the
        /// verse measurement's syllable density (D294 forty-seventh amendment, point 2).
        /// </summary>
        public static ImmutableArray<int> SyllableIndexPerNote(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ImmutableArray<int>.Empty;
            var result = ImmutableArray.CreateBuilder<int>();
            int syllable = 0;
            bool first = true;
            foreach (var note in WalkNotes(raw))
            {
                if (!first && note.DashesBefore >= 2) syllable++;
                result.Add(syllable);
                first = false;
            }
            return result.ToImmutable();
        }

        /// <summary>
        /// The word each emitted note belongs to, by the same walk as
        /// <see cref="SyllableIndexPerNote"/>: a run of three or more dashes before a note,
        /// or an interior division mark (not a staff-line end, the digit 7: D295 first
        /// amendment), begins a new word. Index-aligned with the parsed
        /// degrees; the first word is 0. Serves the Amen measurement's last word (D294
        /// sixty-ninth amendment).
        /// </summary>
        public static ImmutableArray<int> WordIndexPerNote(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ImmutableArray<int>.Empty;
            var result = ImmutableArray.CreateBuilder<int>();
            int word = 0;
            bool first = true;
            foreach (var note in WalkNotes(raw))
            {
                if (!first && note.DashesBefore >= 3) word++;
                result.Add(word);
                first = false;
            }
            return result.ToImmutable();
        }

        /// <summary>How far a written flat sign reaches when a melody is read.</summary>
        public enum FlatSignReach
        {
            /// <summary>To the end of its word (a dash run of three or more, or a division
            /// mark): the rule of 2026-08-25 (ISS-188 Step A), kept for comparison.</summary>
            Word,

            /// <summary>To the end of its staff line (the digit 7), and to the melody's end
            /// where no staff-line end follows it (D575, his "1, build it" 2026-12-12).</summary>
            StaffLine,
        }

        /// <summary>
        /// D575 (his "1, build it" 2026-12-12): the reach every reading of a flat sign takes
        /// when none is named — to the end of the sign's STAFF LINE. Read from the scribes' own
        /// writing of the sign again (antiphons of modes 1, 5 and 6, every manuscript of the
        /// Cantus Database folder): after a sign, a later word holding a B of that octave
        /// carries its own sign in 279 of 1,966 words (14.2%) on the same staff line and in
        /// 559 of 1,498 (37.3%) after a line end; and a B with no sign of its own on the sign's
        /// line leaps directly from or to the F a tritone away as often (3.6%) as a B the word
        /// rule read flat (3.0%). Settable so a measurement can read both ways.
        /// </summary>
        public static FlatSignReach FlatReach { get; set; } = FlatSignReach.StaffLine;

        /// <summary>
        /// The note indices (positions in the emitted note sequence, aligned with
        /// <see cref="CantusMelodyEntry.RelativeSteps"/>) that a written flat sign
        /// governs: a flat character flats every following B at its own octave —
        /// <c>i</c> → <c>j</c>/<c>J</c>, <c>y</c> → <c>b</c>/<c>B</c>,
        /// <c>z</c> → <c>q</c>/<c>Q</c> — up to the end of its staff line (D575; under
        /// <see cref="FlatSignReach.Word"/>, the rule of 2026-08-25, up to the next word
        /// boundary). An uppercase <c>I</c>/<c>Y</c>/<c>Z</c> cancels
        /// its flat early (defensive: no natural sign occurs anywhere in the
        /// embedded corpus). Sparse: most melodies return an empty array.
        /// <paramref name="reach"/> null = <see cref="FlatReach"/>.
        /// </summary>
        public static ImmutableArray<int> FlattedNoteIndices(string raw, FlatSignReach? reach = null)
        {
            if (string.IsNullOrWhiteSpace(raw)) return ImmutableArray<int>.Empty;
            var flats = ImmutableArray.CreateBuilder<int>();
            int noteIndex = 0;
            foreach (var note in WalkNotes(raw, reach ?? FlatReach))
            {
                if (note.IsFlat) flats.Add(noteIndex);
                noteIndex++;
            }
            return flats.ToImmutable();
        }

        private static IEnumerable<int> ExpandToPitchIndices(string raw)
        {
            foreach (var note in WalkNotes(raw))
                yield return note.PitchIndex;
        }

        /// <summary>
        /// The single shared walk both the degree emission and the flat flags
        /// read, so the two can never disagree about which notes exist or in
        /// what order. Emits exactly the notes the pre-refactor chunk expansion
        /// emitted (the full-corpus reparse test guards this byte-for-byte).
        /// <para>Flat scope (D575, 2026-12-12): a lowercase flat sign arms
        /// the flat for its own octave's B; a staff-line end (the digit 7)
        /// disarms all flats, and under <see cref="FlatSignReach.Word"/> (his rule of
        /// 2026-08-25) a word boundary (dash run ≥ 3) does too; an uppercase natural
        /// sign disarms its own. The
        /// E-accidental characters <c>w</c>/<c>x</c> do not occur in the corpus
        /// and stay skipped, as before.</para>
        /// </summary>
        private static IEnumerable<VolpianoNote> WalkNotes(string raw, FlatSignReach? reach = null)
        {
            string s = Preprocess(raw, out string signatureFlats, out int[] origin);
            bool wordReach = (reach ?? FlatReach) == FlatSignReach.Word;

            // Flat state per governed pitch index: i→j (8), y→b (1), z→q (15).
            // A SIGNATURE flat (written between the clef "1" and the first dash,
            // e.g. "1i-…") governs the WHOLE melody — neither a word boundary nor a
            // staff-line end clears it. An in-line flat reaches to its staff line's end
            // (D575), or under the Word reach to its word's end.
            bool stickyJ = signatureFlats.Contains('i');
            bool stickyB = signatureFlats.Contains('y');
            bool stickyQ = signatureFlats.Contains('z');
            bool flatJ = false, flatB = false, flatQ = false;

            int dashRun = 0, runStart = 0;
            int dashesBeforeNote = 0; // the run before the next emitted note; a flat sign in between keeps it
            int leadStart = 0;        // where that run begins in the original string
            int lineEndStart = -1;    // D295 first amendment: a staff-line end right after the note before
            for (int k = 0; k < s.Length; k++)
            {
                char ch = s[k];
                if (ch == '-')
                {
                    if (dashRun == 0) runStart = lineEndStart >= 0 && dashesBeforeNote == 0 ? lineEndStart : origin[k];
                    dashRun++;
                    continue;
                }
                if (ch == LineEnd)
                {
                    // D295 first amendment: a staff-line end ends no word and no syllable: the
                    // dash run goes on through it ("---7--" is five dashes, a word boundary;
                    // "d7--c" two, a syllable). It ends an in-line flat's reach, as the word
                    // boundary it was read as did (the scribe writes the flat again on the new
                    // line), so no flat reading changes. Standing right after a note, its place
                    // goes with the next note's lead, so a slice from that note's start still
                    // carries it.
                    if (dashRun == 0 && dashesBeforeNote == 0 && lineEndStart < 0) lineEndStart = origin[k];
                    flatJ = flatB = flatQ = false;
                    continue;
                }
                if (dashRun >= 3 && wordReach)
                {
                    // Word boundary, Word reach only: every armed flat expires; signatures hold.
                    flatJ = flatB = flatQ = false;
                }
                if (dashRun > 0) { dashesBeforeNote = dashRun; leadStart = runStart; }
                dashRun = 0;

                switch (ch)
                {
                    case 'i': flatJ = true; continue;
                    case 'y': flatB = true; continue;
                    case 'z': flatQ = true; continue;
                    // A natural (defensive; none occur in the corpus) disarms
                    // both the word flat and the signature for its letter.
                    case 'I': flatJ = false; stickyJ = false; continue;
                    case 'Y': flatB = false; stickyB = false; continue;
                    case 'Z': flatQ = false; stickyQ = false; continue;
                }

                int? v = MapChar(ch);
                if (!v.HasValue) continue;
                bool isFlat = v.Value switch
                {
                    8 => flatJ || stickyJ,
                    1 => flatB || stickyB,
                    15 => flatQ || stickyQ,
                    _ => false
                };
                int place = origin[k];
                yield return new VolpianoNote(v.Value, isFlat, dashesBeforeNote,
                    CharStart: dashesBeforeNote > 0 ? leadStart : lineEndStart >= 0 ? lineEndStart : place, CharEnd: place + 1);
                dashesBeforeNote = 0;
                lineEndStart = -1;
            }
        }

        /// <summary>
        /// The shared preprocessing: clef strip, contamination cuts,
        /// trailing-text cut, the D295 division-mark handling (interior 0–7
        /// digits → word separators; trailing digits cut), and the ".." → "-"
        /// replacement. The only copy since D465's third amendment:
        /// <see cref="CantusPitchExtractor"/> and the Volpiano index map read this walk.
        /// <para>Clef handling (widened 2026-08-25, ISS-189 work): a leading "1"
        /// is stripped together with its run of dashes, dots, and accidental
        /// characters. Flat characters found in that clef zone come back in
        /// <paramref name="signatureFlats"/> — a flat beside the clef is a
        /// SIGNATURE governing the whole melody. This also recovers the four
        /// corpus entries whose clef is punctuated "1i-", "1.--", or "1..--":
        /// the old exact-prefix strip missed them, and the digit cut then
        /// emptied those melodies silently.</para>
        /// </summary>
        private static string Preprocess(string raw, out string signatureFlats, out int[] origin)
        {
            signatureFlats = string.Empty;
            // Trim (as string.Trim), keeping where the kept text begins in the original string:
            // every character's place travels with it through the rewriting below
            // (D465 third amendment), so a note can be found in the original string.
            int lo = 0, hi = raw.Length;
            while (lo < hi && char.IsWhiteSpace(raw[lo])) lo++;
            while (hi > lo && char.IsWhiteSpace(raw[hi - 1])) hi--;
            string s = raw.Substring(lo, hi - lo);
            int offset = lo;

            // Remove the leading volpiano clef marker. Signature flats are ONLY
            // the accidentals directly adjacent to the "1", before any dash
            // ("1i-…"); after the first dash an i/y/z is an ordinary in-line
            // flat and stays in the string for the walk.
            if (s.StartsWith("1", StringComparison.Ordinal))
            {
                int i = 1;
                while (i < s.Length && s[i] is 'i' or 'y' or 'z')
                {
                    signatureFlats += s[i];
                    i++;
                }
                while (i < s.Length && s[i] is '-' or '.')
                    i++;
                s = s.Substring(i);
                offset += i;
            }

            // Stop at first known contamination marker.
            int cut = -1;
            foreach (var marker in new[] { "Mode", "Cantus", "&" })
            {
                int idx = s.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                    cut = cut < 0 ? idx : Math.Min(cut, idx);
            }
            if (cut >= 0)
                s = s.Substring(0, cut);

            // Remove trailing text (often starts after a space) BEFORE judging
            // digits, so label text can never make a trailing digit look interior.
            int firstSpace = s.IndexOf(' ');
            if (firstSpace >= 0)
                s = s.Substring(0, firstSpace);

            // Digits 0-7 (D295, ISS-228): a digit FOLLOWED by further pitch
            // content is an interior division mark (quarter/half bar, barline)
            // and becomes a word separator "---" — the notes after it are kept
            // (an in-line flat expires at it only under the Word reach; since D575
            // a flat reaches to its staff line's end, the digit 7). The first
            // digit with NO pitch content after it still cuts the string: the
            // guard against trailing end markers ("5") and label text stands.
            // Note: '8' and '9' are valid Volpiano low pitches (Gamma and low
            // A), so only 0-7 are marks. Before D295 the cut hit the FIRST
            // digit, silently discarding everything after the first interior
            // mark (the ISS-228 damage: 156 BD melodies lost their second
            // statements).
            var marked = new System.Text.StringBuilder(s.Length + 8);
            var markedPlaces = new List<int>(s.Length + 8);
            ReplaceInteriorDivisionMarks(s, offset, marked, markedPlaces);

            // Replace punctuation used in some strings: ".." → "-", left to right, as
            // string.Replace does; the dash stands at the first dot's place.
            var text = new System.Text.StringBuilder(marked.Length);
            var places = new List<int>(marked.Length);
            for (int k = 0; k < marked.Length; k++)
            {
                if (marked[k] == '.' && k + 1 < marked.Length && marked[k + 1] == '.')
                {
                    text.Append('-');
                    places.Add(markedPlaces[k]);
                    k++;
                    continue;
                }
                text.Append(marked[k]);
                places.Add(markedPlaces[k]);
            }

            origin = places.ToArray();
            return text.ToString();
        }

        /// <summary>The character an interior staff-line end (the digit 7) becomes for the walk
        /// (D295 first amendment): not a dash, so it ends no word or syllable.</summary>
        private const char LineEnd = '|';

        /// <summary>
        /// The D295 division-mark rule: interior 0–6 digits become "---" (a
        /// word separator); an interior 7 (the manuscript's staff-line, page or column
        /// end: 7, 77, 777) becomes <see cref="LineEnd"/>, which ends no word (D295 first
        /// amendment, 2026-11-30); the string is cut at the first 0–7 digit standing
        /// after the last pitch character (trailing end markers, label text).
        /// Each written character's place in the original string (<paramref name="offset"/>
        /// plus its index here) goes with it; a mark's three dashes all stand at the mark.
        /// </summary>
        private static void ReplaceInteriorDivisionMarks(string s, int offset,
            System.Text.StringBuilder text, List<int> places)
        {
            int lastPitch = -1;
            for (int i = 0; i < s.Length; i++)
            {
                if (IsPitchChar(s[i])) lastPitch = i;
            }

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '7')
                {
                    if (i > lastPitch)
                        return;
                    if (c == '7')
                    {
                        text.Append(LineEnd);
                        places.Add(offset + i);
                        continue;
                    }
                    text.Append("---");
                    places.Add(offset + i); places.Add(offset + i); places.Add(offset + i);
                    continue;
                }
                text.Append(c);
                places.Add(offset + i);
            }
        }

        /// <summary>A character that emits a note: a pitch letter (either case) or the low pitches '8'/'9'.</summary>
        private static bool IsPitchChar(char ch)
        {
            if (ch == '8' || ch == '9') return true;
            char c = char.ToLowerInvariant(ch);
            return (c >= 'a' && c <= 'h') || (c >= 'j' && c <= 's');
        }

        private static int? MapChar(char ch)
        {
            // Volpiano low pitches: 8 = Gamma (G below A), 9 = A below staff
            if (ch == '8')
                return -2;  // G (Gamma), two diatonic steps below 'a'
            if (ch == '9')
                return -1;  // A, one diatonic step below 'a' (or equivalent)

            // Standard Volpiano pitch letters: a-h, j-s (uppercase = liquescent, same pitch)
            // Note: 'i' is SKIPPED in Volpiano notation, so j and beyond need adjustment
            // Mapping: a=A(0), b=B(1), c=C(2), d=D(3), e=E(4), f=F(5), g=G(6), h=A'(7),
            //          j=B'(8), k=C''(9), l=D''(10), m=E''(11), n=F''(12), o=G''(13),
            //          p=A'''(14), q=B'''(15), r=C''''(16), s=D''''(17)
            char c = char.ToLowerInvariant(ch);
            if (c >= 'a' && c <= 'h')
                return c - 'a';  // a=0 through h=7
            if (c >= 'j' && c <= 's')
                return c - 'a' - 1;  // j=8 through s=17 (subtract 1 to account for skipped 'i')
            return null;
        }

        private static ImmutableArray<int> ToOffsetsFromFinal(List<int> pitchIndices, int finalPitchIndex)
        {
            if (pitchIndices.Count == 0) return ImmutableArray<int>.Empty;

            var offsets = new int[pitchIndices.Count];
            for (int i = 0; i < pitchIndices.Count; i++)
                offsets[i] = pitchIndices[i] - finalPitchIndex;

            return offsets.ToImmutableArray();
        }
    }
}
