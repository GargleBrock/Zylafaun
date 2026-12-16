using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// The ISS-226 Phase-1 measurement (D294 first amendment): every measurable
/// word kind × mode dimension of the proposed ten, plus the C1–C10 conflict
/// evidence, measured over the embedded Cantus corpus and rendered as the
/// review report <c>Design, etc/WORD_MORPHOLOGY_ROWS.md</c>. Aggregate
/// statistics only (D288/D220); nothing here changes a generation default —
/// his review of the rendered report is the gate. Deterministic throughout.
/// </summary>
public static class WordMorphologyMeasurementService
{
    /// <summary>
    /// The row label of an interior cadence-matched word that lands on the
    /// final: a Termination unit INTERIOR to its melody (the close of a verse,
    /// stanza or Benedicamus statement), per the D294 eleventh amendment
    /// (2026-10-18). Not a <see cref="MelodicSegmentKind"/> of its own — the
    /// studio kind is Termination in a phrase that is last at its own level.
    /// </summary>
    public const string InternalTerminationKind = "InternalTermination";

    /// <summary>
    /// The row label of a run of consecutive melismatic syllables (D294
    /// fifteenth to twentieth amendments, 2026-10-19): an overlay measured in
    /// every position, its position tagged. Not yet a
    /// <see cref="MelodicSegmentKind"/>; the classifier carries it as an
    /// InternalMelisma unit with a <c>ChainPosition</c>.
    /// </summary>
    public const string ChainedMelismaKind = "ChainedMelisma";

    private static readonly string[] MeasurableKinds =
    [
        nameof(MelodicSegmentKind.Initium),
        nameof(MelodicSegmentKind.Tenor),
        nameof(MelodicSegmentKind.Body),
        nameof(MelodicSegmentKind.Mediatio),
        InternalTerminationKind,
        nameof(MelodicSegmentKind.InternalMelisma),
        ChainedMelismaKind,
        nameof(MelodicSegmentKind.Termination),
        nameof(MelodicSegmentKind.Cauda),
        nameof(MelodicSegmentKind.TerminalMelismaAppendage)
    ];

    internal static readonly string[] ContourLabels =
        ["Level", "Ascent", "Descent", "Arch", "Trough", "Oscillation"];
    internal static readonly string[] ApexLabels = ["Early", "Middle", "Late"];
    internal static readonly string[] RegisterLabels = ["Low", "Mid", "Upper"];
    internal static readonly string[] IntervalLabels = ["Unison", "Step", "Third", "Fourth", "Fifth+"];
    internal static readonly string[] SeamLabels = ["down 3rd+", "down step", "same", "up step", "up 3rd+"];

    private static readonly string[] TestDimensions =
    [
        "d1 note count", "d2 entry window", "d3 exit window", "d4 contour",
        "d4 apex position", "d5 ambitus", "d5 register band",
        "d6/d7 interval classes", "d9 seam"
    ];

    private sealed record InitiumCandidateSpec(
        int Mode, string Label, string Source, double? Weight, int[] Degrees);

    /// <summary>
    /// The documented initium figures put beside the corpus (C2/C3), converted
    /// SD → degrees-from-final (SD − 1; an SD 7 adjacent to SD 1 is the
    /// subfinal, −1 — each conversion is this pipeline's reading and the
    /// original SD array is printed beside it).
    /// </summary>
    private static readonly InitiumCandidateSpec[] InitiumCandidateSpecs =
    [
        new(1, "1.P.A [1,5,5,6,5]", "PC2 Proper Map", 0.50, [0, 4, 4, 5, 4]),
        new(1, "1.P.B [1,2,4,3,2]", "PC2 Proper Map", 0.35, [0, 1, 3, 2, 1]),
        new(1, "1.P.C [4,5,4,3,2]", "PC2 Proper Map", 0.15, [3, 4, 3, 2, 1]),
        new(1, "introit initium [1,4,5,5]", "MS1/MS2 Introit Map", null, [0, 3, 4, 4]),
        new(1, "psalm-tone [4,5]", "PTIR table", null, [3, 4]),
        new(1, "psalm-tone F–G", "PTIR other table", null, [2, 3]),
        new(1, "office D–F–A", "MS1 office set", null, [0, 2, 4]),
        new(2, "2.P.A [1,3,2,1]", "PC2 Proper Map", 0.45, [0, 2, 1, 0]),
        new(2, "2.P.B [1,2,1,7,1]", "PC2 Proper Map", 0.40, [0, 1, 0, -1, 0]),
        new(2, "2.P.C [2,3,2,1]", "PC2 Proper Map", 0.15, [1, 2, 1, 0]),
        new(2, "verse formula [7,1,2,3]", "MS2/PC2 (verses)", null, [-1, 0, 1, 2]),
        new(3, "3.P.A [4,5,6,5]", "PC2 Proper Map", 0.60, [3, 4, 5, 4]),
        new(3, "3.P.B [3,4,5,3]", "PC2 Proper Map", 0.40, [2, 3, 4, 2]),
        new(3, "introit initium [4,5,6]", "MS1/MS2 Introit Map", null, [3, 4, 5]),
        new(4, "4.P.A [1,3,4,3]", "PC2 Proper Map", 0.55, [0, 2, 3, 2]),
        new(4, "4.P.B [3,4,6,5]", "PC2 Proper Map", 0.45, [2, 3, 5, 4]),
        new(4, "introit initium [3,4,5,6]", "MS1/MS2 Introit Map", null, [2, 3, 4, 5]),
        new(5, "5.P.A [1,3,5,5]", "PC2 Proper Map", 0.80, [0, 2, 4, 4]),
        new(5, "5.P.B [5,4,6,5]", "PC2 Proper Map", 0.20, [4, 3, 5, 4]),
        new(5, "introit initium [1,3,5]", "MS1/MS2 Introit Map", null, [0, 2, 4]),
        new(6, "6.P.A [1,3,4,3]", "PC2 Proper Map", 0.70, [0, 2, 3, 2]),
        new(6, "6.P.B [4,3,2,1]", "PC2 Proper Map", 0.30, [3, 2, 1, 0]),
        new(6, "introit initium [3,4,5,4]", "MS1/MS2 Introit Map", null, [2, 3, 4, 3]),
        new(7, "7.P.A [1,5,6,5]", "PC2 Proper Map", 0.65, [0, 4, 5, 4]),
        new(7, "7.P.B [5,8,7,5]", "PC2 Proper Map", 0.35, [4, 7, 6, 4]),
        new(7, "introit initium [1,5,5,6]", "MS1/MS2 Introit Map", null, [0, 4, 4, 5]),
        new(8, "8.P.A [1,4,3,2,1]", "PC2 Proper Map", 0.50, [0, 3, 2, 1, 0]),
        new(8, "8.P.B [1,2,4,4]", "PC2 Proper Map", 0.50, [0, 1, 3, 3]),
        new(8, "introit initium [1,4,4]", "MS1/MS2 Introit Map", null, [0, 3, 3])
    ];

    // ── Accumulation ────────────────────────────────────────────────────────

    internal sealed class KindAccumulator
    {
        public List<int> NoteCounts { get; } = [];
        public List<int> EntryRel { get; } = [];
        public List<int> ExitRel { get; } = [];
        public List<int> Ambitus { get; } = [];
        public long[] Contour { get; } = new long[6];
        public long[] Apex { get; } = new long[3];
        public long[] Register { get; } = new long[3];
        public long[] Intervals { get; } = new long[5];
        public long AscMoves;
        public long DescMoves;
        public long[] Seams { get; } = new long[5];
        public Dictionary<string, int> Shapes { get; } = [];
        public int LeapToAxisCount;
        public int UnitCount;
        public HashSet<string> MelodyIds { get; } = [];
        public int FlatMarked;
        public int FlatInferred;
        public int FlatUndecided;
        public WordShapeTableAccumulator ShapeTables { get; } = new();

        public void MergeFrom(KindAccumulator other)
        {
            ShapeTables.MergeFrom(other.ShapeTables);
            NoteCounts.AddRange(other.NoteCounts);
            EntryRel.AddRange(other.EntryRel);
            ExitRel.AddRange(other.ExitRel);
            Ambitus.AddRange(other.Ambitus);
            for (int i = 0; i < 6; i++) Contour[i] += other.Contour[i];
            for (int i = 0; i < 3; i++) Apex[i] += other.Apex[i];
            for (int i = 0; i < 3; i++) Register[i] += other.Register[i];
            for (int i = 0; i < 5; i++) Intervals[i] += other.Intervals[i];
            AscMoves += other.AscMoves;
            DescMoves += other.DescMoves;
            for (int i = 0; i < 5; i++) Seams[i] += other.Seams[i];
            foreach (var (k, v) in other.Shapes)
                Shapes[k] = Shapes.TryGetValue(k, out int c) ? c + v : v;
            LeapToAxisCount += other.LeapToAxisCount;
            UnitCount += other.UnitCount;
            MelodyIds.UnionWith(other.MelodyIds);
            FlatMarked += other.FlatMarked;
            FlatInferred += other.FlatInferred;
            FlatUndecided += other.FlatUndecided;
        }
    }

    public static WordMorphologyReport Measure(
        CantusChantCorpus corpus,
        WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;

        var pop = PopulationOf(corpus, opt);
        var full = pop.Full;
        var truncated = pop.Truncated;
        var measured = pop.Measured;
        var offFinal = pop.OffFinal;
        var knownMode = pop.KnownMode;
        var modeZero = pop.ModeZero;

        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();

        // (kind, modeKey) accumulators; modeKey 1..8 known, 0 = annex.
        var accs = new Dictionary<(string Kind, int ModeKey), KindAccumulator>();
        KindAccumulator Acc(string kind, int modeKey)
        {
            if (!accs.TryGetValue((kind, modeKey), out var a))
                accs[(kind, modeKey)] = a = new KindAccumulator();
            return a;
        }

        var flexaByMode = new Dictionary<int, List<FlexaFigure>>();
        int positionalKnown = 0, positionalZero = 0;
        int interiorCadenceFinal = 0, interiorCadenceTenor = 0, interiorCadenceOther = 0;
        int twoNoteOpen = 0, twoNoteOpenRising = 0, openCount = 0, openBeyond5 = 0, openBeyond12 = 0;
        var initiumUnitsByMode = new Dictionary<int, List<int[]>>();
        var chainPositionsKnown = new Dictionary<MelismaChainPosition, int>();
        var chainPositionsZero = new Dictionary<MelismaChainPosition, int>();

        foreach (var (melody, modeKey) in
            knownMode.Select(m => (m, m.Mode)).Concat(modeZero.Select(m => (m, 0))))
        {
            var classified = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (classified.PositionallyClassified)
            {
                if (modeKey == 0) positionalZero++; else positionalKnown++;
            }

            var degrees = melody.DegreesFromFinal;
            int axis = classified.Axis;

            var flatClasses = VolpianoFlatMapService.Instance.GetFlatClasses(melody.ToCatalogueEntry());
            bool flatsUsable = flatClasses.Length == degrees.Length;

            foreach (var unit in classified.Units)
            {
                string kind = RowKindOf(unit);
                var acc = Acc(kind, modeKey);
                AccumulateUnit(acc, unit, degrees, axis, melody.ChantId, opt,
                    flatsUsable ? flatClasses : default);

                if (unit.ChainPosition is { } chainPosition)
                {
                    var counts = modeKey == 0 ? chainPositionsZero : chainPositionsKnown;
                    counts[chainPosition] = counts.GetValueOrDefault(chainPosition) + 1;
                }

                if (modeKey != 0)
                {
                    // Interior cadence-matched morphemes: Mediatio (off the
                    // final) or interior Termination (on it).
                    if (unit.Kind == MelodicSegmentKind.Mediatio || unit.Interior)
                    {
                        int landing = degrees[unit.NoteIndices[^1]];
                        if (landing == 0) interiorCadenceFinal++;
                        else if (landing == axis) interiorCadenceTenor++;
                        else interiorCadenceOther++;
                    }
                    if (unit.Kind == MelodicSegmentKind.Initium)
                    {
                        openCount++;
                        int n = unit.NoteIndices.Length;
                        if (n == 2)
                        {
                            twoNoteOpen++;
                            int move = degrees[unit.NoteIndices[1]] - degrees[unit.NoteIndices[0]];
                            if (move is 3 or 4) twoNoteOpenRising++;
                        }
                        if (n > 5) openBeyond5++;
                        if (n > 12) openBeyond12++;
                        if (!initiumUnitsByMode.TryGetValue(modeKey, out var list))
                            initiumUnitsByMode[modeKey] = list = [];
                        list.Add(unit.NoteIndices.Select(i => degrees[i]).ToArray());
                    }
                }
            }

            if (modeKey != 0 && classified.FlexaFigures.Length > 0)
            {
                if (!flexaByMode.TryGetValue(modeKey, out var list))
                    flexaByMode[modeKey] = list = [];
                list.AddRange(classified.FlexaFigures);
            }
        }

        // ── Rows: global (modes 1–8 pooled), per mode, mode-0 annex ─────────
        var rows = ImmutableArray.CreateBuilder<MeasuredWordKindRow>();
        foreach (string kind in MeasurableKinds)
        {
            var global = new KindAccumulator();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (accs.TryGetValue((kind, mode), out var a)) global.MergeFrom(a);
            }
            rows.Add(ReduceRow(kind, "global", global, opt));
            for (int mode = 1; mode <= 8; mode++)
            {
                var a = accs.TryGetValue((kind, mode), out var found) ? found : new KindAccumulator();
                rows.Add(ReduceRow(kind, $"mode {mode}", a, opt));
            }
            if (opt.IncludeModeZeroAnnex)
            {
                var a = accs.TryGetValue((kind, 0), out var found) ? found : new KindAccumulator();
                rows.Add(ReduceRow(kind, "mode 0 annex", a, opt));
            }
        }

        // ── Dimension-10 tests ──────────────────────────────────────────────
        var modeTests = ImmutableArray.CreateBuilder<ModeDependenceRow>();
        var maneriaTests = ImmutableArray.CreateBuilder<ModeDependenceRow>();
        var verdicts = ImmutableArray.CreateBuilder<DimensionVerdict>();
        foreach (string kind in MeasurableKinds)
        {
            var perMode = new Dictionary<int, KindAccumulator>();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (accs.TryGetValue((kind, mode), out var a)) perMode[mode] = a;
            }
            RunDimensionTests(kind, perMode, opt, modeTests, maneriaTests, verdicts);
        }

        // ── Flexa rows ──────────────────────────────────────────────────────
        var flexaRows = ImmutableArray.CreateBuilder<FlexaModeRow>();
        var allFlexa = flexaByMode.OrderBy(kv => kv.Key).SelectMany(kv => kv.Value).ToList();
        flexaRows.Add(ReduceFlexaRow("global", allFlexa));
        foreach (var kv in flexaByMode.OrderBy(kv => kv.Key))
            flexaRows.Add(ReduceFlexaRow($"mode {kv.Key}", kv.Value));

        // ── Initium candidates (C2/C3) ──────────────────────────────────────
        var candidates = ImmutableArray.CreateBuilder<InitiumCandidateMatch>();
        foreach (var spec in InitiumCandidateSpecs)
        {
            var initia = initiumUnitsByMode.TryGetValue(spec.Mode, out var list) ? list : [];
            int prefix = initia.Count(o => o.Length >= spec.Degrees.Length
                && spec.Degrees.SequenceEqual(o.Take(spec.Degrees.Length)));
            int exact = initia.Count(o => o.SequenceEqual(spec.Degrees));
            candidates.Add(new InitiumCandidateMatch(
                spec.Mode, spec.Label, spec.Source, spec.Weight,
                "(" + string.Join(",", spec.Degrees) + ")",
                prefix, exact, initia.Count));
        }

        // ── C4 dominant-degree rows ─────────────────────────────────────────
        var dominantRows = ImmutableArray.CreateBuilder<DominantDegreeRow>();
        for (int mode = 1; mode <= 8; mode++)
        {
            var sample = knownMode.Where(m => m.Mode == mode).ToList();
            if (sample.Count == 0) continue;
            var dominant = new Dictionary<int, int>();
            var pooled = new Dictionary<int, int>();
            foreach (var m in sample)
            {
                var counts = new Dictionary<int, int>();
                foreach (int d in m.DegreesFromFinal)
                {
                    if (d <= 0) continue;
                    counts[d] = counts.TryGetValue(d, out int c) ? c + 1 : 1;
                    pooled[d] = pooled.TryGetValue(d, out int p) ? p + 1 : 1;
                }
                if (counts.Count == 0) continue;
                int best = counts.OrderByDescending(kv => kv.Value).ThenByDescending(kv => kv.Key).First().Key;
                dominant[best] = dominant.TryGetValue(best, out int b) ? b + 1 : 1;
            }
            dominantRows.Add(new DominantDegreeRow(
                mode, sample.Count,
                [.. dominant.OrderBy(kv => kv.Key).Select(kv => new DegreeCount(kv.Key, kv.Value))],
                [.. pooled.OrderBy(kv => kv.Key).Select(kv => new DegreeCount(kv.Key, kv.Value))]));
        }

        // ── C6 interior-mark landings (raw scan; the scanner self-selects the
        // melodies whose raw carries interior marks, whole or truncated) ──
        var markLandings = new Dictionary<int, int>();
        int markMelodies = 0, markLandingCount = 0, markTerminalOnFinal = 0, markTerminalCount = 0;
        foreach (var m in full.Where(m => m.Mode is >= 1 and <= 8))
        {
            var scan = InteriorMarkLandingScanner.Scan(m);
            if (scan is null) continue;
            markMelodies++;
            foreach (int landing in scan.InteriorLandingDegrees)
            {
                markLandingCount++;
                markLandings[landing] = markLandings.TryGetValue(landing, out int c) ? c + 1 : 1;
            }
            if (scan.TerminalDegree is { } t)
            {
                markTerminalCount++;
                if (t == 0) markTerminalOnFinal++;
            }
        }

        return new WordMorphologyReport
        {
            Options = opt,
            TotalEntries = corpus.Records.Length,
            FullMelodies = full.Count,
            TruncatedExcluded = opt.ExcludeTruncatedMelodies ? truncated.Count : 0,
            OffFinalExcluded = opt.ExcludeOffFinalEndings ? offFinal.Count : 0,
            CutIncipitsExcluded = opt.ExcludeCutIncipits ? pop.CutIncipits.Count : 0,
            KnownModeMeasured = knownMode.Count,
            ModeZeroMeasured = modeZero.Count,
            PositionallyClassifiedKnownMode = positionalKnown,
            PositionallyClassifiedModeZero = positionalZero,
            GenreCensus =
            [
                .. measured.GroupBy(m => CantusGenreLookup.Parse(m.Genre).ToString())
                    .OrderByDescending(g => g.Count())
                    .Select(g => new CountBucket(g.Key, g.Count()))
            ],
            ModeCensus =
            [
                .. measured.GroupBy(m => m.Mode is >= 1 and <= 8 ? m.Mode : 0)
                    .OrderBy(g => g.Key)
                    .Select(g => new CountBucket(g.Key == 0 ? "mode 0" : $"mode {g.Key}", g.Count()))
            ],
            Rows = rows.ToImmutable(),
            ModeTests = modeTests.ToImmutable(),
            ManeriaTests = maneriaTests.ToImmutable(),
            Verdicts = verdicts.ToImmutable(),
            FlexaRows = flexaRows.ToImmutable(),
            InitiumCandidates = candidates.ToImmutable(),
            DominantDegreeRows = dominantRows.ToImmutable(),
            InteriorMarkMelodyCount = markMelodies,
            InteriorMarkLandingCount = markLandingCount,
            InteriorMarkLandings =
                [.. markLandings.OrderBy(kv => kv.Key).Select(kv => new DegreeCount(kv.Key, kv.Value))],
            InteriorMarkTerminalOnFinal = markTerminalOnFinal,
            InteriorMarkTerminalCount = markTerminalCount,
            InteriorCadenceLandingsOnFinal = interiorCadenceFinal,
            InteriorCadenceLandingsOnTenor = interiorCadenceTenor,
            InteriorCadenceLandingsElsewhere = interiorCadenceOther,
            ChainPositionsKnownMode = ChainPositionBuckets(chainPositionsKnown),
            ChainPositionsModeZero = ChainPositionBuckets(chainPositionsZero),
            TwoNoteInitiumCount = twoNoteOpen,
            TwoNoteInitiumRisingFourthOrFifth = twoNoteOpenRising,
            InitiumCount = openCount,
            InitiumsBeyondFive = openBeyond5,
            InitiumsBeyondTwelve = openBeyond12
        };
    }

    /// <summary>
    /// The measured population under the options: the full melodies, the
    /// ISS-228 truncated ones, the off-final ones (D294 twenty-sixth
    /// amendment), what remains after the exclusions, and its known-mode and
    /// mode-0 (re-based) halves. Shared with the cadence cell index so the two
    /// read the same melodies.
    /// </summary>
    public sealed record MeasuredPopulation(
        List<CantusChantRecord> Full,
        List<CantusChantRecord> Truncated,
        List<CantusChantRecord> OffFinal,
        List<CantusChantRecord> CutIncipits,
        List<CantusChantRecord> Measured,
        List<CantusChantRecord> KnownMode,
        List<CantusChantRecord> ModeZero);

    public static MeasuredPopulation PopulationOf(
        CantusChantCorpus corpus, WordMorphologyMeasurementOptions opt)
    {
        var full = corpus.Records
            .Where(m => m.IsFullMelody() && m.DegreesFromFinal.Length >= 3)
            .ToList();

        var truncated = full.Where(CorpusTruncationScan.IsTruncated).ToList();
        var measured = opt.ExcludeTruncatedMelodies
            ? full.Where(m => !CorpusTruncationScan.IsTruncated(m)).ToList()
            : full;

        // D294 twenty-sixth amendment: a known-mode melody ending off the
        // final has a shifted frame (or an open ending) and leaves every row.
        var offFinal = measured
            .Where(m => m.Mode is >= 1 and <= 8 && m.DegreesFromFinal[^1] != 0)
            .ToList();
        if (opt.ExcludeOffFinalEndings) measured = measured.Except(offFinal).ToList();

        // D294 thirty-fifth amendment: a Schlager Alleluia string that filled
        // its 51-character incipit field may stop inside its jubilus; its last
        // note is then not its final, and it leaves every row.
        var cutIncipits = measured
            .Where(m => CorpusTruncationScan.IsCutIncipit(m, opt.CutIncipitIdPrefix, opt.CutIncipitMinTrailingPadding))
            .ToList();
        if (opt.ExcludeCutIncipits) measured = measured.Except(cutIncipits).ToList();

        var knownMode = measured.Where(m => m.Mode is >= 1 and <= 8).ToList();
        var modeZero = opt.IncludeModeZeroAnnex
            ? measured.Where(m => m.Mode is < 1 or > 8)
                .Select(MeasurementReferenceDegrees.RebasedToFinal)
                .ToList()
            : [];

        return new MeasuredPopulation(full, truncated, offFinal, cutIncipits, measured, knownMode, modeZero);
    }

    private static ImmutableArray<CountBucket> ChainPositionBuckets(
        Dictionary<MelismaChainPosition, int> counts)
        => [.. Enum.GetValues<MelismaChainPosition>()
            .Select(p => new CountBucket(p.ToString(), counts.GetValueOrDefault(p)))];

    /// <summary>The row a classified unit accumulates into: its studio kind
    /// name, except that an interior Termination and a melisma chain have
    /// their own rows.</summary>
    private static string RowKindOf(ClassifiedWordUnit unit)
        => unit.Interior ? InternalTerminationKind
        : unit.ChainPosition is not null ? ChainedMelismaKind
        : unit.Kind.ToString();

    internal static void AccumulateUnit(
        KindAccumulator acc,
        ClassifiedWordUnit unit,
        ImmutableArray<int> degrees,
        int axis,
        string melodyId,
        WordMorphologyMeasurementOptions opt,
        ImmutableArray<StoredFlatClass> flatClasses,
        bool countExit = true)
    {
        var seq = unit.NoteIndices.Select(i => degrees[i]).ToArray();
        int n = seq.Length;
        if (n == 0) return;

        acc.UnitCount++;
        acc.MelodyIds.Add(melodyId);
        acc.NoteCounts.Add(n);

        bool tenorAnchored = unit.Kind == MelodicSegmentKind.Tenor;
        bool landingAnchored = IsLandingAnchored(unit.Kind);

        int entryAnchor = tenorAnchored ? axis : landingAnchored ? seq[^1] : 0;
        int exitAnchor = tenorAnchored ? axis : 0;
        acc.EntryRel.Add(seq[0] - entryAnchor);
        // A unit whose final is unknown (a transposed verse framed from its own last
        // note) enters the shape rows but not the landing row (sixty-first amendment).
        if (countExit) acc.ExitRel.Add(seq[^1] - exitAnchor);

        int max = seq.Max(), min = seq.Min();
        acc.Ambitus.Add(max - min);
        int contour = ClassifyContour(seq, opt);
        acc.Contour[contour]++;

        int? apexThird = ApexThirdOf(seq, opt);
        if (apexThird is int apex) acc.Apex[apex]++;

        int first = unit.NoteIndices[0];
        acc.ShapeTables.Add(seq, contour, apexThird, first > 0 ? degrees[first - 1] : null,
            finalKnown: countExit, weight: 1.0, opt.LevelAmbitusMax);

        double mean = seq.Average();
        acc.Register[mean <= opt.RegisterLowMax ? 0 : mean <= opt.RegisterMidMax ? 1 : 2]++;

        bool leapToAxis = false;
        for (int i = 1; i < n; i++)
        {
            int move = seq[i] - seq[i - 1];
            int mag = Math.Abs(move);
            acc.Intervals[mag == 0 ? 0 : mag == 1 ? 1 : mag == 2 ? 2 : mag == 3 ? 3 : 4]++;
            if (move > 0) acc.AscMoves++;
            else if (move < 0) acc.DescMoves++;
            if (move >= 3 && seq[i] == axis) leapToAxis = true;
        }
        if (leapToAxis) acc.LeapToAxisCount++;

        string shape = string.Join(",", tenorAnchored ? seq.Select(d => d - axis) : seq);
        acc.Shapes[shape] = acc.Shapes.TryGetValue(shape, out int c) ? c + 1 : 1;

        if (unit.NextNoteIndex is { } next)
        {
            int seam = degrees[next] - seq[^1];
            acc.Seams[seam <= -2 ? 0 : seam == -1 ? 1 : seam == 0 ? 2 : seam == 1 ? 3 : 4]++;
        }

        if (!flatClasses.IsDefaultOrEmpty)
        {
            foreach (int i in unit.NoteIndices)
            {
                switch (flatClasses[i])
                {
                    case StoredFlatClass.MarkedFlat: acc.FlatMarked++; break;
                    case StoredFlatClass.InferredFlat: acc.FlatInferred++; break;
                    case StoredFlatClass.Undecided: acc.FlatUndecided++; break;
                }
            }
        }
    }

    /// <summary>
    /// The kinds counted in the Termination frame — entry from the word's own landing
    /// note, the landing from the final: Mediatio and Termination, and the closing kinds
    /// ruled into the same frame (D294 sixtieth, sixty-third and sixty-seventh amendments).
    /// </summary>
    internal static bool IsLandingAnchored(MelodicSegmentKind kind)
        => kind is MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination
            or MelodicSegmentKind.SoftDescentClosure or MelodicSegmentKind.FinalisLandingClosure
            or MelodicSegmentKind.EmphaticFinalisLandingClosure;

    /// <summary>
    /// [DESIGNER] contour rule, applied in this order: Level when the ambitus
    /// is within LevelAmbitusMax; Arch/Trough when an interior apex/nadir
    /// rises/falls at least ContourMinRise against BOTH ends; otherwise the
    /// sign of the net change; Oscillation when the net is zero.
    /// </summary>
    /// <summary>The apex third (0 early, 1 middle, 2 late) of a word of three or more notes
    /// wider than the Level edge; null otherwise.</summary>
    internal static int? ApexThirdOf(int[] seq, WordMorphologyMeasurementOptions opt)
    {
        int n = seq.Length;
        int max = seq.Max(), min = seq.Min();
        if (n < 3 || max - min <= opt.LevelAmbitusMax) return null;
        double frac = (double)Array.IndexOf(seq, max) / (n - 1);
        return frac < 1.0 / 3.0 ? 0 : frac > 2.0 / 3.0 ? 2 : 1;
    }

    internal static int ClassifyContour(int[] seq, WordMorphologyMeasurementOptions opt)
    {
        int max = seq.Max(), min = seq.Min();
        if (max - min <= opt.LevelAmbitusMax) return 0;
        int n = seq.Length;
        int apexIdx = Array.IndexOf(seq, max);
        if (apexIdx > 0 && apexIdx < n - 1
            && max - seq[0] >= opt.ContourMinRise && max - seq[^1] >= opt.ContourMinRise)
            return 3;
        int nadirIdx = Array.IndexOf(seq, min);
        if (nadirIdx > 0 && nadirIdx < n - 1
            && seq[0] - min >= opt.ContourMinRise && seq[^1] - min >= opt.ContourMinRise)
            return 4;
        int net = seq[^1] - seq[0];
        if (net > 0) return 1;
        if (net < 0) return 2;
        return 5;
    }

    internal static MeasuredWordKindRow ReduceRow(
        string kind, string scope, KindAccumulator a, WordMorphologyMeasurementOptions opt)
    {
        bool tenorAnchored = kind == nameof(MelodicSegmentKind.Tenor);
        bool landingAnchored = kind is InternalTerminationKind
            || (Enum.TryParse<MelodicSegmentKind>(kind, out var k) && IsLandingAnchored(k));
        long totalMoves = a.Intervals.Sum();
        long directed = a.AscMoves + a.DescMoves;
        var topShapes = a.Shapes
            .Where(kv => kv.Value >= opt.MinShapeCount)
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .ToList();
        long topKCovered = a.Shapes.Values.OrderByDescending(v => v)
            .Take(opt.TopShapeCoverageK).Sum(v => (long)v);

        return new MeasuredWordKindRow
        {
            Kind = kind,
            Scope = scope,
            UnitCount = a.UnitCount,
            MelodyCount = a.MelodyIds.Count,
            Landable = a.UnitCount >= opt.MinUnitsPerRow,
            NotesLow = Percentile(a.NoteCounts, opt.BandLowPercentile),
            NotesMedian = Percentile(a.NoteCounts, 50),
            NotesHigh = Percentile(a.NoteCounts, opt.BandHighPercentile),
            NoteCountHistogram = Histogram(a.NoteCounts),
            EntryAnchorName = tenorAnchored ? "tenor axis" : landingAnchored ? "own landing" : "final",
            ExitAnchorName = tenorAnchored ? "tenor axis" : "final",
            EntryMedian = MedianOf(a.EntryRel),
            EntryHistogram = Histogram(a.EntryRel),
            ExitMedian = MedianOf(a.ExitRel),
            ExitHistogram = Histogram(a.ExitRel),
            ContourCounts = Buckets(ContourLabels, a.Contour),
            ApexPositionCounts = Buckets(ApexLabels, a.Apex),
            AmbitusLow = Percentile(a.Ambitus, opt.BandLowPercentile),
            AmbitusMedian = Percentile(a.Ambitus, 50),
            AmbitusHigh = Percentile(a.Ambitus, opt.BandHighPercentile),
            RegisterBandCounts = Buckets(RegisterLabels, a.Register),
            IntervalClassCounts = Buckets(IntervalLabels, a.Intervals),
            AscendingShareOfDirectedMoves = directed == 0 ? 0 : (double)a.AscMoves / directed,
            RepercussionShare = totalMoves == 0 ? 0 : (double)a.Intervals[0] / totalMoves,
            InitiumLeapToAxisShare = kind == nameof(MelodicSegmentKind.Initium) && a.UnitCount > 0
                ? (double)a.LeapToAxisCount / a.UnitCount
                : double.NaN,
            DistinctShapes = a.Shapes.Count,
            TopShapeCoverage = a.UnitCount == 0 ? 0 : (double)topKCovered / a.UnitCount,
            TopShapes =
            [
                .. topShapes.Take(opt.TopShapesReported)
                    .Select(kv => new ShapeCount("(" + kv.Key + ")", kv.Value))
            ],
            SeamCounts = Buckets(SeamLabels, a.Seams),
            FlatMarked = a.FlatMarked,
            FlatInferred = a.FlatInferred,
            FlatUndecided = a.FlatUndecided,
            ShapeTables = a.ShapeTables.Reduce()
        };
    }

    private static FlexaModeRow ReduceFlexaRow(string scope, List<FlexaFigure> figures)
    {
        var eligible = figures.Where(f => f.FlexaEligible).ToList();
        var depthDegrees = eligible.GroupBy(f => f.DepthDegrees).OrderBy(g => g.Key)
            .Select(g => new DegreeCount(g.Key, g.Count()));
        var depthSemis = eligible.Where(f => f.DepthSemitones.HasValue)
            .GroupBy(f => f.DepthSemitones!.Value).OrderBy(g => g.Key)
            .Select(g => new DegreeCount(g.Key, g.Count()));
        var lengths = eligible.GroupBy(f => f.LengthNotes).OrderBy(g => g.Key)
            .Select(g => new DegreeCount(g.Key, g.Count()));
        return new FlexaModeRow(
            scope, figures.Count, eligible.Count,
            eligible.Count(f => f.Returns), eligible.Count(f => !f.Returns),
            [.. depthDegrees], [.. depthSemis], [.. lengths]);
    }

    // ── Dimension-10 tests ──────────────────────────────────────────────────

    private static void RunDimensionTests(
        string kind,
        Dictionary<int, KindAccumulator> perMode,
        WordMorphologyMeasurementOptions opt,
        ImmutableArray<ModeDependenceRow>.Builder modeTests,
        ImmutableArray<ModeDependenceRow>.Builder maneriaTests,
        ImmutableArray<DimensionVerdict>.Builder verdicts)
    {
        // Per-dimension binned counts per mode.
        var binned = new Dictionary<string, Dictionary<int, long[]>>();
        foreach (string dim in TestDimensions) binned[dim] = [];
        foreach (var (mode, a) in perMode)
        {
            binned["d1 note count"][mode] = Bin(a.NoteCounts, v => BinByUppers(v, opt.NoteCountBinUppers), opt.NoteCountBinUppers.Length + 1);
            binned["d2 entry window"][mode] = Bin(a.EntryRel, v => BinWindow(v, opt.WindowBinHalfWidth), 2 * opt.WindowBinHalfWidth + 1);
            binned["d3 exit window"][mode] = Bin(a.ExitRel, v => BinWindow(v, opt.WindowBinHalfWidth), 2 * opt.WindowBinHalfWidth + 1);
            binned["d4 contour"][mode] = [.. a.Contour];
            binned["d4 apex position"][mode] = [.. a.Apex];
            binned["d5 ambitus"][mode] = Bin(a.Ambitus, v => BinByUppers(v, AmbitusBinUppers), AmbitusBinUppers.Length + 1);
            binned["d5 register band"][mode] = [.. a.Register];
            binned["d6/d7 interval classes"][mode] = [.. a.Intervals];
            binned["d9 seam"][mode] = [.. a.Seams];
        }

        foreach (string dim in TestDimensions)
        {
            var perModeBins = binned[dim];
            int binCount = perModeBins.Count == 0 ? 0 : perModeBins.Values.First().Length;
            if (binCount == 0)
            {
                verdicts.Add(new DimensionVerdict(kind, dim, "THIN", "no observations"));
                continue;
            }

            var total = new long[binCount];
            foreach (var bins in perModeBins.Values)
                for (int i = 0; i < binCount; i++) total[i] += bins[i];

            // Mode tests.
            var modeResults = new List<(string Group, ModeDependenceStatistics.GTestResult Result)>();
            var modePs = new List<double>();
            for (int mode = 1; mode <= 8; mode++)
            {
                if (!perModeBins.TryGetValue(mode, out var group) || group.Sum() < opt.MinCellForTest)
                {
                    modePs.Add(double.NaN);
                    modeResults.Add(($"mode {mode}", null!));
                    continue;
                }
                var rest = new long[binCount];
                for (int i = 0; i < binCount; i++) rest[i] = total[i] - group[i];
                var result = ModeDependenceStatistics.Test(group, rest, opt.MinExpectedPerBin);
                modePs.Add(result?.PValue ?? double.NaN);
                modeResults.Add(($"mode {mode}", result!));
            }
            var modeHolm = ModeDependenceStatistics.HolmAdjust(modePs);
            for (int i = 0; i < modeResults.Count; i++)
            {
                var (group, r) = modeResults[i];
                if (r is null) continue;
                modeTests.Add(new ModeDependenceRow(
                    kind, dim, group, r.GroupN, r.RestN, r.G, r.Dof, r.PValue,
                    modeHolm[i], modeHolm[i] <= opt.SignificanceAlpha, r.CramersV,
                    r.JsdBits, r.MergedBins));
            }

            // Maneria tests (authentic+plagal pairs against the rest).
            var maneriaResults = new List<(string Group, ModeDependenceStatistics.GTestResult Result)>();
            var maneriaPs = new List<double>();
            foreach (var (label, pair) in ManeriaGroups)
            {
                var group = new long[binCount];
                foreach (int mode in pair)
                {
                    if (perModeBins.TryGetValue(mode, out var bins))
                        for (int i = 0; i < binCount; i++) group[i] += bins[i];
                }
                if (group.Sum() < opt.MinCellForTest)
                {
                    maneriaPs.Add(double.NaN);
                    maneriaResults.Add((label, null!));
                    continue;
                }
                var rest = new long[binCount];
                for (int i = 0; i < binCount; i++) rest[i] = total[i] - group[i];
                var result = ModeDependenceStatistics.Test(group, rest, opt.MinExpectedPerBin);
                maneriaPs.Add(result?.PValue ?? double.NaN);
                maneriaResults.Add((label, result!));
            }
            var maneriaHolm = ModeDependenceStatistics.HolmAdjust(maneriaPs);
            for (int i = 0; i < maneriaResults.Count; i++)
            {
                var (group, r) = maneriaResults[i];
                if (r is null) continue;
                maneriaTests.Add(new ModeDependenceRow(
                    kind, dim, group, r.GroupN, r.RestN, r.G, r.Dof, r.PValue,
                    maneriaHolm[i], maneriaHolm[i] <= opt.SignificanceAlpha, r.CramersV,
                    r.JsdBits, r.MergedBins));
            }

            // Verdict.
            var strongestMode = Enumerable.Range(0, modeResults.Count)
                .Where(i => modeResults[i].Result is not null
                    && modeHolm[i] <= opt.SignificanceAlpha
                    && modeResults[i].Result.CramersV >= opt.MinEffectSize)
                .OrderBy(i => modeHolm[i])
                .Select(i => (int?)i)
                .FirstOrDefault();
            var strongestManeria = Enumerable.Range(0, maneriaResults.Count)
                .Where(i => maneriaResults[i].Result is not null
                    && maneriaHolm[i] <= opt.SignificanceAlpha
                    && maneriaResults[i].Result.CramersV >= opt.MinEffectSize)
                .OrderBy(i => maneriaHolm[i])
                .Select(i => (int?)i)
                .FirstOrDefault();
            int ranMode = modeResults.Count(t => t.Result is not null);
            int ranManeria = maneriaResults.Count(t => t.Result is not null);

            if (strongestMode is { } sm)
            {
                var r = modeResults[sm];
                verdicts.Add(new DimensionVerdict(kind, dim, "PER-MODE",
                    $"{r.Group}: Holm-p {Fmt(modeHolm[sm])}, V {r.Result.CramersV:F2} " +
                    $"({ranMode} mode tests ran)"));
            }
            else if (strongestManeria is { } sman)
            {
                var r = maneriaResults[sman];
                verdicts.Add(new DimensionVerdict(kind, dim, "PER-MANERIA",
                    $"{r.Group}: Holm-p {Fmt(maneriaHolm[sman])}, V {r.Result.CramersV:F2} " +
                    $"({ranManeria} maneria tests ran)"));
            }
            else if (ranMode == 0 && ranManeria == 0)
            {
                verdicts.Add(new DimensionVerdict(kind, dim, "THIN",
                    $"no cell reached n ≥ {opt.MinCellForTest}"));
            }
            else
            {
                verdicts.Add(new DimensionVerdict(kind, dim, "GLOBAL",
                    $"no Holm-significant difference at V ≥ {opt.MinEffectSize:F2} " +
                    $"({ranMode} mode + {ranManeria} maneria tests ran)"));
            }
        }
    }

    private static readonly ImmutableArray<int> AmbitusBinUppers = [1, 2, 3, 4, 5, 7];

    private static readonly (string Label, int[] Modes)[] ManeriaGroups =
    [
        ("modes 1+2 (protus)", [1, 2]),
        ("modes 3+4 (deuterus)", [3, 4]),
        ("modes 5+6 (tritus)", [5, 6]),
        ("modes 7+8 (tetrardus)", [7, 8])
    ];

    private static long[] Bin(List<int> values, Func<int, int> binOf, int binCount)
    {
        var bins = new long[binCount];
        foreach (int v in values) bins[binOf(v)]++;
        return bins;
    }

    private static int BinByUppers(int value, ImmutableArray<int> uppers)
    {
        for (int i = 0; i < uppers.Length; i++)
        {
            if (value <= uppers[i]) return i;
        }
        return uppers.Length;
    }

    private static int BinWindow(int value, int halfWidth)
        => Math.Clamp(value, -halfWidth, halfWidth) + halfWidth;

    // ── Small helpers ───────────────────────────────────────────────────────

    private static ImmutableArray<CountBucket> Buckets(string[] labels, long[] counts)
        => [.. labels.Select((l, i) => new CountBucket(l, counts[i]))];

    private static ImmutableArray<DegreeCount> Histogram(List<int> values)
        => [.. values.GroupBy(v => v).OrderBy(g => g.Key).Select(g => new DegreeCount(g.Key, g.Count()))];

    private static int Percentile(List<int> values, int percentile)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        int index = (int)Math.Ceiling(percentile / 100.0 * sorted.Count) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
    }

    private static double MedianOf(List<int> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    private static string Fmt(double p)
        => double.IsNaN(p) ? "—"
            : p < 0.0001 ? "<.0001"
            : p.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Pct(double share)
        => share.ToString("P1", CultureInfo.InvariantCulture);

    internal static string PctOf(long count, long total)
        => total == 0 ? "—" : ((double)count / total).ToString("P1", CultureInfo.InvariantCulture);

    // ── Rendering ───────────────────────────────────────────────────────────

    /// <summary>Renders the Phase-1 review report. Pure over the report value.</summary>
    public static string RenderMarkdown(WordMorphologyReport report)
    {
        var o = report.Options;
        var sb = new StringBuilder();
        var ci = CultureInfo.InvariantCulture;

        sb.AppendLine("# Word morphology rows — ISS-226 Phase 1 (D294 first amendment)");
        sb.AppendLine();
        sb.AppendLine("Measured per word kind × mode over the embedded Cantus corpus, under his");
        sb.AppendLine("Phase-0 ruling: C1–C10 to measurement wherever measurement can decide them;");
        sb.AppendLine("every measurable dimension measured; dimension 10 with stated statistics.");
        sb.AppendLine("Aggregate statistics only (D288/D220). Nothing here has changed a default;");
        sb.AppendLine("his review of this report is the Phase-1 gate. Degrees are diatonic,");
        sb.AppendLine("relative to the modal final (0 = final) unless a row's anchor says otherwise.");
        sb.AppendLine();
        sb.AppendLine("Vocabulary (D296): a MORPHEME is a note group bounded by the Volpiano");
        sb.AppendLine("word-boundary marks of the source chant's text underlay (a dash run of three");
        sb.AppendLine("or more) — the corpus's sub-word unit. WORD is reserved for the studio's");
        sb.AppendLine("MelodicSegmentKind unit. A row's UNITS are classified word-evidence units:");
        sb.AppendLine("one morpheme each, except the Initium unit (leading morphemes merged to the");
        sb.AppendLine("first tenor contact, per the D294 second amendment), Tenor units (merged");
        sb.AppendLine("morpheme runs) and the terminal-melisma units (one syllable).");
        sb.AppendLine();

        sb.AppendLine("## Population");
        sb.AppendLine();
        sb.AppendLine($"- Corpus entries {report.TotalEntries}; full melodies (ductus and sub-3-note");
        sb.AppendLine($"  entries excluded) {report.FullMelodies}.");
        sb.AppendLine($"- Stored-degrees-vs-fresh-reparse check (ISS-228/D295): {report.TruncatedExcluded} incomplete");
        sb.AppendLine("  entries excluded (0 means the regenerated corpus is complete against the");
        sb.AppendLine("  current parser).");
        sb.AppendLine($"- Off-final endings (D294 twenty-sixth amendment): {report.OffFinalExcluded} known-mode");
        sb.AppendLine("  melodies whose last note is not the modal final excluded from every row");
        sb.AppendLine("  (transposed or misassigned modes with a shifted frame, and a few open");
        sb.AppendLine("  endings); 0 when ExcludeOffFinalEndings is off.");
        sb.AppendLine($"- Cut incipits (D294 thirty-fifth amendment): {report.CutIncipitsExcluded} Schlager Alleluia");
        sb.AppendLine("  strings that filled their 51-character incipit field (fewer than");
        sb.AppendLine($"  {o.CutIncipitMinTrailingPadding} trailing dashes) excluded from every row — the string may stop");
        sb.AppendLine("  inside its jubilus, so its last note is not its final; 0 when");
        sb.AppendLine("  ExcludeCutIncipits is off.");
        sb.AppendLine($"- Measured: {report.KnownModeMeasured} known-mode (modes 1–8) + " +
            $"{report.ModeZeroMeasured} mode-0 (annex only, final = last note assumed).");
        sb.AppendLine($"- Positionally classified (≥ {o.MinMorphemesForPositionalRoles} morphemes): " +
            $"{report.PositionallyClassifiedKnownMode} known-mode, {report.PositionallyClassifiedModeZero} mode-0;");
        sb.AppendLine("  the rest contribute only the terminal-melisma observable.");
        sb.AppendLine($"- Genres: {string.Join(", ", report.GenreCensus.Select(b => $"{b.Label} {b.Count}"))}.");
        sb.AppendLine($"- Modes: {string.Join(", ", report.ModeCensus.Select(b => $"{b.Label} {b.Count}"))}.");
        sb.AppendLine();

        RenderOptions(sb, o, ci);
        RenderMeasurability(sb, o);

        foreach (string kind in MeasurableKinds)
            RenderKind(sb, report, kind, o, ci);

        RenderFlexa(sb, report, ci);
        RenderConflicts(sb, report, ci);
        RenderDimensionTen(sb, report, ci);
        RenderLimits(sb, report, o);

        return sb.ToString();
    }

    private static void RenderOptions(StringBuilder sb, WordMorphologyMeasurementOptions o, CultureInfo ci)
    {
        sb.AppendLine("## Options ([DESIGNER] values of this pipeline; none corpus-derived)");
        sb.AppendLine();
        sb.AppendLine($"- ExcludeTruncatedMelodies = {o.ExcludeTruncatedMelodies} (ISS-228); ExcludeOffFinalEndings = {o.ExcludeOffFinalEndings} (D294 twenty-sixth amendment); ExcludeCutIncipits = {o.ExcludeCutIncipits} (D294 thirty-fifth amendment; CutIncipitIdPrefix = \"{o.CutIncipitIdPrefix}\", CutIncipitMinTrailingPadding = {o.CutIncipitMinTrailingPadding}); IncludeModeZeroAnnex = {o.IncludeModeZeroAnnex}");
        sb.AppendLine($"- MinMorphemesForPositionalRoles = {o.MinMorphemesForPositionalRoles}; MinUnitsPerRow = {o.MinUnitsPerRow} (thin rows marked FALLBACK-TO-GLOBAL)");
        sb.AppendLine($"- InitiumUnitExtendsToTenorContact = {o.InitiumUnitExtendsToTenorContact} (leading morphemes merge to the first tenor contact; when false, the first morpheme alone)");
        sb.AppendLine($"- TenorMorphemeAxisShare = {o.TenorMorphemeAxisShare.ToString(ci)}; TenorUnitMinNotes = {o.TenorUnitMinNotes}");
        sb.AppendLine($"- InternalMelismaMinSyllableNotes = {o.InternalMelismaMinSyllableNotes}; TerminalMelismaMinSyllableNotes = {o.TerminalMelismaMinSyllableNotes}");
        sb.AppendLine($"- ChainedMelismaMinSyllableNotes = {o.ChainedMelismaMinSyllableNotes}; ChainedMelismaMinSyllables = {o.ChainedMelismaMinSyllables}");
        sb.AppendLine($"- LevelAmbitusMax = {o.LevelAmbitusMax}; ContourMinRise = {o.ContourMinRise}");
        sb.AppendLine($"- RegisterLowMax = {o.RegisterLowMax.ToString(ci)}; RegisterMidMax = {o.RegisterMidMax.ToString(ci)} (mean degree bands)");
        sb.AppendLine($"- MinShapeCount = {o.MinShapeCount}; TopShapesReported = {o.TopShapesReported}; TopShapeCoverageK = {o.TopShapeCoverageK}");
        sb.AppendLine($"- FlexaMaxDipDegrees = {o.FlexaMaxDipDegrees}");
        sb.AppendLine($"- Tests: MinCellForTest = {o.MinCellForTest}; MinExpectedPerBin = {o.MinExpectedPerBin.ToString(ci)}; " +
            $"alpha = {o.SignificanceAlpha.ToString(ci)} (Holm within each kind × dimension family); MinEffectSize (Cramér's V) = {o.MinEffectSize.ToString(ci)}");
        sb.AppendLine($"- Bands P{o.BandLowPercentile}/P{o.BandHighPercentile}; note-count bin uppers {string.Join(",", o.NoteCountBinUppers)}; window half-width ±{o.WindowBinHalfWidth}");
        sb.AppendLine();
        sb.AppendLine("Classification rules ([DESIGNER], the inferred mapping of limitation 7c):");
        sb.AppendLine("the leading morphemes up to the first tenor contact merge into ONE Initium");
        sb.AppendLine("unit — through the morpheme holding the first note on the recitation axis,");
        sb.AppendLine("stopping before the first Tenor unit, the first Mediatio, and the last");
        sb.AppendLine("morpheme; a melody that never touches the axis keeps the first morpheme");
        sb.AppendLine("alone (InitiumUnitExtendsToTenorContact). The last morpheme = Termination;");
        sb.AppendLine("an interior morpheme ending a cadence-matched D232 phrase = Mediatio when it");
        sb.AppendLine("lands OFF the final, and InternalTermination — a Termination unit interior to");
        sb.AppendLine("its melody, the close of a verse, stanza or statement — when it lands ON the");
        sb.AppendLine("final (D294 eleventh amendment, 2026-10-18); maximal runs of");
        sb.AppendLine("consecutive interior morphemes with axis share ≥ TenorMorphemeAxisShare");
        sb.AppendLine("merge into one Tenor unit (a morpheme is one TEXT word of the source —");
        sb.AppendLine("recitation spans several); the rest = Body. The final morpheme's final");
        sb.AppendLine("syllable, when ≥ TerminalMelismaMinSyllableNotes, is ALSO a terminal-melisma");
        sb.AppendLine("unit — TerminalMelismaAppendage for the Alleluia genre, Cauda elsewhere — so");
        sb.AppendLine("those rows overlap the Termination rows' tails.");
        sb.AppendLine();
        sb.AppendLine("The melisma kinds are OVERLAYS: every word keeps its own kind and the");
        sb.AppendLine("melismas are measured on top (D294 twentieth to twenty-second amendments,");
        sb.AppendLine("2026-10-19). InternalMelisma = one syllable's notes alone, any syllable of");
        sb.AppendLine("≥ InternalMelismaMinSyllableNotes except the melody's last; ChainedMelisma =");
        sb.AppendLine("each maximal run of ≥ ChainedMelismaMinSyllables consecutive syllables of");
        sb.AppendLine("≥ ChainedMelismaMinSyllableNotes, word boundaries ignored, in every position,");
        sb.AppendLine("tagged Interior / InLastWord / EndsMelody. Both overlays are read for every");
        sb.AppendLine("melody, positional or not.");
        sb.AppendLine();
    }

    private static void RenderMeasurability(StringBuilder sb, WordMorphologyMeasurementOptions o)
    {
        sb.AppendLine("## Measurability — what this corpus can and cannot decide");
        sb.AppendLine();
        sb.AppendLine("MEASURED (10 rows): Initium, Tenor, Body, Mediatio, InternalTermination (an");
        sb.AppendLine("interior word closing on the final — a Termination unit interior to its");
        sb.AppendLine("melody, D294 eleventh amendment; not a studio kind of its own), InternalMelisma");
        sb.AppendLine("and ChainedMelisma (syllable overlays, D294 fifteenth to twenty-second");
        sb.AppendLine("amendments), Termination, Cauda, TerminalMelismaAppendage — plus Flexa as a FIGURE");
        sb.AppendLine("observable inside Tenor units (a flexa is a dip in recitation, not a");
        sb.AppendLine("separable morpheme in this corpus).");
        sb.AppendLine();
        sb.AppendLine("UNMEASURED, with the reason (the corpus is office-dominated — antiphons,");
        sb.AppendLine("hymns, BD, Alleluia responds — with no text, no verse marks, no differentiae,");
        sb.AppendLine("no tracts, no mass propers):");
        sb.AppendLine();
        sb.AppendLine("| kind | why measurement cannot reach it |");
        sb.AppendLine("|---|---|");
        sb.AppendLine("| HighOpening | verse structure is unmarked in this catalogue; the Cantus Database folder's gradual and Alleluia verses are measured as WideBody units in VERSE_MORPHOLOGY_ROWS.md |");
        sb.AppendLine("| WideBody | not in this catalogue; MEASURED over the Cantus Database folder (the Mass soloist verses) in VERSE_MORPHOLOGY_ROWS.md — D294 forty-sixth and forty-seventh amendments |");
        sb.AppendLine("| Preparatio | registry-only kind, no documentary or corpus counterpart (C11) |");
        sb.AppendLine("| ConjunctiveClosure | differentiae are not in the corpus (no psalmody, no EUOUAE) |");
        sb.AppendLine("| SoftDescentClosure | gradual verses absent |");
        sb.AppendLine("| FinalisLandingClosure | tracts absent (corpus has no Tract genre) |");
        sb.AppendLine("| EmphaticFinalisLandingClosure | Amens unidentifiable — the corpus carries no text (C7) |");
        sb.AppendLine("| CadentialExtension | Ordinary genres exist only as ~10-note incipit stubs |");
        sb.AppendLine("| Inventio | deliberate free slot; no corpus counterpart (C11) |");
        sb.AppendLine("| Transitus | connective family only; no corpus counterpart (C11) |");
        sb.AppendLine();
    }

    private static void RenderKind(
        StringBuilder sb, WordMorphologyReport report, string kind,
        WordMorphologyMeasurementOptions o, CultureInfo ci)
    {
        var rows = report.Rows.Where(r => r.Kind == kind).ToList();
        var global = rows.First(r => r.Scope == "global");

        sb.AppendLine($"## {kind}");
        sb.AppendLine();
        sb.AppendLine($"Entry anchor: {global.EntryAnchorName}; exit anchor: {global.ExitAnchorName}.");
        sb.AppendLine();
        if (kind == nameof(MelodicSegmentKind.Mediatio))
        {
            sb.AppendLine("(Interior cadence-matched words landing OFF the final — in this corpus on the");
            sb.AppendLine("tenor, by construction of the cutter. A Mediatio never lands on the final:");
            sb.AppendLine("D294 eleventh amendment, 2026-10-18.)");
            sb.AppendLine();
        }
        else if (kind == InternalTerminationKind)
        {
            sb.AppendLine("(Interior cadence-matched words landing ON the final: a Termination unit");
            sb.AppendLine("interior to its melody — the close of a verse, stanza or Benedicamus");
            sb.AppendLine("statement. Not a studio word kind of its own: its kind is Termination in a");
            sb.AppendLine("phrase that is last at its own level. D294 eleventh amendment, 2026-10-18.)");
            sb.AppendLine();
        }
        else if (kind == nameof(MelodicSegmentKind.InternalMelisma))
        {
            sb.AppendLine($"(One syllable's notes alone, any syllable of ≥ {o.InternalMelismaMinSyllableNotes} notes except the");
            sb.AppendLine("melody's last — an overlay; the word carrying it keeps its own kind. D294");
            sb.AppendLine("twenty-first and twenty-second amendments, 2026-10-19.)");
            sb.AppendLine();
        }
        else if (kind == ChainedMelismaKind)
        {
            sb.AppendLine($"(A run of ≥ {o.ChainedMelismaMinSyllables} consecutive syllables of ≥ {o.ChainedMelismaMinSyllableNotes} notes each, word");
            sb.AppendLine("boundaries ignored, measured in every position — an overlay. D294 fifteenth");
            sb.AppendLine("to twentieth amendments, 2026-10-19. The note count is the whole run's.)");
            sb.AppendLine();
            sb.AppendLine("Positions: modes 1–8 " + string.Join(", ",
                report.ChainPositionsKnownMode.Select(b => $"{b.Label} {b.Count}")) +
                "; mode-0 annex " + string.Join(", ",
                report.ChainPositionsModeZero.Select(b => $"{b.Label} {b.Count}")) + ".");
            sb.AppendLine();
        }
        sb.AppendLine($"| scope | units | melodies | notes P{o.BandLowPercentile}/med/P{o.BandHighPercentile} " +
            "| entry med | exit med | ambitus P" + o.BandLowPercentile + "/med/P" + o.BandHighPercentile + " |");
        sb.AppendLine("|---|---:|---:|---|---:|---:|---|");
        foreach (var r in rows)
        {
            string mark = r.Landable ? "" : " ⌄";
            sb.AppendLine($"| {r.Scope}{mark} | {r.UnitCount} | {r.MelodyCount} " +
                $"| {r.NotesLow}/{r.NotesMedian}/{r.NotesHigh} " +
                $"| {r.EntryMedian.ToString("F1", ci)} | {r.ExitMedian.ToString("F1", ci)} " +
                $"| {r.AmbitusLow}/{r.AmbitusMedian}/{r.AmbitusHigh} |");
        }
        sb.AppendLine();
        sb.AppendLine("(⌄ = below MinUnitsPerRow: FALLBACK-TO-GLOBAL.)");
        sb.AppendLine();

        sb.AppendLine("| scope | " + string.Join(" | ", ContourLabels) + " | apex E/M/L |");
        sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 7)));
        foreach (var r in rows)
        {
            long total = r.ContourCounts.Sum(b => b.Count);
            sb.Append($"| {r.Scope} ");
            foreach (var b in r.ContourCounts) sb.Append($"| {PctOf(b.Count, total)} ");
            sb.AppendLine($"| {string.Join("/", r.ApexPositionCounts.Select(b => b.Count))} |");
        }
        sb.AppendLine();

        sb.AppendLine("| scope | " + string.Join(" | ", IntervalLabels) +
            " | asc share | register L/M/U | B♭ m/i/u |");
        sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 8)));
        foreach (var r in rows)
        {
            long total = r.IntervalClassCounts.Sum(b => b.Count);
            sb.Append($"| {r.Scope} ");
            foreach (var b in r.IntervalClassCounts) sb.Append($"| {PctOf(b.Count, total)} ");
            sb.Append($"| {r.AscendingShareOfDirectedMoves.ToString("P0", ci)} ");
            sb.Append($"| {string.Join("/", r.RegisterBandCounts.Select(b => b.Count))} ");
            sb.AppendLine($"| {r.FlatMarked}/{r.FlatInferred}/{r.FlatUndecided} |");
        }
        sb.AppendLine();

        if (kind == nameof(MelodicSegmentKind.Initium))
        {
            sb.AppendLine($"Licensed leap (ascending ≥ fourth landing on the tenor axis): " +
                $"{global.InitiumLeapToAxisShare.ToString("P1", ci)} of initium units (global).");
            sb.AppendLine();
        }

        sb.AppendLine("| scope | seam ↓3rd+ | ↓step | same | ↑step | ↑3rd+ | shapes distinct | top-" +
            o.TopShapeCoverageK + " coverage |");
        sb.AppendLine("|---|" + string.Concat(Enumerable.Repeat("---:|", 7)));
        foreach (var r in rows)
        {
            long total = r.SeamCounts.Sum(b => b.Count);
            sb.Append($"| {r.Scope} ");
            foreach (var b in r.SeamCounts) sb.Append($"| {PctOf(b.Count, total)} ");
            sb.AppendLine($"| {r.DistinctShapes} | {r.TopShapeCoverage.ToString("P1", ci)} |");
        }
        sb.AppendLine();

        sb.AppendLine("Entry/exit histograms (degree:count, relative to the anchors above):");
        sb.AppendLine();
        foreach (var r in rows.Where(r => r.Scope == "global" || r.Landable))
        {
            sb.AppendLine($"- {r.Scope} entry: {HistText(r.EntryHistogram)}");
            sb.AppendLine($"  {r.Scope} exit: {HistText(r.ExitHistogram)}");
        }
        sb.AppendLine();

        sb.AppendLine($"Top shapes (count ≥ {o.MinShapeCount}; " +
            (kind == nameof(MelodicSegmentKind.Tenor) ? "degrees relative to the tenor axis" : "degrees relative to the final") + "):");
        sb.AppendLine();
        foreach (var r in rows.Where(r => r.Scope == "global" || r.Landable))
        {
            sb.AppendLine($"- {r.Scope}: " + (r.TopShapes.Length == 0
                ? "none reached the count floor"
                : string.Join(", ", r.TopShapes.Select(s => $"{s.Shape}×{s.Count}"))));
        }
        sb.AppendLine();
    }

    internal static string HistText(ImmutableArray<DegreeCount> hist)
        => hist.Length == 0 ? "—" : string.Join(", ", hist.Select(h => $"{h.Value}:{h.Count}"));

    private static void RenderFlexa(StringBuilder sb, WordMorphologyReport report, CultureInfo ci)
    {
        sb.AppendLine("## Flexa figures (the C5 observable: below-axis dips inside Tenor units)");
        sb.AppendLine();
        sb.AppendLine("| scope | figures | flexa-eligible | returns | drops | depth degrees (d:n) | depth semitones (s:n) | length notes (l:n) |");
        sb.AppendLine("|---|---:|---:|---:|---:|---|---|---|");
        foreach (var r in report.FlexaRows)
        {
            sb.AppendLine($"| {r.Scope} | {r.FigureCount} | {r.EligibleCount} | {r.ReturnCount} " +
                $"| {r.DropCount} | {HistText(r.DepthDegreeCounts)} | {HistText(r.DepthSemitoneCounts)} " +
                $"| {HistText(r.LengthNoteCounts)} |");
        }
        sb.AppendLine();
        sb.AppendLine("Length counts the notes below the axis, from the departure to the last");
        sb.AppendLine("note before the line comes back up to the axis or the Tenor unit ends.");
        sb.AppendLine();
        sb.AppendLine("Semitone depths use the modal contract's scale (B natural where the contract");
        sb.AppendLine("says so); marked/inferred flats are NOT applied to depths — the B♭ modes'");
        sb.AppendLine("depth-3 counts may therefore overstate minor thirds where a flat governed.");
        sb.AppendLine();
    }

    private static void RenderConflicts(StringBuilder sb, WordMorphologyReport report, CultureInfo ci)
    {
        var o = report.Options;
        sb.AppendLine("## CONFLICT FINDINGS (C1–C10, per the D294 first amendment)");
        sb.AppendLine();

        var openGlobal = report.Rows.First(r => r.Kind == nameof(MelodicSegmentKind.Initium) && r.Scope == "global");
        sb.AppendLine("### C1 + C8 — initium length model and note counts");
        sb.AppendLine();
        sb.AppendLine($"Initium units (known-mode): {report.InitiumCount}. Note counts P{o.BandLowPercentile}/med/P{o.BandHighPercentile}: " +
            $"{openGlobal.NotesLow}/{openGlobal.NotesMedian}/{openGlobal.NotesHigh}; " +
            $"histogram {HistText(openGlobal.NoteCountHistogram)}.");
        sb.AppendLine($"- Two-note initium units: {report.TwoNoteInitiumCount} ({PctOf(report.TwoNoteInitiumCount, report.InitiumCount)}), " +
            $"of which rising a fourth/fifth {report.TwoNoteInitiumRisingFourthOrFifth}.");
        sb.AppendLine($"- Beyond 5 notes: {report.InitiumsBeyondFive} ({PctOf(report.InitiumsBeyondFive, report.InitiumCount)}); " +
            $"beyond 12: {report.InitiumsBeyondTwelve} ({PctOf(report.InitiumsBeyondTwelve, report.InitiumCount)}).");
        sb.AppendLine();
        sb.AppendLine("Reading: a mass inside 3–5 supports the fixed-array claim (C1 first horn, C8");
        sb.AppendLine("document side); a substantial 6–12 tail supports the stabilization state; the");
        sb.AppendLine("2-note share tests the encoded 2-note license. Population caveat: these are");
        sb.AppendLine("office-genre initium units (the corpus has no mass propers). The unit spans");
        sb.AppendLine("the leading morphemes to the first tenor contact (his 2b answer), so short");
        sb.AppendLine("units here are genuinely short intonations, not first morphemes of longer");
        sb.AppendLine("ones.");
        sb.AppendLine();

        sb.AppendLine("### C2 + C3 — documented initium figures against the corpus");
        sb.AppendLine();
        sb.AppendLine("Prefix = initium units beginning with the figure; exact = whole-unit equality.");
        sb.AppendLine("SD → degree conversion is stated in the pipeline (SD−1; an SD 7 adjacent to");
        sb.AppendLine("SD 1 is the subfinal −1). Population caveat as C1: office genres stand in for");
        sb.AppendLine("the Propers these tables describe.");
        sb.AppendLine();
        sb.AppendLine("| mode | figure | source | doc weight | degrees | prefix | exact | mode units | prefix share |");
        sb.AppendLine("|---:|---|---|---:|---|---:|---:|---:|---:|");
        foreach (var c in report.InitiumCandidates)
        {
            sb.AppendLine($"| {c.Mode} | {c.Label} | {c.Source} " +
                $"| {(c.DocumentedWeight is { } w ? w.ToString("F2", ci) : "—")} | {c.DegreeSequence} " +
                $"| {c.PrefixMatchCount} | {c.ExactMatchCount} | {c.ModeInitiumCount} " +
                $"| {PctOf(c.PrefixMatchCount, c.ModeInitiumCount)} |");
        }
        sb.AppendLine();

        sb.AppendLine("### C4 — mode III tenor (B vs C) and mode VII (D vs E)");
        sb.AppendLine();
        sb.AppendLine("Per melody, the most frequent above-final degree; pooled above-final note");
        sb.AppendLine("counts beside it. Mode 3: B = degree 4, C = degree 5. Mode 7: D = degree 4,");
        sb.AppendLine("E = degree 5. All modes shown for context.");
        sb.AppendLine();
        sb.AppendLine("| mode | melodies | per-melody dominant (deg:n) | pooled above-final notes (deg:n) |");
        sb.AppendLine("|---:|---:|---|---|");
        foreach (var r in report.DominantDegreeRows)
        {
            sb.AppendLine($"| {r.Mode} | {r.MelodyCount} | {HistText(r.PerMelodyDominantCounts)} " +
                $"| {HistText(r.AboveFinalNoteCounts)} |");
        }
        sb.AppendLine();

        sb.AppendLine("### C5 — flexa shape and depth");
        sb.AppendLine();
        sb.AppendLine("See the flexa table above. The return-vs-drop shares answer PTIR-return");
        sb.AppendLine("against MS2/PC2-drop-only; the per-mode semitone depths answer the");
        sb.AppendLine("mode-group claim (modes 1/4/6/7 a major second = 2 semitones, modes 2/3/5/8");
        sb.AppendLine("a minor third = 3) and PTIR's mode-3 whole-step flex.");
        sb.AppendLine();

        var interiorTotal = report.InteriorCadenceLandingsOnFinal + report.InteriorCadenceLandingsOnTenor + report.InteriorCadenceLandingsElsewhere;
        sb.AppendLine("### C6 — the Mediatio landing (CLOSED by ruling: D294 eleventh amendment, 2026-10-18)");
        sb.AppendLine();
        sb.AppendLine("RULED, not measured: a Mediatio never lands on the final; the tenor is its");
        sb.AppendLine("default landing (as every built-in Mediatio cell has it); other intermediate");
        sb.AppendLine("degrees per mode are a knob; an interior word that closes on the final is an");
        sb.AppendLine("INTERNAL TERMINATION — the close of a verse, stanza or Benedicamus statement —");
        sb.AppendLine("a Termination unit interior to its melody, rendered above as its own");
        sb.AppendLine("InternalTermination row. The two routes that showed measurement could not");
        sb.AppendLine("decide it are kept for the record:");
        sb.AppendLine();
        sb.AppendLine("1. **Via the D232 segmentation (CIRCULAR — the cadence table's own targets,");
        sb.AppendLine("   not a free landing distribution):** an interior cut exists only where a");
        sb.AppendLine("   FINAL- or TENOR-cadence pattern matched, so every interior cadence landing");
        sb.AppendLine($"   is one of those two by construction. Of {interiorTotal} interior cadence-matched morphemes: " +
            $"on the final {report.InteriorCadenceLandingsOnFinal} ({PctOf(report.InteriorCadenceLandingsOnFinal, interiorTotal)}) — the InternalTermination row; " +
            $"on the tenor {report.InteriorCadenceLandingsOnTenor} ({PctOf(report.InteriorCadenceLandingsOnTenor, interiorTotal)}) — the Mediatio rows; " +
            $"elsewhere {report.InteriorCadenceLandingsElsewhere}.");
        sb.AppendLine();
        sb.AppendLine("2. **Via the interior division marks (the ISS-228 raw strings):** the pitch");
        sb.AppendLine("   before each interior mark, read directly off the raw string for the");
        sb.AppendLine($"   known-mode melodies. {report.InteriorMarkMelodyCount} melodies, " +
            $"{report.InteriorMarkLandingCount} interior landings (degree:count): " +
            $"{HistText(report.InteriorMarkLandings)}.");
        sb.AppendLine($"   Sanity: {report.InteriorMarkTerminalOnFinal}/{report.InteriorMarkTerminalCount} " +
            "of those melodies' TERMINAL notes are degree 0.");
        sb.AppendLine("   READ WITH CARE: inspection of these BD raw strings shows the interior");
        sb.AppendLine("   mark standing between the complete statement and its repeat or variant,");
        sb.AppendLine("   both ending on the final — so these landings are FULL internal closes,");
        sb.AppendLine("   not medial cadences, which is exactly what the concentration on degree 0");
        sb.AppendLine("   says. This route does not decide the mediatio landing either.");
        sb.AppendLine();
        sb.AppendLine("VERDICT: measurement could not decide C6 with this corpus (route 1's landings");
        sb.AppendLine("are the cadence table's own targets; route 2's marks divide statements, not");
        sb.AppendLine("verse halves); his ruling decided it. What the routes established stands:");
        sb.AppendLine("interior FULL closes on the final are real practice here (every unambiguous");
        sb.AppendLine("BD statement close lands the final), and under the ruling they are internal");
        sb.AppendLine("terminations, not mediatio landings — the centos document's final-landing");
        sb.AppendLine("mediant rows (mode 2; the mode-8 Tract mediant) read the same way. The Mediatio");
        sb.AppendLine("rows' exit column is the tenor degree by construction of the cutter; the");
        sb.AppendLine("InternalTermination row's is 0 by definition. A corpus with true phrase marks");
        sb.AppendLine("inside verses would show whether OTHER intermediate degrees occur; none does");
        sb.AppendLine("here (elsewhere = 0).");
        sb.AppendLine();

        sb.AppendLine("### C7 — Emphatic vs plain finalis-landing strength");
        sb.AppendLine();
        sb.AppendLine("NOT MEASURABLE in this corpus: Amens cannot be identified (no text) and the");
        sb.AppendLine("Tract genre is absent, so neither closure kind has a population. The conflict");
        sb.AppendLine("(prose \"stronger\" vs encoded −0.45 against −0.6) stays his to rule, or to");
        sb.AppendLine("route to a future corpus that carries the genres.");
        sb.AppendLine();

        sb.AppendLine("### C9 — closing anchors populated now vs \"stay None until stage 6c\"");
        sb.AppendLine();
        sb.AppendLine("NOT A CORPUS QUESTION: this is a code-consistency conflict between the");
        sb.AppendLine("property documentation and the registry. No measurement bears on it; his");
        sb.AppendLine("ruling stands owed as filed.");
        sb.AppendLine();

        var caudaGlobal = report.Rows.First(r => r.Kind == nameof(MelodicSegmentKind.Cauda) && r.Scope == "global");
        var jubilusRows = report.Rows.Where(r => r.Kind == nameof(MelodicSegmentKind.TerminalMelismaAppendage)).ToList();
        var jubilusAnnex = jubilusRows.FirstOrDefault(r => r.Scope == "mode 0 annex");
        sb.AppendLine("### C10 — Cauda length (4–8 stochastic vs 5–15 tooltip)");
        sb.AppendLine();
        sb.AppendLine($"Cauda units (final-syllable melismas ≥ {report.Options.TerminalMelismaMinSyllableNotes} notes, non-Alleluia genres), " +
            $"known-mode global: {caudaGlobal.UnitCount} units, notes P{report.Options.BandLowPercentile}/med/P{report.Options.BandHighPercentile} = " +
            $"{caudaGlobal.NotesLow}/{caudaGlobal.NotesMedian}/{caudaGlobal.NotesHigh}; histogram {HistText(caudaGlobal.NoteCountHistogram)}.");
        if (jubilusAnnex is not null)
        {
            sb.AppendLine($"TerminalMelismaAppendage (Alleluia, mode-0 annex): {jubilusAnnex.UnitCount} units, " +
                $"{jubilusAnnex.NotesLow}/{jubilusAnnex.NotesMedian}/{jubilusAnnex.NotesHigh}.");
        }
        sb.AppendLine("Caveat: the observable starts at the melisma threshold, so the low tail below");
        sb.AppendLine("it is invisible by construction; read the histogram, not the floor.");
        sb.AppendLine();
    }

    private static void RenderDimensionTen(StringBuilder sb, WordMorphologyReport report, CultureInfo ci)
    {
        sb.AppendLine("## DIMENSION 10 — mode dependence (stated statistics, never impression)");
        sb.AppendLine();
        sb.AppendLine("Each test: one mode's binned distribution against the other modes pooled,");
        sb.AppendLine("likelihood-ratio G-test; bins merged until every expected count ≥ the floor;");
        sb.AppendLine("Holm step-down within each kind × dimension family; effect size Cramér's V;");
        sb.AppendLine("JSD = Jensen–Shannon divergence in bits. Maneria rows pool each");
        sb.AppendLine("authentic+plagal pair. A verdict is PER-MODE only when Holm-significant AND");
        sb.AppendLine("V ≥ the effect floor. d8 carries no test — its mode evidence is the per-mode");
        sb.AppendLine("shape tables; d10 is this section itself.");
        sb.AppendLine();
        sb.AppendLine("### Verdicts");
        sb.AppendLine();
        sb.AppendLine("| kind | dimension | verdict | basis |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var v in report.Verdicts)
            sb.AppendLine($"| {v.Kind} | {v.Dimension} | **{v.Verdict}** | {v.Basis} |");
        sb.AppendLine();

        sb.AppendLine("### Mode tests (only cells that reached the test floor)");
        sb.AppendLine();
        sb.AppendLine("| kind | dimension | group | n | rest n | G | dof | p | Holm p | sig | V | JSD | bins |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|");
        foreach (var t in report.ModeTests)
            AppendTestRow(sb, ci, t);
        sb.AppendLine();
        sb.AppendLine("### Maneria tests");
        sb.AppendLine();
        sb.AppendLine("| kind | dimension | group | n | rest n | G | dof | p | Holm p | sig | V | JSD | bins |");
        sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|");
        foreach (var t in report.ManeriaTests)
            AppendTestRow(sb, ci, t);
        sb.AppendLine();
    }

    private static void AppendTestRow(StringBuilder sb, CultureInfo ci, ModeDependenceRow t)
        => sb.AppendLine($"| {t.Kind} | {t.Dimension} | {t.Group} | {t.GroupN} | {t.RestN} " +
            $"| {t.G.ToString("F1", ci)} | {t.Dof} | {Fmt(t.PValue)} | {Fmt(t.HolmAdjustedP)} " +
            $"| {(t.Significant ? "YES" : "no")} | {t.CramersV.ToString("F2", ci)} " +
            $"| {t.JsdBits.ToString("F3", ci)} | {t.MergedBins} |");

    private static void RenderLimits(
        StringBuilder sb, WordMorphologyReport report, WordMorphologyMeasurementOptions o)
    {
        sb.AppendLine("## Stated limits");
        sb.AppendLine();
        sb.AppendLine("1. The kind classification is INFERRED (limitation 7c): position, cadence");
        sb.AppendLine("   cuts, axis share, and melisma thresholds — every rule a knob above. Rows");
        sb.AppendLine("   carry that noise; no row is a ground truth about a kind, only about its");
        sb.AppendLine("   classification rule.");
        sb.AppendLine("2. The corpus population is office-shaped: no mass propers, no tracts, no");
        sb.AppendLine("   text, no verse marks, no differentiae. Ten kinds are unmeasured for that");
        sb.AppendLine("   reason (their table above); C2/C3 comparisons read office initia beside");
        sb.AppendLine("   Proper-derived tables.");
        sb.AppendLine("3. Interior cadence landings via the segmentation are the cadence table's own");
        sb.AppendLine("   targets (final or tenor), so the Mediatio exit column is the tenor by");
        sb.AppendLine("   construction and the InternalTermination row's is the final by definition");
        sb.AppendLine("   (C6, closed by ruling); the interior-mark sample is small (known-mode BD");
        sb.AppendLine("   only) and reads STATEMENT closes.");
        sb.AppendLine($"4. Mode cells are uneven; rows under {o.MinUnitsPerRow} units and test cells under");
        sb.AppendLine($"   {o.MinCellForTest} observations land nothing of their own. Mode-0 melodies (the");
        sb.AppendLine("   Alleluias among them) ride the final-equals-last-note assumption and stay");
        sb.AppendLine("   out of every test.");
        sb.AppendLine("5. Pitch only — Volpiano carries no rhythm (plan limitation 4c).");
        sb.AppendLine("6. d8's formula concentration is a proxy (shape frequency), not a formula");
        sb.AppendLine("   identification; d7's mode test rides the Unison bin of d6.");
        sb.AppendLine("7. Tenor units and the Initium unit MERGE consecutive morphemes, so their");
        sb.AppendLine("   note counts describe recitation stretches and whole opening spans; every");
        sb.AppendLine("   other kind's counts describe single morphemes (or one syllable, for the");
        sb.AppendLine("   melisma units).");
        sb.AppendLine("8. Nothing here changed a default; his review of this report is the gate");
        sb.AppendLine("   (Phase 2 builds only on ruled rows).");
    }
}
