using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>Where a verse opening ends, by the Initium rule applied to the verse.</summary>
public enum VerseOpeningEnd
{
    /// <summary>At the word holding the verse's first note on the recitation axis.</summary>
    AxisContact,
    /// <summary>Before the first Tenor unit, which begins at or before the axis contact.</summary>
    BeforeTenor,
    /// <summary>The verse never touches the axis before its last word: the first word alone.</summary>
    FirstWordNoAxis
}

/// <summary>One measured verse opening.</summary>
public sealed record VerseOpeningUnit(
    CantusChantRecord Record,
    string Genre,
    int Mode,
    int Axis,
    ImmutableArray<int> NoteIndices,
    ImmutableArray<int> VerseNoteIndices,
    int Words,
    VerseOpeningEnd End)
{
    /// <summary>The verse's first <paramref name="n"/> notes from the final, whatever the
    /// unit's length; null when the verse is shorter.</summary>
    public ImmutableArray<int>? StartFigure(int n)
        => VerseNoteIndices.Length < n ? null : [.. VerseNoteIndices.Take(n).Select(i => Record.DegreesFromFinal[i])];
}

/// <summary>One scope's opening figures: those in <see cref="VerseOpeningMeasurementService.MinFigureVerses"/>
/// or more verses, and whether the scope draws on its own table (enough verses) or the all-modes one.</summary>
public sealed record OpeningFigureTable(
    string Scope,
    int Verses,
    bool OwnTable,
    ImmutableArray<ClosingFigureCount> Recurring,
    int VersesCovered);

public sealed record VerseOpeningScopeExtras(
    string Scope,
    int Units,
    int WordsMedian,
    int EndsAtAxisContact,
    int EndsBeforeTenor,
    int FirstWordNoAxis,
    int FirstNoteOnFinal);

public sealed record VerseOpeningReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }
    public required string CorpusSource { get; init; }
    public required int Records { get; init; }
    public required ImmutableArray<CountBucket> CandidatesByGenre { get; init; }
    public required ImmutableArray<CountBucket> ExcludedMissingMusic { get; init; }
    public required ImmutableArray<CountBucket> ExcludedUnderTwentyNotes { get; init; }
    public required ImmutableArray<CountBucket> ExcludedModeUnknown { get; init; }
    public required ImmutableArray<CountBucket> ExcludedTransposed { get; init; }
    public required int AlleluiasWithoutSectionBar { get; init; }
    public required ImmutableArray<CountBucket> UnitsByGenre { get; init; }
    public required ImmutableArray<VerseOpeningUnit> Units { get; init; }
    public required ImmutableArray<MeasuredWordKindRow> Rows { get; init; }
    public required ImmutableArray<VerseOpeningScopeExtras> Extras { get; init; }
    public required ImmutableArray<OpeningFigureTable> Figures { get; init; }
}

/// <summary>
/// The HighOpening — the verse's opening — over the Cantus Database corpus folder, as
/// D294 fifty-seventh to fifty-ninth amendments define it: entry and exit from the
/// FINAL; the unit is the INITIUM RULE applied to the verse — its leading words through
/// the word holding the first note on the recitation axis (the mode's tenor), stopping
/// before the first Tenor unit; a verse that never touches the axis before its last
/// word (the Termination) keeps its first word alone. The population: gradual verses (GrV),
/// the Alleluia's verse after its first section bar (Al) and the separate Alleluia-verse
/// records (AlV), 20+ notes, a mode digit, no missing-music marker, transposed records
/// out. The seed figures: the verse's first three notes from the final, those in
/// <see cref="MinFigureVerses"/>+ verses, per mode where the mode has MinUnitsPerRow
/// verses, the all-modes table otherwise (fifty-ninth amendment). Words are read by the
/// parser's word walk. A convention, named: the Initium rule's stop before the first
/// Mediatio is NOT applied, since the cadence detection runs on the morpheme tokenizer,
/// which misreads these records (ISS-249). Rendered by the test to
/// <c>Design, etc/VERSE_OPENING_ROWS.md</c> when <c>ZYLAFAUN_VERSE_OPENING_REPORT</c>
/// names a path. Aggregate statistics only (D288).
/// </summary>
public static class VerseOpeningMeasurementService
{
    public const string Kind = nameof(MelodicSegmentKind.HighOpening);
    public const int MinVerseNotes = 20;
    public const int MinFigureVerses = 3;
    public const int FigureNotes = 3;
    public const string AlleluiaVerseLabel = "Al verse";

    public static VerseOpeningReport Measure(CantusChantCorpus corpus, WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;

        var candidates = new Dictionary<string, int>();
        var missingMusic = new Dictionary<string, int>();
        var underTwenty = new Dictionary<string, int>();
        var modeUnknown = new Dictionary<string, int>();
        var transposed = new Dictionary<string, int>();
        var unitsByGenre = new Dictionary<string, int>();
        int alleluiasWithoutBar = 0;
        var units = new List<VerseOpeningUnit>();

        void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int c) ? c + 1 : 1;

        foreach (var r in corpus.Records)
        {
            string? label = r.Genre switch { "GrV" => "GrV", "AlV" => "AlV", "Al" => AlleluiaVerseLabel, _ => null };
            if (label is null || !r.HasMelody || !r.IsFullMelody()) continue;
            Count(candidates, label);
            if (r.HasMissingMusicMarker()) { Count(missingMusic, label); continue; }

            int start = 0, end = r.DegreesFromFinal.Length;
            if (r.Genre == "Al")
            {
                var range = VerseMorphologyMeasurementService.AlleluiaVerseRange(r);
                if (range is null) { alleluiasWithoutBar++; continue; }
                (start, end) = range.Value;
            }
            if (end - start < MinVerseNotes) { Count(underTwenty, label); continue; }
            if (r.Mode == 0) { Count(modeUnknown, label); continue; }
            if (r.Transposed) { Count(transposed, label); continue; }

            var wordOf = CantusMelodyParser.WordIndexPerNote(r.Volpiano);
            if (wordOf.Length != r.DegreesFromFinal.Length) { Count(modeUnknown, label); continue; }

            var unit = OpeningOf(r, label, start, end, wordOf, opt);
            Count(unitsByGenre, label);
            units.Add(unit);
        }

        var rows = ImmutableArray.CreateBuilder<MeasuredWordKindRow>();
        var extras = ImmutableArray.CreateBuilder<VerseOpeningScopeExtras>();
        var figures = ImmutableArray.CreateBuilder<OpeningFigureTable>();
        void Scope(string scope, List<VerseOpeningUnit> scoped, bool isMode)
        {
            if (scoped.Count == 0 && scope != "global") return;
            AddScope(scope, scoped, opt, rows, extras);
            figures.Add(FigureTableOf(scope, scoped, ownTable: !isMode || scoped.Count >= opt.MinUnitsPerRow));
        }
        Scope("global", units, isMode: false);
        for (int mode = 1; mode <= 8; mode++)
            Scope($"mode {mode}", units.Where(u => u.Mode == mode).ToList(), isMode: true);
        foreach (string genre in new[] { "GrV", AlleluiaVerseLabel, "AlV" })
            Scope(genre, units.Where(u => u.Genre == genre).ToList(), isMode: false);

        static ImmutableArray<CountBucket> BucketsOf(Dictionary<string, int> d)
            => [.. d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new CountBucket(kv.Key, kv.Value))];

        return new VerseOpeningReport
        {
            Options = opt,
            CorpusSource = corpus.Source,
            Records = corpus.Records.Length,
            CandidatesByGenre = BucketsOf(candidates),
            ExcludedMissingMusic = BucketsOf(missingMusic),
            ExcludedUnderTwentyNotes = BucketsOf(underTwenty),
            ExcludedModeUnknown = BucketsOf(modeUnknown),
            ExcludedTransposed = BucketsOf(transposed),
            AlleluiasWithoutSectionBar = alleluiasWithoutBar,
            UnitsByGenre = BucketsOf(unitsByGenre),
            Units = [.. units],
            Rows = rows.ToImmutable(),
            Extras = extras.ToImmutable(),
            Figures = figures.ToImmutable()
        };
    }

    /// <summary>The Initium rule on one verse — notes [start, end) of the record.</summary>
    public static VerseOpeningUnit OpeningOf(
        CantusChantRecord r, string genre, int start, int end, ImmutableArray<int> wordOf, WordMorphologyMeasurementOptions opt)
    {
        var d = r.DegreesFromFinal;
        int axis = MeasurementReferenceDegrees.RecitationAxisOf(r);

        // The verse's words, in order, as note-index lists.
        var words = new List<List<int>>();
        for (int i = start; i < end; i++)
        {
            if (words.Count == 0 || wordOf[i] != wordOf[i - 1]) words.Add([]);
            words[^1].Add(i);
        }

        // The axis contact is sought before the last word (the Termination): a verse whose
        // first axis note lies in its last word keeps its first word alone.
        int contact = words.Take(Math.Max(0, words.Count - 1)).ToList().FindIndex(w => w.Any(i => d[i] == axis));
        int stop = contact < 0 ? 0 : contact;
        var why = contact < 0 ? VerseOpeningEnd.FirstWordNoAxis : VerseOpeningEnd.AxisContact;

        // The first Tenor unit: a run of interior words each mostly on the axis, of
        // TenorUnitMinNotes or more together (the classifier's rule).
        int firstTenor = -1;
        for (int w = 1; w < words.Count - 1 && firstTenor < 0; w++)
        {
            if (!Recitational(words[w])) continue;
            int runEnd = w, notes = words[w].Count;
            while (runEnd + 1 < words.Count - 1 && Recitational(words[runEnd + 1])) notes += words[++runEnd].Count;
            if (notes >= opt.TenorUnitMinNotes) firstTenor = w;
            else w = runEnd;
        }
        if (contact >= 0 && firstTenor >= 1 && firstTenor - 1 < stop) { stop = firstTenor - 1; why = VerseOpeningEnd.BeforeTenor; }

        ImmutableArray<int> notesOfUnit = [.. words.Take(stop + 1).SelectMany(w => w)];
        return new VerseOpeningUnit(r, genre, r.Mode, axis, notesOfUnit, [.. Enumerable.Range(start, end - start)], stop + 1, why);

        bool Recitational(List<int> word)
            => word.Count > 0 && (double)word.Count(i => d[i] == axis) / word.Count >= opt.TenorMorphemeAxisShare;
    }

    private static void AddScope(
        string scope, List<VerseOpeningUnit> units, WordMorphologyMeasurementOptions opt,
        ImmutableArray<MeasuredWordKindRow>.Builder rows, ImmutableArray<VerseOpeningScopeExtras>.Builder extras)
    {
        var acc = new WordMorphologyMeasurementService.KindAccumulator();
        foreach (var u in units)
        {
            var unit = new ClassifiedWordUnit(MelodicSegmentKind.HighOpening, u.NoteIndices, SyllableCount: 0, MaxSyllableMelisma: 0, NextNoteIndex: null);
            WordMorphologyMeasurementService.AccumulateUnit(
                acc, unit, u.Record.DegreesFromFinal, u.Axis, u.Record.ChantId, opt, ImmutableArray<StoredFlatClass>.Empty);
        }
        rows.Add(WordMorphologyMeasurementService.ReduceRow(Kind, scope, acc, opt));

        var words = units.Select(u => u.Words).OrderBy(w => w).ToList();
        extras.Add(new VerseOpeningScopeExtras(
            scope, units.Count,
            words.Count == 0 ? 0 : words[(words.Count - 1) / 2],
            units.Count(u => u.End == VerseOpeningEnd.AxisContact),
            units.Count(u => u.End == VerseOpeningEnd.BeforeTenor),
            units.Count(u => u.End == VerseOpeningEnd.FirstWordNoAxis),
            units.Count(u => u.Record.DegreesFromFinal[u.VerseNoteIndices[0]] == 0)));
    }

    private static OpeningFigureTable FigureTableOf(string scope, List<VerseOpeningUnit> units, bool ownTable)
    {
        var withFigure = units.Select(u => (u, Figure: u.StartFigure(FigureNotes))).Where(x => x.Figure is not null).ToList();
        var recurring = withFigure
            .GroupBy(x => string.Join(",", x.Figure!.Value), StringComparer.Ordinal)
            .Where(g => g.Count() >= MinFigureVerses)
            .Select(g => new ClosingFigureCount(g.Key, g.Count(), g.Select(x => x.u.Record.Source).Distinct(StringComparer.Ordinal).Count()))
            .OrderByDescending(f => f.Verses).ThenBy(f => f.Figure, StringComparer.Ordinal)
            .ToImmutableArray();
        return new OpeningFigureTable(scope, withFigure.Count, ownTable, recurring, recurring.Sum(f => f.Verses));
    }

    // ── Rendering ───────────────────────────────────────────────────────────

    public static string RenderMarkdown(VerseOpeningReport report)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = report.Options;
        var sb = new StringBuilder();
        sb.AppendLine("# Verse opening rows — HighOpening");
        sb.AppendLine();
        sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} over {report.CorpusSource} ({report.Records} records, the corpus folder). " +
                      "D294 fifty-seventh to fifty-ninth amendments: entry and exit from the FINAL; the unit is the Initium rule applied to the verse — " +
                      "its leading words through the word holding the first note on the recitation axis (the mode's tenor), stopping before the first Tenor unit; " +
                      "a verse that never touches the axis before its last word keeps its first word alone. Gradual verses, the Alleluia's verse " +
                      $"after its first section bar, the separate Alleluia-verse records; {MinVerseNotes}+ notes, a mode digit, no missing-music marker, transposed out. " +
                      $"Seed figures: the verse's first {FigureNotes} notes from the final, those in {MinFigureVerses}+ verses; a mode with {o.MinUnitsPerRow}+ verses draws on its own table, " +
                      "the others on the all-modes table. Aggregate statistics only (D288).");
        sb.AppendLine();
        sb.AppendLine("Convention, his to overturn: the Initium rule's stop before the first Mediatio is not applied — the cadence detection runs on the morpheme " +
                      "tokenizer, which misreads these records (ISS-249); words are read by the parser's word walk.");
        sb.AppendLine();
        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine("- Candidates (records with a melody): " + Join(report.CandidatesByGenre) + ".");
        sb.AppendLine("- Excluded, missing-music marker inside: " + Join(report.ExcludedMissingMusic) + ".");
        sb.AppendLine($"- Alleluia records without a section bar (respond alone, no verse): {report.AlleluiasWithoutSectionBar}.");
        sb.AppendLine($"- Excluded, fewer than {MinVerseNotes} notes in the verse: " + Join(report.ExcludedUnderTwentyNotes) + ".");
        sb.AppendLine("- Excluded, no mode digit (or the melody string unreadable): " + Join(report.ExcludedModeUnknown) + ".");
        sb.AppendLine("- Excluded, transposed: " + Join(report.ExcludedTransposed) + ".");
        sb.AppendLine("- UNITS: " + Join(report.UnitsByGenre) + ".");
        var sources = report.Units.GroupBy(u => u.Record.Source).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3).Select(g => $"{g.Key} {g.Count()}");
        sb.AppendLine($"- {report.Units.Select(u => u.Record.Source).Distinct().Count()} manuscripts, the most: {string.Join(", ", sources)}.");
        sb.AppendLine();

        var rows = report.Rows.ToList();
        sb.AppendLine("## HighOpening");
        sb.AppendLine();
        sb.AppendLine($"Entry anchor: {rows[0].EntryAnchorName}; exit anchor: {rows[0].ExitAnchorName}. Scopes: global, modes 1–8, and each genre.");
        sb.AppendLine();
        sb.AppendLine($"| scope | units | melodies | notes P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | entry med | exit med | ambitus P{o.BandLowPercentile}/med/P{o.BandHighPercentile} |");
        sb.AppendLine("|---|---:|---:|---|---:|---:|---|");
        foreach (var r in rows)
        {
            string mark = r.Landable ? "" : " ⌄";
            sb.AppendLine($"| {r.Scope}{mark} | {r.UnitCount} | {r.MelodyCount} | {r.NotesLow}/{r.NotesMedian}/{r.NotesHigh} " +
                          $"| {r.EntryMedian.ToString("F1", ci)} | {r.ExitMedian.ToString("F1", ci)} | {r.AmbitusLow}/{r.AmbitusMedian}/{r.AmbitusHigh} |");
        }
        sb.AppendLine();
        sb.AppendLine("(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)");
        sb.AppendLine();

        sb.AppendLine("| scope | " + string.Join(" | ", WordMorphologyMeasurementService.ContourLabels) + " | apex E/M/L |");
        sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 7)));
        foreach (var r in rows)
        {
            long total = r.ContourCounts.Sum(b => b.Count);
            sb.Append($"| {r.Scope} ");
            foreach (var b in r.ContourCounts) sb.Append($"| {WordMorphologyMeasurementService.PctOf(b.Count, total)} ");
            sb.AppendLine($"| {string.Join("/", r.ApexPositionCounts.Select(b => b.Count))} |");
        }
        sb.AppendLine();

        sb.AppendLine("| scope | " + string.Join(" | ", WordMorphologyMeasurementService.IntervalLabels) + " | asc share | register L/M/U |");
        sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 7)));
        foreach (var r in rows)
        {
            long total = r.IntervalClassCounts.Sum(b => b.Count);
            sb.Append($"| {r.Scope} ");
            foreach (var b in r.IntervalClassCounts) sb.Append($"| {WordMorphologyMeasurementService.PctOf(b.Count, total)} ");
            sb.Append($"| {r.AscendingShareOfDirectedMoves.ToString("P0", ci)} ");
            sb.AppendLine($"| {string.Join("/", r.RegisterBandCounts.Select(b => b.Count))} |");
        }
        sb.AppendLine();

        sb.AppendLine("Where the opening ends, and its first note:");
        sb.AppendLine();
        sb.AppendLine("| scope | units | words, median | at the axis contact | before the first Tenor unit | first word, no axis before the last word | first note on the final |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var e in report.Extras)
            sb.AppendLine($"| {e.Scope} | {e.Units} | {e.WordsMedian} | {e.EndsAtAxisContact} | {e.EndsBeforeTenor} | {e.FirstWordNoAxis} | {WordMorphologyMeasurementService.PctOf(e.FirstNoteOnFinal, e.Units)} |");
        sb.AppendLine();

        sb.AppendLine("Entry/exit histograms (from the final; degree:count):");
        sb.AppendLine();
        foreach (var r in rows.Where(r => r.Scope == "global" || r.Landable))
        {
            sb.AppendLine($"- {r.Scope} entry: {WordMorphologyMeasurementService.HistText(r.EntryHistogram)}");
            sb.AppendLine($"  {r.Scope} exit: {WordMorphologyMeasurementService.HistText(r.ExitHistogram)}");
        }
        sb.AppendLine();

        sb.AppendLine($"### Seed figures (the verse's first {FigureNotes} notes from the final, in {MinFigureVerses}+ verses)");
        sb.AppendLine();
        foreach (var t in report.Figures.Where(f => f.Verses > 0))
        {
            string source = t.Scope.StartsWith("mode", StringComparison.Ordinal) ? (t.OwnTable ? " — its own table" : " — draws on the all-modes table") : "";
            sb.AppendLine($"- {t.Scope}{source}: {t.Recurring.Length} figures cover {t.VersesCovered} of {t.Verses} verses" +
                          (t.Recurring.Length == 0 ? "." : ": " + string.Join(", ", t.Recurring.Select(f => $"[{f.Figure}] {f.Verses} ({f.Sources} ms.)")) + "."));
        }
        sb.AppendLine();
        return sb.ToString();
    }

    private static string Join(ImmutableArray<CountBucket> buckets)
        => buckets.Length == 0 ? "none" : string.Join(", ", buckets.Select(b => $"{b.Label} {b.Count}"));
}
