using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// MOTET MELODIC VELOCITY (mode "motet-velocity", 2026-09-03, his commission:
// "Melody. Particularly passages of higher velocity, which is to say, a series
// of notes of shorter duration and with smooth contours").
//
// VELOCITY here is HIS sense — melodic speed, notes per unit of time — never
// the MIDI velocity byte, which the corpus's own README rules stylistically
// irrelevant and which this probe never reads.
//
// The corpus: the analysis-only Palestrina motet MIDI set (PDMX v9,
// rights-filtered, 64 core files in midi_core; the variants_review folder is
// deliberately NOT read, per its README — variants must not inflate
// aggregates). The files are modern MuseScore-derived transcriptions: note
// values may sit at different reduction conventions per transcriber, so every
// "short" judgment is SELF-NORMALIZED to the file's own walking value rather
// than to an absolute duration, and the per-file walking values are reported
// so the convention spread is visible.
//
// DEFINITIONS, STATED BEFORE THE RUN (each a knob, none corpus-derived yet):
//   - WALKING VALUE (per file): the median note duration over all its voices.
//   - SHORT note: duration <= half the file's walking value.
//   - RUN (a velocity passage): within ONE voice, a maximal chain of at least
//     three consecutive SHORT notes, each beginning where the previous ended
//     (gap tolerance Tpq/8 for transcription slop). The first longer note at
//     the run's end is its ARRIVAL, reported separately.
//   - STEP: successive interval of one or two semitones. A run's SMOOTHNESS
//     class: all-step / one-leap / multi-leap.
//   - SWEEP: a maximal unidirectional stretch inside a run, in notes.
//   - SHAPE: ascent / descent / arch (up then down) / bowl (down then up) /
//     winding (three or more direction changes).
//   - SEGMENT: a voice's rest-bounded stretch (a rest of at least one walking
//     value breaks it); a run's position is the third of its segment its
//     start falls in.
//
// Measure only. Nothing is wired anywhere; the report is material for his
// reading, per the C80 probe method, and no list here is a closed set.
// ─────────────────────────────────────────────────────────────────────────────
static class MotetVelocity
{
    // Internal, not private: MassVelocity runs the IDENTICAL battery over the kern
    // masses through these same types and CollectRuns, so the motet-vs-mass
    // comparison can never drift onto two definitions.
    internal const long GapTolerance = 192 / 8; // ticks at the house Tpq of 192

    // The analysis-only motet set lives in the palestrina tree, under
    // GatheredSourceMaterial — NOT under Corpus, whose whole subtree every
    // registered corpus reader sweeps (relocated 2026-09-03 for exactly that
    // reason). Untracked there per the licensing arrangement.
    internal const string MotetCorpusRoot =
        @"E:\ZylaphonX\Branches\Zylafaun-palestrina\Tools\PalestrinaCorpus\GatheredSourceMaterial\Palestrina_Motet_MIDI\midi_core";

    internal sealed record MNote(long On, long Off, int Pitch)
    { public long Dur => Off - On; }

    internal sealed class MVoice
    {
        public required string Name;
        public required int Rank;               // 0 = highest mean pitch
        public required List<MNote> Notes;      // by onset
        public string Bucket = "";              // "top voice" / "inner voice" / "bottom voice"
    }

    internal sealed class Motet
    {
        public required string File;
        public required int DeclaredVoices;     // from the __Nvv filename suffix
        public required List<MVoice> Voices;
        public required long WalkingValue;      // median note duration, ticks at Tpq 192
        public int OverlapPairs;                // same-voice simultaneities (transcription artifacts)

        // The source's own time signatures as (start tick, bar length in
        // ticks), for the C85-docket metric-placement measurement. Filled by
        // the MASS adapter only — the kern grid is the source's; the motet
        // transcriptions' bar lines are the transcribers' and stay unread.
        public IReadOnlyList<(long Tick, long BarTicks)>? TimeSigs;

        /// <summary>Offset of a tick within its bar, and that bar's length —
        /// under the signature in force at the tick. Null when this corpus
        /// carries no trustworthy grid.</summary>
        public (long Offset, long BarTicks)? BarPositionOf(long tick)
        {
            if (TimeSigs is null || TimeSigs.Count == 0) return null;
            var sig = TimeSigs[0];
            foreach (var ts in TimeSigs)
                if (ts.Tick <= tick) sig = ts; else break;
            if (sig.BarTicks <= 0) return null;
            long off = (tick - sig.Tick) % sig.BarTicks;
            if (off < 0) off += sig.BarTicks;
            return (off, sig.BarTicks);
        }
    }

    internal sealed record VelocityRun(Motet Mov, MVoice Voice, int Start, int Length,
        int Steps, int Leaps, int DirChanges, int MaxSweep, string Shape,
        int? ArrivalInterval, double? ArrivalDurRatio, int SegmentThird);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = args.Length > 0
            ? args[0]
            : MotetCorpusRoot;
        if (!Directory.Exists(root))
        { Console.Error.WriteLine($"motet corpus folder not found: {root}"); return; }

        Directory.CreateDirectory(CorpusPaths.ResultsDir);
        var motets = new List<Motet>();
        foreach (string path in Directory.GetFiles(root, "*.mid").OrderBy(p => p))
            motets.Add(Load(path));
        Console.WriteLine($"motets: {motets.Count} core files");

        var runs = new List<VelocityRun>();
        foreach (var m in motets)
            foreach (var v in m.Voices)
                CollectRuns(m, v, runs);

        string md = Report(motets, runs);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "MOTET_VELOCITY.md"), md);
        WriteCsv(runs);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    // ── loading: the shared parser, rescaled to the house Tpq, ranked by register ──
    internal static Motet Load(string path)
    {
        var pm = ParsedMidi.Parse(path);
        double scale = 192.0 / Math.Max(1, pm.Division);
        string name = Path.GetFileNameWithoutExtension(path);
        int declared = 0;
        int vv = name.LastIndexOf("__", StringComparison.Ordinal);
        if (vv >= 0 && name.EndsWith("vv", StringComparison.Ordinal))
            int.TryParse(name[(vv + 2)..^2], out declared);

        var voices = new List<MVoice>();
        int overlaps = 0;
        foreach (var tr in pm.Tracks)
        {
            if (tr.Notes.Count == 0) continue;
            var notes = tr.Notes
                .Select(n => new MNote((long)Math.Round(n.OnTick * scale),
                                       (long)Math.Round(n.OffTick * scale), n.Pitch))
                .OrderBy(n => n.On).ThenByDescending(n => n.Pitch)
                .ToList();
            // Same-voice simultaneities are transcription artifacts for a monophonic
            // part; keep the higher note of an overlapping pair and count the event.
            var clean = new List<MNote>();
            foreach (var n in notes)
            {
                if (clean.Count > 0 && n.On < clean[^1].Off)
                { overlaps++; continue; }
                clean.Add(n);
            }
            voices.Add(new MVoice { Name = tr.Name, Rank = 0, Notes = clean });
        }
        // Rank by mean pitch, highest first — the PDMX files do not follow the mass
        // corpus's channel scheme, so register is the honest ordering.
        foreach (var (v, i) in voices
                     .OrderByDescending(v => v.Notes.Average(n => (double)n.Pitch))
                     .Select((v, i) => (v, i)))
            v.Rank = i;
        voices.Sort((a, b) => a.Rank.CompareTo(b.Rank));
        foreach (var v in voices)
            v.Bucket = v.Rank == 0 ? "top voice"
                     : v.Rank == voices.Count - 1 ? "bottom voice" : "inner voice";

        var allDurs = voices.SelectMany(v => v.Notes).Select(n => n.Dur).OrderBy(d => d).ToList();
        long walking = allDurs.Count == 0 ? 192
            : allDurs[allDurs.Count / 2];

        return new Motet
        {
            File = name, DeclaredVoices = declared, Voices = voices,
            WalkingValue = walking, OverlapPairs = overlaps,
        };
    }

    // ── the runs ────────────────────────────────────────────────────────────
    internal static void CollectRuns(Motet m, MVoice v, List<VelocityRun> outRuns)
    {
        long shortMax = m.WalkingValue / 2;
        var notes = v.Notes;

        // Segment boundaries: a rest of at least one walking value.
        var segStart = new int[notes.Count];
        var segEnd = new int[notes.Count];
        int s0 = 0;
        for (int i = 0; i < notes.Count; i++)
        {
            if (i > 0 && notes[i].On - notes[i - 1].Off >= m.WalkingValue)
            {
                for (int k = s0; k < i; k++) segEnd[k] = i - 1;
                s0 = i;
            }
            segStart[i] = s0;
        }
        for (int k = s0; k < notes.Count; k++) segEnd[k] = notes.Count - 1;

        int i0 = 0;
        while (i0 < notes.Count)
        {
            if (notes[i0].Dur > shortMax) { i0++; continue; }
            int j = i0;
            while (j + 1 < notes.Count
                   && notes[j + 1].Dur <= shortMax
                   && notes[j + 1].On - notes[j].Off <= GapTolerance) j++;
            int len = j - i0 + 1;
            if (len >= 3)
            {
                int steps = 0, leaps = 0, dirChanges = 0, maxSweep = 1, sweep = 1;
                int prevSign = 0;
                for (int k = i0 + 1; k <= j; k++)
                {
                    int iv = notes[k].Pitch - notes[k - 1].Pitch;
                    if (Math.Abs(iv) <= 2) steps++; else leaps++;
                    int sign = Math.Sign(iv);
                    if (sign != 0)
                    {
                        if (prevSign != 0 && sign != prevSign) { dirChanges++; sweep = 1; }
                        else sweep++;
                        if (sweep > maxSweep) maxSweep = sweep;
                        prevSign = sign;
                    }
                }
                string shape = dirChanges switch
                {
                    0 when prevSign > 0 => "ascent",
                    0 when prevSign < 0 => "descent",
                    0 => "level",
                    1 when FirstSign(notes, i0, j) > 0 => "arch",
                    1 => "bowl",
                    2 => "double bend",
                    _ => "winding",
                };
                int? arrIv = null; double? arrRatio = null;
                if (j + 1 < notes.Count && notes[j + 1].On - notes[j].Off <= GapTolerance)
                {
                    arrIv = notes[j + 1].Pitch - notes[j].Pitch;
                    double meanShort = Enumerable.Range(i0, len).Average(k => (double)notes[k].Dur);
                    arrRatio = meanShort > 0 ? notes[j + 1].Dur / meanShort : null;
                }
                int segLen = segEnd[i0] - segStart[i0] + 1;
                int third = segLen <= 1 ? 0
                    : Math.Min(2, 3 * (i0 - segStart[i0]) / segLen);
                outRuns.Add(new VelocityRun(m, v, i0, len, steps, leaps, dirChanges, maxSweep,
                    shape, arrIv, arrRatio, third));
            }
            i0 = j + 1;
        }
    }

    static int FirstSign(List<MNote> notes, int i0, int j)
    {
        for (int k = i0 + 1; k <= j; k++)
        {
            int s = Math.Sign(notes[k].Pitch - notes[k - 1].Pitch);
            if (s != 0) return s;
        }
        return 0;
    }

    // ── the report ──────────────────────────────────────────────────────────
    static string Report(List<Motet> motets, List<VelocityRun> runs)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";

        L("# Motet melodic velocity — runs of short notes and their contours");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run motet-velocity`), " +
          "2026-09-03, at his commission: \"Melody. Particularly passages of higher velocity, " +
          "which is to say, a series of notes of shorter duration and with smooth contours.\" " +
          "VELOCITY is his sense — melodic speed — never the MIDI velocity byte, which is " +
          "never read. Corpus: the analysis-only Palestrina motet MIDI set, midi_core only " +
          "(the variants_review folder is excluded per its own README). These are modern " +
          "transcriptions: every 'short' judgment is self-normalized to the file's own " +
          "walking value (its median note duration), and the walking-value spread is " +
          "reported below. Definitions and knobs are in the source header, stated before " +
          "the run.");
        L();

        // 1. census
        int allNotes = motets.Sum(m => m.Voices.Sum(v => v.Notes.Count));
        L("## 1. Census, and the transcription-convention check");
        L();
        L($"- Motets: {motets.Count}; voices: {motets.Sum(m => m.Voices.Count)}; " +
          $"notes: {allNotes:N0}.");
        int mismatched = motets.Count(m => m.DeclaredVoices > 0 && m.Voices.Count != m.DeclaredVoices);
        L($"- Note-bearing tracks against the filename's declared voice count: " +
          $"{motets.Count - mismatched} agree, {mismatched} disagree" +
          (mismatched > 0
            ? " — " + string.Join(", ", motets
                .Where(m => m.DeclaredVoices > 0 && m.Voices.Count != m.DeclaredVoices)
                .Select(m => $"{m.File} ({m.Voices.Count} against {m.DeclaredVoices}vv)")) + "."
            : "."));
        long artifacts = motets.Sum(m => (long)m.OverlapPairs);
        L($"- Same-voice overlapping notes (transcription artifacts, higher note kept): " +
          $"{artifacts:N0} ({Pct(artifacts, allNotes)} of notes).");
        L();
        L("Walking values (each file's median note duration, in quarters at the house Tpq):");
        L();
        L("| walking value | files |");
        L("|---|---|");
        foreach (var g in motets.GroupBy(m => m.WalkingValue).OrderBy(g => g.Key))
            L($"| {g.Key / 192.0:0.##} | {g.Count()} |");
        L();

        // 2. how much of the music is short
        L("## 2. How much of the music moves fast");
        L();
        var perVc = motets.GroupBy(m => m.DeclaredVoices).OrderBy(g => g.Key);
        L("| voices | motets | short notes (of notes) | short time (of sounding time) | short notes inside runs |");
        L("|---|---|---|---|---|");
        foreach (var g in perVc)
        {
            long n = 0, ns = 0; long t = 0, ts = 0; long inRuns = 0;
            foreach (var m in g)
            {
                long shortMax = m.WalkingValue / 2;
                foreach (var v in m.Voices)
                    foreach (var note in v.Notes)
                    {
                        n++; t += note.Dur;
                        if (note.Dur <= shortMax) { ns++; ts += note.Dur; }
                    }
            }
            foreach (var r in runs.Where(r => r.Mov.DeclaredVoices == g.Key)) inRuns += r.Length;
            L($"| {g.Key} | {g.Count()} | {Pct(ns, n)} | {Pct(ts, t)} | {Pct(inRuns, ns)} |");
        }
        L();

        // 3. the runs themselves
        L("## 3. The velocity passages");
        L();
        double semibreves = motets.Sum(m => m.Voices.Sum(v =>
            v.Notes.Sum(n => (double)n.Dur))) / (4.0 * 192.0);
        L($"- Runs (three or more chained short notes in one voice): **{runs.Count:N0}** " +
          $"— {runs.Count / semibreves * 100:0.0} per 100 semibreves of sounding voice-time.");
        L($"- Mean length {runs.Average(r => (double)r.Length):0.00} notes; the distribution:");
        L();
        L("| run length (notes) | runs | share |");
        L("|---|---|---|");
        foreach (var g in runs.GroupBy(r => Math.Min(r.Length, 10)).OrderBy(g => g.Key))
            L($"| {(g.Key == 10 ? "10 or more" : g.Key.ToString())} | {g.Count():N0} | {Pct(g.Count(), runs.Count)} |");
        L();

        // 4. smoothness
        L("## 4. How smooth the runs are");
        L();
        int allStep = runs.Count(r => r.Leaps == 0);
        int oneLeap = runs.Count(r => r.Leaps == 1);
        L($"- Entirely stepwise: **{Pct(allStep, runs.Count)}**; exactly one leap: " +
          $"{Pct(oneLeap, runs.Count)}; more: {Pct(runs.Count - allStep - oneLeap, runs.Count)}.");
        long stepIv = runs.Sum(r => (long)r.Steps); long leapIv = runs.Sum(r => (long)r.Leaps);
        L($"- Of every interval inside a run, steps are {Pct(stepIv, stepIv + leapIv)}.");
        L();
        L("| shape | runs | share | mean length |");
        L("|---|---|---|---|");
        foreach (var g in runs.GroupBy(r => r.Shape).OrderByDescending(g => g.Count()))
            L($"| {g.Key} | {g.Count():N0} | {Pct(g.Count(), runs.Count)} | {g.Average(r => (double)r.Length):0.0} |");
        L();
        L("| longest sweep inside the run (notes) | runs |");
        L("|---|---|");
        foreach (var g in runs.GroupBy(r => Math.Min(r.MaxSweep, 8)).OrderBy(g => g.Key))
            L($"| {(g.Key == 8 ? "8 or more" : g.Key.ToString())} | {g.Count():N0} |");
        L();

        // 5. the arrival
        L("## 5. Where the runs land");
        L();
        var arr = runs.Where(r => r.ArrivalInterval is not null).ToList();
        L($"- Runs with a directly-joined arrival note: {Pct(arr.Count, runs.Count)}.");
        L($"- The arrival is reached by STEP in {Pct(arr.Count(r => Math.Abs(r.ArrivalInterval!.Value) <= 2), arr.Count)} " +
          $"of those; by third {Pct(arr.Count(r => Math.Abs(r.ArrivalInterval!.Value) is 3 or 4), arr.Count)}; " +
          $"larger {Pct(arr.Count(r => Math.Abs(r.ArrivalInterval!.Value) > 4), arr.Count)}.");
        var ratios = arr.Where(r => r.ArrivalDurRatio is not null)
            .Select(r => r.ArrivalDurRatio!.Value).OrderBy(x => x).ToList();
        if (ratios.Count > 0)
            L($"- The arrival note's duration against the run's mean short duration: median " +
              $"{ratios[ratios.Count / 2]:0.0}x (p90 {ratios[(int)(ratios.Count * 0.9)]:0.0}x) — " +
              "the run discharges into a longer tone.");
        L();

        // 6. where they sit
        L("## 6. Where the runs sit");
        L();
        L("| | opening third of the segment | middle third | closing third |");
        L("|---|---|---|---|");
        L("| share of runs | " + string.Join(" | ",
            new[] { 0, 1, 2 }.Select(t => Pct(runs.Count(r => r.SegmentThird == t), runs.Count))) + " |");
        L();
        L("| voice (by register) | runs | per 100 semibreves of that voice |");
        L("|---|---|---|");
        foreach (var g in runs.GroupBy(r => r.Voice.Bucket).OrderBy(g => g.Key))
        {
            double vt = motets.Sum(m => m.Voices
                .Where(v => v.Bucket == g.Key)
                .Sum(v => v.Notes.Sum(n => (double)n.Dur))) / (4.0 * 192.0);
            L($"| {g.Key} | {g.Count():N0} | {(vt > 0 ? (g.Count() / vt * 100).ToString("0.0") : "—")} |");
        }
        L();

        L("## Limitations");
        L("- Modern transcriptions (the corpus README's own cautions): editorial " +
          "accidentals, duration normalization and arrangement choices can contaminate " +
          "rules; a pattern counts as Palestrinian only where it recurs across " +
          "independent works.");
        L("- The walking value is a per-file median, so a file transcribed at a doubled " +
          "or halved reduction still classifies its own notes correctly, but ABSOLUTE " +
          "speeds are not comparable across files and are not reported.");
        L("- The run threshold (three notes), the short threshold (half the walking " +
          "value), the gap tolerance and the segment-break rest (one walking value) are " +
          "stated knobs, not measured facts; every one is his to move.");
        L("- Same-voice overlaps are resolved by keeping the higher note; the artifact " +
          "rate is in §1.");
        L("- Metric placement of runs is NOT measured: bar lines in these transcriptions " +
          "are the transcribers', and the reduction conventions differ, so a strong/weak " +
          "reading would measure the encodings, not the practice.");
        L("- The mass-corpus comparison lives in MASS_VELOCITY.md (`dotnet run " +
          "mass-velocity`): the identical battery over the kern masses, with these motet " +
          "numbers beside the mass numbers.");
        return sb.ToString();
    }

    static void WriteCsv(List<VelocityRun> runs)
    {
        using var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "motet_velocity_runs.csv"));
        w.WriteLine("File,Voices,VoiceRank,VoiceName,StartQuarters,LengthNotes,Steps,Leaps," +
                    "DirChanges,MaxSweep,Shape,ArrivalInterval,ArrivalDurRatio,SegmentThird");
        foreach (var r in runs)
            w.WriteLine($"\"{r.Mov.File}\",{r.Mov.DeclaredVoices},{r.Voice.Rank}," +
                        $"\"{r.Voice.Name}\",{r.Voice.Notes[r.Start].On / 192.0:0.##},{r.Length}," +
                        $"{r.Steps},{r.Leaps},{r.DirChanges},{r.MaxSweep},{r.Shape}," +
                        $"{r.ArrivalInterval},{r.ArrivalDurRatio:0.###},{r.SegmentThird}");
    }
}
