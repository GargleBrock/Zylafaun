using System.Text;

namespace SonoritySequence;

// The sonority-sequence battery: the dissonance-reduction skeleton and measurements M1-M5,
// commissioned 2026-08-19 (settled in the counterpoint thread). Measure only; nothing here
// touches engine code. Results: Results\SONORITY_SEQUENCE_ANALYSIS.md plus CSVs; the digest
// lands as PALESTRINA_CORPUS_HEURISTICS.md §18.

static class Program
{
    static void Main(string[] args)
    {
        // Nothing else may stand in this body: since C91 moved the root-trace layer into
        // the Zylafaun assembly, the dispatch below mentions Zylafaun-hosted types, and the
        // runtime JITs a body's type references before executing it — so the resolving hook
        // must be installed in a body that mentions none.
        ZylafaunHost.Install();
        Dispatch(args);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Dispatch(string[] args)
    {
        if (args.Length > 0 && args[0] == "factors") { Factors.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "trajectory") { Trajectory.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "held") { Held.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "outer-motion") { OuterMotion.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "flux") { Flux.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "root-trace") { RootTrace.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "flux-span") { FluxSpan.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "motet-velocity") { MotetVelocity.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "mass-velocity") { MassVelocity.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "passed-runs") { PassedRuns.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "run-causes") { RunCauses.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "run-context") { RunContext.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "chain-lengths") { ChainLengths.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "third-context") { ThirdContext.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "harmonic-cogency") { HarmonicCogency.Run(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "harmonic-cogency-excerpts") { HarmonicCogency.RunExcerpts(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "harmonic-cogency-compositions") { HarmonicCogency.RunCompositions(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "harmonic-cogency-tables") { HarmonicCogency.RunTables(args.Skip(1).ToArray()); return; }
        if (args.Length > 0 && args[0] == "harmonic-cogency-verify-service") { HarmonicCogency.RunVerifyService(args.Skip(1).ToArray()); return; }
        Run(args);
    }

    // Separate method: the resolving hook must be installed before the runtime JITs any
    // body that mentions a Zylafaun type.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Classing.Configure();
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        // The final, stamped the same way the corpus analyzer stamps it (Program.cs there):
        // the lowest pitch of the concluding sonority, sampled at the last attack anywhere.
        // Without this every Movement.Mode reads "unclassified" and the D179 per-mode tables
        // are empty.
        foreach (var mov in movs)
        {
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
        }

        // CANONICAL = the extended reduction (his rulings 2026-08-19); the commission-literal
        // reduction runs beside it as the bound.
        var allEntries = new List<(Movement Mov, Entry E)>();          // canonical, variant W (plain)
        var allChains = new List<OscillationChain>();                  // canonical, both variants
        var allExceptions = new List<ExceptionRow>();                  // canonical
        var allFigures = new List<FigureRestatement>();
        var allRepeats = new List<SliceRepeat>();
        var statementsS = new List<(Movement Mov, Entry E)>();         // canonical, variant S, for M2
        int absorbedTotal = 0;
        var removed = new SortedDictionary<string, int>();             // canonical removal/substitution counts

        // the bound: compact aggregates only
        var boundEntries = new List<(Movement Mov, Entry E)>();
        var boundChains = new List<OscillationChain>();
        var boundExceptionsByKind = new SortedDictionary<string, int>();
        var boundRemoved = new SortedDictionary<string, int>();
        int boundAbsorbed = 0;

        // root motion (canonical, plain variant): (TagA, TagB, Motion) -> count, per mode
        var rootMotions = new Dictionary<(string Mode, string TagA, string TagB, string Motion), int>();
        var rootMotionsStrong = new Dictionary<(string Mode, string Motion), int>();

        // per-movement observations for the per-mode tables
        var obDurMinims = new List<ModeStats.Observation>();           // M3 mean entry duration
        var obChangePerBreve = new List<ModeStats.Observation>();      // M3 class changes per breve
        var obOscShare = new List<ModeStats.Observation>();            // M1 chains (len>=4) per 100 entries, plain
        var obRestatedShare = new List<ModeStats.Observation>();       // M2 share of entries with >=2 statements, plain
        var obFigurePerK = new List<ModeStats.Observation>();          // M4 rest-group restatements per 1000 notes
        var obFifthShare = new List<ModeStats.Observation>();          // root motion: 5th-class share of strong-both transitions

        static void Count(SortedDictionary<string, int> d, SkeletonResult sk)
        {
            void Add(string k, int n) { if (n > 0) d[k] = d.GetValueOrDefault(k) + n; }
            Add("passing", sk.RemovedPassing); Add("neighbor", sk.RemovedNeighbor);
            Add("cambiata", sk.RemovedCambiata); Add("anticipation", sk.RemovedAnticipation);
            Add("escape", sk.RemovedEscape);
            Add("suspension-substituted", sk.SubstitutedSuspensions);
            Add("appoggiatura-substituted", sk.SubstitutedAppoggiaturas);
        }

        int done = 0;
        foreach (var mov in movs)
        {
            var sk = SkeletonBuilder.Build(mov, ReductionMode.Extended);
            Count(removed, sk);
            allExceptions.AddRange(sk.Exceptions);

            var entries = Measures.BuildEntries(sk);
            foreach (var e in entries) allEntries.Add((mov, e));

            var (entriesS, absorbed) = Measures.ApplyShortRule(entries);
            absorbedTotal += absorbed;
            foreach (var e in entriesS) statementsS.Add((mov, e));

            var plainChains = Measures.Oscillations(mov, entries, "plain");
            allChains.AddRange(plainChains);
            allChains.AddRange(Measures.Oscillations(mov, entriesS, "short-absorbed"));

            // root motion over the canonical plain entries
            int strongBoth = 0, fifthClass = 0;
            foreach (var (tagA, tagB, motion, strong) in Measures.RootMotions(entries))
            {
                var key = (mov.Mode, tagA, tagB, motion);
                rootMotions[key] = rootMotions.GetValueOrDefault(key) + 1;
                if (strong)
                {
                    var sKey = (mov.Mode, motion);
                    rootMotionsStrong[sKey] = rootMotionsStrong.GetValueOrDefault(sKey) + 1;
                    strongBoth++;
                    if (motion is "up-5th (down-4th)" or "down-5th (up-4th)") fifthClass++;
                }
            }
            if (strongBoth > 0)
                obFifthShare.Add(new(mov.Mode, mov.Mass, fifthClass / (double)strongBoth));

            // the bound: the commission-literal reduction, compact aggregates
            var skB = SkeletonBuilder.Build(mov, ReductionMode.CommissionLiteral);
            Count(boundRemoved, skB);
            foreach (var e in skB.Exceptions)
                boundExceptionsByKind[e.GrammarKind] = boundExceptionsByKind.GetValueOrDefault(e.GrammarKind) + 1;
            var entriesB = Measures.BuildEntries(skB);
            foreach (var e in entriesB) boundEntries.Add((mov, e));
            var (entriesBS, absorbedB) = Measures.ApplyShortRule(entriesB);
            boundAbsorbed += absorbedB;
            boundChains.AddRange(Measures.Oscillations(mov, entriesB, "plain"));

            var figures = Measures.FigureRestatements(mov);
            allFigures.AddRange(figures);
            allRepeats.AddRange(Measures.SliceRepeats(mov));

            if (entries.Count > 0)
            {
                obDurMinims.Add(new(mov.Mode, mov.Mass, entries.Average(e => e.Dur / (double)NoteValue.Minim)));
                int changes = entries.Count(e => !e.PauseBefore) - (entries.Count > 0 && !entries[0].PauseBefore ? 1 : 0);
                if (mov.LastOffTick > 0)
                    obChangePerBreve.Add(new(mov.Mode, mov.Mass, changes / (mov.LastOffTick / (double)NoteValue.Breve)));
                int osc = plainChains.Count(c => c.Length >= 4);
                obOscShare.Add(new(mov.Mode, mov.Mass, 100.0 * osc / entries.Count));
                obRestatedShare.Add(new(mov.Mode, mov.Mass, entries.Count(e => e.Statements >= 2) / (double)entries.Count));
            }
            int notes = mov.Voices.Sum(v => v.Notes.Count);
            if (notes > 0)
                obFigurePerK.Add(new(mov.Mode, mov.Mass,
                    1000.0 * figures.Count(f => f.Kind == "rest-group") / notes));

            if (++done % 100 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"canonical entries {allEntries.Count:N0} (bound {boundEntries.Count:N0}), " +
                          $"chains {allChains.Count:N0}, exceptions {allExceptions.Count:N0} " +
                          $"(bound {boundExceptionsByKind.Values.Sum():N0}), analyzer refusals {Classing.Refusals}");

        WriteCsvs(allEntries, statementsS, allChains, allExceptions, allFigures, allRepeats, rootMotions);
        WriteReport(movs, allEntries, statementsS, allChains, allExceptions, allFigures, allRepeats,
                    absorbedTotal, removed,
                    boundEntries, boundChains, boundExceptionsByKind, boundRemoved, boundAbsorbed,
                    rootMotions, rootMotionsStrong,
                    obDurMinims, obChangePerBreve, obOscShare, obRestatedShare, obFigurePerK, obFifthShare);
        CorpusPaths.PrintReportReminder();
    }

    // ---------------------------------------------------------------- CSVs

    static void WriteCsvs(List<(Movement Mov, Entry E)> entries, List<(Movement Mov, Entry E)> entriesS,
        List<OscillationChain> chains, List<ExceptionRow> exceptions,
        List<FigureRestatement> figures, List<SliceRepeat> repeats,
        Dictionary<(string Mode, string TagA, string TagB, string Motion), int> rootMotions)
    {
        WriteCsv("skeleton_entries.csv",
            new[] { "File", "Mode", "Class", "RootPc", "RootBasis", "StartTick", "DurTicks", "Statements", "PauseBefore" },
            entries.Select(x => new object?[]
                { x.Mov.RelPath, x.Mov.Mode, x.E.Label, x.E.Class?.RootPc ?? -1, x.E.Class?.RootBasis ?? "",
                  x.E.Start, x.E.Dur, x.E.Statements, x.E.PauseBefore }));

        WriteCsv("root_motion_transitions.csv",
            new[] { "Mode", "TagA", "TagB", "Motion", "Count" },
            rootMotions.OrderBy(kv => kv.Key.Mode).ThenBy(kv => kv.Key.TagA).ThenBy(kv => kv.Key.TagB).ThenBy(kv => kv.Key.Motion)
                .Select(kv => new object?[] { kv.Key.Mode, kv.Key.TagA, kv.Key.TagB, kv.Key.Motion, kv.Value }));

        WriteCsv("skeleton_exceptions.csv",
            new[] { "File", "Mode", "Measure", "Beat", "Voice", "Position", "Pitch", "PitchName", "GrammarKind", "BeatClass", "Tick", "DurTicks" },
            exceptions.Select(e => new object?[]
                { e.File, e.Mode, e.Measure, e.Beat, e.Voice, e.Position, e.Pitch, e.PitchName, e.GrammarKind, e.BeatClass, e.Tick, e.DurTicks }));

        WriteCsv("oscillation_chains.csv",
            new[] { "File", "Mode", "Variant", "ClassA", "ClassB", "Length", "Repetitions", "StartTick" },
            chains.Select(c => new object?[]
                { c.File, c.Mode, c.Variant, c.ClassA, c.ClassB, c.Length, c.Repetitions, c.StartTick }));

        var census = entries.GroupBy(x => (x.E.Label, Basis: x.E.Class?.RootBasis ?? ""))
            .Select(g => (g.Key.Label, g.Key.Basis, Dur: g.Sum(x => x.E.Dur), Count: g.Count()))
            .OrderByDescending(t => t.Dur).ToList();
        WriteCsv("sonority_class_census.csv",
            new[] { "Class", "RootBasis", "TotalDurTicks", "EntryCount" },
            census.Select(t => new object?[] { t.Label, t.Basis, t.Dur, t.Count }));

        // M2, both variants, aggregated: statements-per-entry histogram
        WriteCsv("statement_histogram.csv",
            new[] { "Variant", "Statements", "EntryCount" },
            Histo(entries, "plain").Concat(Histo(entriesS, "short-absorbed")));
        static IEnumerable<object?[]> Histo(List<(Movement Mov, Entry E)> es, string variant) =>
            es.GroupBy(x => x.E.Statements).OrderBy(g => g.Key)
              .Select(g => new object?[] { variant, g.Key, g.Count() });

        // M3, aggregated: duration histogram per mode and change-point metric positions
        WriteCsv("harmonic_rhythm.csv",
            new[] { "Mode", "DurBin", "EntryCount" },
            entries.GroupBy(x => (x.Mov.Mode, Bin: DurBin(x.E.Dur)))
                   .OrderBy(g => g.Key.Mode).ThenBy(g => g.Key.Bin)
                   .Select(g => new object?[] { g.Key.Mode, g.Key.Bin, g.Count() }));

        WriteCsv("change_positions.csv",
            new[] { "Mode", "QuarterPos", "BeatClass", "Count" },
            ChangePoints(entries)
                .GroupBy(t => (t.Mode, t.Pos, t.Cls))
                .OrderBy(g => g.Key.Mode).ThenBy(g => g.Key.Pos)
                .Select(g => new object?[] { g.Key.Mode, g.Key.Pos, g.Key.Cls, g.Count() }));

        WriteCsv("figure_restatements.csv",
            new[] { "File", "Mode", "Voice", "Position", "Kind", "NoteCount", "Statements", "StartTick", "Measure" },
            figures.Select(f => new object?[]
                { f.File, f.Mode, f.Voice, f.Position, f.Kind, f.NoteCount, f.Statements, f.StartTick, f.Measure }));

        WriteCsv("slice_repeats.csv",
            new[] { "File", "Mode", "Window", "Tick", "Measure" },
            repeats.Select(r => new object?[] { r.File, r.Mode, r.WindowName, r.Tick, r.Measure }));
    }

    /// <summary>Change points: entry starts that are a CLASS CHANGE (not the movement's first
    /// sound, not re-entries after a general pause), with the metric position of the change.</summary>
    public static IEnumerable<(string Mode, string Pos, string Cls)> ChangePoints(List<(Movement Mov, Entry E)> entries)
    {
        Movement? prev = null;
        bool first = true;
        foreach (var (mov, e) in entries)
        {
            if (!ReferenceEquals(mov, prev)) { prev = mov; first = true; }
            bool isChange = !first && !e.PauseBefore;
            first = false;
            if (!isChange) continue;
            double beat = mov.Locate(e.Start).Beat;
            double q = beat - Math.Floor(beat);
            string pos = q < 1e-9 ? ((int)beat).ToString() : "off";
            yield return (mov.Mode, pos, mov.BeatStrengthAt(e.Start));
        }
    }

    public static string DurBin(long dur)
    {
        double m = dur / (double)NoteValue.Minim;
        return m < 0.5 ? "under-half-minim"
             : m < 1.0 ? "half-to-minim"
             : m < 1.5 ? "minim-to-3sm"
             : m < 2.0 ? "3sm-to-semibreve"
             : m < 3.0 ? "semibreve-to-3minims"
             : m < 4.0 ? "3minims-to-breve"
             : m < 8.0 ? "breve-to-long"
             : "long-or-more";
    }

    static void WriteCsv(string name, IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, name);
        using var w = new StreamWriter(path);
        w.WriteLine(string.Join(",", header));
        foreach (var row in rows)
            w.WriteLine(string.Join(",", row.Select(Field)));
        Console.WriteLine($"  wrote {name}");
        static string Field(object? o)
        {
            string s = o switch
            {
                null => "",
                double d => d.ToString("0.###"),
                bool b => b ? "True" : "False",
                _ => o.ToString() ?? "",
            };
            return s.Contains(',') || s.Contains('"')
                ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }

    // ---------------------------------------------------------------- the report

    static void WriteReport(List<Movement> movs,
        List<(Movement Mov, Entry E)> entries, List<(Movement Mov, Entry E)> entriesS,
        List<OscillationChain> chains, List<ExceptionRow> exceptions,
        List<FigureRestatement> figures, List<SliceRepeat> repeats,
        int absorbed, SortedDictionary<string, int> removed,
        List<(Movement Mov, Entry E)> boundEntries, List<OscillationChain> boundChains,
        SortedDictionary<string, int> boundExceptionsByKind, SortedDictionary<string, int> boundRemoved, int boundAbsorbed,
        Dictionary<(string Mode, string TagA, string TagB, string Motion), int> rootMotions,
        Dictionary<(string Mode, string Motion), int> rootMotionsStrong,
        List<ModeStats.Observation> obDur, List<ModeStats.Observation> obChange,
        List<ModeStats.Observation> obOsc, List<ModeStats.Observation> obRestated,
        List<ModeStats.Observation> obFigure, List<ModeStats.Observation> obFifth)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        L("# Palestrina corpus — the sonority sequence by dissonance reduction (M1–M5 + root motion)");
        L();
        L($"Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run`) over {movs.Count} movements, " +
          $"{DateTime.Now:yyyy-MM-dd}. Commissioned 2026-08-19 (settled in the counterpoint thread); measure only, " +
          "nothing wired into the engine.");
        L();
        L("**The canonical reduction is the EXTENDED shape list (his rulings 2026-08-19):** every " +
          "shape the §4 grammar names participates — passing/neighbor on any metric position, escapes " +
          "deleted, suspensions substituted on any position, and the appoggiatura (a struck dissonance " +
          "resolving by step — a suspension without the preparation) substituted by its resolution " +
          "tone. The commission's literal shape list runs beside it as THE BOUND (section 8): where " +
          "the two disagree is where the added ornament tissue lives.");
        L();
        L("Sonority classes are named by the app's own Hindemith harmonic analyzer " +
          "(`Services/Analysis/Harmony`, `HarmonicAnalysisService.TotalAnalysis` on the pristine Default " +
          "asset, C-major spelling substrate): the pitch-class set is canonicalized — octave placement, " +
          "voicing, ordering and doubling erased — and the class is the analyzer's root plus form. " +
          "Inversions of one triad are one class by construction. A dyad is the interval the analyzer " +
          "names, rooted where it roots it; a single pitch class is \"X alone\" without an analyzer call.");
        L();
        L("Verification (ISS-166 standard, run 2026-08-19, repeated after the extension ruling): every " +
          "headline below was re-derived by independent code from the raw CSVs alone — its own CSV " +
          "parser, chain scanner, short-rule implementation, duration binning and root-motion binning " +
          "over `skeleton_entries.csv`, and its own M4/M5 scanners over `notes.csv` — and matched " +
          "exactly (M1 and M2 histograms both variants, the absorption count, M3 bins, the exception " +
          "totals by kind, the strong-root motion distribution, M4's 67, M5's 0 and 111).");
        L();

        L("## 0. The reduction (canonical: extended shape list)");
        L();
        int totalRemoved = removed.Where(kv => !kv.Key.EndsWith("-substituted")).Sum(kv => kv.Value);
        int totalSubstituted = removed.Where(kv => kv.Key.EndsWith("-substituted")).Sum(kv => kv.Value);
        L($"- Deleted ornament tones: **{totalRemoved:N0}** — " +
          string.Join(", ", removed.Where(kv => !kv.Key.EndsWith("-substituted"))
              .Select(kv => $"{kv.Key} {kv.Value:N0}")) + ".");
        L($"- Substituted by their resolution tone at the dissonance: **{totalSubstituted:N0}** — " +
          string.Join(", ", removed.Where(kv => kv.Key.EndsWith("-substituted"))
              .Select(kv => $"{kv.Key.Replace("-substituted", "")} {kv.Value:N0}")) + ".");
        L($"- **Exceptions — dissonant tones matching NO shape in the reduction: {exceptions.Count:N0}** " +
          "(kept sounding in the skeleton; every one in `skeleton_exceptions.csv`). By grammar kind:");
        foreach (var g in exceptions.GroupBy(e => e.GrammarKind).OrderByDescending(g => g.Count()))
            L($"  - {g.Key}: {g.Count():N0}");
        L($"- Skeleton entries (variant \"plain\"): **{entries.Count:N0}**. Short-sonority absorptions " +
          $"(entry under a minim between two same-class entries; variant \"short-absorbed\"): **{absorbed:N0}**, " +
          $"leaving {entriesS.Count:N0} entries.");
        L($"- Analyzer refusals (class named by raw pitch-class set instead): {Classing.Refusals}.");
        L();

        L("## 1. The class census (context for M1–M3)");
        L();
        long totalDur = entries.Sum(x => x.E.Dur);
        L("Share of skeleton sounding time, top 20 classes:");
        L();
        L("| class | share | entries |");
        L("|---|---|---|");
        foreach (var g in entries.GroupBy(x => x.E.Label)
                     .Select(g => (g.Key, Dur: g.Sum(x => x.E.Dur), N: g.Count()))
                     .OrderByDescending(t => t.Dur).Take(20))
            L($"| {g.Key} | {100.0 * g.Dur / totalDur:0.0}% | {g.N:N0} |");
        L();

        // ---- M1
        L("## 2. M1 — period-2 oscillation run lengths");
        L();
        L("A chain is a maximal alternation of exactly two classes with no general pause inside, at " +
          "least three entries long (A–B–A). The commission counts A–B–A–B as 2 repetitions, so " +
          "repetitions = length div 2; a three-entry chain (A–B–A) is 1 — the shortest return.");
        L();
        foreach (string variant in new[] { "plain", "short-absorbed" })
        {
            var cs = chains.Where(c => c.Variant == variant).ToList();
            L($"### Variant {variant}");
            L();
            L($"Chains: {cs.Count:N0}. Length histogram:");
            L();
            L("| length (entries) | repetitions | chains |");
            L("|---|---|---|");
            foreach (var g in cs.GroupBy(c => c.Length).OrderBy(g => g.Key))
                L($"| {g.Key} | {g.Key / 2} | {g.Count():N0} |");
            L();
            L("Most frequent oscillating pairs (chains of length ≥ 4):");
            L();
            L("| pair | chains | longest |");
            L("|---|---|---|");
            foreach (var g in cs.Where(c => c.Length >= 4)
                         .GroupBy(c => PairKey(c.ClassA, c.ClassB))
                         .OrderByDescending(g => g.Count()).Take(15))
                L($"| {g.Key} | {g.Count():N0} | {g.Max(c => c.Length)} |");
            L();
        }
        L("Per mode (variant plain): chains of length ≥ 4 per 100 skeleton entries, per movement:");
        L();
        foreach (var line in ModeStats.Report("M1 oscillation rate", ModeStats.Aggregate(obOsc), unit: "", scale: 1.0))
            L(line);
        L();

        // ---- M2
        L("## 3. M2 — period-1 run lengths (statements of one class)");
        L();
        L("A skeleton entry is one span of constant class; its STATEMENTS are the distinct ticks " +
          "inside it at which at least one skeleton voice sounds a real attack (suspension-substitution " +
          "onsets excluded; an entry entered by release alone is one statement). A–A = 2 statements.");
        L();
        foreach (var (label, es) in new[] { ("plain", entries), ("short-absorbed", entriesS) })
        {
            L($"### Variant {label}");
            L();
            L("| statements | entries | share |");
            L("|---|---|---|");
            var groups = es.GroupBy(x => Math.Min(x.E.Statements, 10)).OrderBy(g => g.Key).ToList();
            foreach (var g in groups)
                L($"| {(g.Key == 10 ? "10+" : g.Key.ToString())} | {g.Count():N0} | {100.0 * g.Count() / es.Count:0.0}% |");
            L();
        }
        L("Per mode (variant plain): share of entries stated more than once, per movement:");
        L();
        foreach (var line in ModeStats.Report("M2 restated-entry share", ModeStats.Aggregate(obRestated)))
            L(line);
        L();
        int adjPause = CountAcrossPause(entries);
        L($"Same class standing on both sides of a general pause: {adjPause:N0} pause crossings " +
          "(these never join a run).");
        L();

        // ---- M3
        L("## 4. M3 — harmonic rhythm");
        L();
        L("Skeleton entry durations, pooled histogram (variant plain):");
        L();
        L("| duration | entries | share |");
        L("|---|---|---|");
        var binOrder = new[] { "under-half-minim", "half-to-minim", "minim-to-3sm", "3sm-to-semibreve",
                               "semibreve-to-3minims", "3minims-to-breve", "breve-to-long", "long-or-more" };
        var durGroups = entries.GroupBy(x => DurBin(x.E.Dur)).ToDictionary(g => g.Key, g => g.Count());
        foreach (var bin in binOrder)
            L($"| {bin} | {durGroups.GetValueOrDefault(bin):N0} | {100.0 * durGroups.GetValueOrDefault(bin) / entries.Count:0.0}% |");
        L();
        L("Per mode: mean entry duration in minims, per movement:");
        L();
        foreach (var line in ModeStats.Report("M3 mean entry duration (minims)", ModeStats.Aggregate(obDur), unit: " minims", scale: 1.0))
            L(line);
        L();
        L("Per mode: class changes per breve of movement length, per movement:");
        L();
        foreach (var line in ModeStats.Report("M3 changes per breve", ModeStats.Aggregate(obChange), unit: "", scale: 1.0))
            L(line);
        L();
        L("Metric positions of class-change points (movement starts and re-entries after a general " +
          "pause excluded). QuarterPos is the 1-based quarter within the bar; \"off\" is between quarters:");
        L();
        var cps = ChangePoints(entries).ToList();
        L("| position | changes | share |");
        L("|---|---|---|");
        foreach (var g in cps.GroupBy(t => t.Pos)
                     .OrderBy(g => g.Key == "off" ? 99 : int.Parse(g.Key)))
            L($"| {g.Key} | {g.Count():N0} | {100.0 * g.Count() / cps.Count:0.0}% |");
        L();
        L("| beat class | changes | share |");
        L("|---|---|---|");
        foreach (var g in cps.GroupBy(t => t.Cls).OrderByDescending(g => g.Count()))
            L($"| {g.Key.Replace("-quarter", "")} | {g.Count():N0} | {100.0 * g.Count() / cps.Count:0.0}% |");
        L();

        // ---- M4
        L("## 5. M4 — per-voice figure restatement at distance one (actual surface)");
        L();
        L("A figure is the note group between rests (a rest is any nonzero gap); inside one group, " +
          "additionally fixed windows of 3–5 notes. A restatement is exact: same pitches with octave, " +
          "same durations, same internal onset spacing. Statements counts the identical figures in a " +
          "row, first included (A A = 2).");
        L();
        L("| kind | occurrences | statements 2 | 3 | 4 | 5+ |");
        L("|---|---|---|---|---|---|");
        foreach (var g in figures.GroupBy(f => f.Kind).OrderBy(g => g.Key))
            L($"| {g.Key} | {g.Count():N0} | {g.Count(f => f.Statements == 2):N0} " +
              $"| {g.Count(f => f.Statements == 3):N0} | {g.Count(f => f.Statements == 4):N0} " +
              $"| {g.Count(f => f.Statements >= 5):N0} |");
        L();
        L("By voice position (rest-group kind):");
        L();
        L("| position | occurrences |");
        L("|---|---|");
        foreach (var g in figures.Where(f => f.Kind == "rest-group").GroupBy(f => f.Position)
                     .OrderByDescending(g => g.Count()))
            L($"| {g.Key} | {g.Count():N0} |");
        L();
        L("Per mode: rest-group restatement occurrences per 1000 notes, per movement:");
        L();
        foreach (var line in ModeStats.Report("M4 rest-group rate per 1000 notes", ModeStats.Aggregate(obFigure), unit: "", scale: 1.0))
            L(line);
        L();

        // ---- M5
        L("## 6. M5 — exact polyphonic slice repetition (actual surface)");
        L();
        foreach (var (name, len) in new[] { ("breve", "one breve"), ("semibreve", "one semibreve") })
        {
            var rs = repeats.Where(r => r.WindowName == name).ToList();
            L($"Passages of {len} where ALL voices literally repeat the preceding {len} " +
              $"(same pitches, octaves, rhythms): **{rs.Count:N0}**.");
            if (rs.Count > 0)
            {
                L();
                foreach (var r in rs.Take(200))
                    L($"- {r.File}, measure {r.Measure} (tick {r.Tick})");
                if (rs.Count > 200) L($"- … and {rs.Count - 200:N0} more (see slice_repeats.csv)");
            }
            L();
        }

        // ---- root motion
        L("## 7. Root motion between skeleton entries, tagged by root basis");
        L();
        L("His order 2026-08-19. Every transition between adjacent skeleton entries (canonical " +
          "reduction, plain variant, event-counted, never across a general pause) carries the " +
          "ROOT-BASIS TAG of each endpoint, because root authority differs by construction: a " +
          "triad's root is a solid fact, a bare second's is close to noise. Tags: triad-or-larger, " +
          "fifth-dyad, fourth-dyad, third-or-sixth-dyad, second-or-seventh-dyad, tritone-dyad " +
          "(rootless in the Hindemith system), single-tone. STRONG-ROOTED = triad-or-larger, " +
          "fifth-dyad, fourth-dyad. Motion is the directed pitch-class interval between the roots; " +
          "\"up-5th\" is the same pitch-class motion as \"down-4th\". Full matrix: " +
          "`root_motion_transitions.csv`.");
        L();
        long totalTrans = rootMotions.Values.Sum();
        L("Transitions by endpoint tag pair (top 12 of the tag-pair table; share of all " +
          $"{totalTrans:N0} transitions):");
        L();
        L("| from | to | transitions | share |");
        L("|---|---|---|---|");
        foreach (var g in rootMotions.GroupBy(kv => (kv.Key.TagA, kv.Key.TagB))
                     .Select(g => (g.Key.TagA, g.Key.TagB, N: g.Sum(kv => kv.Value)))
                     .OrderByDescending(t => t.N).Take(12))
            L($"| {g.TagA} | {g.TagB} | {g.N:N0} | {100.0 * g.N / totalTrans:0.0}% |");
        L();
        long strongTotal = rootMotionsStrong.Values.Sum();
        L($"**The headline matrix — STRONG-ROOTED endpoints only** ({strongTotal:N0} transitions, " +
          $"{100.0 * strongTotal / totalTrans:0.0}% of all; the rest have at least one weak-rooted " +
          "or rootless endpoint and are reported, not pooled):");
        L();
        L("| motion | transitions | share |");
        L("|---|---|---|");
        foreach (var g in rootMotionsStrong.GroupBy(kv => kv.Key.Motion)
                     .Select(g => (Motion: g.Key, N: g.Sum(kv => kv.Value)))
                     .OrderByDescending(t => t.N))
            L($"| {g.Motion} | {g.N:N0} | {100.0 * g.N / strongTotal:0.0}% |");
        L();
        L("The same distribution with weak-rooted endpoints included (all transitions where both " +
          "endpoints have a root at all):");
        L();
        var allMotion = rootMotions.Where(kv => kv.Key.Motion != "no-root")
            .GroupBy(kv => kv.Key.Motion).Select(g => (Motion: g.Key, N: g.Sum(kv => kv.Value)))
            .OrderByDescending(t => t.N).ToList();
        long allMotionTotal = allMotion.Sum(t => t.N);
        L("| motion | transitions | share |");
        L("|---|---|---|");
        foreach (var g in allMotion)
            L($"| {g.Motion} | {g.N:N0} | {100.0 * g.N / allMotionTotal:0.0}% |");
        L();
        L("Per mode: 5th-class share (up-5th + down-5th) of strong-rooted transitions, per movement:");
        L();
        foreach (var line in ModeStats.Report("Root motion 5th-class share (strong-rooted)", ModeStats.Aggregate(obFifth)))
            L(line);
        L();

        // ---- the bound
        L("## 8. The bound — the commission-literal reduction beside the canonical");
        L();
        L("The commission's shape list applied literally (passing/neighbor only when metrically " +
          "weak, suspensions only on strong positions, no escape, no appoggiatura). Where these " +
          "numbers differ from sections 0–4 is where the added shapes' tissue lives.");
        L();
        int bRemoved = boundRemoved.Where(kv => !kv.Key.EndsWith("-substituted")).Sum(kv => kv.Value);
        int bSubst = boundRemoved.Where(kv => kv.Key.EndsWith("-substituted")).Sum(kv => kv.Value);
        L($"- Deleted: {bRemoved:N0} (" +
          string.Join(", ", boundRemoved.Where(kv => !kv.Key.EndsWith("-substituted"))
              .Select(kv => $"{kv.Key} {kv.Value:N0}")) + ").");
        L($"- Substituted: {bSubst:N0} (" +
          string.Join(", ", boundRemoved.Where(kv => kv.Key.EndsWith("-substituted"))
              .Select(kv => $"{kv.Key.Replace("-substituted", "")} {kv.Value:N0}")) + ").");
        L($"- Exceptions: {boundExceptionsByKind.Values.Sum():N0} (" +
          string.Join(", ", boundExceptionsByKind.OrderByDescending(kv => kv.Value)
              .Select(kv => $"{kv.Key} {kv.Value:N0}")) + ").");
        L($"- Entries: {boundEntries.Count:N0} plain; short-rule absorptions {boundAbsorbed:N0}.");
        L();
        L("M2 statements per entry, canonical vs bound (plain variant):");
        L();
        L("| statements | canonical | bound |");
        L("|---|---|---|");
        var cHist = entries.GroupBy(x => Math.Min(x.E.Statements, 10)).ToDictionary(g => g.Key, g => g.Count());
        var bHist = boundEntries.GroupBy(x => Math.Min(x.E.Statements, 10)).ToDictionary(g => g.Key, g => g.Count());
        for (int s = 1; s <= 10; s++)
            L($"| {(s == 10 ? "10+" : s.ToString())} | {cHist.GetValueOrDefault(s):N0} | {bHist.GetValueOrDefault(s):N0} |");
        L();
        L("M1 chain lengths, canonical vs bound (plain variant):");
        L();
        L("| length | canonical | bound |");
        L("|---|---|---|");
        var cLen = chains.Where(c => c.Variant == "plain").GroupBy(c => c.Length).ToDictionary(g => g.Key, g => g.Count());
        var bLen = boundChains.GroupBy(c => c.Length).ToDictionary(g => g.Key, g => g.Count());
        foreach (int len in cLen.Keys.Union(bLen.Keys).OrderBy(x => x))
            L($"| {len} | {cLen.GetValueOrDefault(len):N0} | {bLen.GetValueOrDefault(len):N0} |");
        L();

        string path = Path.Combine(CorpusPaths.ResultsDir, "SONORITY_SEQUENCE_ANALYSIS.md");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine($"  wrote SONORITY_SEQUENCE_ANALYSIS.md");
    }

    static string PairKey(string a, string b) =>
        string.CompareOrdinal(a, b) <= 0 ? a + "  <->  " + b : b + "  <->  " + a;

    /// <summary>How often the same class stands on both sides of a general pause (never a run).</summary>
    static int CountAcrossPause(List<(Movement Mov, Entry E)> entries)
    {
        int n = 0;
        for (int i = 1; i < entries.Count; i++)
            if (ReferenceEquals(entries[i].Mov, entries[i - 1].Mov)
                && entries[i].E.PauseBefore && entries[i].E.Label == entries[i - 1].E.Label)
                n++;
        return n;
    }
}
