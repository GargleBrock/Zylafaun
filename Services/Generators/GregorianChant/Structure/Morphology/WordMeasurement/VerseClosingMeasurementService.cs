using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>One measured verse closing: the verse record, the notes of its last word, and
/// the verse's degrees in the frame the record gives (from the final; a transposed verse
/// from its own last note).</summary>
public sealed record VerseClosingUnit(
    CantusChantRecord Record,
    string Kind,
    int Mode,
    bool Transposed,
    ImmutableArray<int> LastWordIndices,
    ImmutableArray<int> Degrees,
    int LastSyllableNotes)
{
    public int Landing => Degrees[^1];

    /// <summary>The verse's last <paramref name="n"/> notes counted from the landing,
    /// whatever words they lie in; null when the verse is shorter.</summary>
    public ImmutableArray<int>? TailFromLanding(int n)
        => Degrees.Length < n ? null : [.. Degrees.Skip(Degrees.Length - n).Select(d => d - Landing)];
}

/// <summary>A closing figure in one scope: degrees from the landing, how many verses and
/// manuscripts carry it.</summary>
public sealed record ClosingFigureCount(string Figure, int Verses, int Sources);

/// <summary>One scope's closing figures and their coverage.</summary>
public sealed record ClosingFigureTable(
    string Kind,
    string Scope,
    int FigureNotes,
    int Verses,
    ImmutableArray<ClosingFigureCount> Recurring,
    int VersesCovered);

/// <summary>The verse-closing numbers of one scope, beside its <see cref="MeasuredWordKindRow"/>.</summary>
public sealed record VerseClosingScopeExtras(
    string Kind,
    string Scope,
    int Units,
    int LastSyllableMedian,
    int LastSyllablesOfSixOrMore,
    int LastWordShorterThanFigure);

public sealed record VerseClosingReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }
    public required string CorpusSource { get; init; }
    public required int Records { get; init; }
    public required ImmutableArray<CountBucket> CandidatesByGenre { get; init; }
    public required ImmutableArray<CountBucket> ExcludedMissingMusic { get; init; }
    public required ImmutableArray<CountBucket> ExcludedUnderTwentyNotes { get; init; }
    public required ImmutableArray<CountBucket> ExcludedModeUnknown { get; init; }
    public required ImmutableArray<CountBucket> ExcludedOffFinal { get; init; }
    public required ImmutableArray<CountBucket> UnitsByGenre { get; init; }
    public required ImmutableArray<VerseClosingUnit> Units { get; init; }
    public required ImmutableArray<MeasuredWordKindRow> Rows { get; init; }
    public required ImmutableArray<VerseClosingScopeExtras> Extras { get; init; }
    public required ImmutableArray<ClosingFigureTable> Figures { get; init; }
}

/// <summary>
/// The two verse-closing kinds over the Cantus Database corpus folder, as the D294
/// rulings define them. Both are counted in the Termination frame (sixtieth and
/// sixty-third amendments): entry and shape from the last word's own landing, the
/// landing from the final; the unit is the verse's LAST WORD whole (sixty-first and
/// sixty-fourth), read by the parser's word walk.
/// <list type="bullet">
/// <item>SoftDescentClosure — the gradual verses (GrV) of 20+ notes with a mode digit and
/// no missing-music marker; the off-final endings KEPT (the genre's open endings);
/// a TRANSPOSED verse enters the shape rows, counted from its landing, and not the
/// landing row (sixty-first amendment); its closing figure THREE notes (sixty-second).</item>
/// <item>FinalisLandingClosure — every tract record (Tc, TcV) of 20+ notes with a mode
/// digit and no missing-music marker; the twenty-sixth amendment's off-final exclusion
/// applies (sixty-fourth); its closing figure FIVE notes (sixty-fifth); the global row
/// pools modes 2 and 8 and is the row for a tract asked in any other mode (sixty-sixth).</item>
/// </list>
/// The closing figures are the verse's last notes counted from the landing, whatever
/// words they lie in, those recurring in <see cref="MinFigureVerses"/> or more verses
/// listed — aggregate statistics only (D288; every figure is under 12 notes, D328).
/// Rendered by the test to <c>Design, etc/VERSE_CLOSING_ROWS.md</c> when
/// <c>ZYLAFAUN_VERSE_CLOSING_REPORT</c> names a path.
/// </summary>
public static class VerseClosingMeasurementService
{
    public const string SoftDescentKind = nameof(MelodicSegmentKind.SoftDescentClosure);
    public const string FinalisLandingKind = nameof(MelodicSegmentKind.FinalisLandingClosure);
    public const int MinVerseNotes = 20;
    public const int MinFigureVerses = 3;
    public const int CaudaSyllableNotes = 6;

    private sealed record KindSpec(
        string Kind, MelodicSegmentKind SegmentKind, string[] Genres, int FigureNotes, bool ExcludeOffFinal);

    private static readonly KindSpec[] Kinds =
    [
        new(SoftDescentKind, MelodicSegmentKind.SoftDescentClosure, ["GrV"], 3, ExcludeOffFinal: false),
        new(FinalisLandingKind, MelodicSegmentKind.FinalisLandingClosure, ["Tc", "TcV"], 5, ExcludeOffFinal: true),
    ];

    /// <summary>The closing figure's length for the kind, in notes.</summary>
    public static int FigureNotesOf(string kind) => Kinds.Single(k => k.Kind == kind).FigureNotes;

    public static VerseClosingReport Measure(CantusChantCorpus corpus, WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;

        var candidates = new Dictionary<string, int>();
        var missingMusic = new Dictionary<string, int>();
        var underTwenty = new Dictionary<string, int>();
        var modeUnknown = new Dictionary<string, int>();
        var offFinal = new Dictionary<string, int>();
        var unitsByGenre = new Dictionary<string, int>();
        var units = new List<VerseClosingUnit>();

        void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int c) ? c + 1 : 1;

        foreach (var r in corpus.Records)
        {
            var spec = Kinds.FirstOrDefault(k => k.Genres.Contains(r.Genre));
            if (spec is null || !r.HasMelody || !r.IsFullMelody()) continue;
            Count(candidates, r.Genre);
            if (r.HasMissingMusicMarker()) { Count(missingMusic, r.Genre); continue; }
            var d = r.DegreesFromFinal;
            if (d.Length < MinVerseNotes) { Count(underTwenty, r.Genre); continue; }
            if (r.Mode == 0) { Count(modeUnknown, r.Genre); continue; }
            if (spec.ExcludeOffFinal && opt.ExcludeOffFinalEndings && !r.Transposed && d[^1] != 0) { Count(offFinal, r.Genre); continue; }

            var wordOf = CantusMelodyParser.WordIndexPerNote(r.Volpiano);
            var syllableOf = CantusMelodyParser.SyllableIndexPerNote(r.Volpiano);
            if (wordOf.Length != d.Length || syllableOf.Length != d.Length) { Count(modeUnknown, r.Genre); continue; }

            ImmutableArray<int> lastWord = [.. Enumerable.Range(0, d.Length).Where(i => wordOf[i] == wordOf[^1])];
            int lastSyllableNotes = syllableOf.Count(s => s == syllableOf[^1]);
            Count(unitsByGenre, r.Genre);
            units.Add(new VerseClosingUnit(r, spec.Kind, r.Mode, r.Transposed, lastWord, d, lastSyllableNotes));
        }

        var rows = ImmutableArray.CreateBuilder<MeasuredWordKindRow>();
        var extras = ImmutableArray.CreateBuilder<VerseClosingScopeExtras>();
        var figures = ImmutableArray.CreateBuilder<ClosingFigureTable>();
        foreach (var spec in Kinds)
        {
            var ofKind = units.Where(u => u.Kind == spec.Kind).ToList();
            void Scope(string scope, List<VerseClosingUnit> scoped)
            {
                if (scoped.Count == 0 && scope != "global") return;
                AddScope(spec, scope, scoped, opt, rows, extras);
                figures.Add(FigureTableOf(spec, scope, scoped));
            }
            Scope("global", ofKind);
            for (int mode = 1; mode <= 8; mode++)
                Scope($"mode {mode}", ofKind.Where(u => u.Mode == mode).ToList());
            Scope("transposed", ofKind.Where(u => u.Transposed).ToList());
        }

        static ImmutableArray<CountBucket> BucketsOf(Dictionary<string, int> d)
            => [.. d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new CountBucket(kv.Key, kv.Value))];

        return new VerseClosingReport
        {
            Options = opt,
            CorpusSource = corpus.Source,
            Records = corpus.Records.Length,
            CandidatesByGenre = BucketsOf(candidates),
            ExcludedMissingMusic = BucketsOf(missingMusic),
            ExcludedUnderTwentyNotes = BucketsOf(underTwenty),
            ExcludedModeUnknown = BucketsOf(modeUnknown),
            ExcludedOffFinal = BucketsOf(offFinal),
            UnitsByGenre = BucketsOf(unitsByGenre),
            Units = [.. units],
            Rows = rows.ToImmutable(),
            Extras = extras.ToImmutable(),
            Figures = figures.ToImmutable()
        };
    }

    private static void AddScope(
        KindSpec spec, string scope, List<VerseClosingUnit> units, WordMorphologyMeasurementOptions opt,
        ImmutableArray<MeasuredWordKindRow>.Builder rows, ImmutableArray<VerseClosingScopeExtras>.Builder extras)
    {
        var acc = new WordMorphologyMeasurementService.KindAccumulator();
        foreach (var u in units)
        {
            var unit = new ClassifiedWordUnit(spec.SegmentKind, u.LastWordIndices, SyllableCount: 0, MaxSyllableMelisma: 0, NextNoteIndex: null);
            WordMorphologyMeasurementService.AccumulateUnit(
                acc, unit, u.Degrees, axis: 0, u.Record.ChantId, opt, ImmutableArray<StoredFlatClass>.Empty,
                countExit: !u.Transposed);
        }
        rows.Add(WordMorphologyMeasurementService.ReduceRow(spec.Kind, scope, acc, opt));

        var lastSyllables = units.Select(u => u.LastSyllableNotes).OrderBy(n => n).ToList();
        extras.Add(new VerseClosingScopeExtras(
            spec.Kind, scope, units.Count,
            lastSyllables.Count == 0 ? 0 : lastSyllables[(lastSyllables.Count - 1) / 2],
            lastSyllables.Count(n => n >= CaudaSyllableNotes),
            units.Count(u => u.LastWordIndices.Length < spec.FigureNotes)));
    }

    private static ClosingFigureTable FigureTableOf(KindSpec spec, string scope, List<VerseClosingUnit> units)
    {
        var withFigure = units.Select(u => (u, Figure: u.TailFromLanding(spec.FigureNotes))).Where(x => x.Figure is not null).ToList();
        var recurring = withFigure
            .GroupBy(x => string.Join(",", x.Figure!.Value), StringComparer.Ordinal)
            .Where(g => g.Count() >= MinFigureVerses)
            .Select(g => new ClosingFigureCount(g.Key, g.Count(), g.Select(x => x.u.Record.Source).Distinct(StringComparer.Ordinal).Count()))
            .OrderByDescending(f => f.Verses).ThenBy(f => f.Figure, StringComparer.Ordinal)
            .ToImmutableArray();
        return new ClosingFigureTable(spec.Kind, scope, spec.FigureNotes, withFigure.Count, recurring, recurring.Sum(f => f.Verses));
    }

    // ── Rendering ───────────────────────────────────────────────────────────

    public static string RenderMarkdown(VerseClosingReport report)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = report.Options;
        var sb = new StringBuilder();
        sb.AppendLine("# Verse closing rows — SoftDescentClosure and FinalisLandingClosure");
        sb.AppendLine();
        sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} over {report.CorpusSource} ({report.Records} records, the corpus folder). " +
                      "D294 sixtieth to sixty-sixth amendments: the unit is the verse's LAST WORD whole (read by the parser's word walk); " +
                      "entry from the word's own landing, the landing (exit) from the final. SoftDescentClosure = the gradual verses, off-final endings kept, " +
                      "a transposed verse in the shape rows only (its exit not counted); closing figure three notes. FinalisLandingClosure = every tract record " +
                      "(Tc, TcV), the off-final exclusion applied; closing figure five notes; the global row pools modes 2 and 8 and serves a tract in any other mode. " +
                      $"{MinVerseNotes}+ notes, a mode digit, no missing-music marker. Closing figures: the verse's last notes from the landing, those in {MinFigureVerses}+ verses listed. " +
                      "Aggregate statistics only (D288).");
        sb.AppendLine();
        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine("- Candidates (records with a melody): " + Join(report.CandidatesByGenre) + ".");
        sb.AppendLine("- Excluded, missing-music marker inside: " + Join(report.ExcludedMissingMusic) + ".");
        sb.AppendLine($"- Excluded, fewer than {MinVerseNotes} notes: " + Join(report.ExcludedUnderTwentyNotes) + ".");
        sb.AppendLine("- Excluded, no mode digit (or the melody string unreadable): " + Join(report.ExcludedModeUnknown) + ".");
        sb.AppendLine("- Excluded, off the final (FinalisLandingClosure only): " + Join(report.ExcludedOffFinal) + ".");
        sb.AppendLine("- UNITS: " + Join(report.UnitsByGenre) + ".");
        foreach (var kind in Kinds)
        {
            var ofKind = report.Units.Where(u => u.Kind == kind.Kind).ToList();
            var sources = ofKind.GroupBy(u => u.Record.Source).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3)
                .Select(g => $"{g.Key} {g.Count()}");
            sb.AppendLine($"- {kind.Kind}: {ofKind.Count} units, transposed {ofKind.Count(u => u.Transposed)}, off the final {ofKind.Count(u => !u.Transposed && u.Landing != 0)}; " +
                          $"{ofKind.Select(u => u.Record.Source).Distinct().Count()} manuscripts, the most: {string.Join(", ", sources)}.");
        }
        sb.AppendLine();

        foreach (var kind in Kinds)
        {
            var rows = report.Rows.Where(r => r.Kind == kind.Kind).ToList();
            var extras = report.Extras.Where(e => e.Kind == kind.Kind).ToList();
            if (rows.Count == 0) continue;
            sb.AppendLine($"## {kind.Kind}");
            sb.AppendLine();
            sb.AppendLine(kind.Kind == SoftDescentKind
                ? "The gradual verse's last word. Scopes: global, modes 1–8 (a transposed verse counted under its digit), transposed alone."
                : "The tract verse's last word. Scopes: global (modes 2 and 8 pooled: the row for a tract in any other mode), modes 2 and 8.");
            sb.AppendLine();
            sb.AppendLine($"Entry anchor: {rows[0].EntryAnchorName}; exit anchor: {rows[0].ExitAnchorName}.");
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

            sb.AppendLine($"The last syllable (a Cauda unit at {CaudaSyllableNotes}+ notes, thirty-third amendment) and the closing figure against the last word:");
            sb.AppendLine();
            sb.AppendLine($"| scope | units | last syllable notes, median | last syllable of {CaudaSyllableNotes}+ notes | last word shorter than the {kind.FigureNotes}-note figure |");
            sb.AppendLine("|---|---:|---:|---:|---:|");
            foreach (var e in extras)
                sb.AppendLine($"| {e.Scope} | {e.Units} | {e.LastSyllableMedian} | {WordMorphologyMeasurementService.PctOf(e.LastSyllablesOfSixOrMore, e.Units)} | {e.LastWordShorterThanFigure} |");
            sb.AppendLine();

            sb.AppendLine("Entry/exit histograms (entry from the own landing, exit from the final; degree:count):");
            sb.AppendLine();
            foreach (var r in rows.Where(r => r.Scope == "global" || r.Landable))
            {
                sb.AppendLine($"- {r.Scope} entry: {WordMorphologyMeasurementService.HistText(r.EntryHistogram)}");
                sb.AppendLine($"  {r.Scope} exit: {WordMorphologyMeasurementService.HistText(r.ExitHistogram)}");
            }
            sb.AppendLine();

            sb.AppendLine($"### Closing figures ({kind.FigureNotes} notes from the landing, in {MinFigureVerses}+ verses)");
            sb.AppendLine();
            foreach (var t in report.Figures.Where(f => f.Kind == kind.Kind && f.Verses > 0))
            {
                sb.AppendLine($"- {t.Scope}: {t.Recurring.Length} figures cover {t.VersesCovered} of {t.Verses} verses" +
                              (t.Recurring.Length == 0 ? "." : ": " + string.Join(", ", t.Recurring.Select(f => $"[{f.Figure}] {f.Verses} ({f.Sources} ms.)")) + "."));
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Join(ImmutableArray<CountBucket> buckets)
        => buckets.Length == 0 ? "none" : string.Join(", ", buckets.Select(b => $"{b.Label} {b.Count}"));
}
