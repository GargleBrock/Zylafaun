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

/// <summary>One psalm-tone ending (differentia): the antiphon record that carries it, the
/// note index where it begins (after the antiphon's last section bar), the database's
/// differentia code, the psalm tone's tenor and the antiphon's opening degree.</summary>
public sealed record DifferentiaUnit(
    CantusChantRecord Record,
    int Mode,
    int Start,
    string Code,
    int Tenor,
    int AntiphonOpening)
{
    public ImmutableArray<int> Degrees => [.. Record.DegreesFromFinal.Skip(Start)];
    public int Notes => Record.DegreesFromFinal.Length - Start;
    public string Key => string.Join(",", Degrees);
}

/// <summary>One stored ending of a mode's table: its degrees from the final, how many
/// units carry it, and the database codes written with it.</summary>
public sealed record DifferentiaEnding(string Ending, int Notes, int Units, ImmutableArray<CountBucket> Codes);

/// <summary>One antiphon opening degree in a mode: its units and the share of its commonest ending.</summary>
public sealed record DifferentiaOpeningKey(int Opening, int Units, int DistinctEndings, string CommonestEnding, double CommonestShare);

/// <summary>One mode's ending table (D294 fifty-sixth amendment).</summary>
public sealed record DifferentiaModeTable(
    int Mode,
    int Units,
    int UnitsOverListedNotes,
    int EndingsLeftOutByQuarterRule,
    int UnitsLeftOutByQuarterRule,
    ImmutableArray<DifferentiaEnding> Endings,
    ImmutableArray<CountBucket> Codes,
    ImmutableArray<DifferentiaOpeningKey> Openings)
{
    public int UnitsInTable => Endings.Sum(e => e.Units);

    /// <summary>How many endings, commonest first, cover the given share of the table's units.</summary>
    public int EndingsCovering(double share)
    {
        int total = UnitsInTable, covered = 0, n = 0;
        foreach (var e in Endings)
        {
            if (total == 0 || covered >= share * total) break;
            covered += e.Units;
            n++;
        }
        return n;
    }
}

public sealed record ConjunctiveClosureReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }
    public required string CorpusSource { get; init; }
    public required int Records { get; init; }
    public required int AntiphonsWithMelody { get; init; }
    public required int WithEuouaeText { get; init; }
    public required int ExcludedMissingMusic { get; init; }
    public required int ExcludedNoSectionBar { get; init; }
    public required int ExcludedUnderMinNotes { get; init; }
    public required int ExcludedModeUnknown { get; init; }
    public required int ExcludedTransposed { get; init; }
    public required ImmutableArray<DifferentiaUnit> Units { get; init; }
    public required ImmutableArray<MeasuredWordKindRow> Rows { get; init; }
    public required ImmutableArray<DifferentiaModeTable> Tables { get; init; }
}

/// <summary>
/// The psalm-tone ending (ConjunctiveClosure, the differentia) over the Cantus Database
/// corpus folder, as D294 fifty-fourth to fifty-sixth amendments define it: antiphons
/// only, whose manuscript text carries "euouae"; one unit = the notes after the
/// antiphon's last section bar, at <see cref="MinNotes"/> or more; out: the
/// missing-music marker, no section bar or no notes after it, no mode digit, transposed
/// records. ENTRY from the psalm tone's TENOR (the mode's), EXIT from the ANTIPHON'S
/// OPENING NOTE (the look-ahead). The ending TABLE, per mode: the distinct endings of
/// <see cref="MaxStoredNotes"/> notes or fewer with their database codes and counts, an
/// ending found only where it is a quarter or more of its record's notes left out (the
/// licence, D288 fourth amendment, D328); keyed by the antiphon's opening degree, an
/// opening with <see cref="MinUnitsPerOpening"/> units drawing on its own counts, the
/// mode's whole table otherwise. Rendered by the test to
/// <c>Design, etc/CONJUNCTIVE_CLOSURE_ROWS.md</c> when
/// <c>ZYLAFAUN_CONJUNCTIVE_CLOSURE_REPORT</c> names a path; the report lists the endings
/// that cover 80% of each mode's table, with counts — aggregate statistics.
/// </summary>
public static class ConjunctiveClosureMeasurementService
{
    public const string Kind = nameof(MelodicSegmentKind.ConjunctiveClosure);
    public const int MinNotes = 3;
    public const int MaxStoredNotes = 12;
    public const int MinUnitsPerOpening = 30;
    public const double ReportedCoverage = 0.8;

    public static bool TextCarriesEuouae(CantusChantRecord r)
    {
        string text = string.IsNullOrWhiteSpace(r.TextManuscript) ? r.Text : r.TextManuscript;
        var letters = new string((text ?? "").Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());
        return letters.Contains("euouae", StringComparison.Ordinal);
    }

    /// <summary>The character index of the record's last section bar (a "4" with pitches on
    /// both sides); -1 when it holds none.</summary>
    public static int LastSectionBar(string volpiano)
    {
        int lastBar = -1;
        bool pitchBefore = false;
        for (int k = 0; k < volpiano.Length; k++)
        {
            char c = volpiano[k];
            if (char.IsLetter(c)) { pitchBefore = true; continue; }
            if (c == '4' && pitchBefore && volpiano.Skip(k + 1).Any(char.IsLetter)) lastBar = k;
        }
        return lastBar;
    }

    /// <summary>
    /// D517 first amendment: the record without its Euouae (the psalm-tone ending written after
    /// the chant): unchanged when its text carries none; its notes and Volpiano cut at the last
    /// section bar when it does; null when it does but no such bar with notes on both sides is
    /// found, so its Euouae cannot be told apart (the caller leaves it out).
    /// </summary>
    /// <remarks>
    /// D517 second amendment (2026-12-01): AN ANTIPHON'S psalm-tone ending is cut off whether
    /// or not its text says "euouae". The folder writes the ending after the antiphon's double
    /// bar under three kinds of text: "| euouae", the psalm's opening words ("| ~Laudate"), or
    /// nothing at all; the first amendment cut only the first kind, so 1,711 antiphons were
    /// measured with the ending still on, and some 2,300 more, whose ending does not close on
    /// the final, were left out by the measurements' last-note check. For a record of genre "A":
    /// the notes after the last double bar that has notes on both sides are not the antiphon,
    /// whatever the text says; where no such double bar stands and the text says something
    /// after the chant (<see cref="TextNamesWhatFollows"/>), the last SINGLE bar with notes on
    /// both sides is where the antiphon ends (some sources set the ending off that way); a
    /// single bar under a text that says nothing more is left as a division inside the
    /// antiphon. Other genres are read as before (a double bar there divides respond and verse).
    /// </remarks>
    public static CantusChantRecord? WithoutEuouae(CantusChantRecord r)
    {
        bool euouae = TextCarriesEuouae(r);
        bool antiphon = r.Genre == "A";
        if (!euouae && !antiphon) return r;
        int lastBar = LastSectionBar(r.Volpiano);
        if (lastBar < 0 && antiphon && (euouae || TextNamesWhatFollows(r)))
            lastBar = LastBar(r.Volpiano, '3');
        if (lastBar < 0) return euouae ? null : r;
        if (NotesBefore(r, lastBar) is not int start || start <= 0 || start > r.DegreesFromFinal.Length)
            return null;
        return r with { Volpiano = r.Volpiano[..lastBar], DegreesFromFinal = r.DegreesFromFinal[..start] };
    }

    /// <summary>D517 second amendment: the record's text says something after the chant: the
    /// Euouae, a psalm's opening words (marked "~"), or a section stroke ("|"). The manuscript
    /// text and the standard text are both read (the standard text usually drops them).</summary>
    public static bool TextNamesWhatFollows(CantusChantRecord r)
    {
        if (TextCarriesEuouae(r)) return true;
        return (r.TextManuscript ?? "").IndexOfAny(['~', '|']) >= 0 || (r.Text ?? "").IndexOfAny(['~', '|']) >= 0;
    }

    /// <summary>The character index of the last <paramref name="digit"/> with pitches on both
    /// sides; -1 when the melody string holds none.</summary>
    private static int LastBar(string volpiano, char digit)
    {
        int lastBar = -1;
        bool pitchBefore = false;
        for (int k = 0; k < volpiano.Length; k++)
        {
            char c = volpiano[k];
            if (char.IsLetter(c)) { pitchBefore = true; continue; }
            if (c == digit && pitchBefore && volpiano.Skip(k + 1).Any(char.IsLetter)) lastBar = k;
        }
        return lastBar;
    }

    /// <summary>The number of notes the record's melody string holds before character
    /// <paramref name="barIndex"/>; null when that part cannot be read.</summary>
    private static int? NotesBefore(CantusChantRecord r, int barIndex)
    {
        try
        {
            return CantusMelodyParser.Parse(r.ChantId, r.Mode is >= 1 and <= 8 ? r.Mode : 0, r.Volpiano[..barIndex], r.Genre).RelativeSteps.Length;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The note index where the notes after the record's last section bar begin
    /// (a "4" with pitches on both sides); null when the record holds no such bar.</summary>
    public static int? StartAfterLastSectionBar(CantusChantRecord r)
    {
        string v = r.Volpiano;
        int lastBar = LastSectionBar(v);
        if (lastBar < 0) return null;
        try
        {
            return CantusMelodyParser.Parse(r.ChantId, r.Mode is >= 1 and <= 8 ? r.Mode : 0, v[..lastBar], r.Genre).RelativeSteps.Length;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static ConjunctiveClosureReport Measure(CantusChantCorpus corpus, WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;

        int antiphons = 0, euouae = 0, missing = 0, noBar = 0, underMin = 0, modeUnknown = 0, transposed = 0;
        var units = new List<DifferentiaUnit>();
        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody()) continue;
            antiphons++;
            if (!TextCarriesEuouae(r)) continue;
            euouae++;
            if (r.HasMissingMusicMarker()) { missing++; continue; }
            int? start = StartAfterLastSectionBar(r);
            if (start is null || start <= 0 || start >= r.DegreesFromFinal.Length) { noBar++; continue; }
            if (r.DegreesFromFinal.Length - start.Value < MinNotes) { underMin++; continue; }
            if (r.Mode == 0) { modeUnknown++; continue; }
            if (r.Transposed) { transposed++; continue; }
            units.Add(new DifferentiaUnit(r, r.Mode, start.Value, (r.Differentia ?? "").Trim(),
                MeasurementReferenceDegrees.RecitationAxisOf(r), r.DegreesFromFinal[0]));
        }

        var rows = ImmutableArray.CreateBuilder<MeasuredWordKindRow>();
        rows.Add(RowOf("global", units, opt));
        for (int mode = 1; mode <= 8; mode++)
            rows.Add(RowOf($"mode {mode}", units.Where(u => u.Mode == mode).ToList(), opt));

        var tables = ImmutableArray.CreateBuilder<DifferentiaModeTable>();
        for (int mode = 1; mode <= 8; mode++)
            tables.Add(TableOf(mode, units.Where(u => u.Mode == mode).ToList()));

        return new ConjunctiveClosureReport
        {
            Options = opt,
            CorpusSource = corpus.Source,
            Records = corpus.Records.Length,
            AntiphonsWithMelody = antiphons,
            WithEuouaeText = euouae,
            ExcludedMissingMusic = missing,
            ExcludedNoSectionBar = noBar,
            ExcludedUnderMinNotes = underMin,
            ExcludedModeUnknown = modeUnknown,
            ExcludedTransposed = transposed,
            Units = [.. units],
            Rows = rows.ToImmutable(),
            Tables = tables.ToImmutable()
        };
    }

    /// <summary>The shared row, its entry counted from the tenor and its exit from the
    /// antiphon's opening note (fifty-fourth amendment).</summary>
    private static MeasuredWordKindRow RowOf(string scope, List<DifferentiaUnit> units, WordMorphologyMeasurementOptions opt)
    {
        var acc = new WordMorphologyMeasurementService.KindAccumulator();
        foreach (var u in units)
        {
            var unit = new ClassifiedWordUnit(MelodicSegmentKind.ConjunctiveClosure,
                [.. Enumerable.Range(u.Start, u.Notes)], SyllableCount: 0, MaxSyllableMelisma: 0, NextNoteIndex: null);
            WordMorphologyMeasurementService.AccumulateUnit(
                acc, unit, u.Record.DegreesFromFinal, axis: u.Tenor, u.Record.ChantId, opt, ImmutableArray<StoredFlatClass>.Empty);
        }
        acc.EntryRel.Clear();
        acc.EntryRel.AddRange(units.Select(u => u.Record.DegreesFromFinal[u.Start] - u.Tenor));
        acc.ExitRel.Clear();
        acc.ExitRel.AddRange(units.Select(u => u.Record.DegreesFromFinal[^1] - u.AntiphonOpening));
        return WordMorphologyMeasurementService.ReduceRow(Kind, scope, acc, opt) with
        {
            EntryAnchorName = "psalm-tone tenor",
            ExitAnchorName = "antiphon's opening note"
        };
    }

    private static DifferentiaModeTable TableOf(int mode, List<DifferentiaUnit> units)
    {
        var listable = units.Where(u => u.Notes <= MaxStoredNotes).ToList();
        var groups = listable.GroupBy(u => u.Key, StringComparer.Ordinal).ToList();
        // The quarter rule read per stored ending: kept when at least one record holds it
        // under a quarter of that record's notes.
        var kept = groups.Where(g => g.Any(u => 4 * u.Notes < u.Record.DegreesFromFinal.Length)).ToList();
        var leftOut = groups.Except(kept).ToList();
        var keptUnits = kept.SelectMany(g => g).ToList();

        var endings = kept
            .Select(g => new DifferentiaEnding(g.Key, g.First().Notes, g.Count(), CodesOf(g)))
            .OrderByDescending(e => e.Units).ThenBy(e => e.Ending, StringComparer.Ordinal)
            .ToImmutableArray();

        var openings = keptUnits.GroupBy(u => u.AntiphonOpening)
            .Where(g => g.Count() >= MinUnitsPerOpening)
            .Select(g =>
            {
                var top = g.GroupBy(u => u.Key, StringComparer.Ordinal).OrderByDescending(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).First();
                return new DifferentiaOpeningKey(g.Key, g.Count(), g.Select(u => u.Key).Distinct().Count(), top.Key, (double)top.Count() / g.Count());
            })
            .OrderByDescending(o => o.Units).ThenBy(o => o.Opening)
            .ToImmutableArray();

        return new DifferentiaModeTable(
            mode, units.Count, units.Count - listable.Count,
            leftOut.Count, leftOut.Sum(g => g.Count()),
            endings, CodesOf(units), openings);
    }

    private static ImmutableArray<CountBucket> CodesOf(IEnumerable<DifferentiaUnit> units)
        => [.. units.GroupBy(u => u.Code.Length == 0 ? "(none)" : u.Code, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CountBucket(g.Key, g.Count()))];

    // ── Rendering ───────────────────────────────────────────────────────────

    public static string RenderMarkdown(ConjunctiveClosureReport report)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = report.Options;
        var sb = new StringBuilder();
        sb.AppendLine("# Psalm-tone ending rows — ConjunctiveClosure (the differentia)");
        sb.AppendLine();
        sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} over {report.CorpusSource} ({report.Records} records, the corpus folder). " +
                      "D294 fifty-fourth to fifty-sixth amendments: antiphons whose manuscript text carries euouae; one unit = the notes after the antiphon's " +
                      $"last section bar, {MinNotes}+ notes; out: the missing-music marker, no section bar, no mode digit, transposed. Entry from the psalm tone's tenor, " +
                      "exit from the antiphon's opening note. The ending is drawn whole from the table — per mode, the distinct endings of " +
                      $"{MaxStoredNotes} notes or fewer with their codes and counts, an ending found only at a quarter or more of its record's notes left out — " +
                      $"keyed by the antiphon's opening degree ({MinUnitsPerOpening}+ units), the mode's whole table otherwise; the walker does nothing; no user endings. " +
                      $"The endings covering {ReportedCoverage:P0} of each mode's table are listed. Aggregate statistics only (D288).");
        sb.AppendLine();
        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine($"- Antiphons with a melody: {report.AntiphonsWithMelody}; the manuscript text carrying euouae: {report.WithEuouaeText}.");
        sb.AppendLine($"- Excluded: missing-music marker {report.ExcludedMissingMusic}; no section bar or no notes after it {report.ExcludedNoSectionBar}; " +
                      $"fewer than {MinNotes} notes after the bar {report.ExcludedUnderMinNotes}; no mode digit {report.ExcludedModeUnknown}; transposed {report.ExcludedTransposed}.");
        sb.AppendLine($"- UNITS: {report.Units.Length} — " + string.Join(", ", Enumerable.Range(1, 8).Select(m => $"mode {m} {report.Units.Count(u => u.Mode == m)}")) + ".");
        var sources = report.Units.GroupBy(u => u.Record.Source).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(3).Select(g => $"{g.Key} {g.Count()}");
        sb.AppendLine($"- {report.Units.Select(u => u.Record.Source).Distinct().Count()} manuscripts, the most: {string.Join(", ", sources)}.");
        sb.AppendLine();

        sb.AppendLine("## The rows");
        sb.AppendLine();
        sb.AppendLine("Entry anchor: the psalm tone's tenor; exit anchor: the antiphon's opening note.");
        sb.AppendLine();
        sb.AppendLine($"| scope | units | notes P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | entry med | exit med | ambitus P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | Unison/Step/Third/Fourth/Fifth+ |");
        sb.AppendLine("|---|---:|---|---:|---:|---|---|");
        foreach (var r in report.Rows)
        {
            long total = r.IntervalClassCounts.Sum(b => b.Count);
            sb.AppendLine($"| {r.Scope} | {r.UnitCount} | {r.NotesLow}/{r.NotesMedian}/{r.NotesHigh} | {r.EntryMedian.ToString("F1", ci)} | {r.ExitMedian.ToString("F1", ci)} " +
                          $"| {r.AmbitusLow}/{r.AmbitusMedian}/{r.AmbitusHigh} | {string.Join(" / ", r.IntervalClassCounts.Select(b => WordMorphologyMeasurementService.PctOf(b.Count, total)))} |");
        }
        sb.AppendLine();
        sb.AppendLine("Entry/exit histograms (degree:count):");
        sb.AppendLine();
        foreach (var r in report.Rows)
        {
            sb.AppendLine($"- {r.Scope} entry (from the tenor): {WordMorphologyMeasurementService.HistText(r.EntryHistogram)}");
            sb.AppendLine($"  {r.Scope} exit (from the antiphon's opening): {WordMorphologyMeasurementService.HistText(r.ExitHistogram)}");
        }
        sb.AppendLine();

        sb.AppendLine("## The ending tables");
        sb.AppendLine();
        sb.AppendLine($"| mode | units | over {MaxStoredNotes} notes | left out by the quarter rule (endings / units) | endings kept | units in the table | endings for 80% |");
        sb.AppendLine("|---|---:|---:|---|---:|---:|---:|");
        foreach (var t in report.Tables)
            sb.AppendLine($"| {t.Mode} | {t.Units} | {t.UnitsOverListedNotes} | {t.EndingsLeftOutByQuarterRule} / {t.UnitsLeftOutByQuarterRule} | {t.Endings.Length} | {t.UnitsInTable} | {t.EndingsCovering(ReportedCoverage)} |");
        sb.AppendLine();

        foreach (var t in report.Tables)
        {
            sb.AppendLine($"### Mode {t.Mode}");
            sb.AppendLine();
            sb.AppendLine("Database codes: " + string.Join(", ", t.Codes.Select(c => $"{c.Label} {c.Count}")) + ".");
            sb.AppendLine();
            sb.AppendLine($"| ending (degrees from the final) | units | share of the table | codes |");
            sb.AppendLine("|---|---:|---:|---|");
            foreach (var e in t.Endings.Take(t.EndingsCovering(ReportedCoverage)))
                sb.AppendLine($"| [{e.Ending}] | {e.Units} | {((double)e.Units / Math.Max(1, t.UnitsInTable)).ToString("P0", ci)} | {string.Join(", ", e.Codes.Take(4).Select(c => $"{c.Label} {c.Count}"))} |");
            sb.AppendLine();
            sb.AppendLine($"Keyed by the antiphon's opening degree ({MinUnitsPerOpening}+ units): " +
                          (t.Openings.Length == 0 ? "none." : string.Join("; ", t.Openings.Select(k =>
                              $"{k.Opening}: {k.Units} units, {k.DistinctEndings} endings, the commonest [{k.CommonestEnding}] {k.CommonestShare.ToString("P0", ci)}")) +
                              $" — together {t.Openings.Sum(k => k.Units)} of {t.UnitsInTable}."));
            sb.AppendLine();
        }
        return sb.ToString();
    }
}
