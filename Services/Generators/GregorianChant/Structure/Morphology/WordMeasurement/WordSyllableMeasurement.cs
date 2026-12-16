using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// COUNTS THE SYLLABLE TABLES (D462 third and fourth amendments) in the antiphons of the Cantus
/// Database folder (<see cref="WordRegisterMeasurement.Antiphons"/>: whole melodies in modes 1–8,
/// psalm-tone ending removed). Each word's notes, and what each begins, come from the Volpiano's
/// divisions (two dashes or more begin a syllable, one a neume inside it, three or a division mark
/// a word); its kind from the corpus classifier. Its text is the manuscript's (the text the
/// melody is laid under; the standardized text where there is none), divided by
/// <see cref="LatinSyllables"/> up to the psalm-tone ending: where the antiphon has as many text
/// words as melody words and a word as many syllables in both, the word is laid on its text, and
/// its accent is the spelling's (<see cref="LatinSyllables.AccentFromEndByRule"/>) or else the
/// books' (<see cref="GregoBaseAccentList"/>, when given).
/// </summary>
public static class WordSyllableMeasurement
{
    public const int MoveCap = 4;

    /// <summary>One text word of an antiphon as the measurement reads it: its mode, the classifier's
    /// unit it belongs to (numbered in the antiphon; -1 where none) and that unit's kind (null where
    /// none: the antiphon could not be classified), its notes from the final, what each begins, each
    /// note's syllable (0 the first), its accent from the end where known, and whether its text lay
    /// on its syllables and the spelling settled the accent.</summary>
    public sealed record AntiphonWord(int Antiphon, int Mode, int Unit, string? Kind, int[] Degrees, int[] Begins, int[] SyllableOf,
        int Syllables, int? AccentFromEnd, bool LaidOnText, bool AccentBySpelling, bool Last);

    /// <summary>Every word of the folder's antiphons, in order.</summary>
    public static IEnumerable<AntiphonWord> Words(CantusChantCorpus cantusFolder, GregoBaseAccentList? accents,
        WordMorphologyMeasurementOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(cantusFolder);
        var opt = options ?? WordMorphologyMeasurementOptions.Default;
        var seg = CorpusMeasurementOptions.Default;
        var cad = CadenceDetectionTable.CreateDefault();
        int antiphon = -1;
        foreach (var melody in WordRegisterMeasurement.Antiphons(cantusFolder))
        {
            var degrees = melody.DegreesFromFinal;
            int n = degrees.Length;
            string volpiano = melody.Volpiano ?? "";
            var wordOf = CantusMelodyParser.WordIndexPerNote(volpiano);
            var syllableOf = CantusMelodyParser.SyllableIndexPerNote(volpiano);
            var spans = CantusMelodyParser.PitchCharSpans(volpiano);
            if (n < 2 || wordOf.Length != n || syllableOf.Length != n || spans.Length != n) continue;
            antiphon++;

            // the classifier's unit, and its kind, of the word each note belongs to
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, seg, cad);
            var kindOf = new string?[n];
            var unitOf = new int[n];
            Array.Fill(unitOf, -1);
            if (c.PositionallyClassified)
            {
                int unit = 0;
                foreach (var u in c.Units.Where(u => u.ChainPosition is null))
                {
                    foreach (int i in u.NoteIndices)
                        if (i >= 0 && i < n && kindOf[i] is null) { kindOf[i] = u.Kind.ToString(); unitOf[i] = unit; }
                    unit++;
                }
            }

            var text = TextWords(melody);
            var groups = Enumerable.Range(0, n).GroupBy(i => wordOf[i]).OrderBy(g => g.Key).Select(g => g.ToArray()).ToList();
            bool textFits = text.Count == groups.Count;
            for (int w = 0; w < groups.Count; w++)
            {
                var idx = groups[w];
                int m = idx.Length;
                var d = idx.Select(i => degrees[i]).ToArray();
                var begins = new int[m];
                var syl = new int[m];
                for (int k = 0; k < m; k++)
                {
                    syl[k] = syllableOf[idx[k]] - syllableOf[idx[0]];
                    begins[k] = k == 0 || syl[k] != syl[k - 1] ? NeumeContext.BeginsSyllable
                        : spans[idx[k]].LeadingDashes >= 1 ? NeumeContext.BeginsNeume : NeumeContext.BeginsNothing;
                }
                int syllables = syl[^1] + 1;
                int? accent = null;
                bool laid = textFits && text[w].Length == syllables, spelled = false;
                if (laid)
                {
                    accent = LatinSyllables.AccentFromEndByRule(text[w]);
                    spelled = accent is not null;
                    if (accent is null && accents?.AccentFromEnd(string.Concat(text[w]), syllables) is int listed && listed <= syllables)
                        accent = listed;
                }
                yield return new AntiphonWord(antiphon, melody.Mode, unitOf[idx[0]], kindOf[idx[0]], d, begins, syl, syllables, accent, laid, spelled,
                    w == groups.Count - 1);
            }
        }
    }

    public static WordSyllableTables Measure(CantusChantCorpus cantusFolder, GregoBaseAccentList? accents,
        WordMorphologyMeasurementOptions? options = null)
    {
        var unitLayouts = new Dictionary<(string Kind, int Notes, string Words), double>();
        var wordAccents = new Dictionary<(string Kind, int Syllables, int Accent), double>();
        (int Antiphon, int Unit, string Kind) open = (-1, -1, "");
        int openNotes = 0;
        var openWords = new List<int>();
        void CloseUnit()
        {
            if (openWords.Count > 0)
            {
                var key = (open.Kind, openNotes, string.Join(" ", openWords));
                unitLayouts[key] = unitLayouts.GetValueOrDefault(key) + 1;
            }
            openWords.Clear();
            openNotes = 0;
        }
        var steps = new Dictionary<(int Begins, int Line, int Prefix, int? Place, bool Last, int Move, int Next), double>();
        var layouts = new Dictionary<(string Shape, string Begins, int Syllables, int? Accent), double>();
        int antiphons = 0, words = 0, laid = 0, bySpelling = 0, fromBooks = 0;

        foreach (var word in Words(cantusFolder, accents, options))
        {
            antiphons = word.Antiphon + 1;
            words++;
            var d = word.Degrees;
            var begins = word.Begins;
            var syl = word.SyllableOf;
            int m = d.Length, syllables = word.Syllables;
            int? accent = word.AccentFromEnd;
            if (word.LaidOnText) laid++;
            if (accent is not null) { if (word.AccentBySpelling) bySpelling++; else fromBooks++; }
            string? kind = word.Kind;
            // the unit's text words, one after another; and each word's accent
            if (kind is null || word.Unit < 0 || (word.Antiphon, word.Unit, kind) != open) CloseUnit();
            if (kind is not null && word.Unit >= 0)
            {
                open = (word.Antiphon, word.Unit, kind);
                openWords.Add(syllables);
                openNotes += m;
                if (accent is int known && syllables >= 3)
                {
                    var ak = (kind, syllables, known);
                    wordAccents[ak] = wordAccents.GetValueOrDefault(ak) + 1;
                }
            }

            // each step inside the word, and after its last note the word's end
            int prefix = 0;
            int? accentIndex = accent is int a ? syllables - a : null;
            for (int t = 0; t < m; t++)
            {
                int line = t == 0 ? 0 : WordShapeTableAccumulator.PreviousMoveLineOf(d[t] - d[t - 1]);
                if (begins[t] != NeumeContext.BeginsNothing) prefix = 0;
                int? place = accentIndex is int ai ? Math.Clamp(syl[t] - ai, -2, 2) : null;
                bool lastSyllable = syl[t] == syllables - 1;
                bool ends = t == m - 1;
                int move = ends ? 0 : Math.Clamp(d[t + 1] - d[t], -MoveCap, MoveCap);
                int next = ends ? NeumeContext.EndsWord : begins[t + 1];
                var sk = (begins[t], line, prefix, place, lastSyllable, move, next);
                steps[sk] = steps.GetValueOrDefault(sk) + 1;
                if (!ends)
                    prefix = next == NeumeContext.BeginsNothing ? NeumeContext.Append(prefix, NeumeContext.DirectionOf(d[t + 1] - d[t])) : 0;
            }

            // a cadence word's last notes on its syllables
            if (kind is not null && ClosingFigures.IsCadenceRow(kind))
            {
                int k0 = Math.Max(0, m - 3);
                string shape = string.Join(" ", d[k0..].Select(x => x - d[^1]));
                string b = string.Join(" ", begins[k0..]);
                var lk = (shape, b, Math.Min(3, syllables), accent);
                layouts[lk] = layouts.GetValueOrDefault(lk) + 1;
            }
        }

        CloseUnit();

        return new WordSyllableTables
        {
            UnitLayouts = [.. unitLayouts.OrderBy(kv => kv.Key.Kind, StringComparer.Ordinal).ThenBy(kv => kv.Key.Notes)
                .ThenBy(kv => kv.Key.Words, StringComparer.Ordinal)
                .Select(kv => new UnitLayoutRow(kv.Key.Kind, kv.Key.Notes, Ints(kv.Key.Words), kv.Value))],
            WordAccents = [.. wordAccents.OrderBy(kv => kv.Key.Kind, StringComparer.Ordinal).ThenBy(kv => kv.Key.Syllables)
                .ThenBy(kv => kv.Key.Accent)
                .Select(kv => new WordAccentRow(kv.Key.Kind, kv.Key.Syllables, kv.Key.Accent, kv.Value))],
            NoteSteps = [.. steps.OrderBy(kv => kv.Key.Begins).ThenBy(kv => kv.Key.Line).ThenBy(kv => kv.Key.Prefix)
                .ThenBy(kv => kv.Key.Place ?? 9).ThenBy(kv => kv.Key.Last).ThenBy(kv => kv.Key.Move).ThenBy(kv => kv.Key.Next)
                .Select(kv => new NoteStepRow(kv.Key.Begins, kv.Key.Line, NeumeContext.Name(kv.Key.Prefix), kv.Key.Place,
                    kv.Key.Last, kv.Key.Move, kv.Key.Next, kv.Value))],
            FigureLayouts = [.. layouts.OrderBy(kv => kv.Key.Shape, StringComparer.Ordinal).ThenBy(kv => kv.Key.Begins, StringComparer.Ordinal)
                .ThenBy(kv => kv.Key.Syllables).ThenBy(kv => kv.Key.Accent ?? 0)
                .Select(kv => new FigureLayoutRow(Ints(kv.Key.Shape), Ints(kv.Key.Begins), kv.Key.Syllables, kv.Key.Accent, kv.Value))],
            Antiphons = antiphons,
            Words = words,
            WordsLaidOnTheirText = laid,
            AccentsBySpelling = bySpelling,
            AccentsFromTheBooks = fromBooks,
        };
    }

    private static ImmutableArray<int> Ints(string s) => [.. s.Split(' ').Select(int.Parse)];

    /// <summary>The antiphon's text words, each as its syllables, up to the psalm-tone ending: the
    /// manuscript's text, the standardized text where it has none; a token holding the division
    /// sign "|" is skipped.</summary>
    public static List<string[]> TextWords(CantusChantRecord melody)
    {
        string text = !string.IsNullOrWhiteSpace(melody.TextManuscript) ? melody.TextManuscript : melody.Text ?? "";
        var result = new List<string[]>();
        foreach (var token in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Contains('|'))
            {
                if (token.Contains("euouae", StringComparison.OrdinalIgnoreCase)) break;
                continue;
            }
            var syllables = LatinSyllables.Syllabify(token);
            if (syllables.Length == 0) continue;
            if (string.Concat(syllables) == "euouae") break;
            result.Add(syllables);
        }
        return result;
    }
}
