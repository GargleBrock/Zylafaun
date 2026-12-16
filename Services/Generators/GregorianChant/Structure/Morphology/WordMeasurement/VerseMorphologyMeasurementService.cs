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

/// <summary>One measured verse: the record it comes from, its notes, its syllables
/// and, where found, the respond it answers.</summary>
public sealed record VerseUnit(
    CantusChantRecord Record,
    string Genre,
    string Kind,
    string VerseClass,
    int Mode,
    bool Transposed,
    ImmutableArray<int> NoteIndices,
    ImmutableArray<int> Degrees,
    ImmutableArray<int> SyllableNoteCounts,
    int? RespondAmbitus,
    int? RespondNotes);

/// <summary>The verse-specific numbers of one scope, beside its
/// <see cref="MeasuredWordKindRow"/>.</summary>
public sealed record VerseScopeExtras(
    string Kind,
    string Scope,
    int SyllablesLow,
    int SyllablesMedian,
    int SyllablesHigh,
    int NotesPerSyllableLow,
    int NotesPerSyllableMedian,
    int NotesPerSyllableHigh,
    int NotesPerSyllableMax,
    long SyllableCount,
    long SyllablesOfSixOrMore,
    long SyllablesOfFifteenOrMore,
    int UnitsWithRespond,
    int AmbitusMinusRespondLow,
    int AmbitusMinusRespondMedian,
    int AmbitusMinusRespondHigh,
    int UnitsWiderThanRespond,
    int UnitsAThirdOrMoreWider,
    int NotesMinusRespondMedian);

/// <summary>The verse report.</summary>
public sealed record VerseMorphologyReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }
    public required string CorpusSource { get; init; }
    public required int Records { get; init; }
    public required ImmutableArray<CountBucket> CandidatesByGenre { get; init; }
    public required ImmutableArray<CountBucket> ExcludedUnderTwentyNotes { get; init; }
    public required ImmutableArray<CountBucket> ExcludedMissingMusic { get; init; }
    public required int AlleluiasWithoutSectionBar { get; init; }
    public required ImmutableArray<CountBucket> ExcludedModeUnknown { get; init; }
    public required ImmutableArray<CountBucket> ExcludedTransposedWithoutRespond { get; init; }
    public required ImmutableArray<CountBucket> UnitsByGenre { get; init; }
    public required ImmutableArray<MeasuredWordKindRow> Rows { get; init; }
    public required ImmutableArray<VerseScopeExtras> Extras { get; init; }
}

/// <summary>
/// The WideBody measurement (D294 forty-sixth and forty-seventh amendments, chant
/// thread, 2026-10-24) over the Cantus Database corpus folder: ONE UNIT = ONE WHOLE
/// VERSE RECORD, entry and exit from the MODAL FINAL, the respond's ambitus beside.
/// Two kinds are measured: WideBody — the Mass soloist verses (gradual, tract and
/// offertory verses, and the Alleluia's verse after its first section bar) — and
/// OfficeVerse, the Office responsory verses as a row of their own, their
/// special-melody (S), formula (r) and plain marks kept apart. The dimensions are
/// the nine kinds' (the same accumulator and reducer), plus the verse's syllable
/// density and its ambitus against the respond's. Rendered by the test to
/// <c>Design, etc/VERSE_MORPHOLOGY_ROWS.md</c> when
/// <c>ZYLAFAUN_VERSE_MORPHOLOGY_REPORT</c> names a path.
/// </summary>
public static class VerseMorphologyMeasurementService
{
    public const string WideBodyKind = nameof(MelodicSegmentKind.WideBody);
    public const string OfficeVerseKind = "OfficeVerse";
    public const string AlleluiaVerseGenre = "Al verse";
    public const int MinVerseNotes = 20;

    /// <summary>The Mass verse genres with the respond genre each answers.</summary>
    private static readonly (string Verse, string Respond)[] MassVerseGenres =
        [("GrV", "Gr"), ("TcV", "Tc"), ("OfV", "Of")];

    /// <summary>How far back (records of the same source) a verse's respond is sought.</summary>
    private const int RespondSearchDistance = 12;

    public static VerseMorphologyReport Measure(
        CantusChantCorpus corpus, WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;
        var records = corpus.Records;

        var candidates = new Dictionary<string, int>();
        var underTwenty = new Dictionary<string, int>();
        var missingMusic = new Dictionary<string, int>();
        var modeUnknown = new Dictionary<string, int>();
        var transposedNoRespond = new Dictionary<string, int>();
        var unitsByGenre = new Dictionary<string, int>();
        int alleluiasWithoutBar = 0;
        var units = new List<VerseUnit>();

        void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int c) ? c + 1 : 1;

        for (int i = 0; i < records.Length; i++)
        {
            var r = records[i];
            if (!r.HasMelody || !r.IsFullMelody()) continue;

            string? genreLabel = null;
            string? respondGenre = null;
            string kind;
            if (r.Genre == "V") { genreLabel = "V"; kind = OfficeVerseKind; respondGenre = "R"; }
            else if (r.Genre == "Al") { genreLabel = AlleluiaVerseGenre; kind = WideBodyKind; }
            else
            {
                var mass = MassVerseGenres.FirstOrDefault(g => g.Verse == r.Genre);
                if (mass.Verse is null) continue;
                genreLabel = mass.Verse; kind = WideBodyKind; respondGenre = mass.Respond;
            }

            Count(candidates, genreLabel);

            // (3) a verse with the missing-music marker inside is out.
            if (r.HasMissingMusicMarker()) { Count(missingMusic, genreLabel); continue; }

            // The unit's notes: the whole record, or the Alleluia's verse after the first section bar (4).
            ImmutableArray<int> indices;
            int? respondAmbitus = null, respondNotes = null;
            ImmutableArray<int> framed;
            int mode;
            bool transposed;
            if (r.Genre == "Al")
            {
                var split = AlleluiaVerseRange(r);
                if (split is null) { alleluiasWithoutBar++; continue; }
                var (start, end) = split.Value;
                indices = [.. Enumerable.Range(start, end - start)];
                if (indices.Length < MinVerseNotes) { Count(underTwenty, genreLabel); continue; }
                mode = r.Mode;
                transposed = r.Transposed;
                if (mode == 0) { Count(modeUnknown, genreLabel); continue; }
                framed = r.DegreesFromFinal; // the Alleluia's own final frames both halves
                var respond = framed.Take(start).ToArray();
                if (transposed)
                {
                    // A transposed Alleluia: frame both halves from the respond's last note, the final.
                    var parsed = ParsedDegrees(r, mode);
                    if (parsed.Length != r.DegreesFromFinal.Length) { Count(transposedNoRespond, genreLabel); continue; }
                    int final = parsed[start - 1];
                    framed = [.. parsed.Select(d => d - final)];
                    respond = framed.Take(start).ToArray();
                }
                if (respond.Length > 0) { respondAmbitus = respond.Max() - respond.Min(); respondNotes = respond.Length; }
            }
            else
            {
                indices = [.. Enumerable.Range(0, r.DegreesFromFinal.Length)];
                if (indices.Length < MinVerseNotes) { Count(underTwenty, genreLabel); continue; }

                var respondRecord = FindRespond(records, i, respondGenre!);
                bool respondUsable = respondRecord is not null && respondRecord.HasMelody;

                // The verse's mode is its own mark; a verse without a mode digit (the formula
                // mark "r", "*", "?") takes its respond's mode — an Office verse's mode is the
                // responsory's (forty-sixth amendment).
                bool modeFromRespond = r.Mode == 0 && respondUsable && respondRecord!.Mode != 0;
                mode = r.Mode != 0 ? r.Mode : modeFromRespond ? respondRecord!.Mode : 0;
                transposed = r.Mode != 0 ? r.Transposed : modeFromRespond && respondRecord!.Transposed;
                if (mode == 0) { Count(modeUnknown, genreLabel); continue; }

                if (!transposed)
                {
                    framed = modeFromRespond ? ParsedDegrees(r, mode) : r.DegreesFromFinal;
                    if (framed.Length != r.DegreesFromFinal.Length) { Count(modeUnknown, genreLabel); continue; }
                    if (respondUsable)
                    {
                        var rd = modeFromRespond || respondRecord!.Mode != mode
                            ? ParsedDegrees(respondRecord!, mode)
                            : respondRecord!.DegreesFromFinal;
                        if (rd.Length > 0) { respondAmbitus = rd.Max() - rd.Min(); respondNotes = rd.Length; }
                    }
                }
                else
                {
                    // A transposed verse ends off the final, so the record's last-note frame is
                    // wrong for it; the respond's last note is the final. Without a respond the
                    // unit's frame is unknown and it is excluded.
                    if (!respondUsable || !respondRecord!.Transposed) { Count(transposedNoRespond, genreLabel); continue; }
                    var parsedVerse = ParsedDegrees(r, mode);
                    var parsedRespond = ParsedDegrees(respondRecord, mode);
                    if (parsedVerse.Length != r.DegreesFromFinal.Length || parsedRespond.Length == 0) { Count(transposedNoRespond, genreLabel); continue; }
                    int final = parsedRespond[^1];
                    framed = [.. parsedVerse.Select(d => d - final)];
                    var rd = parsedRespond.Select(d => d - final).ToArray();
                    respondAmbitus = rd.Max() - rd.Min();
                    respondNotes = rd.Length;
                }
            }

            string verseClass = kind == OfficeVerseKind
                ? CantusModeMark.IsSpecialVerseMelody(r.ModeMark) ? "special (S)"
                  : CantusModeMark.IsFormula(r.ModeMark) ? "formula (r)" : "plain"
                : genreLabel;

            var syllables = SyllableNoteCounts(r, indices);
            Count(unitsByGenre, genreLabel);
            units.Add(new VerseUnit(r, genreLabel, kind, verseClass, mode, transposed, indices,
                [.. indices.Select(k => framed[k])], syllables, respondAmbitus, respondNotes));
        }

        // Rows: per kind, the scopes global, mode 1–8, and the classes (Mass genres / Office marks).
        var rows = ImmutableArray.CreateBuilder<MeasuredWordKindRow>();
        var extras = ImmutableArray.CreateBuilder<VerseScopeExtras>();
        foreach (string kind in new[] { WideBodyKind, OfficeVerseKind })
        {
            var ofKind = units.Where(u => u.Kind == kind).ToList();
            AddScope(kind, "global", ofKind, opt, rows, extras);
            for (int mode = 1; mode <= 8; mode++)
                AddScope(kind, $"mode {mode}", ofKind.Where(u => u.Mode == mode).ToList(), opt, rows, extras);
            AddScope(kind, "transposed", ofKind.Where(u => u.Transposed).ToList(), opt, rows, extras);
            foreach (string cls in ofKind.Select(u => u.VerseClass).Distinct().OrderBy(s => s, StringComparer.Ordinal))
                AddScope(kind, cls, ofKind.Where(u => u.VerseClass == cls).ToList(), opt, rows, extras);
        }

        static ImmutableArray<CountBucket> BucketsOf(Dictionary<string, int> d)
            => [.. d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new CountBucket(kv.Key, kv.Value))];

        return new VerseMorphologyReport
        {
            Options = opt,
            CorpusSource = corpus.Source,
            Records = records.Length,
            CandidatesByGenre = BucketsOf(candidates),
            ExcludedUnderTwentyNotes = BucketsOf(underTwenty),
            ExcludedMissingMusic = BucketsOf(missingMusic),
            AlleluiasWithoutSectionBar = alleluiasWithoutBar,
            ExcludedModeUnknown = BucketsOf(modeUnknown),
            ExcludedTransposedWithoutRespond = BucketsOf(transposedNoRespond),
            UnitsByGenre = BucketsOf(unitsByGenre),
            Rows = rows.ToImmutable(),
            Extras = extras.ToImmutable()
        };
    }

    private static void AddScope(
        string kind, string scope, List<VerseUnit> units, WordMorphologyMeasurementOptions opt,
        ImmutableArray<MeasuredWordKindRow>.Builder rows, ImmutableArray<VerseScopeExtras>.Builder extras)
    {
        var acc = new WordMorphologyMeasurementService.KindAccumulator();
        var syllablesPerUnit = new List<int>();
        var notesPerSyllable = new List<int>();
        var ambitusDiff = new List<int>();
        var notesDiff = new List<int>();
        foreach (var u in units)
        {
            // The accumulator's anchors: a WideBody unit is neither tenor- nor
            // landing-anchored, so entry and exit are counted from the final (0).
            var unit = new ClassifiedWordUnit(
                MelodicSegmentKind.WideBody,
                [.. Enumerable.Range(0, u.Degrees.Length)],
                u.SyllableNoteCounts.Length,
                u.SyllableNoteCounts.Length == 0 ? 0 : u.SyllableNoteCounts.Max(),
                NextNoteIndex: null);
            WordMorphologyMeasurementService.AccumulateUnit(
                acc, unit, u.Degrees, axis: 0, u.Record.ChantId, opt, ImmutableArray<StoredFlatClass>.Empty);
            syllablesPerUnit.Add(u.SyllableNoteCounts.Length);
            notesPerSyllable.AddRange(u.SyllableNoteCounts);
            if (u.RespondAmbitus is { } ra)
            {
                int ambitus = u.Degrees.Max() - u.Degrees.Min();
                ambitusDiff.Add(ambitus - ra);
                notesDiff.Add(u.Degrees.Length - (u.RespondNotes ?? 0));
            }
        }
        rows.Add(WordMorphologyMeasurementService.ReduceRow(kind, scope, acc, opt));
        extras.Add(new VerseScopeExtras(
            kind, scope,
            Pct(syllablesPerUnit, opt.BandLowPercentile), Pct(syllablesPerUnit, 50), Pct(syllablesPerUnit, opt.BandHighPercentile),
            Pct(notesPerSyllable, opt.BandLowPercentile), Pct(notesPerSyllable, 50), Pct(notesPerSyllable, opt.BandHighPercentile),
            notesPerSyllable.Count == 0 ? 0 : notesPerSyllable.Max(),
            notesPerSyllable.Count,
            notesPerSyllable.Count(n => n >= 6),
            notesPerSyllable.Count(n => n >= 15),
            ambitusDiff.Count,
            Pct(ambitusDiff, opt.BandLowPercentile), Pct(ambitusDiff, 50), Pct(ambitusDiff, opt.BandHighPercentile),
            ambitusDiff.Count(d => d > 0),
            ambitusDiff.Count(d => d >= 2),
            Pct(notesDiff, 50)));
    }

    /// <summary>The nearest preceding record of the respond's genre in the same source,
    /// within <see cref="RespondSearchDistance"/> records; null when none.</summary>
    public static CantusChantRecord? FindRespond(ImmutableArray<CantusChantRecord> records, int verseIndex, string respondGenre)
    {
        var verse = records[verseIndex];
        for (int k = verseIndex - 1; k >= 0 && verseIndex - k <= RespondSearchDistance; k--)
        {
            var c = records[k];
            if (c.Source != verse.Source) return null;
            if (c.Genre == respondGenre) return c;
        }
        return null;
    }

    /// <summary>The Alleluia's verse (forty-seventh amendment, point 4): the notes after the
    /// first section bar ("4" with pitches on both sides) up to the next section bar or the
    /// end, as [start, end) note indices; null when the record holds no section bar.</summary>
    public static (int Start, int End)? AlleluiaVerseRange(CantusChantRecord r)
    {
        string v = r.Volpiano;
        int firstBar = InteriorSectionBarAt(v, 0);
        if (firstBar < 0) return null;
        int start = NotesBefore(r, firstBar);
        int secondBar = InteriorSectionBarAt(v, firstBar + 1);
        int end = secondBar < 0 ? r.DegreesFromFinal.Length : NotesBefore(r, secondBar);
        if (start <= 0 || end <= start) return null;
        return (start, Math.Min(end, r.DegreesFromFinal.Length));
    }

    private static int InteriorSectionBarAt(string v, int from)
    {
        bool pitchBefore = from > 0 && v.Take(from).Any(char.IsLetter);
        for (int k = from; k < v.Length; k++)
        {
            char c = v[k];
            if (char.IsLetter(c)) { pitchBefore = true; continue; }
            if (c == '4' && pitchBefore && v.Skip(k + 1).Any(char.IsLetter)) return k;
        }
        return -1;
    }

    /// <summary>How many notes the parser emits before character position
    /// <paramref name="charIndex"/> of the record's Volpiano.</summary>
    private static int NotesBefore(CantusChantRecord r, int charIndex)
    {
        string prefix = r.Volpiano[..charIndex];
        try
        {
            return CantusMelodyParser.Parse(r.ChantId, r.Mode is >= 1 and <= 8 ? r.Mode : 0, prefix, r.Genre).RelativeSteps.Length;
        }
        catch (ArgumentException)
        {
            return 0;
        }
    }

    /// <summary>The record's degrees from the given mode's table final, before any re-basing.</summary>
    private static ImmutableArray<int> ParsedDegrees(CantusChantRecord r, int mode)
    {
        try
        {
            return CantusMelodyParser.Parse(r.ChantId, mode is >= 1 and <= 8 ? mode : 0, r.Volpiano, r.Genre).RelativeSteps;
        }
        catch (ArgumentException)
        {
            return ImmutableArray<int>.Empty;
        }
    }

    /// <summary>The note count of each syllable inside the unit's note range, read from
    /// the Volpiano's dash runs by the parser's own walk (two or more dashes before a
    /// note begin a syllable; a division mark counts as a word boundary).</summary>
    private static ImmutableArray<int> SyllableNoteCounts(CantusChantRecord r, ImmutableArray<int> indices)
    {
        if (indices.Length == 0) return ImmutableArray<int>.Empty;
        var syllableOfNote = CantusMelodyParser.SyllableIndexPerNote(r.Volpiano);
        int lo = indices[0], hi = Math.Min(indices[^1], syllableOfNote.Length - 1);
        if (hi < lo) return ImmutableArray<int>.Empty;
        var counts = ImmutableArray.CreateBuilder<int>();
        int current = -1, run = 0;
        for (int i = lo; i <= hi; i++)
        {
            if (syllableOfNote[i] != current)
            {
                if (run > 0) counts.Add(run);
                current = syllableOfNote[i];
                run = 0;
            }
            run++;
        }
        if (run > 0) counts.Add(run);
        return counts.ToImmutable();
    }

    private static int Pct(List<int> values, int percentile)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        int index = (int)Math.Ceiling(percentile / 100.0 * sorted.Count) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    // ── Rendering ───────────────────────────────────────────────────────────

    public static string RenderMarkdown(VerseMorphologyReport report)
    {
        var ci = CultureInfo.InvariantCulture;
        var o = report.Options;
        var sb = new StringBuilder();
        sb.AppendLine("# Verse morphology rows — WideBody and the Office verse");
        sb.AppendLine();
        sb.AppendLine($"Rendered {DateTime.Now:yyyy-MM-dd} over {report.CorpusSource} ({report.Records} records, the corpus folder). " +
                      "D294 forty-sixth amendment: entry and exit from the MODAL FINAL. Forty-seventh: one unit = one whole verse record " +
                      $"of {MinVerseNotes}+ notes; WideBody = the Mass soloist verses (gradual, tract and offertory verses, the Alleluia's verse after " +
                      "its first section bar); the Office responsory verses a row of their own (OfficeVerse), special (S) / formula (r) / plain apart; " +
                      "a verse with the missing-music marker inside is out; no off-final exclusion. Aggregate statistics only (D288/D220).");
        sb.AppendLine();
        sb.AppendLine("Measurement conventions, his to overturn: a verse's mode is its own mark; a verse WITHOUT a mode digit (the formula mark r, *, ?, a final letter) " +
                      "takes its respond's mode where the respond has one, and is otherwise MODE-UNKNOWN and in no row — its frame is unknown (the formula-marked Office " +
                      "verses of 20+ notes all answer responsories marked r themselves, the short responsories, so none reaches a row); " +
                      "a TRANSPOSED verse is framed from its respond's last note (the final), and one without a respond is out; the respond is the " +
                      $"nearest preceding record of the respond genre in the same source within {RespondSearchDistance} records (for an Alleluia, its own notes before the section bar). " +
                      "Syllables are read from the Volpiano's dash runs (two or more dashes begin a syllable). No flat inference ran over this corpus.");
        sb.AppendLine();
        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine("- Candidates (records with a melody): " + Join(report.CandidatesByGenre) + ".");
        sb.AppendLine($"- Excluded, fewer than {MinVerseNotes} notes: " + Join(report.ExcludedUnderTwentyNotes) + ".");
        sb.AppendLine("- Excluded, missing-music marker inside: " + Join(report.ExcludedMissingMusic) + ".");
        sb.AppendLine($"- Alleluia records without a section bar (respond alone, no unit): {report.AlleluiasWithoutSectionBar}.");
        sb.AppendLine("- Excluded, mode unknown: " + Join(report.ExcludedModeUnknown) + ".");
        sb.AppendLine("- Excluded, transposed without a respond to frame from: " + Join(report.ExcludedTransposedWithoutRespond) + ".");
        sb.AppendLine("- UNITS: " + Join(report.UnitsByGenre) + ".");
        sb.AppendLine();

        foreach (string kind in new[] { WideBodyKind, OfficeVerseKind })
        {
            var rows = report.Rows.Where(r => r.Kind == kind).ToList();
            var extras = report.Extras.Where(e => e.Kind == kind).ToList();
            if (rows.Count == 0) continue;

            sb.AppendLine($"## {kind}");
            sb.AppendLine();
            sb.AppendLine(kind == WideBodyKind
                ? "The Mass soloist verses. Scopes: global, modes 1–8 (a transposed verse counted under its digit), transposed alone, and each genre."
                : "The Office responsory verses — NOT WideBody, reported beside it (forty-seventh amendment, point 1). Scopes: global, modes 1–8, transposed alone, and the mark classes.");
            sb.AppendLine();
            sb.AppendLine("Entry anchor: final; exit anchor: final.");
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

            sb.AppendLine("| scope | " + string.Join(" | ", WordMorphologyMeasurementService.IntervalLabels) + " | asc share | register L/M/U | shapes distinct | top-" + o.TopShapeCoverageK + " coverage |");
            sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 9)));
            foreach (var r in rows)
            {
                long total = r.IntervalClassCounts.Sum(b => b.Count);
                sb.Append($"| {r.Scope} ");
                foreach (var b in r.IntervalClassCounts) sb.Append($"| {WordMorphologyMeasurementService.PctOf(b.Count, total)} ");
                sb.Append($"| {r.AscendingShareOfDirectedMoves.ToString("P0", ci)} ");
                sb.Append($"| {string.Join("/", r.RegisterBandCounts.Select(b => b.Count))} ");
                sb.AppendLine($"| {r.DistinctShapes} | {r.TopShapeCoverage.ToString("P1", ci)} |");
            }
            sb.AppendLine();

            sb.AppendLine("Syllable density (the description's 15–40 notes a syllable) and the respond comparison (the description's \"a third beyond the norm\"):");
            sb.AppendLine();
            sb.AppendLine($"| scope | syllables P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | notes/syllable P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | max | syllables ≥6 | ≥15 | with respond | ambitus − respond P{o.BandLowPercentile}/med/P{o.BandHighPercentile} | wider | ≥ a third wider | notes − respond med |");
            sb.AppendLine("|---|---|---|---:|---:|---:|---:|---|---:|---:|---:|");
            foreach (var e in extras)
            {
                sb.AppendLine($"| {e.Scope} | {e.SyllablesLow}/{e.SyllablesMedian}/{e.SyllablesHigh} | {e.NotesPerSyllableLow}/{e.NotesPerSyllableMedian}/{e.NotesPerSyllableHigh} | {e.NotesPerSyllableMax} " +
                              $"| {WordMorphologyMeasurementService.PctOf(e.SyllablesOfSixOrMore, e.SyllableCount)} | {WordMorphologyMeasurementService.PctOf(e.SyllablesOfFifteenOrMore, e.SyllableCount)} " +
                              $"| {e.UnitsWithRespond} | {e.AmbitusMinusRespondLow}/{e.AmbitusMinusRespondMedian}/{e.AmbitusMinusRespondHigh} " +
                              $"| {WordMorphologyMeasurementService.PctOf(e.UnitsWiderThanRespond, e.UnitsWithRespond)} | {WordMorphologyMeasurementService.PctOf(e.UnitsAThirdOrMoreWider, e.UnitsWithRespond)} | {e.NotesMinusRespondMedian} |");
            }
            sb.AppendLine();

            sb.AppendLine("Entry/exit histograms (degree:count, from the final):");
            sb.AppendLine();
            foreach (var r in rows.Where(r => r.Scope == "global" || r.Landable))
            {
                sb.AppendLine($"- {r.Scope} entry: {WordMorphologyMeasurementService.HistText(r.EntryHistogram)}");
                sb.AppendLine($"  {r.Scope} exit: {WordMorphologyMeasurementService.HistText(r.ExitHistogram)}");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Join(ImmutableArray<CountBucket> buckets)
        => buckets.Length == 0 ? "none" : string.Join(", ", buckets.Select(b => $"{b.Label} {b.Count}"));
}
