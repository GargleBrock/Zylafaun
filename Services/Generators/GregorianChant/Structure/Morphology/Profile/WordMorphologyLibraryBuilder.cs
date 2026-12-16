using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// Builds the word-morphology LIBRARY (D294 eighty-eighth amendment) from the measurement
/// services: the catalogue kinds from the compiled-in catalogue, but the opening and closing
/// words from the folder's antiphons (hundred-and-first and -second amendments,
/// <see cref="KindsFromTheAntiphons"/>);
/// WideBody, HighOpening and the five closing kinds from the Cantus Database corpus folder (which lives outside every
/// tree and is never shipped — so the library is generated here, by a development run,
/// and the resulting file is what ships). Rows are taken as the services measure them —
/// their outlines stand as measured (eighty-sixth amendment (4)) — with the Phase 2 shape
/// tables each row now carries; the Amen's row is counted here, with the sixty-ninth
/// amendment's balancing.
/// </summary>
public static class WordMorphologyLibraryBuilder
{
    /// <summary>Environment variable naming the path a development run writes a new library
    /// version to (the test <c>WordMorphologyLibraryTests</c>).</summary>
    public const string OutputPathVariable = "ZYLAFAUN_WORD_MORPHOLOGY_LIBRARY";

    /// <summary>The serializer settings of the shipped files and of the fingerprint: compact,
    /// a generated file is never read or edited by hand.</summary>
    public static readonly JsonSerializerOptions FileJson = new() { WriteIndented = false };

    /// <summary>
    /// D294 hundred-and-first amendment (his "1, build it" 2026-11-28): the catalogue kinds whose
    /// rows are counted from the Cantus Database folder's ANTIPHONS (psalm-tone ending removed)
    /// instead of the compiled-in catalogue — the opening word, whose catalogue rows came from
    /// Alleluias, Benedicamus and hymns and ran about twice the antiphons' length (library
    /// version 8); the hundred-and-second (his "1, build it" the same day, version 9): the
    /// closing word too, with its Gregorian closing figures. Every other catalogue kind is still
    /// counted from the catalogue.
    /// </summary>
    public static readonly ImmutableHashSet<string> KindsFromTheAntiphons =
        [nameof(MelodicSegmentKind.Initium), nameof(MelodicSegmentKind.Termination)];
    private static readonly JsonSerializerOptions CanonicalJson = new() { WriteIndented = false };

    private static readonly Regex Integer = new(@"-?\d+", RegexOptions.Compiled);

    public static WordMorphologyLibrary Build(
        CantusChantCorpus catalogue,
        CantusChantCorpus? cantusFolder,
        int version,
        WordMorphologyMeasurementOptions? options = null,
        GregoBaseAccentList? accents = null)
    {
        if (catalogue is null) throw new ArgumentNullException(nameof(catalogue));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;
        var rows = new List<WordMorphologyLibraryRow>();

        var catalogueReport = WordMorphologyMeasurementService.Measure(catalogue, opt);
        var cadenceIndex = CadenceCellIndexService.Build(catalogue, opt);
        rows.AddRange(catalogueReport.Rows
            .Select(r => FromMeasured(r, GregorianFiguresOf(cadenceIndex, r), "final"))
            .OfType<WordMorphologyLibraryRow>());
        string countedFrom = $"the compiled-in Cantus Index catalogue ({catalogue.Source})";

        if (cantusFolder is not null)
        {
            var verses = VerseMorphologyMeasurementService.Measure(cantusFolder, opt);
            rows.AddRange(verses.Rows.Where(r => r.Kind == VerseMorphologyMeasurementService.WideBodyKind)
                .Select(r => FromMeasured(r, null, null)).OfType<WordMorphologyLibraryRow>());

            var opening = VerseOpeningMeasurementService.Measure(cantusFolder, opt);
            rows.AddRange(opening.Rows.Select(r => FromMeasured(r,
                    opening.Figures.Where(f => f.Scope == r.Scope)
                        .SelectMany(f => f.Recurring)
                        .Select(c => new WordMorphologyFigure(DegreesOf(c.Figure), c.Verses)),
                    "final"))
                .OfType<WordMorphologyLibraryRow>());

            var closing = VerseClosingMeasurementService.Measure(cantusFolder, opt);
            rows.AddRange(closing.Rows.Select(r => FromMeasured(r,
                    closing.Figures.Where(f => f.Kind == r.Kind && f.Scope == r.Scope)
                        .SelectMany(f => f.Recurring)
                        .Select(c => new WordMorphologyFigure(DegreesOf(c.Figure), c.Verses)),
                    "own landing"))
                .OfType<WordMorphologyLibraryRow>());

            var differentiae = ConjunctiveClosureMeasurementService.Measure(cantusFolder, opt);
            rows.AddRange(differentiae.Rows.Select(r => FromMeasured(r,
                    differentiae.Tables.Where(t => r.Scope == $"mode {t.Mode}")
                        .SelectMany(t => t.Endings)
                        .Select(e => new WordMorphologyFigure(DegreesOf(e.Ending), e.Units)),
                    "final"))
                .OfType<WordMorphologyLibraryRow>());

            rows.Add(AmenRow(AmenMorphologyMeasurementService.Measure(cantusFolder, options: opt), opt));
            countedFrom += $", and the Cantus Database corpus folder ({cantusFolder.Source})";

            // D294 hundred-and-first and hundred-and-second amendments: the kinds in
            // KindsFromTheAntiphons (the opening and the closing word) are counted from the
            // folder's antiphons, psalm-tone ending removed, as the register is, in place of the
            // catalogue (1,407 whole melodies, 85 of them antiphons); a cadence row's Gregorian
            // closing figures from the same antiphons' cadences.
            var antiphons = new CantusChantCorpus(cantusFolder.Source, cantusFolder.License,
                [.. WordRegisterMeasurement.Antiphons(cantusFolder)]);
            var antiphonReport = WordMorphologyMeasurementService.Measure(antiphons, opt);
            var antiphonCadences = CadenceCellIndexService.Build(antiphons, opt);
            rows.RemoveAll(r => KindsFromTheAntiphons.Contains(r.Kind));
            rows.AddRange(antiphonReport.Rows
                .Where(r => KindsFromTheAntiphons.Contains(r.Kind))
                .Select(r => FromMeasured(r, GregorianFiguresOf(antiphonCadences, r), "final"))
                .OfType<WordMorphologyLibraryRow>());
            countedFrom += "; the opening word (Initium) and the closing word (Termination, with its closing figures) from the folder's antiphons, psalm-tone ending removed";
        }

        // D294 ninety-seventh amendment: each mode's register, from the antiphons of the folder.
        ImmutableArray<WordRegisterTables> register = cantusFolder is null ? [] : WordRegisterMeasurement.Measure(cantusFolder, opt);

        // D462 fourth amendment: the syllable tables, from the same antiphons, their accents by spelling
        // and, where given, from the books (version 14 on).
        WordSyllableTables? syllables = cantusFolder is null ? null : WordSyllableMeasurement.Measure(cantusFolder, accents, opt);

        var ordered = rows.OrderBy(r => r.Kind, StringComparer.Ordinal).ThenBy(r => r.Mode).ToImmutableArray();
        return new WordMorphologyLibrary
        {
            Version = version,
            Fingerprint = FingerprintOf(ordered),
            CountedFrom = countedFrom,
            Rows = ordered,
            Register = register,
            RegisterCountedFrom = register.IsEmpty ? null
                : $"the antiphons of the Cantus Database corpus folder ({cantusFolder!.Source}), psalm-tone ending removed, words by the corpus classifier",
            RegisterFingerprint = register.IsEmpty ? null : RegisterFingerprintOf(register),
            Syllables = syllables,
            SyllablesCountedFrom = syllables is null ? null
                : $"the antiphons of the Cantus Database corpus folder ({cantusFolder!.Source}), psalm-tone ending removed, each word's manuscript text divided by the rules of Latin syllables and laid on its syllables; accents by spelling, else "
                  + (accents is null ? "unknown" : $"from {accents.Source}"),
            SyllablesFingerprint = syllables is null ? null : SyllablesFingerprintOf(syllables),
        };
    }

    /// <summary>The SHA-256, in hexadecimal, of the rows written in canonical form.</summary>
    public static string FingerprintOf(ImmutableArray<WordMorphologyLibraryRow> rows)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(rows, CanonicalJson));
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    /// <summary>The SHA-256, in hexadecimal, of the register tables written in canonical form.</summary>
    public static string RegisterFingerprintOf(ImmutableArray<WordRegisterTables> register)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(register, CanonicalJson));
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    /// <summary>The SHA-256, in hexadecimal, of the syllable tables written in canonical form.</summary>
    public static string SyllablesFingerprintOf(WordSyllableTables syllables)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(syllables, CanonicalJson));
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static string Serialize(WordMorphologyLibrary library) => JsonSerializer.Serialize(library, FileJson);

    public static WordMorphologyLibrary? Deserialize(string json) => JsonSerializer.Deserialize<WordMorphologyLibrary>(json, FileJson);

    /// <summary>A measured row as a library row; null for a row with no words or a scope
    /// that is not one mode or all modes (the mode-0 annex, the verse classes).</summary>
    private static WordMorphologyLibraryRow? FromMeasured(
        MeasuredWordKindRow r, IEnumerable<WordMorphologyFigure>? figures, string? figuresCountedFrom)
    {
        int? mode = ModeOf(r.Scope);
        if (mode is null || r.UnitCount == 0 || r.ShapeTables is null) return null;
        ImmutableArray<WordMorphologyFigure> kept = figures is null ? [] : [.. figures.Where(f => f.Degrees.Length > 0)];
        return new WordMorphologyLibraryRow
        {
            Kind = r.Kind,
            Mode = mode.Value,
            Units = r.UnitCount,
            EntryAnchor = r.EntryAnchorName,
            ExitAnchor = r.ExitAnchorName,
            NoteCount = Weighted(r.NoteCountHistogram),
            Entry = Weighted(r.EntryHistogram),
            Exit = Weighted(r.ExitHistogram),
            RegisterBand = [.. r.RegisterBandCounts.Select(b => (double)b.Count)],
            Shapes = r.ShapeTables,
            Figures = kept,
            FiguresCountedFrom = kept.IsEmpty ? null : figuresCountedFrom,
        };
    }

    /// <summary>
    /// The GREGORIAN CLOSING FIGURES of a cadence row (D294 twenty-eighth amendment, D393
    /// second clarification, ninety-third amendment): the cadence cell index's last three
    /// notes up to and including the landing, read across word boundaries, each with its
    /// corpus count as its weight, degrees from the final — for Mediatio, the interior close
    /// on the final and the Termination ending the melody, in modes 1–8; null for every other
    /// row and for the all-modes rows (a figure counted from the final does not pool across
    /// modes, ninety-second amendment).
    /// </summary>
    private static IEnumerable<WordMorphologyFigure>? GregorianFiguresOf(CadenceCellIndex index, MeasuredWordKindRow r)
    {
        int? mode = ModeOf(r.Scope);
        if (mode is not (>= 1 and <= 8)) return null;
        var m = index.Modes.FirstOrDefault(x => x.Mode == mode);
        if (m is null) return null;
        var kind = r.Kind switch
        {
            nameof(MelodicSegmentKind.Mediatio) => m.Mediatio,
            nameof(MelodicSegmentKind.Termination) => m.Termination,
            WordProfileRow.InteriorCloseRow => m.InteriorTermination,
            _ => null,
        };
        return kind?.Last3.Select(e => new WordMorphologyFigure(e.Degrees, e.Count));
    }

    private static int? ModeOf(string scope)
        => scope == "global" ? 0
        : scope.StartsWith("mode ", StringComparison.Ordinal) && int.TryParse(scope.AsSpan(5), out int m) && m is >= 1 and <= 8 ? m
        : null;

    private static ImmutableArray<WeightedCount> Weighted(ImmutableArray<DegreeCount> histogram)
        => [.. histogram.Select(h => new WeightedCount(h.Value, h.Count))];

    private static ImmutableArray<int> DegreesOf(string figure)
        => [.. Integer.Matches(figure).Select(m => int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>
    /// The Amen's one row (seventieth amendment), counted from its units with the sixty-ninth
    /// amendment's balancing — repeats within a manuscript once, each manuscript one equal
    /// weight — the weights then RESCALED to sum to the kept units, so the row enters a blend
    /// with its true number of words. Entry from the Amen's own landing; exit (the landing)
    /// from the final where the record frames it; the join is not known (the units do not
    /// carry the note before them) and is left empty.
    /// </summary>
    private static WordMorphologyLibraryRow AmenRow(AmenMorphologyReport report, WordMorphologyMeasurementOptions opt)
    {
        var balanced = SourceBalancing.Balance(report.Units, u => u.Source, u => u.ShapeKey,
            report.CollapseRepeatsWithinSource, report.WeightBySource);
        double total = balanced.Sum(b => b.Weight);
        double scale = total > 0 ? balanced.Length / total : 0;

        var noteCount = new Dictionary<int, double>();
        var entry = new Dictionary<int, double>();
        var exit = new Dictionary<int, double>();
        var register = new double[3];
        var shapes = new WordShapeTableAccumulator();
        foreach (var b in balanced)
        {
            var u = b.Unit;
            double w = b.Weight * scale;
            int[] fromLanding = [.. u.FromLanding];
            if (fromLanding.Length == 0) continue;
            Add(noteCount, fromLanding.Length, w);
            Add(entry, fromLanding[0], w);
            bool finalKnown = u.LandingFromFinal is not null;
            int offset = u.LandingFromFinal ?? 0;
            int[] degrees = [.. fromLanding.Select(d => d + offset)];
            if (finalKnown)
            {
                Add(exit, offset, w);
                double mean = degrees.Average();
                register[mean <= opt.RegisterLowMax ? 0 : mean <= opt.RegisterMidMax ? 1 : 2] += w;
            }
            shapes.Add(degrees,
                WordMorphologyMeasurementService.ClassifyContour(degrees, opt),
                WordMorphologyMeasurementService.ApexThirdOf(degrees, opt),
                previousNote: null, finalKnown, w, opt.LevelAmbitusMax);
        }

        return new WordMorphologyLibraryRow
        {
            Kind = nameof(MelodicSegmentKind.EmphaticFinalisLandingClosure),
            Mode = 0,
            Units = balanced.Length,
            EntryAnchor = "own landing",
            ExitAnchor = "final",
            NoteCount = Histogram(noteCount),
            Entry = Histogram(entry),
            Exit = Histogram(exit),
            RegisterBand = [.. register],
            Shapes = shapes.Reduce(),
            Figures = [.. report.Balanced.LastThree.Select(f =>
                new WordMorphologyFigure(DegreesOf(f.Figure), f.Share * balanced.Length))],
            FiguresCountedFrom = "own landing",
        };
    }

    private static void Add(Dictionary<int, double> d, int value, double weight)
        => d[value] = d.GetValueOrDefault(value) + weight;

    private static ImmutableArray<WeightedCount> Histogram(Dictionary<int, double> d)
        => [.. d.OrderBy(kv => kv.Key).Select(kv => new WeightedCount(kv.Key, kv.Value))];
}
