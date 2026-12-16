using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>
/// One measured template-row proposal: everything a <c>TemplateRow</c> needs,
/// derived as aggregate statistics over one corpus genre group (D232), plus the
/// evidence (shares, per-mode counts, competing sequences) his review reads.
/// </summary>
public sealed record MeasuredGenreRow
{
    public required CantusGenre Genre { get; init; }
    public required int MelodyCount { get; init; }
    /// <summary>Mode (1–8) → melody count; the reported statistic of his 2b choice.</summary>
    public required ImmutableDictionary<int, int> ModeCounts { get; init; }
    /// <summary>How many of the group's melodies had NO source mode (measured under the mode-0 assumptions).</summary>
    public required int ModeUnknownCount { get; init; }

    /// <summary>Per-dimension winning enum value with its share of the group.</summary>
    public required ImmutableDictionary<string, (string Value, double Share)> Dimensions { get; init; }

    /// <summary>The proposed base sequence (position-wise modal kinds at the median count).</summary>
    public required ImmutableArray<PhraseTypeKind> BaseSequence { get; init; }
    /// <summary>The three most frequent verbatim kind sequences, for comparison.</summary>
    public required ImmutableArray<(string Sequence, int Count)> TopSequences { get; init; }

    public required int MedianPhraseCount { get; init; }
    public required int MinPhrases { get; init; }
    public required int MaxPhrases { get; init; }
    public required ImmutableArray<PhraseTypeKind> SignatureAnchors { get; init; }

    // Modal color (ISS-190): B notes across the group, transcriber-marked
    // flats, and D233-consumable (Strong) inferred flats among the unmarked.
    public required int BNotes { get; init; }
    public required int MarkedFlats { get; init; }
    public required int InferredFlats { get; init; }

    // Numeric medians, reported so the enum assignments can be checked.
    public required double MedianNotes { get; init; }
    public required double MedianNotesPerSyllable { get; init; }
    public required double MedianAmbitusSpan { get; init; }
    public required double MedianTenorShare { get; init; }
    public required double MedianFormulaEndingShare { get; init; }
    public required double MedianFourGramShare { get; init; }
    public required double MedianMaxMelisma { get; init; }
}

/// <summary>The whole measurement: proposed rows, excluded groups, and the options that produced them.</summary>
public sealed record CorpusMeasurementReport
{
    public required CorpusMeasurementOptions Options { get; init; }
    public required int TotalMelodies { get; init; }
    public required int MeasuredMelodies { get; init; }
    /// <summary>Mode-0 full melodies measured under the mode-0 assumptions.</summary>
    public required int ModeZeroMeasured { get; init; }
    /// <summary>Mode-0 full melodies excluded (only when the knob is off).</summary>
    public required int ModeZeroExcluded { get; init; }
    public required ImmutableArray<MeasuredGenreRow> Rows { get; init; }
    /// <summary>Genre groups below the row threshold: genre → melody count.</summary>
    public required ImmutableArray<(string Group, int Count)> ExcludedGroups { get; init; }
    /// <summary>
    /// Corpus entries that are NOT full melodies (single-dash incipit/ductus
    /// tokens), by genre — the reason a populous-looking genre can propose no
    /// row: every Kyrie, Sanctus, Agnus Dei, and Gloria entry is such a token.
    /// </summary>
    public required ImmutableArray<(string Group, int Count)> NonFullEntries { get; init; }
}

/// <summary>
/// The D232 measuring pipeline: filters the embedded corpus to full melodies of
/// modes 1–8 with a decodable genre, measures each
/// (<see cref="CorpusMelodyMorphologyMeasurer"/>), groups by genre, and distills
/// each large-enough group into a <see cref="MeasuredGenreRow"/>. Deterministic;
/// callable with no window (D78). Writing rows into
/// <c>PhraseStructureLibrary</c> is a SEPARATE later step that happens only
/// after his review of the rendered report.
/// </summary>
public static class CorpusTemplateRowMeasurementService
{
    public static CorpusMeasurementReport Measure(
        CantusChantCorpus corpus, CorpusMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        options ??= CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();

        // Mode-0 entries: measured under the two [DESIGNER] assumptions on
        // CorpusMeasurementOptions (final = last note; empirical recitation
        // axis), or excluded when the knob is off. Heuristic mode inference was
        // evaluated and rejected — see the options file for the calibration.
        var eligible = corpus.Records
            .Where(m => m.IsFullMelody()
                && !m.DegreesFromFinal.IsDefaultOrEmpty
                && (m.Mode is >= 1 and <= 8
                    || (m.Mode == 0 && options.IncludeModeZeroMelodies)))
            .Select(MeasurementReferenceDegrees.RebasedToFinal)
            .OrderBy(m => m.ChantId, StringComparer.Ordinal)
            .ToList();
        int modeZeroMeasured = eligible.Count(m => m.Mode == 0);
        int modeZeroExcluded = corpus.Records.Count(m =>
            m.IsFullMelody() && !m.DegreesFromFinal.IsDefaultOrEmpty && m.Mode == 0) - modeZeroMeasured;

        var nonFull = corpus.Records
            .Where(m => !m.IsFullMelody() || m.DegreesFromFinal.IsDefaultOrEmpty)
            .GroupBy(m => CantusGenreLookup.Parse(m.Genre))
            .OrderByDescending(g => g.Count())
            .Select(g => (g.Key == CantusGenre.Unknown
                ? "(no genre letter)"
                : CantusGenreLookup.GetFullName(g.Key), g.Count()))
            .ToImmutableArray();

        var measurements = new List<CorpusMelodyMeasurement>(eligible.Count);
        foreach (var melody in eligible)
        {
            measurements.Add(CorpusMelodyMorphologyMeasurer.Measure(melody, options, cadenceTable));
        }

        var rows = ImmutableArray.CreateBuilder<MeasuredGenreRow>();
        var excluded = ImmutableArray.CreateBuilder<(string, int)>();
        foreach (var group in measurements
            .GroupBy(m => m.Genre)
            .OrderByDescending(g => g.Count()))
        {
            string name = group.Key == CantusGenre.Unknown
                ? "(no genre letter)"
                : CantusGenreLookup.GetFullName(group.Key);
            if (group.Key == CantusGenre.Unknown || group.Count() < options.MinMelodiesPerRow)
            {
                excluded.Add((name, group.Count()));
                continue;
            }
            rows.Add(BuildRow(group.Key, group.ToList(), options));
        }

        return new CorpusMeasurementReport
        {
            Options = options,
            TotalMelodies = corpus.Records.Length,
            MeasuredMelodies = measurements.Count,
            ModeZeroMeasured = modeZeroMeasured,
            ModeZeroExcluded = modeZeroExcluded,
            Rows = rows.ToImmutable(),
            ExcludedGroups = excluded.ToImmutable(),
            NonFullEntries = nonFull
        };
    }

    private static MeasuredGenreRow BuildRow(
        CantusGenre genre, List<CorpusMelodyMeasurement> group, CorpusMeasurementOptions options)
    {
        var modeCounts = group.GroupBy(m => m.Mode)
            .ToImmutableDictionary(g => g.Key, g => g.Count());

        var dimensions = ImmutableDictionary.CreateBuilder<string, (string, double)>();
        void Dim<T>(string dimension, Func<CorpusMelodyMeasurement, T> selector) where T : notnull
        {
            var winner = group.GroupBy(selector).OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key.ToString(), StringComparer.Ordinal).First();
            dimensions[dimension] = (winner.Key.ToString()!, (double)winner.Count() / group.Count);
        }
        Dim("Density", m => m.Density);
        Dim("Ambitus", m => m.Ambitus);
        Dim("Contour", m => m.Contour);
        Dim("Recitation", m => m.Recitation);
        Dim("Cadence", m => m.Cadence);
        Dim("Ornament", m => m.Ornament);
        Dim("Formula", m => m.Formula);
        Dim("Boundary", m => m.Boundary);
        Dim("Repetition", m => m.Repetition);
        Dim("Mode", m => m.ModeBehavior);

        var phraseCounts = group.Select(m => m.PhraseCount).OrderBy(c => c).ToList();
        int median = phraseCounts[phraseCounts.Count / 2];
        int minBand = Math.Max(2, Percentile(phraseCounts, options.CountBandLowPercentile));
        int maxBand = Math.Max(minBand, Percentile(phraseCounts, options.CountBandHighPercentile));

        var baseSequence = PositionwiseModalSequence(group, median);

        var topSequences = group
            .GroupBy(m => string.Join(" → ", m.PhraseKinds))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Take(3)
            .Select(g => (g.Key, g.Count()))
            .ToImmutableArray();

        // Signature anchors: non-boundary kinds present in enough of the group.
        var anchorCounts = new Dictionary<PhraseTypeKind, int>();
        foreach (var m in group)
        {
            var interior = new HashSet<PhraseTypeKind>();
            for (int i = 1; i < m.PhraseKinds.Length - 1; i++) interior.Add(m.PhraseKinds[i]);
            foreach (var k in interior)
                anchorCounts[k] = anchorCounts.TryGetValue(k, out int c) ? c + 1 : 1;
        }
        var anchors = anchorCounts
            .Where(kv => (double)kv.Value / group.Count >= options.SignatureAnchorShare)
            .OrderBy(kv => kv.Key.ToString(), StringComparer.Ordinal)
            .Select(kv => kv.Key)
            .ToImmutableArray();

        return new MeasuredGenreRow
        {
            Genre = genre,
            MelodyCount = group.Count,
            ModeCounts = modeCounts,
            ModeUnknownCount = group.Count(m => m.Mode == 0),
            Dimensions = dimensions.ToImmutable(),
            BaseSequence = baseSequence,
            TopSequences = topSequences,
            MedianPhraseCount = median,
            MinPhrases = minBand,
            MaxPhrases = maxBand,
            SignatureAnchors = anchors,
            BNotes = group.Sum(m => m.BNoteCount),
            MarkedFlats = group.Sum(m => m.MarkedFlatCount),
            InferredFlats = group.Sum(m => m.InferredFlatCount),
            MedianNotes = Median(group.Select(m => (double)m.NoteCount)),
            MedianNotesPerSyllable = Median(group.Select(m => m.MeanNotesPerSyllable)),
            MedianAmbitusSpan = Median(group.Select(m => (double)m.AmbitusSpan)),
            MedianTenorShare = Median(group.Select(m => m.TenorShare)),
            MedianFormulaEndingShare = Median(group.Select(m => m.FormulaEndingShare)),
            MedianFourGramShare = Median(group.Select(m => m.RepeatedFourGramShare)),
            MedianMaxMelisma = Median(group.Select(m => (double)m.MaxSyllableMelisma))
        };
    }

    /// <summary>
    /// The proposed base sequence: melodies are stretched proportionally onto
    /// the group's median phrase count, and each slot takes the most frequent
    /// kind mapped to it. First and last slots read only actual first/last
    /// kinds, so openings and closes stay honest.
    /// </summary>
    private static ImmutableArray<PhraseTypeKind> PositionwiseModalSequence(
        List<CorpusMelodyMeasurement> group, int slots)
    {
        if (slots < 2) slots = 2;
        var counts = new Dictionary<PhraseTypeKind, int>[slots];
        for (int s = 0; s < slots; s++) counts[s] = new Dictionary<PhraseTypeKind, int>();

        foreach (var m in group)
        {
            int len = m.PhraseKinds.Length;
            if (len == 0) continue;
            for (int i = 0; i < len; i++)
            {
                int slot = i == 0 ? 0
                    : i == len - 1 ? slots - 1
                    : len <= 2 ? 0
                    : 1 + (int)Math.Round((double)(i - 1) / Math.Max(1, len - 2) * Math.Max(0, slots - 3));
                if (slot <= 0 && i > 0) slot = Math.Min(1, slots - 1);
                if (slot >= slots - 1 && i < len - 1) slot = Math.Max(slots - 2, 0);
                var dict = counts[slot];
                dict[m.PhraseKinds[i]] = dict.TryGetValue(m.PhraseKinds[i], out int c) ? c + 1 : 1;
            }
        }

        // A slot no melody mapped anything to is DROPPED, never filled with an
        // invented kind (no-invented-semantics rule).
        var sequence = ImmutableArray.CreateBuilder<PhraseTypeKind>(slots);
        for (int s = 0; s < slots; s++)
        {
            if (counts[s].Count == 0) continue;
            sequence.Add(counts[s].OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key.ToString(), StringComparer.Ordinal).First().Key);
        }
        return sequence.ToImmutable();
    }

    private static int Percentile(List<int> sorted, int percentile)
    {
        if (sorted.Count == 0) return 0;
        int index = (int)Math.Round((percentile / 100.0) * (sorted.Count - 1));
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return 0;
        return sorted[sorted.Count / 2];
    }

    /// <summary>
    /// Renders the whole measurement as the markdown report he reviews before
    /// any row is written into the library: the knob values, the threshold
    /// tables, the classification table, and every proposed row with its
    /// evidence.
    /// </summary>
    public static string RenderMarkdown(CorpusMeasurementReport report)
    {
        if (report is null) throw new ArgumentNullException(nameof(report));
        var o = report.Options;
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;

        sb.AppendLine("# Corpus-measured morphology template rows (D232)");
        sb.AppendLine();
        sb.AppendLine("Generated by `CorpusTemplateRowMeasurementService` over the embedded Cantus");
        sb.AppendLine($"corpus: {report.TotalMelodies} entries, {report.MeasuredMelodies} measured (full melodies,");
        sb.AppendLine("modes 1–8). NOTHING here has been written into `PhraseStructureLibrary` —");
        sb.AppendLine("these are proposals awaiting his review. Aggregate numbers only (D220).");
        sb.AppendLine();
        sb.AppendLine($"Melodies without a source mode: {report.ModeZeroMeasured} measured under the two");
        sb.AppendLine("mode-0 assumptions — FINAL = LAST NOTE (degrees re-based to the melody's own");
        sb.AppendLine("final pitch) and the EMPIRICAL RECITATION AXIS (its most frequent degree above");
        sb.AppendLine("the final standing in for the modal tenor). Both are [DESIGNER] assumptions.");
        sb.AppendLine("Stated plainly: for such a melody the Cadence dimension IS the first assumption,");
        sb.AppendLine("not a measurement. Heuristic mode inference was evaluated and REJECTED — against");
        sb.AppendLine("the 655 known-mode melodies it is 40% exact at confidence ≥0.25 (n=276), 64% at");
        sb.AppendLine("≥0.35 (n=48), and assigns nothing at the corpus builder's 0.70 threshold.");
        if (report.ModeZeroExcluded > 0)
            sb.AppendLine($"Excluded mode-0 melodies (knob off): {report.ModeZeroExcluded}.");
        sb.AppendLine();

        sb.AppendLine("## Knob values used ([DESIGNER], every one changeable)");
        sb.AppendLine();
        sb.AppendLine("| Knob | Value | Meaning |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| IncludeModeZeroMelodies | {o.IncludeModeZeroMelodies} | mode-0 melodies measured under the two assumptions above |");
        sb.AppendLine($"| CadenceCutMinSpanNotes | {o.CadenceCutMinSpanNotes} | fewest notes before a cadence match may cut a phrase |");
        sb.AppendLine($"| MaxSpanNotes | {o.MaxSpanNotes} | ceiling forcing a cut without a match |");
        sb.AppendLine($"| TailFoldFraction | {o.TailFoldFraction.ToString(ci)} | tail shorter than this × ceiling folds back |");
        sb.AppendLine($"| MelismaticNotesPerSyllable | {o.MelismaticNotesPerSyllable.ToString(ci)} | span mean notes/syllable ≥ this = Melismatic |");
        sb.AppendLine($"| RecitationalTenorShare | {o.RecitationalTenorShare.ToString(ci)} | span tenor share ≥ this = Recitational |");
        sb.AppendLine($"| IterativeMatchShare / LengthTolerance | {o.IterativeMatchShare.ToString(ci)} / {o.IterativeLengthTolerance.ToString(ci)} | span repeats previous = Iterative |");
        sb.AppendLine($"| DensityNotesPerSyllableBounds | {string.Join(" / ", o.DensityNotesPerSyllableBounds)} | Sparse / Moderate / Dense / HighlyOrnate |");
        sb.AppendLine($"| AmbitusSpanBounds | {string.Join(" / ", o.AmbitusSpanBounds)} | Narrow / Moderate / Wide (degrees) |");
        sb.AppendLine($"| RecitationTenorShareBounds | {string.Join(" / ", o.RecitationTenorShareBounds)} | None / Light / Strong / Dominant |");
        sb.AppendLine($"| OrnamentMaxMelismaBounds | {string.Join(" / ", o.OrnamentMaxMelismaBounds)} | Low / Moderate / High / Saturated (longest word melisma) |");
        sb.AppendLine($"| FormulaEndingShareBounds | {string.Join(" / ", o.FormulaEndingShareBounds)} | Free / BoundaryFormulas / Pervasive |");
        sb.AppendLine($"| RepetitionFourGramShareBounds | {string.Join(" / ", o.RepetitionFourGramShareBounds)} | Through / Reprise / (Strophic·Paired·Responsorial) |");
        sb.AppendLine($"| ArchApexCentralFraction / ContourMinRise | {o.ArchApexCentralFraction.ToString(ci)} / {o.ContourMinRise} | Arch detection |");
        sb.AppendLine($"| ModeBehaviorPolarizedShare / TenorLead | {o.ModeBehaviorPolarizedShare.ToString(ci)} / {o.ModeBehaviorTenorLead.ToString(ci)} | Weak / Polarized / TenorDominant / FinalDominant |");
        sb.AppendLine($"| MinMelodiesPerRow | {o.MinMelodiesPerRow} | smallest genre group proposing a row |");
        sb.AppendLine($"| CountBand percentiles | P{o.CountBandLowPercentile}–P{o.CountBandHighPercentile} | phrase-count band |");
        sb.AppendLine($"| SignatureAnchorShare | {o.SignatureAnchorShare.ToString(ci)} | interior kind present in ≥ this share = anchor |");
        sb.AppendLine();

        sb.AppendLine("## Span → phrase-kind classification table ([DESIGNER])");
        sb.AppendLine();
        sb.AppendLine("| Position | Character | Condition | Kind |");
        sb.AppendLine("|---|---|---|---|");
        sb.AppendLine("| First | Melismatic | — | MelismaticIntonation |");
        sb.AppendLine("| First | Recitational | — | DirectRecitation |");
        sb.AppendLine("| First | Plain/Iterative | starts at/above tenor | Exclamatory |");
        sb.AppendLine("| First | Plain/Iterative | starts below final | Intonation |");
        sb.AppendLine("| First | Plain/Iterative | starts on final | FinalisIntonation |");
        sb.AppendLine("| First | Plain/Iterative | otherwise | Intonation |");
        sb.AppendLine("| Medial | Iterative | — | Iterative |");
        sb.AppendLine("| Medial | Melismatic | — | OpenMelisma |");
        sb.AppendLine("| Medial | Recitational | — | StableRecitation |");
        sb.AppendLine("| Medial | Plain | ends on final | Cadential |");
        sb.AppendLine("| Medial | Plain | ends on tenor | Bridge |");
        sb.AppendLine("| Medial | Plain | otherwise | Progressive |");
        sb.AppendLine("| Last | Iterative | — | StrophicRepeat |");
        sb.AppendLine("| Last | Melismatic | ends on final | ExtendedMelisma |");
        sb.AppendLine("| Last | Melismatic | otherwise | Transitional |");
        sb.AppendLine("| Last | Recitational | — | DirectCadence |");
        sb.AppendLine("| Last | Plain | ends on final | Cadential |");
        sb.AppendLine("| Last | Plain | otherwise | Transitional |");
        sb.AppendLine();

        sb.AppendLine("## Proposed rows");
        foreach (var row in report.Rows)
        {
            sb.AppendLine();
            sb.AppendLine($"### {CantusGenreLookup.GetFullName(row.Genre)} — {row.MelodyCount} melodies");
            sb.AppendLine();
            var modes = string.Join(", ", row.ModeCounts.OrderBy(kv => kv.Key)
                .Select(kv => kv.Key == 0 ? $"no source mode: {kv.Value}" : $"mode {kv.Key}: {kv.Value}"));
            sb.AppendLine($"Modes (reported statistic, not a row-splitter): {modes}");
            sb.AppendLine();
            if (row.ModeUnknownCount > 0)
            {
                sb.AppendLine($"Melodies measured under the mode-0 assumptions: {row.ModeUnknownCount} of {row.MelodyCount}.");
                sb.AppendLine();
            }
            sb.AppendLine("| Dimension | Winning value | Share | Median measurement |");
            sb.AppendLine("|---|---|---|---|");
            string Pc(double v) => (v * 100).ToString("0", ci) + "%";
            string N(double v) => v.ToString("0.##", ci);
            var medians = new Dictionary<string, string>
            {
                ["Density"] = $"{N(row.MedianNotesPerSyllable)} notes/syllable",
                ["Ambitus"] = $"{N(row.MedianAmbitusSpan)} degrees",
                ["Recitation"] = $"tenor share {Pc(row.MedianTenorShare)}",
                ["Ornament"] = $"longest melisma {N(row.MedianMaxMelisma)}",
                ["Formula"] = $"matched endings {Pc(row.MedianFormulaEndingShare)}",
                ["Repetition"] = $"repeated 4-grams {Pc(row.MedianFourGramShare)}",
            };
            foreach (var dim in new[] { "Density", "Ambitus", "Contour", "Recitation", "Cadence",
                "Ornament", "Formula", "Boundary", "Repetition", "Mode" })
            {
                var (value, share) = row.Dimensions[dim];
                medians.TryGetValue(dim, out var med);
                sb.AppendLine($"| {dim} | {value} | {Pc(share)} | {med ?? "—"} |");
            }
            sb.AppendLine();
            sb.AppendLine($"Base sequence (median {row.MedianPhraseCount} phrases, median {N(row.MedianNotes)} notes):");
            sb.AppendLine();
            sb.AppendLine($"> {string.Join(" → ", row.BaseSequence)}");
            sb.AppendLine();
            sb.AppendLine($"Count band: {row.MinPhrases}–{row.MaxPhrases} phrases " +
                $"(P{report.Options.CountBandLowPercentile}–P{report.Options.CountBandHighPercentile}).");
            sb.AppendLine($"Signature anchors: {(row.SignatureAnchors.IsEmpty ? "none reach the share bound" : string.Join(", ", row.SignatureAnchors))}.");
            if (row.BNotes > 0)
            {
                int neither = row.BNotes - row.MarkedFlats - row.InferredFlats;
                sb.AppendLine($"Modal color (ISS-190/D233): {row.BNotes} B notes — " +
                    $"{row.MarkedFlats} marked flat ({Pc((double)row.MarkedFlats / row.BNotes)}), " +
                    $"{row.InferredFlats} inferred flat at Strong ({Pc((double)row.InferredFlats / row.BNotes)}), " +
                    $"{neither} undecided ({Pc((double)neither / row.BNotes)}) — undecided is NOT B♮.");
            }
            else
            {
                sb.AppendLine("Modal color (ISS-190): the group's melodies touch no B at all.");
            }
            sb.AppendLine();
            sb.AppendLine("Most frequent verbatim sequences:");
            foreach (var (seq, count) in row.TopSequences)
            {
                sb.AppendLine($"- ({count}×) {seq}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("## Groups below the row threshold");
        sb.AppendLine();
        foreach (var (group, count) in report.ExcludedGroups)
        {
            sb.AppendLine($"- {group}: {count} melodies — no row proposed.");
        }
        sb.AppendLine();
        sb.AppendLine("## Entries that are not full melodies (incipit / ductus tokens)");
        sb.AppendLine();
        sb.AppendLine("These never reach measurement — a genre listed here with no row above has");
        sb.AppendLine("NO full melodies in the corpus, only opening fragments of ~10 notes:");
        sb.AppendLine();
        foreach (var (group, count) in report.NonFullEntries)
        {
            sb.AppendLine($"- {group}: {count} entries.");
        }
        return sb.ToString();
    }
}
