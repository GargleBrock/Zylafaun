using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// Does context settle the bare third? (ruling C83, 2026-09-02)
//
// C83 records his distinction: the third-or-sixth dyad "is ambiguous in the sense
// that it could support either supposition more or less strongly in the right
// context," while a complex non-triadic sonority may "make an equal case for all
// the pitch classes, but the best case may be so weak as to be meaningless."
// Those are two different objects, not two points on one scale.
//
// The open question C83 leaves him is whether C81's rule — a root must be a pitch
// class ACTUALLY SOUNDING — holds absolutely, or whether the third-or-sixth dyad
// is its exception. Today the rule forces one reading: the set {G, B} is read as
// G with its fifth absent, because the E of an E minor reading is not sounding.
//
// THE TEST. Each bare third has exactly two candidate readings, and each reading
// predicts one specific absent pitch class:
//   - the SOUNDING-ROOT reading takes the lower note L as root; it predicts the
//     fifth above it, (L+7) mod 12. For {G, B} that is D.
//   - the ABSENT-ROOT reading takes the upper note U as the fifth of a root that
//     is not sounding; it predicts that root, (U+5) mod 12. For {G, B} that is E.
// The probe asks which prediction the surrounding music makes good on. It decides
// nothing: it reports how often context settles the case at all, and which way it
// settles when it does, so his ruling can be made against measured numbers.
//
// Measure only. Nothing here touches engine code.
// ─────────────────────────────────────────────────────────────────────────────
static class ThirdContext
{
    /// <summary>One maximal run of contiguous slices carrying the same bare third.</summary>
    sealed record Bare(string File, long Start, long Dur, int Low, int High, int BassPc,
        bool SixthInBass, bool MajorThird, int WitA, int WitB, bool NearCadence,
        string Prev, string Next, string Window, bool CompletedA, bool CompletedB,
        string[] Control,
        // the voice-leading test: what a voice actually DOES with each candidate's
        // predicted pitch class, rather than whether that pitch class is merely nearby
        bool ArrivesA, bool ArrivesB, bool BassArrivesA, bool BassArrivesB,
        bool ResolvedFromA, bool ResolvedFromB, int BassOut, bool HasNext,
        // the same four questions at four displaced attacks in the same movement
        int CtrlArrivesA, int CtrlArrivesB, int CtrlBassA, int CtrlBassB, int CtrlSamples,
        int CtrlResA, int CtrlResB);

    /// <summary>The displaced windows the base-rate control is read from: the same window
    /// shape, the same movement, the same pitch-class pair, taken from four other places in
    /// the piece. Fixed offsets rather than random ones, so the probe stays deterministic;
    /// four of them, so a single offset cannot land on the music's own periodicity.
    /// Internal: RootTrace's alongside-distribution control (C81 sixth amendment) uses the
    /// same offsets so the two probes are displaced identically.</summary>
    internal static readonly long[] ControlOffsetBreves = { 4, 8, 12, 16 };

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string corpusRoot = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var anchors = LoadAnchorTicks();
        var movs = CorpusLoader.LoadAll(corpusRoot);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var rows = new List<Bare>();
        long soundingTicks = 0, bareTicks = 0;
        var removedByKind = new Dictionary<string, int>();

        int done = 0;
        foreach (var mov in movs)
        {
            // C82: the incidental dissonance is removed before anything is read.
            var suppress = Vocabulary.OrnamentTones(DissonanceAnalyzer.Analyze(mov), removedByKind);
            var slices = SonorityAnalyzer.BuildSlices(mov, suppress);
            var aticks = anchors.TryGetValue(mov.RelPath, out var al) ? al : new List<long>();
            foreach (var s in slices) soundingTicks += s.Dur;

            for (int i = 0; i < slices.Count; i++)
            {
                var s = slices[i];
                if (s.Pcs.Length != 2) continue;
                int d = s.Pcs[1] - s.Pcs[0];
                int low, high;
                if (d is 3 or 4) { low = s.Pcs[0]; high = s.Pcs[1]; }
                else if (d is 8 or 9) { low = s.Pcs[1]; high = s.Pcs[0]; }  // the sixth's lower third-member is the upper pc
                else continue;

                // extend over contiguous slices carrying the same pitch-class pair
                int j = i;
                while (j + 1 < slices.Count && slices[j].ContiguousWith(slices[j + 1])
                       && slices[j + 1].Pcs.Length == 2
                       && slices[j + 1].Pcs[0] == s.Pcs[0] && slices[j + 1].Pcs[1] == s.Pcs[1]) j++;
                long start = s.Start, end = slices[j].End;
                bareTicks += end - start;

                int bassPc = ((s.Pitches[0] % 12) + 12) % 12;
                int witA = (low + 7) % 12;          // the fifth the sounding-root reading predicts
                int witB = (high + 5) % 12;         // the absent root the other reading predicts

                var prev = i > 0 && slices[i - 1].ContiguousWith(s) ? slices[i - 1] : null;
                var next = j + 1 < slices.Count && slices[j].ContiguousWith(slices[j + 1]) ? slices[j + 1] : null;

                // the window: every contiguous slice whose span lies within one semibreve
                // on either side, the bare third itself excluded
                var win = new HashSet<int>();
                for (int k = i - 1; k >= 0 && slices[k].ContiguousWith(slices[k + 1])
                                   && start - slices[k].Start <= NoteValue.Semibreve; k--)
                    foreach (int pc in slices[k].Pcs) win.Add(pc);
                for (int k = j + 1; k < slices.Count && slices[k - 1].ContiguousWith(slices[k])
                                   && slices[k].End - end <= NoteValue.Semibreve; k++)
                    foreach (int pc in slices[k].Pcs) win.Add(pc);

                bool nearCad = aticks.Any(t => t >= start - NoteValue.Breve && t <= end + NoteValue.Semiminim);

                // "Completed" = the next sonority is this same third with one witness added.
                bool compA = next is not null && next.Pcs.Length == 3
                             && next.Pcs.Contains(low) && next.Pcs.Contains(high) && next.Pcs.Contains(witA);
                bool compB = next is not null && next.Pcs.Length == 3
                             && next.Pcs.Contains(low) && next.Pcs.Contains(high) && next.Pcs.Contains(witB);

                // The base-rate control: the identical window rule applied at four displaced
                // positions in the same movement, so "the witness is there" can be told from
                // "that pitch class is common in this piece."
                long movStart = slices[0].Start, movSpan = slices[^1].End - movStart;
                bool movSpanOk = movSpan > 0;
                var control = new string[ControlOffsetBreves.Length];
                for (int c = 0; c < ControlOffsetBreves.Length; c++)
                {
                    if (movSpan <= 0) { control[c] = "no neighbour"; continue; }
                    long cs = movStart + (start - movStart + ControlOffsetBreves[c] * NoteValue.Breve) % movSpan;
                    control[c] = Verdict(WindowPcs(slices, cs, cs + (end - start)), witA, witB);
                }

                // ── the voice-leading test ──────────────────────────────────────────
                // What a voice actually does with each candidate's predicted pitch class:
                // does one ARRIVE on it at the attack that ends the bare third, is it the
                // BASS that arrives, and did the bare third come about because a voice
                // holding that pitch class RESOLVED into a member of the third?
                var (atkPcs, bassPitchNext) = At(mov, end, suppress);
                bool hasNext = atkPcs.Count > 0 || bassPitchNext != int.MaxValue;
                int bassPcNext = bassPitchNext == int.MaxValue ? -1 : ((bassPitchNext % 12) + 12) % 12;
                bool arrA = atkPcs.Contains(witA), arrB = atkPcs.Contains(witB);
                bool bassA = bassPcNext == witA && arrA, bassB = bassPcNext == witB && arrB;
                bool resA = ResolvedInto(mov, start, witA, low, high, suppress);
                bool resB = ResolvedInto(mov, start, witB, low, high, suppress);
                int bassOut = bassPcNext < 0 ? int.MinValue : Fold(bassPcNext - bassPc);

                int cA = 0, cB = 0, cbA = 0, cbB = 0, cN = 0, crA = 0, crB = 0;
                for (int c = 0; c < ControlOffsetBreves.Length && movSpanOk; c++)
                {
                    long ct = movStart + (end - movStart + ControlOffsetBreves[c] * NoteValue.Breve) % movSpan;
                    long snapped = NextSliceStart(slices, ct);
                    if (snapped < 0) continue;
                    var (ca, cbass) = At(mov, snapped, suppress);
                    if (ca.Count == 0 && cbass == int.MaxValue) continue;
                    cN++;
                    int cbPc = cbass == int.MaxValue ? -1 : ((cbass % 12) + 12) % 12;
                    if (ca.Contains(witA)) { cA++; if (cbPc == witA) cbA++; }
                    if (ca.Contains(witB)) { cB++; if (cbPc == witB) cbB++; }
                    // the resolution question asked at a displaced attack: does a voice
                    // holding the predicted pitch class move onto one of THIS third's two
                    // notes there? Same pitch classes, different music.
                    if (ResolvedInto(mov, snapped, witA, low, high, suppress)) crA++;
                    if (ResolvedInto(mov, snapped, witB, low, high, suppress)) crB++;
                }

                rows.Add(new Bare(mov.RelPath, start, end - start, low, high, bassPc,
                    bassPc == high, d is 4 or 8, witA, witB, nearCad,
                    Verdict(prev?.Pcs, witA, witB), Verdict(next?.Pcs, witA, witB),
                    Verdict(win, witA, witB), compA, compB, control,
                    arrA, arrB, bassA, bassB, resA, resB, bassOut, hasNext,
                    cA, cB, cbA, cbB, cN, crA, crB));

                i = j;
            }
            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{rows.Count:N0} bare thirds and sixths");
        WriteCsv(rows);
        string md = Report(rows, soundingTicks, bareTicks, movs.Count);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "BARE_THIRD_CONTEXT.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    static int Fold(int d) { d = ((d % 12) + 12) % 12; return d > 6 ? d - 12 : d; }

    /// <summary>What the voices are doing at tick <paramref name="t"/>, with the C82 ornament
    /// removal honoured: the pitch classes ATTACKED exactly there, and the lowest sounding
    /// pitch. `int.MaxValue` for the bass means nothing is sounding.</summary>
    static (HashSet<int> AttackPcs, int BassPitch) At(Movement mov, long t, HashSet<(int, int)> sup)
    {
        var atk = new HashSet<int>();
        int bass = int.MaxValue;
        for (int vi = 0; vi < mov.Voices.Count; vi++)
        {
            var v = mov.Voices[vi];
            int idx = v.IndexOfNoteAt(t);
            if (idx < 0 || sup.Contains((vi, idx))) continue;
            var n = v.Notes[idx];
            if (n.Pitch < bass) bass = n.Pitch;
            if (n.OnTick == t) atk.Add(((n.Pitch % 12) + 12) % 12);
        }
        return (atk, bass);
    }

    /// <summary>True when a voice sounding <paramref name="witPc"/> immediately before
    /// <paramref name="t"/> moves at <paramref name="t"/> onto one of the bare third's own
    /// two pitch classes. This is the departure half of the voice-leading test: the
    /// candidate's predicted tone was there and RESOLVED into the third, rather than merely
    /// having been in the vicinity. Internal: RootTrace's alongside distribution (C81 sixth
    /// amendment) is keyed by this same departure event, so both probes must read it with
    /// one definition.</summary>
    internal static bool ResolvedInto(Movement mov, long t, int witPc, int low, int high, HashSet<(int, int)> sup)
    {
        for (int vi = 0; vi < mov.Voices.Count; vi++)
        {
            var v = mov.Voices[vi];
            int before = v.IndexOfNoteAt(t - 1);
            if (before < 0 || sup.Contains((vi, before))) continue;
            if (((v.Notes[before].Pitch % 12) + 12) % 12 != witPc) continue;
            int now = v.IndexOfNoteAt(t);
            if (now < 0 || now == before || sup.Contains((vi, now))) continue;
            if (v.Notes[now].OnTick != t) continue;
            int pc = ((v.Notes[now].Pitch % 12) + 12) % 12;
            if (pc == low || pc == high) return true;
        }
        return false;
    }

    /// <summary>The start tick of the first slice at or after <paramref name="t"/>, so a
    /// displaced control lands on a real attack rather than in the middle of one.
    /// Internal: shared with RootTrace's alongside-distribution control.</summary>
    internal static long NextSliceStart(List<Slice> sl, long t)
    {
        int lo = 0, hi = sl.Count - 1, idx = -1;
        while (lo <= hi) { int m = (lo + hi) / 2; if (sl[m].Start < t) lo = m + 1; else { idx = m; hi = m - 1; } }
        return idx < 0 ? -1 : sl[idx].Start;
    }

    /// <summary>The pitch classes lying within a semibreve either side of the span
    /// [<paramref name="s"/>, <paramref name="e"/>], by the same rule the observed window
    /// uses: contiguous slices only, so a rest ends the neighbourhood, and the span's own
    /// content excluded. Used for the displaced control windows.</summary>
    static HashSet<int> WindowPcs(List<Slice> sl, long s, long e)
    {
        var set = new HashSet<int>();
        if (sl.Count == 0) return set;
        int lo = 0, hi = sl.Count - 1, idx = sl.Count - 1;
        while (lo <= hi) { int m = (lo + hi) / 2; if (sl[m].End <= s) lo = m + 1; else { idx = m; hi = m - 1; } }
        for (int k = idx - 1; k >= 0 && sl[k].ContiguousWith(sl[k + 1])
                              && s - sl[k].Start <= NoteValue.Semibreve; k--)
            foreach (int pc in sl[k].Pcs) set.Add(pc);
        int j = idx;
        while (j + 1 < sl.Count && sl[j].End <= e) j++;
        for (int k = j + 1; k < sl.Count && sl[k - 1].ContiguousWith(sl[k])
                            && sl[k].End - e <= NoteValue.Semibreve; k++)
            foreach (int pc in sl[k].Pcs) set.Add(pc);
        return set;
    }

    /// <summary>Which reading a neighbouring pitch-class collection supports: the one whose
    /// predicted pitch class is there and whose rival's is not.</summary>
    static string Verdict(IEnumerable<int>? pcs, int witA, int witB)
    {
        if (pcs is null) return "no neighbour";
        var set = pcs.ToHashSet();
        bool a = set.Contains(witA), b = set.Contains(witB);
        return a && b ? "both" : a ? "sounding-root" : b ? "absent-root" : "neither";
    }

    static string Report(List<Bare> rows, long soundingTicks, long bareTicks, int movCount)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double n, double d) => d > 0 ? $"{100.0 * n / d:0.0}%" : "—";

        L("# Does context settle the bare third?");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run third-context`), " +
          "2026-09-02. Ruling C83: root ambiguity has two kinds — a small candidate set that " +
          "context could settle, and a flat one where the best case is too weak to mean " +
          "anything. This probe asks which kind the bare third belongs to. It decides nothing; " +
          "the ruling on C81's sounding-root rule is his.");
        L();
        L("**The test.** A bare third has two readings and each predicts one absent pitch class. " +
          "For `{G, B}`: the SOUNDING-ROOT reading is G major and predicts a D; the ABSENT-ROOT " +
          "reading is E minor and predicts an E. A neighbouring sonority supports a reading when " +
          "it contains that reading's predicted pitch class and not the rival's.");
        L();
        L("**The incidental dissonance is removed first (C82)**, so no passing tone can act as a " +
          "witness for either reading.");
        L();

        L("## 1. Census");
        L();
        L($"- Movements: {movCount:N0}. Bare thirds and sixths: **{rows.Count:N0}**, " +
          $"occupying {Pct(bareTicks, soundingTicks)} of sounding time.");
        L($"- Median duration: {Median(rows.Select(r => r.Dur / (double)NoteValue.Tpq)):0.##} quarters; " +
          $"{Pct(rows.Count(r => r.Dur <= NoteValue.Semiminim), rows.Count)} last a semiminim or less.");
        L($"- The third is in the bass in {Pct(rows.Count(r => !r.SixthInBass), rows.Count)}, " +
          $"the sixth in {Pct(rows.Count(r => r.SixthInBass), rows.Count)}.");
        L($"- Major third {Pct(rows.Count(r => r.MajorThird), rows.Count)}, " +
          $"minor third {Pct(rows.Count(r => !r.MajorThird), rows.Count)}.");
        L($"- Within a breve of a completed suspension cadence: {Pct(rows.Count(r => r.NearCadence), rows.Count)}.");
        L();

        L("## 2. What the neighbours say");
        L();
        L("Each column is a share of all bare thirds. `both` = both predicted pitch classes are " +
          "present, so the neighbour does not discriminate; `neither` = the neighbour is silent " +
          "on the question.");
        L();
        L("| neighbourhood | sounding-root | absent-root | both | neither | no neighbour |");
        L("|---|---|---|---|---|---|");
        void Row(string label, Func<Bare, string> f, List<Bare> g)
        {
            L($"| {label} | " + string.Join(" | ", new[]
                { "sounding-root", "absent-root", "both", "neither", "no neighbour" }
                .Select(v => Pct(g.Count(r => f(r) == v), g.Count))) + " |");
        }
        Row("the sonority before", r => r.Prev, rows);
        Row("the sonority after", r => r.Next, rows);
        Row("everything within a semibreve", r => r.Window, rows);
        L();

        var settledPrev = rows.Where(r => r.Prev is "sounding-root" or "absent-root").ToList();
        var settledNext = rows.Where(r => r.Next is "sounding-root" or "absent-root").ToList();
        var settledWin = rows.Where(r => r.Window is "sounding-root" or "absent-root").ToList();
        L("**The two numbers to read.** How often context settles the case at all, and which way " +
          "it settles when it does:");
        L();
        L("| neighbourhood | settles the case | of those, the ABSENT-root reading |");
        L("|---|---|---|");
        L($"| the sonority before | {Pct(settledPrev.Count, rows.Count)} | {Pct(settledPrev.Count(r => r.Prev == "absent-root"), settledPrev.Count)} |");
        L($"| the sonority after | {Pct(settledNext.Count, rows.Count)} | {Pct(settledNext.Count(r => r.Next == "absent-root"), settledNext.Count)} |");
        L($"| everything within a semibreve | {Pct(settledWin.Count, rows.Count)} | {Pct(settledWin.Count(r => r.Window == "absent-root"), settledWin.Count)} |");
        L();

        L("## 3. Direct completion — the music supplies the missing note itself");
        L();
        L("The next sonority is this same third with one of the two predicted pitch classes " +
          "added, and nothing else.");
        L();
        int compAny = rows.Count(r => r.CompletedA || r.CompletedB);
        L($"- Completed one way or the other: {Pct(compAny, rows.Count)} of all bare thirds.");
        L($"- Completed as the SOUNDING-ROOT reading (the fifth arrives): {Pct(rows.Count(r => r.CompletedA), rows.Count)}.");
        L($"- Completed as the ABSENT-ROOT reading (the missing root arrives below): {Pct(rows.Count(r => r.CompletedB), rows.Count)}.");
        L($"- Of those completed at all, the absent-root share: {Pct(rows.Count(r => r.CompletedB), compAny)}.");
        L();

        L("## 4. Does position carry the resolution?");
        L();
        L("The same pitch-class pair in two positions: the third in the bass, and the sixth in " +
          "the bass. If these resolve differently, position is doing the work.");
        L();
        L("| position | count | settles (window) | of those, absent-root | completed | of those, absent-root |");
        L("|---|---|---|---|---|---|");
        foreach (bool sixth in new[] { false, true })
        {
            var g = rows.Where(r => r.SixthInBass == sixth).ToList();
            var sw = g.Where(r => r.Window is "sounding-root" or "absent-root").ToList();
            int ca = g.Count(r => r.CompletedA || r.CompletedB);
            L($"| {(sixth ? "sixth in the bass" : "third in the bass")} | {g.Count:N0} | " +
              $"{Pct(sw.Count, g.Count)} | {Pct(sw.Count(r => r.Window == "absent-root"), sw.Count)} | " +
              $"{Pct(ca, g.Count)} | {Pct(g.Count(r => r.CompletedB), ca)} |");
        }
        L();
        L("The same split by the quality of the third itself:");
        L();
        L("| third | count | settles (window) | of those, absent-root |");
        L("|---|---|---|---|");
        foreach (bool maj in new[] { true, false })
        {
            var g = rows.Where(r => r.MajorThird == maj).ToList();
            var sw = g.Where(r => r.Window is "sounding-root" or "absent-root").ToList();
            L($"| {(maj ? "major" : "minor")} | {g.Count:N0} | {Pct(sw.Count, g.Count)} | " +
              $"{Pct(sw.Count(r => r.Window == "absent-root"), sw.Count)} |");
        }
        L();

        L("## 5. Near a cadence against elsewhere");
        L();
        L("| where | count | settles (window) | of those, absent-root | sixth in the bass |");
        L("|---|---|---|---|---|");
        foreach (bool near in new[] { true, false })
        {
            var g = rows.Where(r => r.NearCadence == near).ToList();
            var sw = g.Where(r => r.Window is "sounding-root" or "absent-root").ToList();
            L($"| {(near ? "within a breve of a cadence" : "elsewhere")} | {g.Count:N0} | " +
              $"{Pct(sw.Count, g.Count)} | {Pct(sw.Count(r => r.Window == "absent-root"), sw.Count)} | " +
              $"{Pct(g.Count(r => r.SixthInBass), g.Count)} |");
        }
        L();

        L("## 6. The base-rate control");
        L();
        L("A witness being present next to a bare third means nothing until it is compared " +
          "against how often that pitch class turns up anyway. The control applies the " +
          "IDENTICAL window rule — a semibreve either side, contiguous slices only, the span's " +
          "own content excluded — at four displaced positions in the same movement, 4, 8, 12 " +
          "and 16 breves away, wrapped. Same piece, same pitch-class pair, same window shape, " +
          "different music. Fixed offsets rather than random ones, so the probe stays " +
          "deterministic; four of them so a single offset cannot land on the music's own " +
          "periodicity.");
        L();
        var ctrlAll = rows.SelectMany(r => r.Control).ToList();
        string[] cats = { "sounding-root", "absent-root", "both", "neither" };
        L("| verdict | observed, adjacent window | control, displaced window | lift |");
        L("|---|---|---|---|");
        foreach (string cat in cats)
        {
            double obs = 100.0 * rows.Count(r => r.Window == cat) / rows.Count;
            double ctl = 100.0 * ctrlAll.Count(v => v == cat) / ctrlAll.Count;
            L($"| {cat} | {obs:0.0}% | {ctl:0.0}% | {(ctl > 0 ? $"{obs / ctl:0.00}" : "—")} |");
        }
        L();
        L("A lift of 1.00 means the adjacent music says exactly what any other stretch of the " +
          "same piece would say — the witness is there at its ordinary rate and carries no " +
          "information about this sonority. Above 1 is evidence, below 1 is evidence against.");
        L();
        L("The same control, split by the quality of the third — the split §4 could not be " +
          "trusted on:");
        L();
        L("| third | verdict | observed | control | lift |");
        L("|---|---|---|---|---|");
        foreach (bool maj in new[] { true, false })
        {
            var g = rows.Where(r => r.MajorThird == maj).ToList();
            var gc = g.SelectMany(r => r.Control).ToList();
            foreach (string cat in new[] { "sounding-root", "absent-root" })
            {
                double obs = 100.0 * g.Count(r => r.Window == cat) / g.Count;
                double ctl = 100.0 * gc.Count(v => v == cat) / gc.Count;
                L($"| {(maj ? "major" : "minor")} | {cat} | {obs:0.0}% | {ctl:0.0}% | {(ctl > 0 ? $"{obs / ctl:0.00}" : "—")} |");
            }
        }
        L();
        L("**What §6 does to §§2–5.** The raw settling rates do not survive the control. The " +
          "adjacent window supports the sounding-root reading at essentially the rate any other " +
          "stretch of the same piece would (lift 1.02) and supports the absent-root reading LESS " +
          "often than chance (0.87), while the uninformative verdicts are the ones that move — " +
          "`both` at 1.16 and `neither` at 0.71, which is only to say that music next door shares " +
          "more pitch classes than music far away. The major-against-minor gap in §4 is base rate " +
          "too: the lifts are 0.92 and 1.10 where the raw rates were 36.3% and 56.0%. On this " +
          "test, immediate context does not discriminate between the two readings. THAT IS A " +
          "RESULT ABOUT THIS TEST, not a proof that context cannot resolve a bare third: " +
          "'the witness pitch class is somewhere in the neighbourhood' is weak evidence in a " +
          "diatonic repertory where all seven pitch classes circulate constantly. A test built " +
          "on voice-leading — whether the voice that would carry the absent root actually arrives " +
          "on it, and what the bass does — has not been tried.");
        L();
        L("And split by which note is in the bass:");
        L();
        L("| position | verdict | observed | control | lift |");
        L("|---|---|---|---|---|");
        foreach (bool sixth in new[] { false, true })
        {
            var g = rows.Where(r => r.SixthInBass == sixth).ToList();
            var gc = g.SelectMany(r => r.Control).ToList();
            foreach (string cat in new[] { "sounding-root", "absent-root" })
            {
                double obs = 100.0 * g.Count(r => r.Window == cat) / g.Count;
                double ctl = 100.0 * gc.Count(v => v == cat) / gc.Count;
                L($"| {(sixth ? "sixth in the bass" : "third in the bass")} | {cat} | {obs:0.0}% | {ctl:0.0}% | {(ctl > 0 ? $"{obs / ctl:0.00}" : "—")} |");
            }
        }
        L();

        L("## 7. The voice-leading test");
        L();
        L("§6 killed the presence test: asking whether a witness pitch class is somewhere in " +
          "the neighbourhood is nearly uninformative in a repertory where all seven circulate. " +
          "This asks what a VOICE actually does with it. Three questions per bare third, each " +
          "against the same displaced-attack control:");
        L();
        L("- **Arrival** — at the attack that ends the bare third, does a voice arrive on the " +
          "predicted pitch class?");
        L("- **The bass arrival** — is that arriving voice the lowest one? For the absent-root " +
          "reading this is the decisive case: the missing root turning up underneath makes the " +
          "bare third the upper part of that sonority.");
        L("- **Resolution into the third** — did a voice sounding the predicted pitch class " +
          "immediately before move onto one of the third's own two notes? That is the departure " +
          "half: the tone was there and gave way to the third.");
        L();
        var withNext = rows.Where(r => r.HasNext).ToList();
        double ctlN = rows.Sum(r => (double)r.CtrlSamples);
        L("| test | sounding-root reading | control | lift | absent-root reading | control | lift |");
        L("|---|---|---|---|---|---|---|");
        double oArrA = 100.0 * withNext.Count(r => r.ArrivesA) / withNext.Count;
        double oArrB = 100.0 * withNext.Count(r => r.ArrivesB) / withNext.Count;
        double cArrA = 100.0 * rows.Sum(r => r.CtrlArrivesA) / ctlN;
        double cArrB = 100.0 * rows.Sum(r => r.CtrlArrivesB) / ctlN;
        double oBasA = 100.0 * withNext.Count(r => r.BassArrivesA) / withNext.Count;
        double oBasB = 100.0 * withNext.Count(r => r.BassArrivesB) / withNext.Count;
        double cBasA = 100.0 * rows.Sum(r => r.CtrlBassA) / ctlN;
        double cBasB = 100.0 * rows.Sum(r => r.CtrlBassB) / ctlN;
        string Lift(double o, double c) => c > 0 ? $"{o / c:0.00}" : "—";
        L($"| a voice arrives on it | {oArrA:0.0}% | {cArrA:0.0}% | {Lift(oArrA, cArrA)} | {oArrB:0.0}% | {cArrB:0.0}% | {Lift(oArrB, cArrB)} |");
        L($"| the BASS arrives on it | {oBasA:0.0}% | {cBasA:0.0}% | {Lift(oBasA, cBasA)} | {oBasB:0.0}% | {cBasB:0.0}% | {Lift(oBasB, cBasB)} |");
        double oResA = 100.0 * rows.Count(r => r.ResolvedFromA) / rows.Count;
        double oResB = 100.0 * rows.Count(r => r.ResolvedFromB) / rows.Count;
        double cResA = 100.0 * rows.Sum(r => r.CtrlResA) / ctlN;
        double cResB = 100.0 * rows.Sum(r => r.CtrlResB) / ctlN;
        L($"| it resolved into the third | {oResA:0.0}% | {cResA:0.0}% | {Lift(oResA, cResA)} | {oResB:0.0}% | {cResB:0.0}% | {Lift(oResB, cResB)} |");
        L();
        L($"Bare thirds with a following attack to measure: {withNext.Count:N0} of {rows.Count:N0}. " +
          $"Control samples: {ctlN:N0} displaced attacks in the same movements. The resolution " +
          "control asks the same question at those displaced attacks — does a voice holding the " +
          "predicted pitch class move onto THIS third's two notes there — so the same pitch " +
          "classes are tested against different music.");
        L();

        L("**Reading §7.** The two halves of the test answer differently, and only one of them " +
          "carries information. ARRIVAL is below chance for both readings — a bare third is not " +
          "typically completed by a voice turning up on either predicted pitch class, and the " +
          "bass does so least of all. DEPARTURE is far above chance for both: a bare third is " +
          "produced by a voice leaving a completing tone about five and a half times more often " +
          "than the same departure happens at a displaced attack for the sounding-root reading, " +
          "and about two and three-quarter times more often for the absent-root reading. So the " +
          "bare third is mostly a RESIDUE rather than a fragment awaiting completion; and both " +
          "readings are real, with the sounding-root reading about twice as strongly supported. " +
          "That is his C83 first kind — a small candidate set, both members viable, one better " +
          "supported — arrived at from the departure side rather than the arrival side.");
        L();

        L("## 8. What the bass does across the bare third");
        L();
        L("The bass's own directed pitch-class move out of the bare third, folded to −5..+6. " +
          "The move that would confirm the absent-root reading is the bass falling to the " +
          "predicted root; where the third is in the bass that is a fall of a third or a fourth " +
          "depending on the quality, so the table is split by what the bass is carrying.");
        L();
        L("| bass move | third in the bass | sixth in the bass |");
        L("|---|---|---|");
        var b3 = withNext.Where(r => !r.SixthInBass && r.BassOut != int.MinValue).ToList();
        var b6 = withNext.Where(r => r.SixthInBass && r.BassOut != int.MinValue).ToList();
        foreach (int f in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6 })
            L($"| {f:+0;-0;0} semitones | {Pct(b3.Count(r => r.BassOut == f), b3.Count)} | {Pct(b6.Count(r => r.BassOut == f), b6.Count)} |");
        L();
        L("| named move | third in the bass | sixth in the bass |");
        L("|---|---|---|");
        L($"| the bass moves ONTO the sounding-root reading's fifth | {Pct(b3.Count(r => (r.BassPc + r.BassOut + 12) % 12 == r.WitA), b3.Count)} | {Pct(b6.Count(r => (r.BassPc + r.BassOut + 12) % 12 == r.WitA), b6.Count)} |");
        L($"| the bass moves ONTO the absent-root reading's root | {Pct(b3.Count(r => (r.BassPc + r.BassOut + 12) % 12 == r.WitB), b3.Count)} | {Pct(b6.Count(r => (r.BassPc + r.BassOut + 12) % 12 == r.WitB), b6.Count)} |");
        L($"| the bass stays | {Pct(b3.Count(r => r.BassOut == 0), b3.Count)} | {Pct(b6.Count(r => r.BassOut == 0), b6.Count)} |");
        L();

        L("## 9. The voice-leading test near a cadence, and by quality");
        L();
        L("| group | count | a voice arrives on the sounding-root fifth | on the absent root | the BASS arrives on the absent root |");
        L("|---|---|---|---|---|");
        void VlRow(string label, List<Bare> g)
        {
            if (g.Count == 0) return;
            L($"| {label} | {g.Count:N0} | {Pct(g.Count(r => r.ArrivesA), g.Count)} | " +
              $"{Pct(g.Count(r => r.ArrivesB), g.Count)} | {Pct(g.Count(r => r.BassArrivesB), g.Count)} |");
        }
        VlRow("all", withNext);
        VlRow("major third", withNext.Where(r => r.MajorThird).ToList());
        VlRow("minor third", withNext.Where(r => !r.MajorThird).ToList());
        VlRow("third in the bass", withNext.Where(r => !r.SixthInBass).ToList());
        VlRow("sixth in the bass", withNext.Where(r => r.SixthInBass).ToList());
        VlRow("within a breve of a cadence", withNext.Where(r => r.NearCadence).ToList());
        VlRow("elsewhere", withNext.Where(r => !r.NearCadence).ToList());
        L();

        L("## Limitations");
        L("- A witness is only a pitch class present in a neighbouring sonority. It is not " +
          "evidence that the neighbour is functioning as the completion — a D next to `{G, B}` " +
          "may belong to something else entirely.");
        L("- The window reading pools everything within a semibreve on both sides, so it settles " +
          "more cases than the immediate neighbours and settles them on weaker evidence. The " +
          "three neighbourhoods are reported separately for that reason.");
        L("- Spelling is not read, so a diminished fourth spelled as a major third is one object " +
          "here with the major third.");
        L("- The incidental dissonance is removed first, so the probe cannot see whether an " +
          "ornament tone would have supplied a witness. That is C82's simplification working as " +
          "ruled, not an oversight.");
        L("- **§§2–5 carry no base-rate correction; §6 is the correction, and the two must be " +
          "read together.** The raw shares in §§2–5 count how often a witness is present, which " +
          "is not the same as how often its presence is informative: the two witnesses sit at " +
          "different distances below the third's lower note and those pitch classes do not occur " +
          "equally often in this repertory. Where §6's lift is near 1.00 the corresponding share " +
          "in §§2–5 is chance and should not be read as evidence.");
        L("- The control's displaced windows are drawn from the same movement, so they carry its " +
          "mode and its habits — which is the point — but a movement whose total span is shorter " +
          "than the offset wraps, and a wrapped window can land near the occurrence it controls " +
          "for. Four offsets limit that; they do not abolish it.");
        L("- Nothing here rules on C81. It reports which of C83's two kinds the bare third " +
          "belongs to, so the ruling can be made against numbers.");
        return sb.ToString();
    }

    static double Median(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        if (l.Count == 0) return 0;
        return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2.0;
    }

    static void WriteCsv(List<Bare> rows)
    {
        using var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "bare_third_context.csv"));
        w.WriteLine("File,Start,DurQuarters,LowPc,HighPc,BassPc,SixthInBass,MajorThird," +
                    "WitnessSoundingRoot,WitnessAbsentRoot,NearCadence,Prev,Next,Window," +
                    "CompletedSoundingRoot,CompletedAbsentRoot,Control4,Control8,Control12,Control16");
        int n = 0;
        foreach (var r in rows)
        {
            if (n++ % 8 != 0) continue;
            w.WriteLine($"\"{r.File}\",{r.Start},{r.Dur / (double)NoteValue.Tpq:0.###},{r.Low},{r.High}," +
                        $"{r.BassPc},{r.SixthInBass},{r.MajorThird},{r.WitA},{r.WitB},{r.NearCadence}," +
                        $"{r.Prev},{r.Next},{r.Window},{r.CompletedA},{r.CompletedB}," +
                        string.Join(",", r.Control));
        }
    }

    static Dictionary<string, List<long>> LoadAnchorTicks()
    {
        var map = new Dictionary<string, List<long>>();
        string path = Path.Combine(CorpusPaths.ResultsDir, "cadences.csv");
        var lines = File.ReadAllLines(path);
        var head = SplitCsv(lines[0].TrimStart('﻿'));
        int iFile = Array.IndexOf(head, "File"), iTick = Array.IndexOf(head, "Tick");
        int iSusp = Array.IndexOf(head, "Susp"), iEvaded = Array.IndexOf(head, "Evaded");
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f[iSusp] == "None" || f[iEvaded] == "True") continue;
            if (!map.TryGetValue(f[iFile], out var l)) map[f[iFile]] = l = new List<long>();
            l.Add(long.Parse(f[iTick]));
        }
        foreach (var l in map.Values) l.Sort();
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
}
