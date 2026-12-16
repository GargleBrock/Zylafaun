using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

/// <summary>Precision/recall of one rule or class threshold against the marked entries.</summary>
public sealed record CalibrationLine(
    string Name,
    int TruePositives,
    int FalsePositives,
    int FalseNegatives)
{
    public double Precision => TruePositives + FalsePositives == 0
        ? 0 : (double)TruePositives / (TruePositives + FalsePositives);
    public double Recall => TruePositives + FalseNegatives == 0
        ? 0 : (double)TruePositives / (TruePositives + FalseNegatives);
}

/// <summary>The whole calibration: base rates, per-rule and per-class lines, corpus-wide coverage.</summary>
public sealed record FlatCalibrationReport
{
    public required FlatInferenceOptions Options { get; init; }
    /// <summary>Entries whose Raw marks at least one flat (the ground-truth set).</summary>
    public required int MarkedEntries { get; init; }
    /// <summary>All B notes across the marked entries.</summary>
    public required int BNotes { get; init; }
    /// <summary>B notes the transcriber marked flat (the positives).</summary>
    public required int MarkedFlats { get; init; }
    public required ImmutableArray<CalibrationLine> RuleLines { get; init; }
    public required ImmutableArray<CalibrationLine> ClassLines { get; init; }
    /// <summary>Corpus-wide (ALL full melodies): B-note count per assigned class.</summary>
    public required ImmutableDictionary<FlatInferenceClass, int> CorpusWideClassCounts { get; init; }
    public required int CorpusWideBNotes { get; init; }
}

/// <summary>
/// The ISS-189 calibration harness — built FIRST, the judge of every rule: runs
/// the inference over the corpus entries that DO mark flats, with their marks
/// hidden (the flat characters stripped from Raw, which changes no note
/// emission), and scores each rule and each class threshold against the
/// transcriber's marks. Known limit, stated in the report: an unmarked B inside
/// a marked entry is treated as a negative, which is only probably right.
/// </summary>
public static class FlatInferenceCalibration
{
    /// <summary>Removes the flat characters; note emission is unchanged (the walk skips them).</summary>
    public static string StripFlatMarks(string raw) =>
        new(raw.Where(c => c is not ('i' or 'y' or 'z')).ToArray());

    public static FlatCalibrationReport Run(
        CantusMelodyCorpus corpus, FlatInferenceOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        options ??= FlatInferenceOptions.Default;

        var rules = new (string Name, FlatEvidence Flag)[]
        {
            ("Tritone leap", FlatEvidence.TritoneLeap),
            ("Outlined tritone", FlatEvidence.OutlinedTritone),
            ("Upper neighbor above la", FlatEvidence.UpperNeighborAboveLa),
            ("Soft-hexachord context", FlatEvidence.SoftHexachordContext),
            ("Mode prior alone", FlatEvidence.ModePrior),
        };
        var ruleTallies = rules.ToDictionary(r => r.Name, _ => (tp: 0, fp: 0, fn: 0));

        var thresholds = new (string Name, FlatInferenceClass Min)[]
        {
            ("Strong and above (D233: counts as inferred flat)", FlatInferenceClass.Strong),
            ("Contextual and above (reported, never consumed)", FlatInferenceClass.Contextual),
        };
        var classTallies = thresholds.ToDictionary(t => t.Name, _ => (tp: 0, fp: 0, fn: 0));

        int markedEntries = 0, bNotes = 0, markedFlats = 0;

        foreach (var m in corpus.Melodies)
        {
            if (string.IsNullOrWhiteSpace(m.Raw) || !m.IsFullMelody()) continue;
            var truth = CantusMelodyParser.FlattedNoteIndices(m.Raw);
            if (truth.IsEmpty) continue;

            var stripped = CantusMelodyParser.Parse(
                m.MelodyId, m.Mode, StripFlatMarks(m.Raw), m.Genre);
            var reference = CantusMelodyParser.Parse(m.MelodyId, m.Mode, m.Raw, m.Genre);
            if (stripped.RelativeSteps.Length != reference.RelativeSteps.Length)
                continue; // alignment guard; the tests assert this never fires

            markedEntries++;
            var truthSet = truth.ToHashSet();
            markedFlats += truth.Length;

            foreach (var b in FlatInferenceEngine.Infer(stripped, options))
            {
                bNotes++;
                bool positive = truthSet.Contains(b.NoteIndex);

                foreach (var (name, flag) in rules)
                {
                    bool fired = b.Evidence.HasFlag(flag);
                    var t = ruleTallies[name];
                    if (fired && positive) t.tp++;
                    else if (fired) t.fp++;
                    else if (positive) t.fn++;
                    ruleTallies[name] = t;
                }
                foreach (var (name, min) in thresholds)
                {
                    bool flagged = b.Class >= min;
                    var t = classTallies[name];
                    if (flagged && positive) t.tp++;
                    else if (flagged) t.fp++;
                    else if (positive) t.fn++;
                    classTallies[name] = t;
                }
            }
        }

        // Corpus-wide coverage: what each class would flag across ALL full melodies.
        var wide = new Dictionary<FlatInferenceClass, int>
        {
            [FlatInferenceClass.Undecidable] = 0,
            [FlatInferenceClass.Contextual] = 0,
            [FlatInferenceClass.Strong] = 0,
        };
        int wideB = 0;
        foreach (var m in corpus.Melodies)
        {
            if (string.IsNullOrWhiteSpace(m.Raw) || !m.IsFullMelody()) continue;
            foreach (var b in FlatInferenceEngine.Infer(m, options))
            {
                wideB++;
                wide[b.Class]++;
            }
        }

        return new FlatCalibrationReport
        {
            Options = options,
            MarkedEntries = markedEntries,
            BNotes = bNotes,
            MarkedFlats = markedFlats,
            RuleLines = [.. rules.Select(r => new CalibrationLine(
                r.Name, ruleTallies[r.Name].tp, ruleTallies[r.Name].fp, ruleTallies[r.Name].fn))],
            ClassLines = [.. thresholds.Select(t => new CalibrationLine(
                t.Name, classTallies[t.Name].tp, classTallies[t.Name].fp, classTallies[t.Name].fn))],
            CorpusWideClassCounts = wide.ToImmutableDictionary(),
            CorpusWideBNotes = wideB
        };
    }

    public static string RenderMarkdown(FlatCalibrationReport r)
    {
        if (r is null) throw new ArgumentNullException(nameof(r));
        var ci = CultureInfo.InvariantCulture;
        string Pc(double v) => (v * 100).ToString("0.#", ci) + "%";
        var sb = new StringBuilder();

        sb.AppendLine("# Flat-inference calibration (ISS-189)");
        sb.AppendLine();
        sb.AppendLine("The rules run over the corpus entries that MARK flats, with the marks");
        sb.AppendLine("hidden, and are scored against the transcriber's marks. Stated limit: an");
        sb.AppendLine("unmarked B inside a marked entry counts as a negative — only probably right.");
        sb.AppendLine("NOTHING consumes any class until he rules which classes count.");
        sb.AppendLine();
        sb.AppendLine($"Ground truth: {r.MarkedEntries} marked entries; {r.BNotes} B notes, of which");
        sb.AppendLine($"{r.MarkedFlats} are marked flat (base rate {Pc((double)r.MarkedFlats / Math.Max(1, r.BNotes))}).");
        sb.AppendLine();
        sb.AppendLine("## Per rule (each alone)");
        sb.AppendLine();
        sb.AppendLine("| Rule | Fired on | Precision | Recall |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var line in r.RuleLines)
        {
            sb.AppendLine($"| {line.Name} | {line.TruePositives + line.FalsePositives} | {Pc(line.Precision)} | {Pc(line.Recall)} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Per class threshold (what a consumer would take)");
        sb.AppendLine();
        sb.AppendLine("| Threshold | Flagged | Precision | Recall |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var line in r.ClassLines)
        {
            sb.AppendLine($"| {line.Name} | {line.TruePositives + line.FalsePositives} | {Pc(line.Precision)} | {Pc(line.Recall)} |");
        }
        sb.AppendLine();
        sb.AppendLine("## Corpus-wide coverage (all full melodies, marked or not)");
        sb.AppendLine();
        sb.AppendLine($"B notes in the whole corpus: {r.CorpusWideBNotes}. Class assignment:");
        foreach (var (cls, count) in r.CorpusWideClassCounts.OrderByDescending(kv => kv.Key))
        {
            sb.AppendLine($"- {cls}: {count} ({Pc((double)count / Math.Max(1, r.CorpusWideBNotes))})");
        }
        sb.AppendLine();
        sb.AppendLine("## Knobs used");
        sb.AppendLine();
        var o = r.Options;
        sb.AppendLine($"WindowNotes {o.WindowNotes}; weights: leap {o.TritoneLeapWeight.ToString(ci)}, outline {o.OutlinedTritoneWeight.ToString(ci)}, " +
            $"neighbor {o.UpperNeighborWeight.ToString(ci)}, hexachord {o.SoftHexachordWeight.ToString(ci)}; " +
            $"mode priors 1–8: {string.Join(" / ", o.ModePriorByMode.Skip(1).Select(v => v.ToString(ci)))}.");
        return sb.ToString();
    }
}
