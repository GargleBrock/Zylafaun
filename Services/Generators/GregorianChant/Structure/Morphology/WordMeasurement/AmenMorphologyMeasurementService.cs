using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>One measured Amen: the record it closes, its notes counted from its own last
/// note, that note from the final where the record's mode frames it, and the notes on
/// each of its two syllables.</summary>
public sealed record AmenUnit(
    CantusChantRecord Record,
    int Mode,
    bool Transposed,
    ImmutableArray<int> FromLanding,
    int? LandingFromFinal,
    int NotesOnA,
    int NotesOnMen)
{
    public string Source => Record.Source;

    /// <summary>The shape the within-manuscript collapse compares: the Amen from its
    /// landing, with the landing from the final where it is known.</summary>
    public string ShapeKey => string.Join(",", FromLanding) + "|"
        + (LandingFromFinal?.ToString(CultureInfo.InvariantCulture) ?? "?");
}

/// <summary>A value with how many units carry it and their share of the total weight.</summary>
public sealed record WeightedValue(int Value, int Units, double Share);

/// <summary>A figure (degrees from the landing) with how many units and manuscripts carry
/// it and their share of the total weight.</summary>
public sealed record WeightedFigure(string Figure, int Notes, int Units, int Sources, double Share);

/// <summary>One manuscript's place in the measurement.</summary>
public sealed record AmenSourceRow(string Source, int Units, int Kept, double WeightEach, double UnweightedShare, double BalancedShare);

/// <summary>The Amen's numbers under one weighting.</summary>
public sealed record AmenStatistics(
    string Weighting,
    int Units,
    int NotesLow, int NotesMedian, int NotesHigh,
    int NotesOnAMedian, int NotesOnMenMedian,
    double ShareASixOrMore, double ShareMenSixOrMore,
    int AmbitusLow, int AmbitusMedian, int AmbitusHigh,
    ImmutableArray<WeightedValue> Entry,
    ImmutableArray<WeightedValue> Lowest,
    ImmutableArray<WeightedValue> Highest,
    ImmutableArray<WeightedFigure> LastTwo,
    ImmutableArray<WeightedFigure> LastThree,
    ImmutableArray<WeightedFigure> WholeAmens,
    double ShareOverListedNotes);

public sealed record AmenMorphologyReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }
    public required bool CollapseRepeatsWithinSource { get; init; }
    public required bool WeightBySource { get; init; }
    public required string CorpusSource { get; init; }
    public required int Records { get; init; }
    public required ImmutableArray<CountBucket> TextEndsAmenByGenre { get; init; }
    public required ImmutableArray<CountBucket> NotThisKindByGenre { get; init; }
    public required int ExcludedMissingMusic { get; init; }
    public required int ExcludedUnderTwentyNotes { get; init; }
    public required int ExcludedLastWordNotTwoSyllables { get; init; }
    public required int ExcludedOffFinal { get; init; }
    public required ImmutableArray<AmenUnit> Units { get; init; }
    public required ImmutableArray<AmenSourceRow> Sources { get; init; }
    public required AmenStatistics Unweighted { get; init; }
    public required AmenStatistics Balanced { get; init; }
}

/// <summary>
/// The Amen word kind (EmphaticFinalisLandingClosure) over the Cantus Database corpus
/// folder, as D294 sixty-seventh and sixty-eighth amendments define it: the unit is the
/// melody's LAST WORD when it carries two syllables, in a hymn, hymn verse, sequence or
/// Gloria whose text ends "Amen", of 20+ notes, without the missing-music marker; the
/// twenty-sixth amendment leaves out an Amen with a mode digit that lands off the final.
/// Counted from the Amen's own landing (the Termination frame); the landing from the
/// final where the record's mode frames it (a mode digit, not transposed). One global
/// row. The two ISS-247 remedies (<see cref="SourceBalancing"/>, sixty-ninth amendment)
/// are switches, both on by default; the report gives every number unweighted beside
/// the balanced one. Rendered by the test to <c>Design, etc/AMEN_MORPHOLOGY_ROWS.md</c>
/// when <c>ZYLAFAUN_AMEN_MORPHOLOGY_REPORT</c> names a path. Aggregate statistics only:
/// a whole Amen is listed only at <see cref="MaxListedNotes"/> notes or fewer (D328).
/// </summary>
public static class AmenMorphologyMeasurementService
{
    public const int MinChantNotes = 20;
    public const int MaxListedNotes = 12;

    /// <summary>The genres whose closing Amen is this kind (sixty-eighth amendment, point 2).</summary>
    public static readonly ImmutableArray<string> AmenGenres = ["H", "HV", "Sq", "Gl"];

    private static readonly Regex Word = new("[A-Za-z]+", RegexOptions.Compiled);

    /// <summary>True when the record's text — the manuscript's spelling, or the standardized
    /// text where that is empty — ends with the word "Amen".</summary>
    public static bool TextEndsAmen(CantusChantRecord r)
    {
        string text = string.IsNullOrWhiteSpace(r.TextManuscript) ? r.Text : r.TextManuscript;
        var words = Word.Matches(text ?? "");
        return words.Count > 0 && string.Equals(words[^1].Value, "amen", StringComparison.OrdinalIgnoreCase);
    }

    public static AmenMorphologyReport Measure(
        CantusChantCorpus corpus,
        bool collapseRepeatsWithinSource = true,
        bool weightBySource = true,
        WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;

        var byGenre = new Dictionary<string, int>();
        var notThisKind = new Dictionary<string, int>();
        int missingMusic = 0, underTwenty = 0, notTwoSyllables = 0, offFinal = 0;
        var units = new List<AmenUnit>();

        void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int c) ? c + 1 : 1;

        foreach (var r in corpus.Records)
        {
            if (!r.HasMelody || !r.IsFullMelody() || !TextEndsAmen(r)) continue;
            Count(byGenre, r.Genre);
            if (!AmenGenres.Contains(r.Genre)) { Count(notThisKind, r.Genre); continue; }
            if (r.HasMissingMusicMarker()) { missingMusic++; continue; }
            var d = r.DegreesFromFinal;
            if (d.Length < MinChantNotes) { underTwenty++; continue; }

            // The melody's last word, read by the parser's own walk (the morpheme tokenizer's
            // span map misreads the database's melody strings).
            var wordOf = CantusMelodyParser.WordIndexPerNote(r.Volpiano);
            var syllableOf = CantusMelodyParser.SyllableIndexPerNote(r.Volpiano);
            if (wordOf.Length != d.Length || syllableOf.Length != d.Length) { notTwoSyllables++; continue; }
            var lastWord = Enumerable.Range(0, d.Length).Where(i => wordOf[i] == wordOf[^1]).ToList();
            var syllables = lastWord.GroupBy(i => syllableOf[i]).Select(g => g.Count()).ToList();
            if (syllables.Count != 2) { notTwoSyllables++; continue; }

            bool framed = r.Mode != 0 && !r.Transposed;
            if (opt.ExcludeOffFinalEndings && framed && d[^1] != 0) { offFinal++; continue; }

            int landing = d[^1];
            units.Add(new AmenUnit(
                r, r.Mode, r.Transposed,
                [.. lastWord.Select(i => d[i] - landing)],
                framed ? landing : null,
                syllables[0],
                syllables[1]));
        }

        var unweighted = units.Select(u => (Unit: u, Weight: 1.0)).ToList();
        var balancedUnits = SourceBalancing.Balance(
            units, u => u.Source, u => u.ShapeKey, collapseRepeatsWithinSource, weightBySource);
        var balanced = balancedUnits.Select(b => (b.Unit, b.Weight)).ToList();

        double balancedTotal = balanced.Sum(b => b.Weight);
        var sources = units.GroupBy(u => u.Source, StringComparer.Ordinal)
            .Select(g =>
            {
                var kept = balancedUnits.Where(b => b.Unit.Source == g.Key).ToList();
                return new AmenSourceRow(
                    g.Key, g.Count(), kept.Count,
                    kept.Count == 0 ? 0 : kept[0].Weight,
                    units.Count == 0 ? 0 : (double)g.Count() / units.Count,
                    balancedTotal == 0 ? 0 : kept.Sum(b => b.Weight) / balancedTotal);
            })
            .OrderByDescending(s => s.Units).ThenBy(s => s.Source, StringComparer.Ordinal)
            .ToImmutableArray();

        static ImmutableArray<CountBucket> BucketsOf(Dictionary<string, int> d)
            => [.. d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new CountBucket(kv.Key, kv.Value))];

        return new AmenMorphologyReport
        {
            Options = opt,
            CollapseRepeatsWithinSource = collapseRepeatsWithinSource,
            WeightBySource = weightBySource,
            CorpusSource = corpus.Source,
            Records = corpus.Records.Length,
            TextEndsAmenByGenre = BucketsOf(byGenre),
            NotThisKindByGenre = BucketsOf(notThisKind),
            ExcludedMissingMusic = missingMusic,
            ExcludedUnderTwentyNotes = underTwenty,
            ExcludedLastWordNotTwoSyllables = notTwoSyllables,
            ExcludedOffFinal = offFinal,
            Units = [.. units],
            Sources = sources,
            Unweighted = StatisticsOf("unweighted", unweighted, opt),
            Balanced = StatisticsOf(BalancedLabel(collapseRepeatsWithinSource, weightBySource), balanced, opt)
        };
    }

    private static string BalancedLabel(bool collapse, bool weight) => (collapse, weight) switch
    {
        (true, true) => "repeats collapsed, weighted by manuscript",
        (true, false) => "repeats collapsed",
        (false, true) => "weighted by manuscript",
        _ => "unweighted"
    };

    private static AmenStatistics StatisticsOf(
        string weighting, IReadOnlyList<(AmenUnit Unit, double Weight)> units, WordMorphologyMeasurementOptions opt)
    {
        List<(int Value, double Weight)> Values(Func<AmenUnit, int> f) => [.. units.Select(u => (f(u.Unit), u.Weight))];
        double Share(Func<AmenUnit, bool> f)
        {
            double total = units.Sum(u => u.Weight);
            return total == 0 ? 0 : units.Where(u => f(u.Unit)).Sum(u => u.Weight) / total;
        }

        var notes = Values(u => u.FromLanding.Length);
        var ambitus = Values(u => u.FromLanding.Max() - u.FromLanding.Min());
        var whole = FiguresOf(units, u => u.FromLanding);
        return new AmenStatistics(
            weighting,
            units.Count,
            WeightedPercentile(notes, opt.BandLowPercentile), WeightedPercentile(notes, 50), WeightedPercentile(notes, opt.BandHighPercentile),
            WeightedPercentile(Values(u => u.NotesOnA), 50), WeightedPercentile(Values(u => u.NotesOnMen), 50),
            Share(u => u.NotesOnA >= 6), Share(u => u.NotesOnMen >= 6),
            WeightedPercentile(ambitus, opt.BandLowPercentile), WeightedPercentile(ambitus, 50), WeightedPercentile(ambitus, opt.BandHighPercentile),
            HistogramOf(Values(u => u.FromLanding[0])),
            HistogramOf(Values(u => u.FromLanding.Min())),
            HistogramOf(Values(u => u.FromLanding.Max())),
            FiguresOf(units, u => u.FromLanding.Length >= 2 ? u.FromLanding[^2..] : null),
            FiguresOf(units, u => u.FromLanding.Length >= 3 ? u.FromLanding[^3..] : null),
            [.. whole.Where(f => f.Notes <= MaxListedNotes)],
            whole.Where(f => f.Notes > MaxListedNotes).Sum(f => f.Share));
    }

    /// <summary>The value at which the cumulative weight first reaches the percentile.</summary>
    private static int WeightedPercentile(List<(int Value, double Weight)> values, int percentile)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v.Value).ToList();
        double target = percentile / 100.0 * sorted.Sum(v => v.Weight);
        double cumulative = 0;
        foreach (var (value, weight) in sorted)
        {
            cumulative += weight;
            if (cumulative >= target - 1e-9) return value;
        }
        return sorted[^1].Value;
    }

    private static ImmutableArray<WeightedValue> HistogramOf(List<(int Value, double Weight)> values)
    {
        double total = values.Sum(v => v.Weight);
        return [.. values.GroupBy(v => v.Value).OrderBy(g => g.Key)
            .Select(g => new WeightedValue(g.Key, g.Count(), total == 0 ? 0 : g.Sum(v => v.Weight) / total))];
    }

    private static ImmutableArray<WeightedFigure> FiguresOf(
        IReadOnlyList<(AmenUnit Unit, double Weight)> units, Func<AmenUnit, ImmutableArray<int>?> figureOf)
    {
        var withFigure = units.Select(u => (u.Unit, u.Weight, Figure: figureOf(u.Unit))).Where(x => x.Figure is not null).ToList();
        double total = withFigure.Sum(x => x.Weight);
        return [.. withFigure
            .GroupBy(x => string.Join(",", x.Figure!.Value), StringComparer.Ordinal)
            .Select(g => new WeightedFigure(
                g.Key, g.First().Figure!.Value.Length, g.Count(),
                g.Select(x => x.Unit.Source).Distinct(StringComparer.Ordinal).Count(),
                total == 0 ? 0 : g.Sum(x => x.Weight) / total))
            .OrderByDescending(f => f.Share).ThenBy(f => f.Figure, StringComparer.Ordinal)];
    }

    // ── Rendering ───────────────────────────────────────────────────────────

    public static string RenderMarkdown(AmenMorphologyReport report)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = report.Options;
        var u = report.Unweighted;
        var b = report.Balanced;
        var sb = new StringBuilder();
        sb.AppendLine("# Amen morphology rows — EmphaticFinalisLandingClosure");
        sb.AppendLine();
        sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} over {report.CorpusSource} ({report.Records} records, the corpus folder). " +
                      "D294 sixty-seventh amendment: counted from the Amen's own landing, the landing from the final where the mode frames it. " +
                      $"Sixty-eighth: the unit is the melody's last word when it has two syllables, in a hymn, hymn verse, sequence or Gloria whose text ends \"Amen\", of {MinChantNotes}+ notes, " +
                      "without the missing-music marker; one global row; the twenty-sixth amendment leaves out an Amen with a mode digit that lands off the final. " +
                      "Sixty-ninth (ISS-247 remedies 1 and 2): " +
                      (report.CollapseRepeatsWithinSource ? "within one manuscript, Amens of the same shape count once; " : "repeats within a manuscript are NOT collapsed; ") +
                      (report.WeightBySource ? "each manuscript's kept Amens share one equal total weight. " : "manuscripts are NOT weighted. ") +
                      $"Every number is given unweighted and balanced. Aggregate statistics only (D288); a whole Amen is listed only at {MaxListedNotes} notes or fewer (D328).");
        sb.AppendLine();

        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine("- Text ends \"Amen\", with a melody: " + Join(report.TextEndsAmenByGenre) + ".");
        sb.AppendLine("- Not this kind (the antiphon's Amen is the differentia's word; the invitatory's ends the invitatory tone; a verse's is the next chant's cue): " + Join(report.NotThisKindByGenre) + ".");
        sb.AppendLine($"- Excluded: missing-music marker {report.ExcludedMissingMusic}; fewer than {MinChantNotes} notes {report.ExcludedUnderTwentyNotes}; " +
                      $"last word not two syllables {report.ExcludedLastWordNotTwoSyllables}; off the final with a mode digit {report.ExcludedOffFinal}.");
        int framed = report.Units.Count(x => x.LandingFromFinal is not null);
        sb.AppendLine($"- UNITS: {report.Units.Length} (with a mode digit, not transposed: {framed}, landing on the final in all; " +
                      $"transposed {report.Units.Count(x => x.Transposed)}; no mode digit {report.Units.Count(x => x.Mode == 0)}).");
        sb.AppendLine();

        sb.AppendLine("## Manuscripts");
        sb.AppendLine();
        sb.AppendLine("| manuscript | Amens | kept after the collapse | weight each | share unweighted | share balanced |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var s in report.Sources)
            sb.AppendLine($"| {s.Source} | {s.Units} | {s.Kept} | {s.WeightEach.ToString("F3", ci)} | {s.UnweightedShare.ToString("P0", ci)} | {s.BalancedShare.ToString("P0", ci)} |");
        sb.AppendLine();

        sb.AppendLine("## The row");
        sb.AppendLine();
        sb.AppendLine($"| | {u.Weighting} | {b.Weighting} |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| units measured | {u.Units} | {b.Units} |");
        sb.AppendLine($"| notes P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | {u.NotesLow}/{u.NotesMedian}/{u.NotesHigh} | {b.NotesLow}/{b.NotesMedian}/{b.NotesHigh} |");
        sb.AppendLine($"| notes on \"A\", median | {u.NotesOnAMedian} | {b.NotesOnAMedian} |");
        sb.AppendLine($"| notes on \"men\", median | {u.NotesOnMenMedian} | {b.NotesOnMenMedian} |");
        sb.AppendLine($"| \"A\" of six or more notes | {u.ShareASixOrMore.ToString("P0", ci)} | {b.ShareASixOrMore.ToString("P0", ci)} |");
        sb.AppendLine($"| \"men\" of six or more notes | {u.ShareMenSixOrMore.ToString("P0", ci)} | {b.ShareMenSixOrMore.ToString("P0", ci)} |");
        sb.AppendLine($"| ambitus P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | {u.AmbitusLow}/{u.AmbitusMedian}/{u.AmbitusHigh} | {b.AmbitusLow}/{b.AmbitusMedian}/{b.AmbitusHigh} |");
        sb.AppendLine($"| first note from the landing | {HistText(u.Entry)} | {HistText(b.Entry)} |");
        sb.AppendLine($"| lowest note from the landing | {HistText(u.Lowest)} | {HistText(b.Lowest)} |");
        sb.AppendLine($"| highest note from the landing | {HistText(u.Highest)} | {HistText(b.Highest)} |");
        sb.AppendLine();

        AppendFigures(sb, "The last two notes, from the landing", u.LastTwo, b.LastTwo, ci);
        AppendFigures(sb, "The last three notes, from the landing", u.LastThree, b.LastThree, ci);
        AppendFigures(sb, $"The whole Amen, from the landing ({MaxListedNotes} notes or fewer; longer: {u.ShareOverListedNotes.ToString("P0", ci)} unweighted, {b.ShareOverListedNotes.ToString("P0", ci)} balanced, not listed)",
            u.WholeAmens, b.WholeAmens, ci);
        return sb.ToString();
    }

    private static void AppendFigures(StringBuilder sb, string title, ImmutableArray<WeightedFigure> unweighted, ImmutableArray<WeightedFigure> balanced, CultureInfo ci)
    {
        sb.AppendLine($"### {title}");
        sb.AppendLine();
        sb.AppendLine("| figure | Amens | manuscripts | share unweighted | share balanced |");
        sb.AppendLine("|---|---:|---:|---:|---:|");
        var balancedByFigure = balanced.ToDictionary(f => f.Figure, StringComparer.Ordinal);
        foreach (var f in unweighted.OrderByDescending(f => balancedByFigure.TryGetValue(f.Figure, out var bf) ? bf.Share : 0).ThenByDescending(f => f.Share).ThenBy(f => f.Figure, StringComparer.Ordinal))
        {
            double bs = balancedByFigure.TryGetValue(f.Figure, out var bf) ? bf.Share : 0;
            sb.AppendLine($"| [{f.Figure}] | {f.Units} | {f.Sources} | {f.Share.ToString("P0", ci)} | {bs.ToString("P0", ci)} |");
        }
        sb.AppendLine();
    }

    private static string HistText(ImmutableArray<WeightedValue> values)
        => string.Join(" ", values.Select(v => $"{v.Value}:{v.Share.ToString("P0", CultureInfo.InvariantCulture)}"));

    private static string Join(ImmutableArray<CountBucket> buckets)
        => buckets.Length == 0 ? "none" : string.Join(", ", buckets.Select(x => $"{(x.Label.Length == 0 ? "(no genre)" : x.Label)} {x.Count}"));
}
