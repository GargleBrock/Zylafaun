using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The clefs one instrument or voice is written in, by today's common practice in a score
    /// at concert pitch (D552, his order 2026-11-27: "let Zylaphon decide the clef, though it
    /// should probably know something about common practice that I haven't entered"). The
    /// first clef is the instrument's own; the others, in order, the ones its part turns to
    /// for a register its own clef would put on many ledger lines. <see cref="ChangesClef"/>
    /// false: a voice, or a part of unknown name, which opens in the clef its range needs and
    /// changes clef only for a phrase beyond three ledger lines (D552 sixth amendment).
    /// </summary>
    /// <param name="Family">The instrument or voice recognised ("Bassoon", "Viola", "Unknown").</param>
    /// <param name="Clefs">The clefs it uses, its own first.</param>
    /// <param name="ChangesClef">True when its part may change clef where the register moves.</param>
    /// <param name="CostPerNote">What each clef of <paramref name="Clefs"/> costs a note
    /// written in it, against the ledger lines it saves (<see cref="AutomaticClefs"/>): 0 for
    /// the instrument's own clef, more for a clef its players turn to only higher up (the
    /// treble clef costs a bassoon or a cello 2, so they stay in the tenor clef up to about
    /// D5 as their parts do). Null: 0.3 for each step down the list. All zero where no clef
    /// is the instrument's own (a keyboard's one staff here stands for its two).</param>
    /// <param name="FirstClefOpens">For a part that keeps one clef by its range (<paramref name="ChangesClef"/>
    /// false): true when it always opens in the first of <paramref name="Clefs"/>, whatever its
    /// range (an alto voice in the alto clef, the Settings window's box "Alto voices in the alto
    /// clef", D552 sixth amendment); false when its opening clef is the one its range needs.</param>
    public sealed record ClefPracticeEntry(
        string Family,
        IReadOnlyList<ClefType> Clefs,
        bool ChangesClef,
        IReadOnlyList<double>? CostPerNote = null,
        bool FirstClefOpens = false)
    {
        /// <summary>The cost of one note written in the clef at <paramref name="index"/> of <see cref="Clefs"/>.</summary>
        public double CostOf(int index)
            => CostPerNote != null && index < CostPerNote.Count ? CostPerNote[index] : AutomaticClefs.OtherClefCostPerNote * index;
    }

    /// <summary>
    /// Recognises a part's instrument or voice from its name, in English, Italian, German
    /// and French, and gives the clefs common practice writes it in (D552). The names are
    /// matched in order, most particular first: "contrafagotto" before "fagotto", "corno
    /// inglese" before "corno", "violoncello" before "violino". Only the five-line staff's
    /// clefs that alphaTab draws as themselves are used: treble, bass, alto, tenor, and the
    /// treble and bass clefs with an octave sign.
    ///
    /// <para>Every voice is shown at concert pitch (D405 first amendment), so the clefs are a
    /// concert-pitch score's: a horn in the treble clef above and the bass clef below, as a
    /// score in C writes it; an instrument written an octave from where it sounds (piccolo,
    /// double bass, contrabassoon, guitar, glockenspiel) in the clef with the octave sign
    /// that shows its notes where its own part shows them. The soprano, mezzo-soprano and
    /// baritone clefs are not used: no player of today reads them (his remark 2026-11-27 on
    /// the mezzo-soprano clef of Bassoon 1 in his score of Beethoven's Fourth).</para>
    ///
    /// <para>D552 FOURTH AMENDMENT (his order 2026-12-06, on the Counterpoint agent's
    /// "ByLengthPitchTogether Ionian seed 1", whose Soprano sings E3 to F4 and was drawn in the
    /// treble clef: "use the clef we have that places the voice on the staff that requires the
    /// fewest ledger lines"): a sung part, and a part whose name the program does not know,
    /// still keeps one clef for the whole piece, but chosen from the treble clef in all five
    /// of its octaves (two octaves up, one up, as written, one down, two down) and the bass
    /// clef, as the one that puts the part's notes on the fewest ledger lines in all; of clefs
    /// equal in that, the one its name gives (<see cref="VoiceClefs"/>). An instrument's part
    /// is chosen as before, by its common practice.</para>
    ///
    /// <para>D552 SIXTH AMENDMENT (his order 2026-12-11, "yes, build it", on his words "We
    /// don't care about counts over spans. We care about limiting the extrema"; replaces the
    /// fourth amendment's totals and withdraws the fifth amendment's setting): a voice opens in
    /// the clef its range needs, chosen from its name's clef, the treble clef, the treble clef
    /// an octave down and the bass clef by the ledger lines of its highest and lowest notes,
    /// and changes clef only for a phrase beyond three ledger lines (<see cref="AutomaticClefs"/>).
    /// The treble clef two octaves down is used for no part (his words: "treble clef with a 15
    /// below makes no sense whatsoever" for a bass voice). An alto voice opens in the alto
    /// clef when the Settings window's box "Alto voices in the alto clef" is ticked
    /// (<see cref="WithAltoClefChoice"/>).</para>
    /// </summary>
    public static class ClefPractice
    {
        private const ClefType T = ClefType.TrebleG;
        private const ClefType T8va = ClefType.TrebleG_OctaveUp;
        private const ClefType T15ma = ClefType.TrebleG_DoubleOctaveUp;
        private const ClefType T8vb = ClefType.TrebleG_OctaveDown;
        private const ClefType B = ClefType.BassF;
        private const ClefType B8vb = ClefType.BassF_OctaveDown;
        private const ClefType A = ClefType.AltoC;
        private const ClefType Tn = ClefType.TenorC;

        // (Static fields are set in the order written: these costs before the entries that use them.)
        private static readonly double[] Even2 = { 0, 0 };
        // A bass instrument's tenor clef costs little; its treble clef, kept for the very top, much.
        private static readonly double[] BassTenorTreble = { 0, 0.5, 2.0 };
        // An instrument whose second clef serves its whole upper or lower register.
        private static readonly double[] OwnThenOther = { 0, 0.5 };
        // The viola's treble clef: only where the alto clef would put a passage on three or more lines.
        private static readonly double[] AltoThenTreble = { 0, 1.0 };

        /// <summary>
        /// The clefs a sung part is chosen from (D552 sixth amendment): <paramref name="own"/>,
        /// the clef its name gives, first, so it wins a tie; then the treble clef, the treble
        /// clef an octave down and the bass clef, the clefs voices are written in today.
        /// </summary>
        public static ClefType[] VoiceClefs(ClefType own)
            => new[] { own }.Concat(new[] { T, T8vb, B }.Where(c => c != own)).ToArray();

        /// <summary>
        /// A part whose name says nothing known: chosen as a voice is, by its range, from the
        /// treble clef, the bass clef, the treble clef an octave down, one octave up and two
        /// octaves up (D552 sixth amendment: the treble clef two octaves down is used for no part).
        /// </summary>
        public static readonly ClefPracticeEntry Unknown = new("Unknown", new[] { T, B, T8vb, T8va, T15ma }, ChangesClef: false);

        /// <summary>An alto voice under the Settings window's box "Alto voices in the alto clef": opens in the alto clef, and turns to the voices' clefs only for a phrase beyond three ledger lines.</summary>
        public static readonly ClefPracticeEntry AltoVoiceInAltoClef = new("Alto voice", new[] { A }.Concat(VoiceClefs(T)).ToArray(), false, FirstClefOpens: true);

        /// <summary>
        /// The practice an alto voice follows under the Settings window's box "Alto voices in
        /// the alto clef" (D552 sixth amendment): <see cref="AltoVoiceInAltoClef"/> where the box
        /// is ticked and <paramref name="practice"/> is the alto voice's; otherwise <paramref name="practice"/>.
        /// </summary>
        public static ClefPracticeEntry WithAltoClefChoice(ClefPracticeEntry practice, bool altoInAltoClef)
            => altoInAltoClef && ReferenceEquals(practice, AltoVoice) ? AltoVoiceInAltoClef : practice;

        private static readonly ClefPracticeEntry AltoVoice = new("Alto voice", VoiceClefs(T), false);

        // (pattern, entry), tried in order on the name folded to lower case without accents.
        private static readonly (Regex Pattern, ClefPracticeEntry Entry)[] Table = Build(
            // The General MIDI synthesizer sounds a voice is named for when its file names
            // nothing (D411 fourth amendment) are no instrument: "Lead 8 (bass + lead)" and
            // "Pad 4 (choir)" are not a bass or a choir.
            (@"^(lead|pad|fx) \d", Unknown),
            // Woodwinds, the particular names first.
            (@"contra ?fagott|kontrafagott|contrebasson|contrabassoon|double bassoon", new("Contrabassoon", new[] { B8vb }, false)),
            (@"fagott|bassoon|basson|\bfg\b|\bbsn\b", new("Bassoon", new[] { B, Tn, T }, true, BassTenorTreble)),
            (@"corno inglese|cor anglais|english horn|englisch ?horn", new("English horn", new[] { T }, false)),
            (@"bassetto|basset", new("Basset horn", new[] { T, B }, true, OwnThenOther)),
            (@"contra ?bass clarinet|contrabass clarinet|clarinetto contrabbasso|kontrabassklarinette", new("Contrabass clarinet", new[] { B8vb }, false)),
            (@"bass ?clarinet|clarinetto basso|clarinette basse|bassklarinette|clarone", new("Bass clarinet", new[] { B, T }, true, OwnThenOther)),
            (@"clarinet|klarinette|clarinette|\bcl\b|\bclar\b", new("Clarinet", new[] { T }, false)),
            (@"piccolo|ottavino|kleine flote|petite flute", new("Piccolo", new[] { T8va }, false)),
            (@"flaut|flute|flote|\bfl\b", new("Flute", new[] { T }, false)),
            (@"oboe|oboi|hautbois|hoboe|\bob\b", new("Oboe", new[] { T }, false)),
            (@"(soprano|alto) ?sax", new("Saxophone (soprano or alto)", new[] { T }, false)),
            (@"tenor ?sax", new("Tenor saxophone", new[] { T8vb }, false)),
            (@"baritone ?sax|bariton ?sax", new("Baritone saxophone", new[] { B, T }, true, OwnThenOther)),
            (@"bass ?sax", new("Bass saxophone", new[] { B8vb }, false)),
            (@"recorder|blockflote|flauto dolce", new("Recorder", new[] { T8va }, false)),
            // Brass.
            (@"corno|\bcorni\b|\bhorn|\bcor\b|\bcors\b|horner|waldhorn", new("Horn", new[] { T, B }, true, OwnThenOther)),
            (@"\btromb[ae]\b|trumpet|trompete|trompette|cornet|flugelhorn|clarino", new("Trumpet", new[] { T }, false)),
            (@"bass ?trombone|trombone basso|bassposaune|trombone basse", new("Bass trombone", new[] { B }, false)),
            (@"alto ?trombone|trombone alto|altposaune", new("Alto trombone", new[] { A, T }, true, AltoThenTreble)),
            (@"trombon|posaune|\btbn\b|\btrb\b", new("Trombone", new[] { B, Tn }, true, OwnThenOther)),
            (@"euphonium|baritone horn|tenor tuba", new("Euphonium", new[] { B, Tn }, true, OwnThenOther)),
            (@"tuba|cimbasso|ophicl", new("Tuba", new[] { B }, false)),
            // Percussion with pitch.
            (@"timpan|pauken|timbales|kettle ?drum|\btimp\b", new("Timpani", new[] { B }, false)),
            (@"glocken|campanelli|carillon", new("Glockenspiel", new[] { T15ma }, false)),
            (@"xylo", new("Xylophone", new[] { T8va }, false)),
            (@"celest", new("Celesta", new[] { T8va }, false)),
            (@"vibraphon|tubular bell|chimes|campane", new("Vibraphone or bells", new[] { T }, false)),
            (@"marimba", new("Marimba", new[] { T, B }, true, Even2)),
            // Keyboards and harp: two staves in print; here one, treble and bass alike.
            (@"pian|klavier|cembalo|harpsichord|clavecin|clavicemb|\bclavi\b|clavinet|organ|orgel|orgue|arpa\b|harp|harfe|harpe|accordion|akkordeon", new("Keyboard or harp", new[] { T, B }, true, Even2)),
            // Plucked. General MIDI's "Slap Bass" and "Synth Bass" are bass guitars.
            (@"bass guitar|electric bass|e-bass|fretless|slap bass|synth bass", new("Bass guitar", new[] { B8vb }, false)),
            (@"guitar|gitarre|chitarra|guitare|\blute\b|liuto|laute|\bluth|mandol", new("Guitar or lute", new[] { T8vb }, false)),
            // Strings, the lower names first ("violoncello" holds "violon", "contrabbasso" holds "basso").
            (@"violoncell|\bcell[oi]|\bvc\b|\bvlc\b|gamba", new("Cello", new[] { B, Tn, T }, true, BassTenorTreble)),
            (@"contrabbass|kontrabass|contrebasse|double ?bass|contrabass|string bass|acoustic bass|\bbassi\b|\bbasso\b|violone|\bcb\b|\bkb\b", new("Double bass", new[] { B8vb }, false)),
            (@"\bviolas?\b|\bviole\b|bratsche|\bvlas?\b|violetta", new("Viola", new[] { A, T }, true, AltoThenTreble)),
            (@"violin|violon|geige|fiddle|\bvn\b|\bvl\b|\bvlns?\b", new("Violin", new[] { T }, false)),
            // Voices: the clef their range needs at the extremes, the clef the name gives
            // winning a tie, changed only for a phrase beyond three ledger lines (D552 sixth
            // amendment: a "Soprano" singing E3 to F4 opens in the treble clef an octave down,
            // a "Bass" singing C2 to D3 in the bass clef). The alto voice is an entry of its own
            // for the Settings window's box "Alto voices in the alto clef"; the countertenor,
            // the old altus, goes with it.
            (@"soprano|sopran|superius|discantus|mezzo", new("Soprano voice", VoiceClefs(T), false)),
            (@"contralto|\balto\b|\baltus\b|\balt\b|counter ?tenor|countertenor", AltoVoice),
            (@"\btenor|tenore|\btenors?\b", new("Tenor voice", VoiceClefs(T8vb), false)),
            (@"bariton", new("Baritone voice", VoiceClefs(B), false)),
            (@"\bbassus\b|\bbass\b|\bbasse\b|\bbajo\b", new("Bass voice", VoiceClefs(B), false)),
            // A sung voice whose part the name does not say ("Cantus" may be any voice that
            // holds the cantus firmus; "Quintus", "Vagans", a choir): chosen the same way.
            // "Voice 1" is not read as sung: the program names every kind of part so.
            (@"cantus|quintus|sextus|septimus|vagans|choir|chorus|\bcoro\b|\bchor\b|schola|cantor|\bchant|voice oohs", new("Voice", VoiceClefs(T), false)));

        private static (Regex, ClefPracticeEntry)[] Build(params (string Pattern, ClefPracticeEntry Entry)[] rows)
            => rows.Select(r => (new Regex(r.Pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled), r.Entry)).ToArray();

        /// <summary>
        /// The practice for a part: its instrument's name first (the instrument a voice was
        /// given, D412), else the part's own name; <see cref="Unknown"/> when neither names
        /// an instrument or voice this table knows.
        /// </summary>
        public static ClefPracticeEntry For(string? instrumentName, string? partName)
            => Recognise(instrumentName) ?? Recognise(partName) ?? Unknown;

        /// <summary>
        /// The practice a part follows when its channel names a clef (D552 first amendment,
        /// his words 2026-11-27: "let it change to tenor clef too if that's consistent with
        /// common practice"): the named clef becomes the part's own, and the part changes clef
        /// as its instrument's practice does. Null, the named clef standing for the whole
        /// piece, where that is not common practice: an instrument or voice that keeps one
        /// clef, a part the table does not know, or a clef its instrument is not written in
        /// (a cello named in the alto clef). A named clef that is one of the instrument's
        /// other clefs (a cello named in the tenor clef) takes the own clef's place and cost,
        /// and the own clef takes the cost the named one had.
        /// </summary>
        public static ClefPracticeEntry? WithNamedClef(ClefPracticeEntry practice, ClefType named)
        {
            if (practice == null) throw new ArgumentNullException(nameof(practice));
            if (!practice.ChangesClef) return null;
            int at = -1;
            for (int i = 0; i < practice.Clefs.Count; i++)
                if (practice.Clefs[i] == named) { at = i; break; }
            if (at < 0) return null;
            if (at == 0) return practice;
            var clefs = new List<ClefType> { named };
            var costs = new List<double> { 0 };
            for (int i = 0; i < practice.Clefs.Count; i++)
            {
                if (i == at) continue;
                clefs.Add(practice.Clefs[i]);
                costs.Add(i == 0 ? practice.CostOf(at) : practice.CostOf(i));
            }
            return practice with { Clefs = clefs, CostPerNote = costs };
        }

        /// <summary>The practice a name names, or null.</summary>
        public static ClefPracticeEntry? Recognise(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string folded = Fold(name);
            foreach (var (pattern, entry) in Table)
                if (pattern.IsMatch(folded)) return entry;
            return null;
        }

        /// <summary>Lower case, accents taken off ("Flûte" → "flute", "Hörner" → "horner"), runs of punctuation as one space.</summary>
        internal static string Fold(string name)
        {
            var decomposed = name.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            bool space = false;
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(c) || c == '-')
                {
                    sb.Append(char.ToLowerInvariant(c));
                    space = false;
                }
                else if (!space && sb.Length > 0)
                {
                    sb.Append(' ');
                    space = true;
                }
            }
            return sb.ToString().TrimEnd();
        }
    }
}
