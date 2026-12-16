using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// ONE chant record of the Cantus network — the record type of the whole corpus
    /// (D294 forty-fourth amendment, chant thread, 2026-10-24). It is shaped by the
    /// Cantus Database's per-source row; the Cantus Index catalogue melodies
    /// (<see cref="CantusMelodyEntry"/>, the compiled-in corpus tolerated until the
    /// rebuild is done) are converted into it when loaded, their place and text
    /// fields empty. Four groups of fields, as he confirmed them: identity, place,
    /// classification, content. Exact quantities are integers (D391).
    /// </summary>
    /// <param name="ChantId">The database's chant id (the Cantus Database node id), or the catalogue melody id.</param>
    /// <param name="Database">"CD" the Cantus Database; "CI" the Cantus Index melody catalogue.</param>
    /// <param name="ChantLink">The record's web address — the licence's attribution.</param>
    /// <param name="Source">The source siglum, e.g. "CH-P 18". Empty for a catalogue melody.</param>
    /// <param name="Folio">The folio or page, as written ("002r", "331").</param>
    /// <param name="Sequence">The chant's order on the folio; null when not given.</param>
    /// <param name="Feast">The feast, as the database names it.</param>
    /// <param name="Service">The Office hour or "MI" (Mass), as coded.</param>
    /// <param name="Genre">The Cantus genre code: A, R, V, Al, Gr, GrV, Tc, TcV, Of, OfV, ...</param>
    /// <param name="CantusId">The Cantus ID of the chant's text.</param>
    /// <param name="ModeMark">The mode field as written: "1".."8", "2T", "1S", "r", "*", "?", "G", ...; see <see cref="CantusModeMark"/>.</param>
    /// <param name="Mode">1–8 read from the mark's leading digit; 0 when the mark carries none.</param>
    /// <param name="Transposed">The mark carries "T": the chant is written in transposition.</param>
    /// <param name="Finalis">The database's finalis field (rarely filled).</param>
    /// <param name="Differentia">The psalm-tone differentia (antiphons).</param>
    /// <param name="Text">The standardized full text.</param>
    /// <param name="TextManuscript">The text as the manuscript spells it.</param>
    /// <param name="TextSyllabified">The syllabified text where the database gives it.</param>
    /// <param name="Volpiano">The melody string as exported.</param>
    /// <param name="DegreesFromFinal">One integer per note: its diatonic degree from the final (0 = the final); empty when there is no melody.</param>
    public sealed record CantusChantRecord(
        string ChantId,
        string Database,
        string ChantLink,
        string Source,
        string Folio,
        int? Sequence,
        string Feast,
        string Service,
        string Genre,
        string CantusId,
        string ModeMark,
        int Mode,
        bool Transposed,
        string Finalis,
        string Differentia,
        string Text,
        string TextManuscript,
        string TextSyllabified,
        string Volpiano,
        ImmutableArray<int> DegreesFromFinal)
    {
        public const string CantusDatabaseCode = "CD";
        public const string CantusIndexCatalogueCode = "CI";

        /// <summary>True when the record carries at least one note.</summary>
        public bool HasMelody => !DegreesFromFinal.IsDefaultOrEmpty;

        /// <summary>The Cantus Index catalogue melody as this record (D294 forty-fourth
        /// amendment: converted at load, place and text fields empty).</summary>
        public static CantusChantRecord FromCatalogueEntry(CantusMelodyEntry e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            return new CantusChantRecord(
                ChantId: e.MelodyId,
                Database: CantusIndexCatalogueCode,
                ChantLink: $"https://cantusindex.org/melody/{e.MelodyId}",
                Source: "", Folio: "", Sequence: null, Feast: "", Service: "",
                Genre: e.Genre ?? "",
                CantusId: "",
                ModeMark: e.Mode is >= 1 and <= 8 ? e.Mode.ToString() : "",
                Mode: e.Mode,
                Transposed: false,
                Finalis: "", Differentia: "",
                Text: "", TextManuscript: "", TextSyllabified: "",
                Volpiano: e.Raw ?? "",
                DegreesFromFinal: e.RelativeSteps);
        }

        /// <summary>The five fields the catalogue record holds, as that record — the
        /// bridge for code that still takes <see cref="CantusMelodyEntry"/>.</summary>
        public CantusMelodyEntry ToCatalogueEntry()
            => new(ChantId, Genre, Mode, Volpiano, DegreesFromFinal);
    }

    /// <summary>The whole corpus: every record of every loaded source, or the catalogue
    /// melodies converted (<see cref="FromCatalogue"/>).</summary>
    public sealed record CantusChantCorpus(
        string Source,
        string License,
        ImmutableArray<CantusChantRecord> Records)
    {
        public static CantusChantCorpus FromCatalogue(CantusMelodyCorpus catalogue)
        {
            if (catalogue is null) throw new ArgumentNullException(nameof(catalogue));
            return new CantusChantCorpus(
                catalogue.Source,
                catalogue.License,
                [.. catalogue.Melodies.Select(CantusChantRecord.FromCatalogueEntry)]);
        }
    }

    /// <summary>
    /// Readings of the Cantus Database's mode field, as its field description defines
    /// them (cantusdatabase.org/description, read 2026-10-24): a digit 1–8 is the mode;
    /// "T" after the digit, written in transposition; "S" after the digit, a responsory
    /// verse sung to a special melody (not the mode's verse tone); "r", any of the simple
    /// formulas (a verse or psalm tone); "*", notation not provided; "?", the mode not
    /// identifiable, or uncertain when it follows a digit. Some sources write the final's
    /// letter instead ("G", "Gd", "Da"): the final is known, the mode is not.
    /// </summary>
    public static class CantusModeMark
    {
        /// <summary>1–8 from the mark's leading digit; 0 for every other mark.</summary>
        public static int ModeOf(string? mark)
        {
            var m = (mark ?? "").Trim();
            return m.Length > 0 && m[0] is >= '1' and <= '8' ? m[0] - '0' : 0;
        }

        public static bool IsTransposed(string? mark) => (mark ?? "").Contains('T');

        /// <summary>A responsory verse sung to a special melody, not the verse tone: "1S".."8S".</summary>
        public static bool IsSpecialVerseMelody(string? mark) => ModeOf(mark) != 0 && (mark ?? "").Contains('S');

        /// <summary>"r": one of the simple formulas (a verse tone, a psalm tone).</summary>
        public static bool IsFormula(string? mark) => (mark ?? "").Trim() == "r";

        public static bool IsUncertain(string? mark) => (mark ?? "").Contains('?');

        public static bool NotationNotProvided(string? mark) => (mark ?? "").Trim() == "*";

        /// <summary>A mark that names the final's letter (A–G) instead of a mode.</summary>
        public static bool IsFinalLetter(string? mark)
        {
            var m = (mark ?? "").Trim();
            return m.Length > 0 && m[0] is >= 'A' and <= 'G';
        }
    }

    /// <summary>Degrees from the final for a Cantus Database record (the catalogue's
    /// degrees come with the catalogue record and are kept as they are).</summary>
    public static class CantusChantDegrees
    {
        /// <summary>
        /// The parser's degrees from the mode's final (modes 1–8; unknown modes are read
        /// from D and re-based by the measurement's annex). A TRANSPOSED record is re-based
        /// so that its LAST NOTE is 0, because the database's finalis field is empty for
        /// nearly every transposed chant (2,986 of 3,139 at the 2026-10-24 download) and
        /// the mode table's final is not the written one. Stated limitation: a transposed
        /// chant that does not end on its final is then framed from its last note.
        /// </summary>
        public static ImmutableArray<int> Compute(string chantId, int mode, bool transposed, string genre, string volpiano)
        {
            if (string.IsNullOrWhiteSpace(volpiano)) return ImmutableArray<int>.Empty;
            ImmutableArray<int> steps;
            try
            {
                steps = CantusMelodyParser.Parse(chantId, mode is >= 1 and <= 8 ? mode : 0, volpiano, genre).RelativeSteps;
            }
            catch (ArgumentException)
            {
                return ImmutableArray<int>.Empty;
            }
            if (transposed && steps.Length > 0)
            {
                int last = steps[^1];
                steps = [.. steps.Select(d => d - last)];
            }
            return steps;
        }
    }

    /// <summary>The ductus and full-melody readings of <see cref="CantusMelodyEntryExtensions"/>
    /// on the one record type, with the same rule, so that the converted catalogue
    /// measures identically.</summary>
    public static class CantusChantRecordExtensions
    {
        private static readonly Regex DuctusIdPattern = new(
            @"^m(bos|scb|tha)\d+$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>A psalm-tone ductus of the catalogue (ids mbos/mscb/mtha, or a string
        /// without the two-dash syllable marks). A record without a melody is not a ductus.</summary>
        public static bool IsDuctus(this CantusChantRecord r)
        {
            if (r is null || string.IsNullOrWhiteSpace(r.ChantId)) return false;
            if (DuctusIdPattern.IsMatch(r.ChantId)) return true;
            return r.Volpiano.Length > 0 && !r.Volpiano.Contains("--", StringComparison.Ordinal);
        }

        public static bool IsFullMelody(this CantusChantRecord r) => !r.IsDuctus();

        /// <summary>The melody string holds the missing-music marker ("6------6") with
        /// pitches after it: the written melody has a gap.</summary>
        public static bool HasMissingMusicMarker(this CantusChantRecord r)
        {
            var v = r.Volpiano;
            int i = v.IndexOf('6');
            while (i >= 0)
            {
                for (int k = i + 1; k < v.Length; k++)
                    if (char.IsLetter(v[k])) return true;
                i = v.IndexOf('6', i + 1);
            }
            return false;
        }

        /// <summary>The melody string holds a section bar ("4") with pitches on both
        /// sides — in an Alleluia record, the respond and its verse divided.</summary>
        public static bool HasInteriorSectionBar(this CantusChantRecord r)
        {
            var v = r.Volpiano;
            bool pitchBefore = false;
            for (int k = 0; k < v.Length; k++)
            {
                char c = v[k];
                if (char.IsLetter(c)) { pitchBefore = true; continue; }
                if (c == '4' && pitchBefore)
                {
                    for (int j = k + 1; j < v.Length; j++)
                        if (char.IsLetter(v[j])) return true;
                }
            }
            return false;
        }
    }
}
