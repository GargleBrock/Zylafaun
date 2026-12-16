using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// MASS MELODIC VELOCITY (mode "mass-velocity", 2026-09-03, his word: "yes,
// implement the next probe" — the comparison MOTET_VELOCITY.md named as its
// natural next probe).
//
// The IDENTICAL battery MotetVelocity runs over the motet MIDI set, run over
// the merged mass corpus (the 1,319 kern + curated-MIDI movements every other
// probe reads), through the same types and the same CollectRuns — no second
// definition of a run, a step, a sweep, a shape or an arrival exists. The
// motet side is re-run live in the same process, so both columns of every
// table come from the same code at the same commit.
//
// Two deliberate differences of reading, neither a definition change:
//   - Voice buckets come from the ISS-162 Position stamp (outer-top /
//     internal / outer-bottom), not from mean-pitch rank: the mass corpus
//     states its voice order and per-voice reports must use Position.
//   - The kern masses are in original mensural values at Tpq 192, so a
//     walking value of 1 quarter is the SEMIMINIM there, while the motet
//     transcriptions' quarter is whatever the transcriber chose. The
//     walking-value normalization is what makes the two comparable at all.
//
// Measure only. Nothing is wired anywhere; the report is material for his
// reading, per the C80 probe method, and no list here is a closed set.
// ─────────────────────────────────────────────────────────────────────────────
static class MassVelocity
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"mass corpus: {movs.Count} movements");
        var masses = movs.Select(Adapt).Where(m => m.Voices.Count > 0).ToList();
        var massRuns = new List<MotetVelocity.VelocityRun>();
        foreach (var m in masses)
            foreach (var v in m.Voices)
                MotetVelocity.CollectRuns(m, v, massRuns);

        List<MotetVelocity.Motet>? motets = null;
        List<MotetVelocity.VelocityRun>? motetRuns = null;
        if (Directory.Exists(MotetVelocity.MotetCorpusRoot))
        {
            motets = Directory.GetFiles(MotetVelocity.MotetCorpusRoot, "*.mid")
                .OrderBy(p => p).Select(MotetVelocity.Load).ToList();
            motetRuns = new List<MotetVelocity.VelocityRun>();
            foreach (var m in motets)
                foreach (var v in m.Voices)
                    MotetVelocity.CollectRuns(m, v, motetRuns);
            Console.WriteLine($"motet corpus: {motets.Count} core files (comparison columns)");
        }
        else
            Console.Error.WriteLine(
                $"motet corpus not found at {MotetVelocity.MotetCorpusRoot} — mass columns only");

        string md = Report(movs, masses, massRuns, motets, motetRuns);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "MASS_VELOCITY.md"), md);
        WriteCsv(massRuns);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    // ── adapting a corpus movement to the battery's voice shape ─────────────
    // Internal: PassedRuns loads the mass corpus through the same adapter.
    internal static MotetVelocity.Motet Adapt(Movement mov)
    {
        var voices = new List<MotetVelocity.MVoice>();
        for (int i = 0; i < mov.Voices.Count; i++)
        {
            var vp = mov.Voices[i];
            if (vp.Notes.Count == 0) continue;
            voices.Add(new MotetVelocity.MVoice
            {
                Name = vp.Name,
                Rank = i,
                Notes = vp.Notes
                    .Select(n => new MotetVelocity.MNote(n.OnTick, n.OffTick, n.Pitch))
                    .ToList(),
                Bucket = vp.Position switch
                {
                    "outer-top" => "top voice",
                    "outer-bottom" => "bottom voice",
                    _ => "inner voice",
                },
            });
        }
        var allDurs = voices.SelectMany(v => v.Notes).Select(n => n.Dur)
            .OrderBy(d => d).ToList();
        long walking = allDurs.Count == 0 ? 192 : allDurs[allDurs.Count / 2];
        return new MotetVelocity.Motet
        {
            File = mov.RelPath, DeclaredVoices = voices.Count, Voices = voices,
            WalkingValue = walking, OverlapPairs = 0,
            // the source's own grid (a whole note is 4 * Tpq ticks)
            TimeSigs = mov.TimeSigs
                .Select(ts => (ts.Tick, ts.Den > 0 ? ts.Num * 4L * 192 / ts.Den : 0L))
                .ToList(),
        };
    }

    // ── the side-by-side report ─────────────────────────────────────────────
    static string Report(List<Movement> movs,
        List<MotetVelocity.Motet> masses, List<MotetVelocity.VelocityRun> massRuns,
        List<MotetVelocity.Motet>? motets, List<MotetVelocity.VelocityRun>? motetRuns)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";
        bool cmp = motets is not null && motetRuns is not null;
        string Mo(Func<List<MotetVelocity.Motet>, List<MotetVelocity.VelocityRun>, string> f)
            => cmp ? f(motets!, motetRuns!) : "—";

        L("# Mass melodic velocity — the motet battery over the kern masses, side by side");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run mass-velocity`), " +
          "2026-09-03: the comparison MOTET_VELOCITY.md named as its natural next probe, run on " +
          "his word. Both columns of every table come from the identical code — the same run, " +
          "step, sweep, shape and arrival definitions in MotetVelocity.CollectRuns — executed " +
          "in one process over the two corpora. The mass corpus is the merged kern + curated-" +
          "MIDI set every other probe reads; the motet corpus is the analysis-only MIDI set " +
          "(midi_core only). Every 'short' judgment is self-normalized to the file's own " +
          "walking value (its median note duration), which is what makes the two encoding " +
          "conventions comparable at all.");
        L();

        // 1. census
        L("## 1. Census");
        L();
        int massNotes = masses.Sum(m => m.Voices.Sum(v => v.Notes.Count));
        L($"- Masses: {movs.Select(m => m.Mass).Distinct().Count()} works, " +
          $"{masses.Count:N0} movements; voices: {masses.Sum(m => m.Voices.Count):N0}; " +
          $"notes: {massNotes:N0}.");
        if (cmp)
            L($"- Motets (comparison side): {motets!.Count} files; " +
              $"voices: {motets.Sum(m => m.Voices.Count)}; " +
              $"notes: {motets.Sum(m => m.Voices.Sum(v => v.Notes.Count)):N0}.");
        L();
        L("Walking values (each file's median note duration, in quarters at the house Tpq — " +
          "in the kern masses' original values 1 quarter is the semiminim):");
        L();
        L("| walking value | mass movements | motet files |");
        L("|---|---|---|");
        var wKeys = masses.Select(m => m.WalkingValue)
            .Concat(cmp ? motets!.Select(m => m.WalkingValue) : Enumerable.Empty<long>())
            .Distinct().OrderBy(w => w);
        foreach (long w in wKeys)
            L($"| {w / 192.0:0.##} | {masses.Count(m => m.WalkingValue == w):N0} | " +
              $"{(cmp ? motets!.Count(m => m.WalkingValue == w).ToString() : "—")} |");
        L();

        // 2. how much of the music is short
        L("## 2. How much of the music moves fast");
        L();
        (double NsOfN, double TsOfT, double InRuns) ShortShares(
            List<MotetVelocity.Motet> corpus, List<MotetVelocity.VelocityRun> runs,
            Func<MotetVelocity.Motet, bool>? pick = null)
        {
            long n = 0, ns = 0, t = 0, ts = 0, inRuns = 0;
            foreach (var m in corpus)
            {
                if (pick is not null && !pick(m)) continue;
                long shortMax = m.WalkingValue / 2;
                foreach (var v in m.Voices)
                    foreach (var note in v.Notes)
                    {
                        n++; t += note.Dur;
                        if (note.Dur <= shortMax) { ns++; ts += note.Dur; }
                    }
            }
            foreach (var r in runs)
                if (pick is null || pick(r.Mov)) inRuns += r.Length;
            return (ns / (double)Math.Max(1, n), ts / (double)Math.Max(1, t),
                    inRuns / (double)Math.Max(1, ns));
        }
        var sMass = ShortShares(masses, massRuns);
        L("| | short notes (of notes) | short time (of sounding time) | short notes inside runs |");
        L("|---|---|---|---|");
        L($"| masses | {sMass.NsOfN:P1} | {sMass.TsOfT:P1} | {sMass.InRuns:P1} |");
        if (cmp)
        {
            var sMot = ShortShares(motets!, motetRuns!);
            L($"| motets | {sMot.NsOfN:P1} | {sMot.TsOfT:P1} | {sMot.InRuns:P1} |");
        }
        L();
        L("By voice count (mass movements against motet files):");
        L();
        L("| voices | mass movements | mass short notes | motet files | motet short notes |");
        L("|---|---|---|---|---|");
        var vcKeys = masses.Select(m => m.DeclaredVoices)
            .Concat(cmp ? motets!.Select(m => m.DeclaredVoices) : Enumerable.Empty<int>())
            .Distinct().OrderBy(v => v);
        foreach (int vc in vcKeys)
        {
            var aM = ShortShares(masses, massRuns, m => m.DeclaredVoices == vc);
            int nM = masses.Count(m => m.DeclaredVoices == vc);
            int nT = cmp ? motets!.Count(m => m.DeclaredVoices == vc) : 0;
            string motCol = nT > 0
                ? ShortShares(motets!, motetRuns!, m => m.DeclaredVoices == vc).NsOfN.ToString("P1")
                : "—";
            L($"| {vc} | {(nM > 0 ? nM.ToString("N0") : "—")} | " +
              $"{(nM > 0 ? aM.NsOfN.ToString("P1") : "—")} | " +
              $"{(nT > 0 ? nT.ToString() : "—")} | {motCol} |");
        }
        L();

        // 3. the runs
        L("## 3. The velocity passages");
        L();
        double Semibreves(List<MotetVelocity.Motet> corpus) =>
            corpus.Sum(m => m.Voices.Sum(v => v.Notes.Sum(n => (double)n.Dur))) / (4.0 * 192.0);
        L($"- Mass runs (three or more chained short notes in one voice): **{massRuns.Count:N0}** " +
          $"— {massRuns.Count / Semibreves(masses) * 100:0.0} per 100 semibreves of sounding " +
          $"voice-time; mean length {massRuns.Average(r => (double)r.Length):0.00} notes.");
        if (cmp)
            L($"- Motet runs: {motetRuns!.Count:N0} — " +
              $"{motetRuns.Count / Semibreves(motets!) * 100:0.0} per 100 semibreves; " +
              $"mean length {motetRuns.Average(r => (double)r.Length):0.00} notes.");
        int NotesOf(List<MotetVelocity.Motet> corpus) =>
            corpus.Sum(m => m.Voices.Sum(v => v.Notes.Count));
        L($"- Per NOTE — the comparison the walking-value conventions cannot distort " +
          $"(the mass semibreve holds two walking notes, the typical motet semibreve " +
          $"four, so per-semibreve rates are not comparable across the corpora): masses " +
          $"{100.0 * massRuns.Count / NotesOf(masses):0.00} runs begun per 100 notes" +
          (cmp ? $", motets {100.0 * motetRuns!.Count / NotesOf(motets!):0.00}" : "") + ".");
        L();
        L("| run length (notes) | mass share | motet share |");
        L("|---|---|---|");
        for (int len = 3; len <= 10; len++)
        {
            int lk = len;
            L($"| {(lk == 10 ? "10 or more" : lk.ToString())} | " +
              $"{Pct(massRuns.Count(r => Math.Min(r.Length, 10) == lk), massRuns.Count)} | " +
              Mo((_, rs) => Pct(rs.Count(r => Math.Min(r.Length, 10) == lk), rs.Count)) + " |");
        }
        L();

        // 4. smoothness, direction, and its changes
        L("## 4. Smoothness, direction, and its changes");
        L();
        L("| | entirely stepwise | exactly one leap | steps among intra-run intervals |");
        L("|---|---|---|---|");
        string SmoothRow(List<MotetVelocity.VelocityRun> rs)
        {
            long st = rs.Sum(r => (long)r.Steps), lp = rs.Sum(r => (long)r.Leaps);
            return $"{Pct(rs.Count(r => r.Leaps == 0), rs.Count)} | " +
                   $"{Pct(rs.Count(r => r.Leaps == 1), rs.Count)} | {Pct(st, st + lp)}";
        }
        L($"| masses | {SmoothRow(massRuns)} |");
        if (cmp) L($"| motets | {SmoothRow(motetRuns!)} |");
        L();
        L("| shape | mass share | mass mean length | motet share | motet mean length |");
        L("|---|---|---|---|---|");
        foreach (string shape in new[]
                 { "descent", "ascent", "bowl", "arch", "double bend", "winding", "level" })
        {
            var gM = massRuns.Where(r => r.Shape == shape).ToList();
            string mot = "— | —";
            if (cmp)
            {
                var gT = motetRuns!.Where(r => r.Shape == shape).ToList();
                mot = $"{Pct(gT.Count, motetRuns!.Count)} | " +
                      $"{(gT.Count > 0 ? gT.Average(r => (double)r.Length).ToString("0.0") : "—")}";
            }
            L($"| {shape} | {Pct(gM.Count, massRuns.Count)} | " +
              $"{(gM.Count > 0 ? gM.Average(r => (double)r.Length).ToString("0.0") : "—")} | {mot} |");
        }
        L();
        L("| longest sweep inside the run (notes) | mass share | motet share |");
        L("|---|---|---|");
        for (int sw = 1; sw <= 8; sw++)
        {
            int sk = sw;
            L($"| {(sk == 8 ? "8 or more" : sk.ToString())} | " +
              $"{Pct(massRuns.Count(r => Math.Min(r.MaxSweep, 8) == sk), massRuns.Count)} | " +
              Mo((_, rs) => Pct(rs.Count(r => Math.Min(r.MaxSweep, 8) == sk), rs.Count)) + " |");
        }
        L();

        // 5. the arrival
        L("## 5. Where the runs land");
        L();
        L("| | joined arrival | arrival by step | arrival by third | median arrival duration |");
        L("|---|---|---|---|---|");
        string ArrRow(List<MotetVelocity.VelocityRun> rs)
        {
            var arr = rs.Where(r => r.ArrivalInterval is not null).ToList();
            var ratios = arr.Where(r => r.ArrivalDurRatio is not null)
                .Select(r => r.ArrivalDurRatio!.Value).OrderBy(x => x).ToList();
            return $"{Pct(arr.Count, rs.Count)} | " +
                   $"{Pct(arr.Count(r => Math.Abs(r.ArrivalInterval!.Value) <= 2), arr.Count)} | " +
                   $"{Pct(arr.Count(r => Math.Abs(r.ArrivalInterval!.Value) is 3 or 4), arr.Count)} | " +
                   $"{(ratios.Count > 0 ? ratios[ratios.Count / 2].ToString("0.0") + "x" : "—")}";
        }
        L($"| masses | {ArrRow(massRuns)} |");
        if (cmp) L($"| motets | {ArrRow(motetRuns!)} |");
        L();

        // 6. where the runs sit
        L("## 6. Where the runs sit");
        L();
        L("| | opening third of the segment | middle third | closing third |");
        L("|---|---|---|---|");
        string ThirdsRow(List<MotetVelocity.VelocityRun> rs) => string.Join(" | ",
            new[] { 0, 1, 2 }.Select(t => Pct(rs.Count(r => r.SegmentThird == t), rs.Count)));
        L($"| mass runs | {ThirdsRow(massRuns)} |");
        if (cmp) L($"| motet runs | {ThirdsRow(motetRuns!)} |");
        L();
        L("| voice | mass runs per 100 semibreves | motet runs per 100 semibreves |");
        L("|---|---|---|");
        foreach (string bucket in new[] { "top voice", "inner voice", "bottom voice" })
        {
            string Rate(List<MotetVelocity.Motet> corpus, List<MotetVelocity.VelocityRun> rs)
            {
                double vt = corpus.Sum(m => m.Voices.Where(v => v.Bucket == bucket)
                    .Sum(v => v.Notes.Sum(n => (double)n.Dur))) / (4.0 * 192.0);
                int c = rs.Count(r => r.Voice.Bucket == bucket);
                return vt > 0 ? (c / vt * 100).ToString("0.0") : "—";
            }
            L($"| {bucket} | {Rate(masses, massRuns)} | " +
              (cmp ? Rate(motets!, motetRuns!) : "—") + " |");
        }
        L();

        // 7. metric placement — masses only (the C85 docket's 2d, on his word
        // 2026-09-04). The kern grid is the source's own; motet bar lines are
        // the transcribers' and are never read.
        L("## 7. Metric placement — masses only (his 2d order)");
        L();
        var placed = massRuns
            .Select(r => (Run: r,
                Start: r.Mov.BarPositionOf(r.Voice.Notes[r.Start].On),
                Arrival: r.ArrivalInterval is not null
                    ? r.Mov.BarPositionOf(r.Voice.Notes[r.Start + r.Length].On) : null))
            .Where(x => x.Start is not null).ToList();
        var byBar = placed.GroupBy(x => x.Start!.Value.BarTicks)
            .OrderByDescending(g => g.Count()).ToList();
        L("Bar lengths in force at run starts (the kern sources' own signatures): " +
          string.Join(", ", byBar.Select(g =>
              $"{g.Key / 192.0:0.#}-quarter bars {Pct(g.Count(), placed.Count)}")) + ".");
        L();
        var dom = byBar.First();
        int q = (int)(dom.Key / 192);
        L($"Within the dominant {q}-quarter bar (in the original values the minim falls on " +
          "quarters 0, 2, 4, 6 — the tactus grid), position of the run's FIRST note and of " +
          "its ARRIVAL note:");
        L();
        L("| quarter of the bar | " + string.Join(" | ", Enumerable.Range(0, q)) + " | off-grid |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", q + 1)));
        string PosRow(IEnumerable<long> offsets)
        {
            var xs = offsets.ToList();
            var cells = new List<string>();
            for (int i = 0; i < q; i++)
            {
                int ii = i;
                cells.Add(Pct(xs.Count(o => o == ii * 192L), xs.Count));
            }
            cells.Add(Pct(xs.Count(o => o % 192 != 0), xs.Count));
            return string.Join(" | ", cells);
        }
        L("| run starts | " + PosRow(dom.Select(x => x.Start!.Value.Offset)) + " |");
        var domArr = dom.Where(x => x.Arrival is not null && x.Arrival!.Value.BarTicks == dom.Key)
            .Select(x => x.Arrival!.Value.Offset).ToList();
        L("| arrivals | " + PosRow(domArr) + " |");
        L();
        long minim = 2 * 192;
        L($"- Run starts on a MINIM position (the tactus): " +
          $"{Pct(dom.Count(x => x.Start!.Value.Offset % minim == 0), dom.Count())}; " +
          $"arrivals on a minim position: {Pct(domArr.Count(o => o % minim == 0), domArr.Count)}.");
        L();

        L("## Limitations");
        L("- The kern masses are in original mensural values and the motets are modern " +
          "MuseScore-derived transcriptions; the per-file walking-value normalization is " +
          "the whole bridge between them, and any motet file transcribed at an unusual " +
          "reduction contributes on its own convention.");
        L("- Mass voice buckets use the ISS-162 Position stamp; motet buckets use mean-pitch " +
          "rank (the PDMX files state no voice order). Where voices cross heavily the two " +
          "readings of 'inner' can differ.");
        L("- The run threshold (three notes), the short threshold (half the walking value), " +
          "the gap tolerance and the segment-break rest (one walking value) are stated knobs, " +
          "identical on both sides; every one is his to move.");
        L("- Metric placement (§7) is measured in the MASSES ONLY, against the kern " +
          "sources' own signatures; the motets' bar lines are the transcribers' and are " +
          "never read. §7 reports raw positions on the grid and the minim-position " +
          "aggregate; it names no position strong or weak.");
        L("- The motet folder was relocated to GatheredSourceMaterial on 2026-09-03: under " +
          "Corpus/ every registered reader swept its 70 .mid files into the merged mass " +
          "corpus. All committed probe results predate the placement and are clean.");
        return sb.ToString();
    }

    static void WriteCsv(List<MotetVelocity.VelocityRun> runs)
    {
        using var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "mass_velocity_runs.csv"));
        w.WriteLine("File,Voices,VoiceBucket,VoiceName,StartQuarters,LengthNotes,Steps,Leaps," +
                    "DirChanges,MaxSweep,Shape,ArrivalInterval,ArrivalDurRatio,SegmentThird");
        foreach (var r in runs)
            w.WriteLine($"\"{r.Mov.File}\",{r.Mov.DeclaredVoices},{r.Voice.Bucket}," +
                        $"\"{r.Voice.Name}\",{r.Voice.Notes[r.Start].On / 192.0:0.##},{r.Length}," +
                        $"{r.Steps},{r.Leaps},{r.DirChanges},{r.MaxSweep},{r.Shape}," +
                        $"{r.ArrivalInterval},{r.ArrivalDurRatio:0.###},{r.SegmentThird}");
    }
}
