using System.Globalization;
using System.Text;
using Zylafaun.Services.Analysis.Harmony;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// The phrase-trajectory battery (Phase 0 of the line/closure work, commissioned
// 2026-08-29 in the counterpoint thread on his "Proceed with phase 0"; the
// palestrina thread owns the canonical recording of the numbers).
//
// The question under measure, his words: cadences "end it, but they don't give
// any closure", and "we have yet to do anything about line". Closure and line
// are properties of a whole phrase's trajectory, and every rule built so far
// judges a point; this pass measures the trajectories the practice writes, so
// the later phrase-plan knobs are corpus numbers rather than guesses.
//   T1  texture by distance to a cadence arrival — tension, attack density,
//       onset alignment, dissonant time share, per quarter-note cell over the
//       last 4 breve bars into each completed suspension cadence.
//   T2  per-voice line over rest-delimited phrases — apex position and
//       uniqueness, range, step shares, contour by phrase thirds, the final
//       approach, final tone duration.
//   T3  ensemble arrival — who attacks at the arrival, who rests, arrival
//       tone durations, the arrival sonority, the rare full stops.
// Measure only; nothing here touches engine code.
//
// Anchors: the completed suspension cadences of the corpus analyzer's own
// cadences.csv (Susp not None, not Evaded) — the same subset TensionAnalysis
// anchors its inter-cadence spans on, so the two batteries cannot disagree on
// what a close is. Cells are attributed to the NEAREST FOLLOWING anchor and
// truncated at the previous anchor, so no quarter is counted into two closes.
// ─────────────────────────────────────────────────────────────────────────────
static class Trajectory
{
    const int ProfileQuarters = 32;          // 4 breve bars back from the arrival
    const long CellTicks = NoteValue.Semiminim;

    sealed record Anchor(long Tick, bool FullStop, string Sonority);

    sealed record CellRow(string File, long AnchorTick, int Dist, double Tension,
        int Attacks, int DistinctOnsets, double DissShare, long SoundDur);

    sealed record PhraseRow(string File, string Voice, string Position, int NoteCount,
        double ApexPos, int ApexTouches, int Range, double StepShare, double StepShareLast3,
        double DescShareLast3, string FinalApproach, double FinalDurRatio, bool CadenceFinal,
        double ThirdA, double ThirdB, double ThirdC);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Classing.Configure();
        var profile = DissonanceProfile.CreateDefault();
        var key = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var anchors = LoadAnchors(out int totalAnchors, out int fullStops);
        Console.WriteLine($"anchors: {totalAnchors:N0} completed suspension cadences " +
                          $"({fullStops} full stops) in {anchors.Count:N0} movements");

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var cells = new List<CellRow>();
        var phrases = new List<PhraseRow>();
        var arrivalDur = new List<double>();          // duration in quarters of tones attacked at T
        long arrSounding = 0, arrAttacking = 0, arrResting = 0, arrCount = 0;
        // corpus-wide baseline over every sounding slice and every onset
        double baseTenNum = 0, baseTenDen = 0, baseDissDur = 0, baseSoundDur = 0;
        long baseAttacks = 0, baseDistinct = 0;
        var tensionMemo = new Dictionary<string, double>();

        int done = 0;
        foreach (var mov in movs)
        {
            var slices = SonorityAnalyzer.BuildSlices(mov);
            var slTension = new double[slices.Count];
            var slDiss = new bool[slices.Count];
            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                var distinct = s.Pitches.Distinct().OrderBy(p => p).ToArray();
                double t = double.NaN;
                if (distinct.Length >= 2)
                {
                    string mk = string.Join(",", distinct);
                    if (!tensionMemo.TryGetValue(mk, out t))
                    {
                        try { t = HarmonicAnalysisService.TotalTension(profile, distinct, key); }
                        catch { t = double.NaN; }
                        tensionMemo[mk] = t;
                    }
                }
                slTension[i] = t;
                slDiss[i] = IntervalDissonant(distinct);
                if (!double.IsNaN(t)) { baseTenNum += t * s.Dur; baseTenDen += s.Dur; }
                if (slDiss[i]) baseDissDur += s.Dur;
                baseSoundDur += s.Dur;
            }

            var onsets = mov.Voices.SelectMany(v => v.Notes).Select(n => n.OnTick)
                .OrderBy(t => t).ToList();
            baseAttacks += onsets.Count;
            baseDistinct += onsets.Distinct().Count();

            // T1 cells + T3 arrivals
            if (anchors.TryGetValue(mov.RelPath, out var alist))
            {
                for (int k = 0; k < alist.Count; k++)
                {
                    long T = alist[k].Tick;
                    long prevT = k > 0 ? alist[k - 1].Tick : 0;
                    for (int d = 0; d < ProfileQuarters; d++)
                    {
                        long cellEnd = T - d * CellTicks, cellStart = cellEnd - CellTicks;
                        if (cellStart < prevT || cellStart < 0) break;
                        cells.Add(MeasureCell(mov.RelPath, T, d, cellStart, cellEnd,
                            slices, slTension, slDiss, onsets));
                    }

                    arrCount++;
                    foreach (var v in mov.Voices)
                    {
                        var n = v.NoteAt(T);
                        if (n == null) { arrResting++; continue; }
                        arrSounding++;
                        if (n.OnTick == T) { arrAttacking++; arrivalDur.Add(n.Dur / 192.0); }
                    }
                }
            }

            // T2 per-voice line over rest-delimited phrases (the corpus analyzer's
            // own threshold: a rest of one semiminim or longer ends a phrase)
            var anchorTicks = anchors.TryGetValue(mov.RelPath, out var al2)
                ? al2.Select(a => a.Tick).ToHashSet() : new HashSet<long>();
            foreach (var v in mov.Voices)
            {
                v.BuildPhrases(NoteValue.Semiminim);
                foreach (var ph in v.Phrases)
                {
                    if (ph.NoteCount < 6) continue;
                    phrases.Add(MeasurePhrase(mov.RelPath, v, ph, anchorTicks));
                }
            }

            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{cells.Count:N0} profile cells, {phrases.Count:N0} phrases (>=6 notes), " +
                          $"{arrCount:N0} arrivals");

        WriteCellCsv(cells);
        WritePhraseCsv(phrases);
        string md = BuildReport(cells, phrases, totalAnchors, fullStops,
            arrSounding, arrAttacking, arrResting, arrCount, arrivalDur,
            baseTenNum, baseTenDen, baseDissDur, baseSoundDur, baseAttacks, baseDistinct,
            anchors);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "TRAJECTORY_ANALYSIS.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    /// <summary>The same interval-class predicate the engine's C75 cap consumes: a second
    /// (or its compound) between any sounding pair, or a fourth/tritone above the lowest
    /// tone. Deliberately NOT tension — the pair-sum grows with voice count (ISS-126).</summary>
    static bool IntervalDissonant(int[] distinct)
    {
        if (distinct.Length < 2) return false;
        for (int i = 0; i < distinct.Length; i++)
            for (int j = i + 1; j < distinct.Length; j++)
            {
                int ic = (distinct[j] - distinct[i]) % 12;
                if (ic > 6) ic = 12 - ic;
                if (ic is 1 or 2) return true;
            }
        int lo = distinct[0];
        for (int i = 1; i < distinct.Length; i++)
            if ((distinct[i] - lo) % 12 is 5 or 6) return true;
        return false;
    }

    static CellRow MeasureCell(string file, long T, int d, long cellStart, long cellEnd,
        List<Slice> slices, double[] slTension, bool[] slDiss, List<long> onsets)
    {
        double tenNum = 0, tenDen = 0, dissDur = 0; long soundDur = 0;
        // slices are contiguous and sorted; find the first that could overlap
        int lo = 0, hi = slices.Count - 1, first = slices.Count;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (slices[mid].End > cellStart) { first = mid; hi = mid - 1; } else lo = mid + 1;
        }
        for (int i = first; i < slices.Count && slices[i].Start < cellEnd; i++)
        {
            long seg = Math.Min(slices[i].End, cellEnd) - Math.Max(slices[i].Start, cellStart);
            if (seg <= 0) continue;
            soundDur += seg;
            if (!double.IsNaN(slTension[i])) { tenNum += slTension[i] * seg; tenDen += seg; }
            if (slDiss[i]) dissDur += seg;
        }
        int a = LowerBound(onsets, cellStart), b = LowerBound(onsets, cellEnd);
        int attacks = b - a, distinctOn = 0;
        for (int i = a; i < b; i++) if (i == a || onsets[i] != onsets[i - 1]) distinctOn++;
        return new CellRow(file, T, d,
            tenDen > 0 ? tenNum / tenDen : double.NaN,
            attacks, distinctOn,
            soundDur > 0 ? dissDur / soundDur : double.NaN, soundDur);
    }

    static int LowerBound(List<long> sorted, long value)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (sorted[mid] < value) lo = mid + 1; else hi = mid; }
        return lo;
    }

    static PhraseRow MeasurePhrase(string file, VoicePart v, Phrase ph, HashSet<long> anchorTicks)
    {
        var notes = v.Notes.GetRange(ph.StartIndex, ph.NoteCount);
        int m = notes.Count - 1;
        var moves = new int[m];
        for (int i = 0; i < m; i++) moves[i] = notes[i + 1].Pitch - notes[i].Pitch;

        int apex = notes.Max(n => n.Pitch);
        var firstApex = notes.First(n => n.Pitch == apex);
        double apexPos = ph.PositionOf(firstApex.OnTick);
        int touches = notes.Count(n => n.Pitch == apex);
        int range = apex - notes.Min(n => n.Pitch);

        int steps = moves.Count(x => Math.Abs(x) <= 2 && x != 0);
        int last3n = Math.Min(3, m);
        int steps3 = 0, desc3 = 0;
        for (int i = m - last3n; i < m; i++)
        {
            if (Math.Abs(moves[i]) <= 2 && moves[i] != 0) steps3++;
            if (moves[i] < 0) desc3++;
        }
        int last = moves[m - 1];
        string approach = last == 0 ? "repeat"
            : last >= -2 && last < 0 ? "step-from-above"
            : last <= 2 && last > 0 ? "step-from-below"
            : last < 0 ? "leap-from-above" : "leap-from-below";

        var durs = notes.Select(n => (double)n.Dur).OrderBy(x => x).ToList();
        double med = durs[durs.Count / 2];
        double finalRatio = med > 0 ? notes[^1].Dur / med : double.NaN;

        // contour by phrase thirds: mean signed semitones per move in each third
        int a = m / 3, b = 2 * m / 3;
        double ta = Mean(moves, 0, a), tb = Mean(moves, a, b), tc = Mean(moves, b, m);

        bool cadFinal = anchorTicks.Any(t => t >= ph.LastOnsetTick && t <= ph.EndTick);

        return new PhraseRow(file, v.Name, v.Position, notes.Count, apexPos, touches, range,
            m > 0 ? steps / (double)m : double.NaN,
            last3n > 0 ? steps3 / (double)last3n : double.NaN,
            last3n > 0 ? desc3 / (double)last3n : double.NaN,
            approach, finalRatio, cadFinal, ta, tb, tc);

        static double Mean(int[] xs, int from, int to)
        {
            if (to <= from) return double.NaN;
            double s = 0; for (int i = from; i < to; i++) s += xs[i];
            return s / (to - from);
        }
    }

    /// <summary>Completed suspension cadences (Susp not None, not Evaded), per movement,
    /// sorted by tick — TensionAnalysis's LoadCadenceArrivals with the flags kept.</summary>
    static Dictionary<string, List<Anchor>> LoadAnchors(out int total, out int fullStops)
    {
        var map = new Dictionary<string, List<Anchor>>();
        string path = Path.Combine(CorpusPaths.ResultsDir, "cadences.csv");
        var lines = File.ReadAllLines(path);
        var head = SplitCsv(lines[0].TrimStart('\uFEFF'));
        int iFile = Array.IndexOf(head, "File"), iTick = Array.IndexOf(head, "Tick");
        int iSusp = Array.IndexOf(head, "Susp"), iEvaded = Array.IndexOf(head, "Evaded");
        int iFull = Array.IndexOf(head, "FullStop"), iSon = Array.IndexOf(head, "Sonority");
        total = 0; fullStops = 0;
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f[iSusp] == "None" || f[iEvaded] == "True") continue;
            bool fs = f[iFull] == "True";
            total++; if (fs) fullStops++;
            if (!map.TryGetValue(f[iFile], out var l)) map[f[iFile]] = l = new List<Anchor>();
            l.Add(new Anchor(long.Parse(f[iTick]), fs, f[iSon]));
        }
        foreach (var l in map.Values) l.Sort((x, y) => x.Tick.CompareTo(y.Tick));
        return map;
    }

    static string[] SplitCsv(string line)
    {
        var outp = new List<string>(); bool q = false; var sb = new StringBuilder();
        foreach (char c in line)
        {
            if (c == '"') q = !q;
            else if (c == ',' && !q) { outp.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        outp.Add(sb.ToString());
        return outp.ToArray();
    }

    static void WriteCellCsv(List<CellRow> cells)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,AnchorTick,Dist,Tension,Attacks,DistinctOnsets,DissShare,SoundDurTicks");
        foreach (var c in cells)
            sb.AppendLine(string.Join(",", c.File, c.AnchorTick, c.Dist,
                double.IsNaN(c.Tension) ? "" : c.Tension.ToString("F3", CultureInfo.InvariantCulture),
                c.Attacks, c.DistinctOnsets,
                double.IsNaN(c.DissShare) ? "" : c.DissShare.ToString("F4", CultureInfo.InvariantCulture),
                c.SoundDur));
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "trajectory_cells.csv"), sb.ToString());
        Console.WriteLine("  wrote trajectory_cells.csv");
    }

    static void WritePhraseCsv(List<PhraseRow> phrases)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,Voice,Position,NoteCount,ApexPos,ApexTouches,Range,StepShare," +
                      "StepShareLast3,DescShareLast3,FinalApproach,FinalDurRatio,CadenceFinal," +
                      "ThirdA,ThirdB,ThirdC");
        foreach (var p in phrases)
            sb.AppendLine(string.Join(",", p.File, p.Voice, p.Position, p.NoteCount,
                p.ApexPos.ToString("F3", CultureInfo.InvariantCulture), p.ApexTouches, p.Range,
                p.StepShare.ToString("F3", CultureInfo.InvariantCulture),
                p.StepShareLast3.ToString("F3", CultureInfo.InvariantCulture),
                p.DescShareLast3.ToString("F3", CultureInfo.InvariantCulture),
                p.FinalApproach,
                double.IsNaN(p.FinalDurRatio) ? "" : p.FinalDurRatio.ToString("F3", CultureInfo.InvariantCulture),
                p.CadenceFinal,
                p.ThirdA.ToString("F3", CultureInfo.InvariantCulture),
                p.ThirdB.ToString("F3", CultureInfo.InvariantCulture),
                p.ThirdC.ToString("F3", CultureInfo.InvariantCulture)));
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "line_phrases.csv"), sb.ToString());
        Console.WriteLine("  wrote line_phrases.csv");
    }

    static double Pct(List<double> sorted, double q)
    {
        if (sorted.Count == 0) return double.NaN;
        int i = (int)Math.Ceiling(q * sorted.Count) - 1;
        return sorted[Math.Clamp(i, 0, sorted.Count - 1)];
    }

    static string F(double x, string fmt = "F1") =>
        double.IsNaN(x) ? "—" : x.ToString(fmt, CultureInfo.InvariantCulture);

    static string BuildReport(List<CellRow> cells, List<PhraseRow> phrases,
        int totalAnchors, int fullStops,
        long arrSounding, long arrAttacking, long arrResting, long arrCount, List<double> arrivalDur,
        double baseTenNum, double baseTenDen, double baseDissDur, double baseSoundDur,
        long baseAttacks, long baseDistinct,
        Dictionary<string, List<Anchor>> anchors)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Phrase trajectory — what the practice does that a point-filter cannot see");
        sb.AppendLine();
        sb.AppendLine($"Phase 0 of the line/closure work. Anchors: {totalAnchors:N0} completed suspension");
        sb.AppendLine($"cadences ({fullStops} full stops). Cells: {cells.Count:N0} quarter-note cells over the");
        sb.AppendLine($"last {ProfileQuarters} quarters into each arrival, truncated at the previous anchor.");
        sb.AppendLine($"Phrases: {phrases.Count:N0} rest-delimited voice phrases of 6+ notes (gap >= one semiminim,");
        sb.AppendLine("the corpus analyzer's own threshold). Units: 192 ticks per transcription quarter.");
        sb.AppendLine();

        // ── T1: the distance profile ──
        double baseTen = baseTenDen > 0 ? baseTenNum / baseTenDen : double.NaN;
        double baseDiss = baseSoundDur > 0 ? baseDissDur / baseSoundDur : double.NaN;
        double baseAtkPerQ = baseSoundDur > 0 ? baseAttacks / (baseSoundDur / 192.0) : double.NaN;
        double baseAlign = baseDistinct > 0 ? baseAttacks / (double)baseDistinct : double.NaN;
        sb.AppendLine("## T1. The approach to the close: texture by distance to the arrival");
        sb.AppendLine();
        sb.AppendLine("Distance d covers the quarter beginning d quarters before the arrival. Alignment =");
        sb.AppendLine("attacks per distinct onset tick (1.0 = every voice moves alone; the voice count is");
        sb.AppendLine("the ceiling). Dissonant share uses the engine's interval-class predicate (C75), not");
        sb.AppendLine("tension. The BASELINE row is the whole corpus, every sounding quarter.");
        sb.AppendLine();
        sb.AppendLine("dist | cells  | tension p50 | p90  | pooled | attacks/q | alignment | diss share");
        sb.AppendLine("-----|--------|-------------|------|--------|-----------|-----------|-----------");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "BASE | {0,6} | {1,11} | {2,4} | {3,6} | {4,9:F2} | {5,9:F2} | {6,9:P1}",
            "all", "—", "—", F(baseTen), baseAtkPerQ, baseAlign, baseDiss));
        for (int d = 0; d < ProfileQuarters; d++)
        {
            var g = cells.Where(c => c.Dist == d).ToList();
            if (g.Count == 0) continue;
            var ten = g.Where(c => !double.IsNaN(c.Tension)).Select(c => c.Tension).OrderBy(x => x).ToList();
            double poolNum = 0, poolDen = 0, dissNum = 0, dissDen = 0;
            foreach (var c in g)
            {
                if (!double.IsNaN(c.Tension)) { poolNum += c.Tension * c.SoundDur; poolDen += c.SoundDur; }
                if (!double.IsNaN(c.DissShare)) { dissNum += c.DissShare * c.SoundDur; dissDen += c.SoundDur; }
            }
            long atk = g.Sum(c => (long)c.Attacks), dst = g.Sum(c => (long)c.DistinctOnsets);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,4} | {1,6} | {2,11} | {3,4} | {4,6} | {5,9:F2} | {6,9:F2} | {7,9:P1}",
                d, g.Count, F(Pct(ten, 0.5)), F(Pct(ten, 0.9)),
                F(poolDen > 0 ? poolNum / poolDen : double.NaN),
                atk / (double)g.Count,
                dst > 0 ? atk / (double)dst : double.NaN,
                dissDen > 0 ? dissNum / dissDen : double.NaN));
        }
        sb.AppendLine();

        // ── T3: the arrival ──
        sb.AppendLine("## T3. The arrival itself");
        sb.AppendLine();
        double vpa = arrCount > 0 ? (arrSounding + arrResting) / (double)arrCount : double.NaN;
        sb.AppendLine($"- Arrivals sampled: {arrCount:N0}; mean voices per movement at the arrival {F(vpa, "F2")}.");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "- Of the voice-slots at an arrival: {0:P1} sound and ATTACK at the arrival tick, " +
            "{1:P1} sound but are held from before, {2:P1} rest through it.",
            arrAttacking / (double)(arrSounding + arrResting),
            (arrSounding - arrAttacking) / (double)(arrSounding + arrResting),
            arrResting / (double)(arrSounding + arrResting)));
        var ad = arrivalDur.OrderBy(x => x).ToList();
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "- Arrival-tone duration (tones attacked at the arrival), quarters: p50 {0}, p90 {1}, " +
            "share >= a semibreve {2:P1}.",
            F(Pct(ad, 0.5), "F2"), F(Pct(ad, 0.9), "F2"),
            ad.Count > 0 ? ad.Count(x => x >= 4.0) / (double)ad.Count : 0));
        sb.AppendLine($"- Full stops (all voices rest within a breve after the arrival): {fullStops} of " +
                      $"{totalAnchors:N0} — the close normally elides onward (C72's finding from the other side).");
        sb.AppendLine();
        sb.AppendLine("Arrival sonority (the cadence detector's own label):");
        sb.AppendLine();
        var son = anchors.Values.SelectMany(l => l).GroupBy(a => a.Sonority)
            .OrderByDescending(g => g.Count()).ToList();
        int sonTotal = son.Sum(g => g.Count());
        foreach (var g in son.Take(6))
            sb.AppendLine($"- {g.Key}: {g.Count():N0} ({100.0 * g.Count() / sonTotal:0.0}%)");
        sb.AppendLine();

        // ── T2: line ──
        sb.AppendLine("## T2. Line: per-voice phrase statistics");
        sb.AppendLine();
        sb.AppendLine("CAD = the phrase ends at a completed suspension cadence arrival; free = it does not.");
        sb.AppendLine("Contour thirds are mean signed semitones per melodic move in the first, middle and");
        sb.AppendLine("last third of the phrase's moves (positive = rising).");
        sb.AppendLine();
        sb.AppendLine("group                |      n | apex pos p50 | 1-touch | range p50 | step  | step L3 | desc L3 | finaldur p50 | thirds A/B/C");
        sb.AppendLine("---------------------|--------|--------------|---------|-----------|-------|---------|---------|--------------|-------------");
        foreach (var (label, sel) in new (string, Func<PhraseRow, bool>)[]
        {
            ("all", _ => true),
            ("cadence-final", p => p.CadenceFinal),
            ("free", p => !p.CadenceFinal),
            ("outer-top CAD", p => p.Position == "outer-top" && p.CadenceFinal),
            ("internal CAD", p => p.Position == "internal" && p.CadenceFinal),
            ("outer-bottom CAD", p => p.Position == "outer-bottom" && p.CadenceFinal),
            ("outer-top free", p => p.Position == "outer-top" && !p.CadenceFinal),
            ("internal free", p => p.Position == "internal" && !p.CadenceFinal),
            ("outer-bottom free", p => p.Position == "outer-bottom" && !p.CadenceFinal),
        })
        {
            var g = phrases.Where(sel).ToList();
            if (g.Count == 0) continue;
            var apex = g.Select(p => p.ApexPos).OrderBy(x => x).ToList();
            var range = g.Select(p => (double)p.Range).OrderBy(x => x).ToList();
            var fdr = g.Where(p => !double.IsNaN(p.FinalDurRatio)).Select(p => p.FinalDurRatio).OrderBy(x => x).ToList();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-21}| {1,6} | {2,12} | {3,7:P0} | {4,9} | {5,5:P0} | {6,7:P0} | {7,7:P0} | {8,12} | {9:+0.00;-0.00}/{10:+0.00;-0.00}/{11:+0.00;-0.00}",
                label, g.Count, F(Pct(apex, 0.5), "F2"),
                g.Count(p => p.ApexTouches == 1) / (double)g.Count,
                F(Pct(range, 0.5), "F0"),
                g.Average(p => p.StepShare), g.Average(p => p.StepShareLast3), g.Average(p => p.DescShareLast3),
                F(Pct(fdr, 0.5), "F2"),
                g.Average(p => p.ThirdA), g.Average(p => p.ThirdB), g.Average(p => p.ThirdC)));
        }
        sb.AppendLine();
        sb.AppendLine("Apex position histogram (share of phrases whose apex first sounds in each fifth of");
        sb.AppendLine("the phrase), cadence-final vs free:");
        sb.AppendLine();
        sb.AppendLine("group         | 0-0.2 | 0.2-0.4 | 0.4-0.6 | 0.6-0.8 | 0.8-1.0");
        sb.AppendLine("--------------|-------|---------|---------|---------|--------");
        foreach (var (label, sel) in new (string, Func<PhraseRow, bool>)[]
            { ("cadence-final", p => p.CadenceFinal), ("free", p => !p.CadenceFinal) })
        {
            var g = phrases.Where(sel).ToList();
            if (g.Count == 0) continue;
            var shares = new double[5];
            foreach (var p in g) shares[Math.Clamp((int)(p.ApexPos * 5), 0, 4)]++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-14}| {1,5:P0} | {2,7:P0} | {3,7:P0} | {4,7:P0} | {5,7:P0}",
                label, shares[0] / g.Count, shares[1] / g.Count, shares[2] / g.Count,
                shares[3] / g.Count, shares[4] / g.Count));
        }
        sb.AppendLine();
        sb.AppendLine("The final approach (the last melodic move of the phrase):");
        sb.AppendLine();
        sb.AppendLine("group             | step-above | step-below | leap-above | leap-below | repeat");
        sb.AppendLine("------------------|------------|------------|------------|------------|-------");
        foreach (var (label, sel) in new (string, Func<PhraseRow, bool>)[]
        {
            ("cadence-final", p => p.CadenceFinal), ("free", p => !p.CadenceFinal),
            ("outer-bottom CAD", p => p.Position == "outer-bottom" && p.CadenceFinal),
        })
        {
            var g = phrases.Where(sel).ToList();
            if (g.Count == 0) continue;
            double Share(string k) => g.Count(p => p.FinalApproach == k) / (double)g.Count;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-18}| {1,10:P1} | {2,10:P1} | {3,10:P1} | {4,10:P1} | {5:P1}",
                label, Share("step-from-above"), Share("step-from-below"),
                Share("leap-from-above"), Share("leap-from-below"), Share("repeat")));
        }
        sb.AppendLine();

        sb.AppendLine("## Limitations");
        sb.AppendLine("- Anchors are the DETECTED completed suspension cadences; misses and false detections");
        sb.AppendLine("  flow into every profile. Evaded cadences and cadences without suspensions are not");
        sb.AppendLine("  anchors, so \"free\" phrases include phrases ending at weaker real closes.");
        sb.AppendLine("- A voice phrase is rest-delimited; where a voice sings through a texture cadence");
        sb.AppendLine("  without a rest, its line at that close lives inside a longer phrase row.");
        sb.AppendLine("- Tension is the shipped analyzer's pair-sum (ISS-126): it grows with voice count,");
        sb.AppendLine("  and the voice count itself thins near some closes — read the tension columns");
        sb.AppendLine("  beside the alignment column, not alone.");
        sb.AppendLine("- Contour thirds divide MOVES, not time; melismatic runs weight their third heavier.");
        sb.AppendLine("- Corpus side only; the engine's own trajectories are the other half (unmeasured).");
        return sb.ToString();
    }
}
