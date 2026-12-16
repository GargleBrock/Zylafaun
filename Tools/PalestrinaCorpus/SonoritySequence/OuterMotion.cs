using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// The outer-voice motion-direction battery (mode "outer-motion", commissioned
// 2026-08-31, ruling C78). Measure only; nothing here touches engine code.
//
// The commission: to what extent is SAME-DIRECTION motion of the bass and the
// soprano — "parallel directions," meaning any movement of the two outer
// voices in the same general direction, explicitly NOT parallel intervals —
// differentiated between UPWARD motions and DOWNWARD motions?
//
// Operational definitions, stated because they decide borderline cases:
//   - Soprano = the movement's outer-top voice, bass = its outer-bottom voice,
//     BY WRITTEN IDENTITY (VoicePart.Position, stamped once by the loader).
//     A moment where an inner voice crosses above the top voice does not
//     re-assign the pair.
//   - An EVENT is a tick where the top voice or the bottom voice (or both)
//     attacks a note. At the event each of the two voices is in one state:
//       up / down    it attacks, its previous note ended exactly at this tick
//                    (no rest between), and the pitch changed;
//       repeat       it attacks the same pitch under the same continuity;
//       hold         it sounds a note attacked earlier;
//       unclassified it rests here, this is its first note, or it re-enters
//                    after a rest — direction across silence is not a motion.
//   - A BOTH-MOVE event has both voices in {up, down}. Classes:
//       similar-up / similar-down            same sign (the commission's subject)
//       contrary-expanding / -contracting    opposite signs (top up = expanding)
//     One voice in {up,down} against {hold,repeat} is OBLIQUE; both in
//     {hold,repeat} is REPEAT-STATIC; any unclassified voice excludes the
//     event from motion classes (counted by reason).
//   - Step = |pitch change| <= 2 semitones; leap otherwise.
//   - Everything is measured on the SURFACE notes — no dissonance reduction.
//
// Extension (his order 2026-08-31, C78 first amendment): not just ONE step in
// the same direction but TWO and THREE. Two run analyses:
//   CHAINS  maximal sequences of consecutive event ticks, each a similar event
//           of the same direction with nothing between them — the strictest
//           reading (both voices attack together at every step).
//   SPANS   each voice's own MONOTONE RUNS (consecutive continuity moves of
//           one sign; a repeat or a rest breaks the run, matching M9); a span
//           is a time-overlapping pair of same-direction runs in the two
//           voices, and its length k = the smaller of the two voices' move
//           counts inside the overlap window. This is the staggered-attack
//           reading the event classification cannot see.
// ─────────────────────────────────────────────────────────────────────────────
static class OuterMotion
{
    sealed record EventRow(string File, string Mode, string Mass, int VoiceCount,
        long Tick, int Measure, string BeatClass, int TopDelta, int BotDelta, string Class);

    /// <summary>One same-direction run: Kind "chain" (consecutive similar events, both
    /// voices attacking together at every step) or "span" (time-overlapping monotone runs
    /// of the two voices; Length = the smaller voice's move count in the overlap).</summary>
    sealed record RunRow(string Kind, string File, string Mode, int VoiceCount,
        string Direction, int Length, long StartTick, int Measure);

    /// <summary>One voice's monotone run: consecutive continuity moves of one sign.
    /// MoveTicks holds the attack tick of every move in the run.</summary>
    sealed record MonotoneRun(int Sign, List<long> MoveTicks)
    {
        public long First => MoveTicks[0];
        public long Last => MoveTicks[^1];
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        // Stamp finals so Movement.Mode is defined (same recipe as the other modes here).
        foreach (var mov in movs)
        {
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;
        }

        var rows = new List<EventRow>();                 // both-move events only (the CSV)
        var runRows = new List<RunRow>();                // strict chains + staggered spans
        long evTotal = 0, evExcluded = 0, evOblique = 0, evRepeatStatic = 0;
        // marginal per-voice direction counts over ALL continuity attacks
        var topMarg = new long[3];                       // up, down, repeat
        var botMarg = new long[3];
        var obDownShare = new List<ModeStats.Observation>();   // per movement: down share of similar

        int done = 0, skippedOneVoice = 0;
        foreach (var mov in movs)
        {
            if (mov.Voices.Count < 2) { skippedOneVoice++; continue; }
            var top = mov.Voices[0];
            var bot = mov.Voices[^1];

            int simUp = 0, simDown = 0;
            string chainDir = ""; int chainLen = 0; long chainStart = 0;
            void FlushChain()
            {
                if (chainLen > 0)
                    runRows.Add(new RunRow("chain", mov.RelPath, mov.Mode, mov.Voices.Count,
                        chainDir, chainLen, chainStart, mov.Locate(chainStart).Measure));
                chainLen = 0; chainDir = "";
            }
            foreach (long t in top.Notes.Select(n => n.OnTick)
                         .Concat(bot.Notes.Select(n => n.OnTick)).Distinct().OrderBy(x => x))
            {
                evTotal++;
                var (ts, td) = StateAt(top, t);
                var (bs, bd) = StateAt(bot, t);
                CountMarginal(topMarg, ts);
                CountMarginal(botMarg, bs);

                bool topMoves = ts is 'U' or 'D', botMoves = bs is 'U' or 'D';
                bool topStill = ts is 'H' or 'R', botStill = bs is 'H' or 'R';
                string cls = "";
                if (topMoves && botMoves)
                {
                    cls = ts == bs ? (ts == 'U' ? "similar-up" : "similar-down")
                        : ts == 'U' ? "contrary-expanding" : "contrary-contracting";
                    if (cls == "similar-up") simUp++;
                    else if (cls == "similar-down") simDown++;
                    rows.Add(new EventRow(mov.RelPath, mov.Mode, mov.Mass, mov.Voices.Count,
                        t, mov.Locate(t).Measure, mov.BeatStrengthAt(t), td, bd, cls));
                }
                else if ((topMoves && botStill) || (botMoves && topStill)) evOblique++;
                else if (topStill && botStill) evRepeatStatic++;
                else evExcluded++;

                // the strict chain: consecutive similar events of one direction, with no
                // event of any other kind between them
                if (cls is "similar-up" or "similar-down")
                {
                    string dir = cls == "similar-up" ? "up" : "down";
                    if (dir == chainDir) chainLen++;
                    else { FlushChain(); chainDir = dir; chainLen = 1; chainStart = t; }
                }
                else FlushChain();
            }
            FlushChain();

            // the staggered spans: overlapping monotone runs of the two voices
            var topRuns = MonotoneRuns(top);
            var botRuns = MonotoneRuns(bot);
            foreach (var tr in topRuns)
                foreach (var br in botRuns)
                {
                    if (br.First > tr.Last) break;                 // bot runs sorted by start
                    if (br.Sign != tr.Sign || br.Last < tr.First) continue;
                    long winStart = Math.Max(tr.First, br.First);
                    long winEnd = Math.Min(tr.Last, br.Last);
                    int kTop = tr.MoveTicks.Count(x => x >= winStart && x <= winEnd);
                    int kBot = br.MoveTicks.Count(x => x >= winStart && x <= winEnd);
                    int k = Math.Min(kTop, kBot);
                    if (k >= 1)
                        runRows.Add(new RunRow("span", mov.RelPath, mov.Mode, mov.Voices.Count,
                            tr.Sign > 0 ? "up" : "down", k, winStart, mov.Locate(winStart).Measure));
                }

            if (simUp + simDown >= 5)
                obDownShare.Add(new(mov.Mode, mov.Mass, simDown / (double)(simUp + simDown)));
            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{evTotal:N0} events, {rows.Count:N0} both-move " +
                          $"({rows.Count(r => r.Class.StartsWith("similar")):N0} similar), " +
                          $"{evOblique:N0} oblique, {evRepeatStatic:N0} repeat-static, " +
                          $"{evExcluded:N0} excluded; " +
                          $"{runRows.Count(r => r.Kind == "chain"):N0} chains, " +
                          $"{runRows.Count(r => r.Kind == "span"):N0} spans");

        WriteCsv(rows);
        WriteRunsCsv(runRows);
        string md = BuildReport(rows, runRows, evTotal, evOblique, evRepeatStatic, evExcluded,
                                topMarg, botMarg, obDownShare, skippedOneVoice);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "OUTER_MOTION_DIRECTION.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    /// <summary>The voice's motion state at an event tick. 'U'/'D'/'R' = it attacks with
    /// continuity (previous note ends exactly here) and rises / falls / restrikes the same
    /// pitch; 'H' = it sounds a note attacked earlier; 'F' = this is its first note;
    /// 'A' = it re-enters after a rest; 'X' = it rests through the tick. Delta is the signed
    /// semitone change, meaningful only for 'U'/'D'/'R'.</summary>
    static (char State, int Delta) StateAt(VoicePart v, long t)
    {
        int i = v.IndexOfNoteAt(t);
        if (i >= 0 && v.Notes[i].OnTick == t)
        {
            if (i == 0) return ('F', 0);
            var prev = v.Notes[i - 1];
            if (prev.OffTick < t) return ('A', 0);
            int d = v.Notes[i].Pitch - prev.Pitch;
            return (d > 0 ? 'U' : d < 0 ? 'D' : 'R', d);
        }
        return i >= 0 ? ('H', 0) : ('X', 0);
    }

    static void CountMarginal(long[] m, char state)
    {
        if (state == 'U') m[0]++;
        else if (state == 'D') m[1]++;
        else if (state == 'R') m[2]++;
    }

    /// <summary>The voice's monotone runs, in start order: maximal sequences of consecutive
    /// CONTINUITY moves (previous note ends exactly at the attack) of one sign. A repeat, a
    /// rest, or a sign change ends the run — the M9 definition, applied to semitone deltas.
    /// MoveTicks holds each move's attack tick.</summary>
    static List<MonotoneRun> MonotoneRuns(VoicePart v)
    {
        var runs = new List<MonotoneRun>();
        List<long>? cur = null; int curSign = 0;
        for (int i = 1; i < v.Notes.Count; i++)
        {
            int sign = v.Notes[i - 1].OffTick == v.Notes[i].OnTick
                ? Math.Sign(v.Notes[i].Pitch - v.Notes[i - 1].Pitch) : 0;
            if (sign == 0) { cur = null; continue; }               // repeat or rest: run ends
            if (cur != null && sign == curSign) cur.Add(v.Notes[i].OnTick);
            else
            {
                cur = new List<long> { v.Notes[i].OnTick };
                curSign = sign;
                runs.Add(new MonotoneRun(sign, cur));
            }
        }
        return runs;
    }

    static void WriteCsv(List<EventRow> rows)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, "outer_motion_events.csv");
        using var w = new StreamWriter(path);
        w.WriteLine("File,Mode,Mass,VoiceCount,Tick,Measure,BeatClass,TopDelta,BotDelta,Class");
        foreach (var r in rows)
            w.WriteLine($"\"{r.File}\",{r.Mode},\"{r.Mass}\",{r.VoiceCount},{r.Tick}," +
                        $"{r.Measure},{r.BeatClass},{r.TopDelta},{r.BotDelta},{r.Class}");
        Console.WriteLine($"  wrote outer_motion_events.csv ({rows.Count:N0} rows)");
    }

    static void WriteRunsCsv(List<RunRow> runs)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, "outer_motion_runs.csv");
        using var w = new StreamWriter(path);
        w.WriteLine("Kind,File,Mode,VoiceCount,Direction,Length,StartTick,Measure");
        foreach (var r in runs)
            w.WriteLine($"{r.Kind},\"{r.File}\",{r.Mode},{r.VoiceCount},{r.Direction}," +
                        $"{r.Length},{r.StartTick},{r.Measure}");
        Console.WriteLine($"  wrote outer_motion_runs.csv ({runs.Count:N0} rows)");
    }

    static string BuildReport(List<EventRow> rows, List<RunRow> runRows, long evTotal, long evOblique,
        long evRepeatStatic, long evExcluded, long[] topMarg, long[] botMarg,
        List<ModeStats.Observation> obDownShare, int skippedOneVoice)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        long uu = rows.Count(r => r.Class == "similar-up");
        long dd = rows.Count(r => r.Class == "similar-down");
        long ud = rows.Count(r => r.Class == "contrary-expanding");
        long du = rows.Count(r => r.Class == "contrary-contracting");
        long n = uu + dd + ud + du;

        L("# Outer-voice motion direction — same-direction motion of bass and soprano, up vs down");
        L();
        L($"Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run outer-motion`), " +
          $"{DateTime.Now:yyyy-MM-dd}. Commissioned 2026-08-31 (ruling C78): to what extent is " +
          "same-direction motion of the two outer voices — any movement in the same general " +
          "direction, NOT parallel intervals — differentiated between upward and downward " +
          "motions? Measure only; nothing wired into the engine.");
        L();
        L("Soprano = the movement's written top voice, bass = its written bottom voice, whatever " +
          "momentary crossing does. An event is a tick where either outer voice attacks; a " +
          "BOTH-MOVE event has both voices changing pitch with continuity (no rest crossed). " +
          "Surface notes, no reduction. Raw both-move events: `outer_motion_events.csv`; " +
          "chains and spans (the two-and-three-step extension, C78 first amendment): " +
          "`outer_motion_runs.csv`.");
        L();

        L("## 1. Event census");
        L();
        L($"- Outer-voice attack events: **{evTotal:N0}**" +
          (skippedOneVoice > 0 ? $" ({skippedOneVoice} one-voice movements skipped)" : "") + ".");
        L($"- Both-move (both voices change pitch): **{n:N0}** ({100.0 * n / evTotal:0.0}%).");
        L($"- Oblique (one moves, the other holds or restrikes): {evOblique:N0} ({100.0 * evOblique / evTotal:0.0}%).");
        L($"- Repeat-static (neither changes pitch): {evRepeatStatic:N0} ({100.0 * evRepeatStatic / evTotal:0.0}%).");
        L($"- Unclassifiable (a voice resting, entering, or re-entering after a rest): " +
          $"{evExcluded:N0} ({100.0 * evExcluded / evTotal:0.0}%).");
        L();

        L("## 2. The four both-move cells, against independence");
        L();
        double pTU = (uu + ud) / (double)n, pBU = (uu + du) / (double)n;
        var cells = new (string Name, long N, double Exp)[]
        {
            ("similar-up", uu, pTU * pBU * n),
            ("similar-down", dd, (1 - pTU) * (1 - pBU) * n),
            ("contrary-expanding (top up, bottom down)", ud, pTU * (1 - pBU) * n),
            ("contrary-contracting (top down, bottom up)", du, (1 - pTU) * pBU * n),
        };
        L($"Marginals inside both-move events: top voice rises in {100 * pTU:0.0}%, " +
          $"bottom voice rises in {100 * pBU:0.0}%. Expected = the count if the two voices' " +
          "directions were independent with those marginals.");
        L();
        L("| class | events | share | expected | observed/expected |");
        L("|---|---|---|---|---|");
        foreach (var c in cells)
            L($"| {c.Name} | {c.N:N0} | {100.0 * c.N / n:0.0}% | {c.Exp:N0} | {c.N / c.Exp:0.00} |");
        L();
        L($"**Similar motion total {uu + dd:N0} ({100.0 * (uu + dd) / n:0.0}% of both-move); " +
          $"within it, UP {uu:N0} ({100.0 * uu / (uu + dd):0.0}%) vs DOWN {dd:N0} " +
          $"({100.0 * dd / (uu + dd):0.0}%) — down/up ratio {(double)dd / uu:0.00}.**");
        L();
        L("Per-voice direction marginals over ALL continuity attacks (context — how much each " +
          "line falls rather than rises on its own):");
        L();
        L("| voice | up | down | repeat | down/up |");
        L("|---|---|---|---|---|");
        L($"| outer-top | {topMarg[0]:N0} | {topMarg[1]:N0} | {topMarg[2]:N0} | {(double)topMarg[1] / topMarg[0]:0.00} |");
        L($"| outer-bottom | {botMarg[0]:N0} | {botMarg[1]:N0} | {botMarg[2]:N0} | {(double)botMarg[1] / botMarg[0]:0.00} |");
        L();

        L("## 3. What similar-up and similar-down are made of");
        L();
        L("Step = at most 2 semitones, leap = 3 or more. Mean |interval| in semitones.");
        L();
        L("| class | events | both step | top step / bottom leap | top leap / bottom step | both leap | mean |top| | mean |bottom| |");
        L("|---|---|---|---|---|---|---|---|");
        foreach (var cls in new[] { "similar-up", "similar-down", "contrary-expanding", "contrary-contracting" })
        {
            var g = rows.Where(r => r.Class == cls).ToList();
            if (g.Count == 0) continue;
            long bs = g.Count(r => Math.Abs(r.TopDelta) <= 2 && Math.Abs(r.BotDelta) <= 2);
            long sl = g.Count(r => Math.Abs(r.TopDelta) <= 2 && Math.Abs(r.BotDelta) > 2);
            long ls = g.Count(r => Math.Abs(r.TopDelta) > 2 && Math.Abs(r.BotDelta) <= 2);
            long ll = g.Count(r => Math.Abs(r.TopDelta) > 2 && Math.Abs(r.BotDelta) > 2);
            L($"| {cls} | {g.Count:N0} | {100.0 * bs / g.Count:0.0}% | {100.0 * sl / g.Count:0.0}% " +
              $"| {100.0 * ls / g.Count:0.0}% | {100.0 * ll / g.Count:0.0}% " +
              $"| {g.Average(r => Math.Abs(r.TopDelta)):0.00} | {g.Average(r => Math.Abs(r.BotDelta)):0.00} |");
        }
        L();
        L("Bottom-voice leap sizes inside similar motion (the falling-fifth question):");
        L();
        L("| |bottom| semitones | similar-up | similar-down |");
        L("|---|---|---|");
        foreach (int a in new[] { 3, 4, 5, 7 })
            L($"| {a} | {rows.Count(r => r.Class == "similar-up" && Math.Abs(r.BotDelta) == a):N0} " +
              $"| {rows.Count(r => r.Class == "similar-down" && Math.Abs(r.BotDelta) == a):N0} |");
        L($"| other leap | {rows.Count(r => r.Class == "similar-up" && Math.Abs(r.BotDelta) is > 2 and not (3 or 4 or 5 or 7)):N0} " +
          $"| {rows.Count(r => r.Class == "similar-down" && Math.Abs(r.BotDelta) is > 2 and not (3 or 4 or 5 or 7)):N0} |");
        L();

        L("## 4. Metric position");
        L();
        L("| class | strong | weak | off |");
        L("|---|---|---|---|");
        foreach (var cls in new[] { "similar-up", "similar-down", "contrary-expanding", "contrary-contracting" })
        {
            var g = rows.Where(r => r.Class == cls).ToList();
            if (g.Count == 0) continue;
            L($"| {cls} | {100.0 * g.Count(r => r.BeatClass == "strong-quarter") / g.Count:0.0}% " +
              $"| {100.0 * g.Count(r => r.BeatClass == "weak-quarter") / g.Count:0.0}% " +
              $"| {100.0 * g.Count(r => r.BeatClass == "off-quarter") / g.Count:0.0}% |");
        }
        L();

        L("## 5. By voice count");
        L();
        L("| voices | both-move | similar share | similar-down share of similar |");
        L("|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => r.VoiceCount).OrderBy(g => g.Key))
        {
            long s = g.LongCount(r => r.Class.StartsWith("similar"));
            long sd = g.LongCount(r => r.Class == "similar-down");
            L($"| {g.Key} | {g.LongCount():N0} | {100.0 * s / g.LongCount():0.0}% " +
              $"| {(s > 0 ? $"{100.0 * sd / s:0.0}%" : "—")} |");
        }
        L();

        L("## 6. Runs — two and three steps in the same direction (strict chains)");
        L();
        L("A CHAIN is a maximal sequence of consecutive event ticks, each a similar event of " +
          "the same direction, with no event of any other kind between them: both voices " +
          "attack together and move the same way at every step. Length = similar events in " +
          "the chain (a chain of length 2 is TWO joint moves = three joint positions).");
        L();
        L("| length | up | down | down/up |");
        L("|---|---|---|---|");
        var chains = runRows.Where(r => r.Kind == "chain").ToList();
        foreach (int len in new[] { 1, 2, 3 })
        {
            long u = chains.LongCount(r => r.Direction == "up" && r.Length == len);
            long d = chains.LongCount(r => r.Direction == "down" && r.Length == len);
            L($"| {len} | {u:N0} | {d:N0} | {(u > 0 ? $"{(double)d / u:0.00}" : "—")} |");
        }
        {
            long u4 = chains.LongCount(r => r.Direction == "up" && r.Length >= 4);
            long d4 = chains.LongCount(r => r.Direction == "down" && r.Length >= 4);
            L($"| 4+ | {u4:N0} | {d4:N0} | {(u4 > 0 ? $"{(double)d4 / u4:0.00}" : "—")} |");
            long u2 = chains.LongCount(r => r.Direction == "up" && r.Length >= 2);
            long d2 = chains.LongCount(r => r.Direction == "down" && r.Length >= 2);
            long u3 = chains.LongCount(r => r.Direction == "up" && r.Length >= 3);
            long d3 = chains.LongCount(r => r.Direction == "down" && r.Length >= 3);
            L();
            L($"Cumulative: length >= 2 — up {u2:N0}, down {d2:N0} (down/up " +
              $"{(u2 > 0 ? $"{(double)d2 / u2:0.00}" : "—")}); length >= 3 — up {u3:N0}, " +
              $"down {d3:N0} (down/up {(u3 > 0 ? $"{(double)d3 / u3:0.00}" : "—")}).");
        }
        L();

        L("## 7. Runs — the staggered reading (overlapping monotone runs)");
        L();
        L("Each voice's MONOTONE RUNS are its maximal sequences of consecutive no-rest moves " +
          "of one sign (a repeat or a rest ends the run — the M9 definition). A SPAN is a " +
          "time-overlapping pair of same-direction runs in the two outer voices; its length " +
          "k is the SMALLER of the two voices' move counts inside the overlap window. This " +
          "counts the two voices drifting the same way across staggered attacks, which the " +
          "event classification above cannot see.");
        L();
        L("| k | up | down | down/up |");
        L("|---|---|---|---|");
        var spans = runRows.Where(r => r.Kind == "span").ToList();
        foreach (int len in new[] { 1, 2, 3 })
        {
            long u = spans.LongCount(r => r.Direction == "up" && r.Length == len);
            long d = spans.LongCount(r => r.Direction == "down" && r.Length == len);
            L($"| {len} | {u:N0} | {d:N0} | {(u > 0 ? $"{(double)d / u:0.00}" : "—")} |");
        }
        {
            long u4 = spans.LongCount(r => r.Direction == "up" && r.Length >= 4);
            long d4 = spans.LongCount(r => r.Direction == "down" && r.Length >= 4);
            L($"| 4+ | {u4:N0} | {d4:N0} | {(u4 > 0 ? $"{(double)d4 / u4:0.00}" : "—")} |");
            long u2 = spans.LongCount(r => r.Direction == "up" && r.Length >= 2);
            long d2 = spans.LongCount(r => r.Direction == "down" && r.Length >= 2);
            long u3 = spans.LongCount(r => r.Direction == "up" && r.Length >= 3);
            long d3 = spans.LongCount(r => r.Direction == "down" && r.Length >= 3);
            L();
            L($"Cumulative: k >= 2 — up {u2:N0}, down {d2:N0} (down/up " +
              $"{(u2 > 0 ? $"{(double)d2 / u2:0.00}" : "—")}); k >= 3 — up {u3:N0}, " +
              $"down {d3:N0} (down/up {(u3 > 0 ? $"{(double)d3 / u3:0.00}" : "—")}).");
        }
        L();

        L("## 8. Per mode: down share of similar motion, per movement");
        L();
        L("Movements with at least 5 similar events contribute one observation each.");
        L();
        foreach (var line in ModeStats.Report("similar-down share", ModeStats.Aggregate(obDownShare)))
            L(line);
        L();

        L("## Limitations");
        L("- The outer pair is by WRITTEN identity: where an inner voice crosses above the top");
        L("  voice, the top voice is still the measured soprano. Crossing between soprano and");
        L("  alto therefore does not disturb this battery, but a passage whose sounding top line");
        L("  is the alto's is measured by the soprano's written line.");
        L("- Direction across a rest is not classified: a voice re-entering after any gap is");
        L("  unclassifiable at that event, so phrase-opening moves are absent from every table.");
        L("- The event classification (sections 1-5) and the chains (section 6) are");
        L("  instant-based: SIMILAR requires the two voices to attack at the SAME tick.");
        L("  Drifting the same direction across staggered attacks is covered only by the");
        L("  spans (section 7).");
        L("- A span pairs each monotone run of one voice with EVERY overlapping same-direction");
        L("  run of the other, so one long run can contribute several spans.");
        L("- A restruck pitch is treated as no motion (oblique against a moving partner),");
        L("  matching the contrapuntal reading of repetition.");
        L("- Surface notes with no dissonance reduction: ornamental tones carry the same weight");
        L("  as structural ones.");
        return sb.ToString();
    }
}
