using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// RUN CAUSES (mode "run-causes", 2026-09-05, ruling C88 — his "1b": measure
// first, then rule).
//
// C88's commission: a statistical distribution is not a musical reason for
// placing a run. This battery tests the three candidate CAUSES of a run's
// placement that are not yet built, over the kern masses (the corpus whose
// bar grid is the source's own):
//
//   Cause 1a — THE RUN LEADS TO AN ARRIVAL. The run exists because a goal
//     tone lies ahead. Measured: what stands at the run's arrival point
//     (duration of the arrival tone against the run's own notes; whether it
//     is long by the file's walking value; its bar position; how many other
//     voices attack with it; whether it ends or nearly ends its segment).
//   Cause 3a — THE RUN ANIMATES A STILL TEXTURE. Motion concentrates where
//     the other voices sustain. Measured: each other voice's state at the
//     run's first onset (holding a tone across it / attacking with it /
//     resting / inside a run of its own), and the other voices' attack
//     density inside run spans against the movement's own base density.
//   Cause 4a — THE RUN TRAVERSES A DISTANCE. The run connects tones that
//     matter to the line. Measured: the interval entering the run (is it a
//     leap, and does the run's first motion oppose the leap's direction —
//     the fill); whether the tone before the run and the arrival tone are
//     long (both ends anchored); the run's net span in semitones.
//
// CONTROLS, pre-stated (the C80 method): every run-conditioned statistic is
// reported beside the same reading at NON-RUN moments of the same corpus —
// other-voice states at every onset that does not begin a run; the corpus
// base rates of leaps, of opposite-sign continuation after a leap, of long
// tones, of co-attacks. A cause is supported to the extent the run-
// conditioned figure clearly exceeds its control; the reading and the
// ruling are HIS. No battery is exhaustive and no list here is a closed set.
//
// DEFINITIONS ARE STATED KNOBS, none corpus-derived (C84.1's pattern,
// C84.4 standing): run/short/segment come from MotetVelocity.CollectRuns
// unchanged (no second definition exists); LONG = at least one walking
// value; co-attack tolerance = the run chain tolerance (GapTolerance);
// MINIM POSITION = bar offset divisible by 384 ticks at the house Tpq 192
// (the kern masses' semiminim is the 192-tick quarter); NEAR SEGMENT END =
// the arrival tone is among its segment's last three notes; adjacency for
// interval statistics = onset gap at most GapTolerance (the run chain's own
// adjacency).
//
// Measure only. Nothing is wired anywhere; the report is material for his
// reading. Results: Results/RUN_CAUSES.md + run_causes.csv (one row per run).
// ─────────────────────────────────────────────────────────────────────────────
static class RunCauses
{
    const long Tol = MotetVelocity.GapTolerance;   // co-attack + adjacency tolerance
    const long MinimTicks = 384;                   // knob: a minim at Tpq 192

    // one measured run with its cause readings
    sealed record CauseRow(
        MotetVelocity.VelocityRun Run,
        int OthersHeld, int OthersCoattack, int OthersRest, int OthersInRun,
        int? EntryInterval, bool? EntryFromLong, bool? FillsEntryLeap,
        bool HasArrival, bool ArrivalLong, bool? ArrivalOnMinim,
        int ArrivalCoattacks, bool ArrivalEndsSegment, bool ArrivalNearSegmentEnd,
        int NetSpan);

    // the control tallies over non-run-start onsets
    sealed class Control
    {
        public long Onsets;
        public long OthersHeld, OthersCoattack, OthersRest, OthersInRun;
        public long CoattackSum;                    // other-voice co-attacks at the onset
        public long Intervals, Leaps;               // within-segment adjacent pairs
        public long LeapTriples, LeapOpposed;       // continuation after a leap
        public long Notes, LongNotes;               // long = >= walking value
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"mass corpus: {movs.Count} movements");
        var masses = movs.Select(MassVelocity.Adapt).Where(m => m.Voices.Count > 0).ToList();

        var rows = new List<CauseRow>();
        var ctrl = new Control();
        double runSpanOtherAttacksPerTickSum = 0; long runSpansMeasured = 0;
        double movementBaseAttacksPerTickSum = 0; long movementsMeasured = 0;

        foreach (var m in masses)
        {
            // this movement's runs, per voice, with tick spans
            var runsByVoice = new Dictionary<MotetVelocity.MVoice, List<MotetVelocity.VelocityRun>>();
            var all = new List<MotetVelocity.VelocityRun>();
            foreach (var v in m.Voices)
            {
                var lst = new List<MotetVelocity.VelocityRun>();
                MotetVelocity.CollectRuns(m, v, lst);
                runsByVoice[v] = lst;
                all.AddRange(lst);
            }
            var runStartIndex = runsByVoice.ToDictionary(
                kv => kv.Key, kv => kv.Value.Select(r => r.Start).ToHashSet());

            // movement base attack density (attacks per tick per voice)
            long movStart = m.Voices.Min(v => v.Notes[0].On);
            long movEnd = m.Voices.Max(v => v.Notes[^1].Off);
            if (movEnd > movStart && m.Voices.Count > 0)
            {
                movementBaseAttacksPerTickSum +=
                    m.Voices.Sum(v => (double)v.Notes.Count)
                    / (movEnd - movStart) / m.Voices.Count;
                movementsMeasured++;
            }

            foreach (var v in m.Voices)
            {
                var notes = v.Notes;
                var (segStart, segEnd) = Segments(m, notes);

                // control: every onset that does NOT begin a run
                for (int i = 0; i < notes.Count; i++)
                {
                    ctrl.Notes++;
                    if (notes[i].Dur >= m.WalkingValue) ctrl.LongNotes++;
                    if (i + 1 < notes.Count && notes[i + 1].On - notes[i].Off <= Tol)
                    {
                        int iv = notes[i + 1].Pitch - notes[i].Pitch;
                        ctrl.Intervals++;
                        if (Math.Abs(iv) > 2)
                        {
                            ctrl.Leaps++;
                            if (i + 2 < notes.Count && notes[i + 2].On - notes[i + 1].Off <= Tol)
                            {
                                int iv2 = notes[i + 2].Pitch - notes[i + 1].Pitch;
                                ctrl.LeapTriples++;
                                if (iv2 != 0 && Math.Sign(iv2) != Math.Sign(iv)) ctrl.LeapOpposed++;
                            }
                        }
                    }
                    if (runStartIndex[v].Contains(i)) continue;
                    var (h, c, r, ir) = OtherVoiceStates(m, v, notes[i].On, runsByVoice);
                    ctrl.Onsets++;
                    ctrl.OthersHeld += h; ctrl.OthersCoattack += c;
                    ctrl.OthersRest += r; ctrl.OthersInRun += ir;
                    ctrl.CoattackSum += c;
                }

                // the runs themselves
                foreach (var run in runsByVoice[v])
                {
                    int i0 = run.Start, j = run.Start + run.Length - 1;
                    long t0 = notes[i0].On;
                    var (h, c, r, ir) = OtherVoiceStates(m, v, t0, runsByVoice);

                    // 3a: other-voice attack density across the run's span
                    long spanEnd = notes[j].Off;
                    if (spanEnd > t0 && m.Voices.Count > 1)
                    {
                        long otherAttacks = 0;
                        foreach (var w in m.Voices)
                        {
                            if (w == v) continue;
                            otherAttacks += CountOnsetsIn(w, t0, spanEnd);
                        }
                        runSpanOtherAttacksPerTickSum +=
                            (double)otherAttacks / (spanEnd - t0) / (m.Voices.Count - 1);
                        runSpansMeasured++;
                    }

                    // 4a: the entry
                    int? entryIv = null; bool? entryLong = null; bool? fills = null;
                    if (i0 > 0 && notes[i0].On - notes[i0 - 1].Off <= Tol)
                    {
                        entryIv = notes[i0].Pitch - notes[i0 - 1].Pitch;
                        entryLong = notes[i0 - 1].Dur >= m.WalkingValue;
                        if (Math.Abs(entryIv.Value) > 2 && run.Length >= 2)
                        {
                            int first = FirstMotionSign(notes, i0, j);
                            fills = first != 0 && first != Math.Sign(entryIv.Value);
                        }
                    }

                    // 1a: the arrival
                    bool hasArr = run.ArrivalInterval is not null && j + 1 < notes.Count;
                    bool arrLong = false; bool? arrOnMinim = null;
                    int arrCo = 0; bool arrEnds = false, arrNear = false;
                    if (hasArr)
                    {
                        var arr = notes[j + 1];
                        arrLong = arr.Dur >= m.WalkingValue;
                        var bp = m.BarPositionOf(arr.On);
                        if (bp is { } p) arrOnMinim = p.Offset % MinimTicks == 0;
                        var (_, co, _, _) = OtherVoiceStates(m, v, arr.On, runsByVoice);
                        arrCo = co;
                        arrEnds = segEnd[j + 1] == j + 1;
                        arrNear = segEnd[j + 1] - (j + 1) <= 2;
                    }

                    rows.Add(new CauseRow(run, h, c, r, ir,
                        entryIv, entryLong, fills,
                        hasArr, arrLong, arrOnMinim, arrCo, arrEnds, arrNear,
                        notes[j].Pitch - notes[i0].Pitch));
                }
            }
        }

        double runDensity = runSpansMeasured > 0
            ? runSpanOtherAttacksPerTickSum / runSpansMeasured : 0;
        double baseDensity = movementsMeasured > 0
            ? movementBaseAttacksPerTickSum / movementsMeasured : 0;

        string md = Report(masses, rows, ctrl, runDensity, baseDensity);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "RUN_CAUSES.md"), md);
        WriteCsv(rows);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    // segment boundaries, CollectRuns' own definition (rest >= one walking value)
    static (int[] segStart, int[] segEnd) Segments(MotetVelocity.Motet m, List<MotetVelocity.MNote> notes)
    {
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
        return (segStart, segEnd);
    }

    static int FirstMotionSign(List<MotetVelocity.MNote> notes, int i0, int j)
    {
        for (int k = i0 + 1; k <= j; k++)
        {
            int s = Math.Sign(notes[k].Pitch - notes[k - 1].Pitch);
            if (s != 0) return s;
        }
        return 0;
    }

    /// <summary>Each OTHER voice's state at tick t: held (a tone begun earlier
    /// still sounding), co-attack (an onset within the tolerance), rest
    /// (neither), and — orthogonally — inside a collected run's span.</summary>
    static (int held, int coattack, int rest, int inRun) OtherVoiceStates(
        MotetVelocity.Motet m, MotetVelocity.MVoice self, long t,
        Dictionary<MotetVelocity.MVoice, List<MotetVelocity.VelocityRun>> runsByVoice)
    {
        int held = 0, co = 0, rest = 0, inRun = 0;
        foreach (var w in m.Voices)
        {
            if (w == self) continue;
            var notes = w.Notes;
            int idx = LastOnsetAtOrBefore(notes, t + Tol);
            if (idx < 0) { rest++; continue; }
            var n = notes[idx];
            if (Math.Abs(n.On - t) <= Tol) co++;
            else if (n.Off > t) held++;
            else rest++;

            foreach (var r in runsByVoice[w])
            {
                long rs = notes.Count > r.Start ? w.Notes[r.Start].On : long.MaxValue;
                long re = w.Notes[r.Start + r.Length - 1].Off;
                if (rs <= t && t < re) { inRun++; break; }
                if (rs > t) break;
            }
        }
        return (held, co, rest, inRun);
    }

    static int LastOnsetAtOrBefore(List<MotetVelocity.MNote> notes, long t)
    {
        int lo = 0, hi = notes.Count - 1, ans = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (notes[mid].On <= t) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return ans;
    }

    static long CountOnsetsIn(MotetVelocity.MVoice w, long from, long to)
    {
        int a = FirstOnsetAtOrAfter(w.Notes, from);
        if (a < 0) return 0;
        long n = 0;
        for (int i = a; i < w.Notes.Count && w.Notes[i].On < to; i++) n++;
        return n;
    }

    static int FirstOnsetAtOrAfter(List<MotetVelocity.MNote> notes, long t)
    {
        int lo = 0, hi = notes.Count - 1, ans = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (notes[mid].On >= t) { ans = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        return ans;
    }

    // ── the report ──────────────────────────────────────────────────────────
    static string Report(List<MotetVelocity.Motet> masses, List<CauseRow> rows,
        Control ctrl, double runDensity, double baseDensity)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";

        L("# Run causes — what places a run, measured against controls (C88)");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run run-causes`), " +
          "2026-09-05, under ruling C88 (\"a statistical distribution is not a musical reason " +
          "for placing a run\"): the three unbuilt candidate causes of run placement, each " +
          "measured beside its stated control over the kern masses. Definitions are stated " +
          "knobs in the source header, written before the run. The reading is his; a cause " +
          "is supported to the extent its run-conditioned figure clearly exceeds its control.");
        L();

        int n = rows.Count;
        L("## 1. Census");
        L();
        L($"- Movements: {masses.Count}; runs measured: {n:N0}; " +
          $"control onsets (non-run-start attacks): {ctrl.Onsets:N0}.");
        L();

        // ── cause 1a ──
        L("## 2. Cause 1a — the run leads to an arrival");
        L();
        var withArr = rows.Where(r => r.HasArrival).ToList();
        L($"- Runs with an arrival tone (a chained note after the last short note): " +
          $"{Pct(withArr.Count, n)}.");
        var ratios = withArr.Where(r => r.Run.ArrivalDurRatio is not null)
            .Select(r => r.Run.ArrivalDurRatio!.Value).OrderBy(x => x).ToList();
        if (ratios.Count > 0)
            L($"- Arrival duration against the run's own mean short note: median x{ratios[ratios.Count / 2]:0.0}; " +
              $"at least x2 in {Pct(ratios.Count(x => x >= 2), ratios.Count)}, " +
              $"at least x3 in {Pct(ratios.Count(x => x >= 3), ratios.Count)} of arrivals.");
        L($"- Arrival tone LONG (>= the file's walking value): {Pct(withArr.Count(r => r.ArrivalLong), withArr.Count)} " +
          $"— control: an arbitrary corpus note is long in {Pct(ctrl.LongNotes, ctrl.Notes)}.");
        var minimKnown = withArr.Where(r => r.ArrivalOnMinim is not null).ToList();
        L($"- Arrival on a minim position of the source's own bar: " +
          $"{Pct(minimKnown.Count(r => r.ArrivalOnMinim == true), minimKnown.Count)} " +
          $"(of {minimKnown.Count:N0} with a trustworthy grid).");
        L($"- Other voices attacking WITH the arrival: mean {(withArr.Count > 0 ? withArr.Average(r => (double)r.ArrivalCoattacks) : 0):0.00} " +
          $"— control: mean {(ctrl.Onsets > 0 ? (double)ctrl.CoattackSum / ctrl.Onsets : 0):0.00} co-attacks at an arbitrary attack.");
        L($"- Arrival ENDS its segment (last note before a rest of a walking value): " +
          $"{Pct(withArr.Count(r => r.ArrivalEndsSegment), withArr.Count)}; " +
          $"within the segment's last three notes: {Pct(withArr.Count(r => r.ArrivalNearSegmentEnd), withArr.Count)}.");
        L();

        // ── cause 3a ──
        L("## 3. Cause 3a — the run animates a still texture");
        L();
        long rHeld = rows.Sum(r => (long)r.OthersHeld), rCo = rows.Sum(r => (long)r.OthersCoattack),
             rRest = rows.Sum(r => (long)r.OthersRest), rInRun = rows.Sum(r => (long)r.OthersInRun);
        long rAll = rHeld + rCo + rRest;
        long cAll = ctrl.OthersHeld + ctrl.OthersCoattack + ctrl.OthersRest;
        L("| other-voice state | at a run start | at a non-run attack (control) |");
        L("|---|---|---|");
        L($"| holding a tone across it | {Pct(rHeld, rAll)} | {Pct(ctrl.OthersHeld, cAll)} |");
        L($"| attacking with it | {Pct(rCo, rAll)} | {Pct(ctrl.OthersCoattack, cAll)} |");
        L($"| resting | {Pct(rRest, rAll)} | {Pct(ctrl.OthersRest, cAll)} |");
        L($"| inside a run of its own | {Pct(rInRun, rAll)} | {Pct(ctrl.OthersInRun, cAll)} |");
        L();
        L($"- STILL (holding or resting, and not inside a run): " +
          $"{Pct(rHeld + rRest - Math.Min(rInRun, rHeld + rRest), rAll)} at run starts against " +
          $"{Pct(ctrl.OthersHeld + ctrl.OthersRest - Math.Min(ctrl.OthersInRun, ctrl.OthersHeld + ctrl.OthersRest), cAll)} at control attacks " +
          "(the in-run overlap subtracted from the held+rest sum is an upper-bound correction; " +
          "the per-state rows above are exact).");
        L($"- Other voices' attack density INSIDE run spans: {runDensity * 1000:0.000} attacks " +
          $"per 1000 ticks per voice, against the movement-wide base {baseDensity * 1000:0.000} " +
          $"(ratio {(baseDensity > 0 ? runDensity / baseDensity : 0):0.00}).");
        L();
        foreach (var bucket in new[] { "top voice", "inner voice", "bottom voice" })
        {
            var br = rows.Where(r => r.Run.Voice.Bucket == bucket).ToList();
            long bh = br.Sum(r => (long)r.OthersHeld), bc = br.Sum(r => (long)r.OthersCoattack),
                 brr = br.Sum(r => (long)r.OthersRest);
            long ball = bh + bc + brr;
            L($"- {bucket}: held {Pct(bh, ball)} / attacking {Pct(bc, ball)} / resting {Pct(brr, ball)} " +
              $"at its run starts ({br.Count:N0} runs).");
        }
        L();

        // ── cause 4a ──
        L("## 4. Cause 4a — the run traverses a distance");
        L();
        var withEntry = rows.Where(r => r.EntryInterval is not null).ToList();
        int entryLeaps = withEntry.Count(r => Math.Abs(r.EntryInterval!.Value) > 2);
        L($"- Runs entered from a chained prior note: {Pct(withEntry.Count, n)}; of those, the " +
          $"entry interval is a LEAP (> a step) in {Pct(entryLeaps, withEntry.Count)} " +
          $"— control: {Pct(ctrl.Leaps, ctrl.Intervals)} of all within-segment intervals are leaps.");
        var fillsKnown = rows.Where(r => r.FillsEntryLeap is not null).ToList();
        L($"- After a leap ENTRY, the run's first motion OPPOSES the leap (the fill) in " +
          $"{Pct(fillsKnown.Count(r => r.FillsEntryLeap == true), fillsKnown.Count)} " +
          $"— control: after any corpus leap the next motion opposes it in {Pct(ctrl.LeapOpposed, ctrl.LeapTriples)}.");
        var entryLongKnown = rows.Where(r => r.EntryFromLong is not null).ToList();
        L($"- The tone BEFORE the run is long: {Pct(entryLongKnown.Count(r => r.EntryFromLong == true), entryLongKnown.Count)}; " +
          $"long at BOTH ends (before-tone and arrival both long): " +
          $"{Pct(rows.Count(r => r.EntryFromLong == true && r.ArrivalLong), rows.Count(r => r.EntryFromLong is not null && r.HasArrival))} " +
          $"— control: the base long-note rate is {Pct(ctrl.LongNotes, ctrl.Notes)} " +
          $"(independent ends would give {Pct((double)ctrl.LongNotes * ctrl.LongNotes / ctrl.Notes, ctrl.Notes)}).");
        var spans = rows.Select(r => Math.Abs(r.NetSpan)).OrderBy(x => x).ToList();
        L($"- Net span (first tone to last, semitones): median {spans[spans.Count / 2]}; " +
          $"a fifth or more in {Pct(spans.Count(x => x >= 7), n)}, an octave or more in " +
          $"{Pct(spans.Count(x => x >= 12), n)}, level (0-2) in {Pct(spans.Count(x => x <= 2), n)}.");
        L();

        L("## 5. Per-run rows");
        L();
        L("`run_causes.csv`: one row per run — file, voice bucket, start tick, length, " +
          "other-voice state counts, entry interval and its length class, fill, arrival " +
          "readings, net span.");
        return sb.ToString();
    }

    static void WriteCsv(List<CauseRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("file,bucket,start_tick,length,others_held,others_coattack,others_rest,others_in_run," +
                      "entry_interval,entry_from_long,fills_entry_leap,has_arrival,arrival_long," +
                      "arrival_on_minim,arrival_coattacks,arrival_ends_segment,arrival_near_segment_end,net_span");
        foreach (var r in rows)
        {
            var notes = r.Run.Voice.Notes;
            sb.AppendLine(string.Join(",",
                Csv(r.Run.Mov.File), r.Run.Voice.Bucket, notes[r.Run.Start].On, r.Run.Length,
                r.OthersHeld, r.OthersCoattack, r.OthersRest, r.OthersInRun,
                r.EntryInterval?.ToString() ?? "", B(r.EntryFromLong), B(r.FillsEntryLeap),
                B(r.HasArrival), B(r.ArrivalLong), B(r.ArrivalOnMinim),
                r.ArrivalCoattacks, B(r.ArrivalEndsSegment), B(r.ArrivalNearSegmentEnd), r.NetSpan));
        }
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "run_causes.csv"), sb.ToString());

        static string Csv(string s) => s.Contains(',') ? $"\"{s}\"" : s;
        static string B(bool? b) => b is null ? "" : b.Value ? "1" : "0";
    }
}
