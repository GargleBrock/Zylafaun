using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

/// <summary>One span of constant pitch content across all voices: from one attack-or-release
/// boundary to the next, with at least one voice sounding.</summary>
public sealed class Slice
{
    public long Start, Dur;
    public long End => Start + Dur;
    public int VoicesSounding, Attacks;      // Attacks = voices whose note begins exactly at Start
    public required int[] Pitches;           // sorted ascending, one per sounding voice
    public required int[] Pcs;               // distinct pitch classes, sorted
    public string Class = "";                // U | D-open | D-imperfect | D-dissonant | T | X
    public string Quality = "";              // maj | min | dim | aug (T only)
    public int RootPc = -1;                  // T only
    public string Inversion = "";            // root | first | second (T only)
    public bool IsTriad => Class == "T";
    public bool ContiguousWith(Slice next) => next.Start == End;
}

/// <summary>A maximal chain of contiguous slices that are each a complete triad (roots may change).</summary>
public sealed class TriadRun
{
    public required string File;
    public long Start, End;
    public long Dur => End - Start;
    public int SliceCount, DistinctRoots, ChordChanges;
    public double MeanVoices;                // time-weighted
    public string PrecedeClass = "start", FollowClass = "end";
    public bool NearCadence;                 // a suspension-cadence arrival within the run's last half note or the half note after it
    public int FirstSliceIndex;
}

public sealed class TextureMetrics
{
    public double AttackDensity;             // attack events per whole note (768 ticks)
    public double MeanSimultaneity;          // mean voices attacking per attack event
    public double Simul3Share;               // share of attack events where >= 3 voices attack together
    public double Simul4Share;
    public double MeanVoices;                // time-weighted voices sounding over the window (silence = 0)
    public int Events;
    public bool Valid;
}

public static class SonorityAnalyzer
{
    static readonly (int[] pat, string qual)[] TriadPatterns =
    {
        (new[] { 0, 4, 7 }, "maj"),
        (new[] { 0, 3, 7 }, "min"),
        (new[] { 0, 3, 6 }, "dim"),
        (new[] { 0, 4, 8 }, "aug"),
    };

    /// <summary>The movement's slice stream. <paramref name="suppressed"/> holds (voice index,
    /// note index) pairs to treat as if they were not sounding — the ornament-removal reading of
    /// the transition table (spec Part 2f). Boundaries still come from every note including the
    /// suppressed ones, so a run's edges land where the music's attacks are; a slice left with no
    /// sounding pitch is dropped, as a silent one always was.</summary>
    /// <param name="leftOutOver">D598 sixth amendment: notes left out of the sonority over a part
    /// of their length only (a suspended note while its dissonance lasts), each with the
    /// stretches in ticks, From inclusive, To exclusive. A stretch's ends are slice boundaries
    /// too. Null = none.</param>
    public static List<Slice> BuildSlices(Movement mov, HashSet<(int Voice, int Note)>? suppressed = null,
        IReadOnlyDictionary<(int Voice, int Note), List<(long From, long To)>>? leftOutOver = null)
    {
        var bounds = new SortedSet<long>();
        foreach (var v in mov.Voices)
            foreach (var n in v.Notes) { bounds.Add(n.OnTick); bounds.Add(n.OffTick); }
        if (leftOutOver is not null)
            foreach (var stretches in leftOutOver.Values)
                foreach (var (from, to) in stretches) { bounds.Add(from); bounds.Add(to); }
        var bl = bounds.ToList();
        var slices = new List<Slice>();
        for (int i = 0; i + 1 < bl.Count; i++)
        {
            long t = bl[i], t2 = bl[i + 1];
            var pitches = new List<int>(); int attacks = 0;
            for (int vi = 0; vi < mov.Voices.Count; vi++)
            {
                var v = mov.Voices[vi];
                int idx = v.IndexOfNoteAt(t);
                if (idx < 0) continue;
                if (suppressed is not null && suppressed.Contains((vi, idx))) continue;
                if (leftOutOver is not null && leftOutOver.TryGetValue((vi, idx), out var stretches)
                    && stretches.Any(x => x.From <= t && t < x.To)) continue;
                var n = v.Notes[idx];
                pitches.Add(n.Pitch); if (n.OnTick == t) attacks++;
            }
            if (pitches.Count == 0) continue;
            pitches.Sort();
            var pcs = pitches.Select(p => ((p % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
            var s = new Slice
            {
                Start = t, Dur = t2 - t,
                VoicesSounding = pitches.Count, Attacks = attacks,
                Pitches = pitches.ToArray(), Pcs = pcs,
            };
            Classify(s);
            slices.Add(s);
        }
        return slices;
    }

    static void Classify(Slice s)
    {
        int n = s.Pcs.Length;
        if (n == 1) { s.Class = "U"; return; }
        if (n == 2)
        {
            int ic = Ic(s.Pcs[1] - s.Pcs[0]);
            s.Class = ic == 5 ? "D-open" : ic is 3 or 4 ? "D-imperfect" : "D-dissonant";
            return;
        }
        if (n == 3)
        {
            foreach (var root in s.Pcs)
                foreach (var (pat, qual) in TriadPatterns)
                {
                    if (s.Pcs.Contains((root + pat[1]) % 12) && s.Pcs.Contains((root + pat[2]) % 12))
                    {
                        s.Class = "T"; s.Quality = qual; s.RootPc = root;
                        int bassPc = ((s.Pitches[0] % 12) + 12) % 12;
                        s.Inversion = bassPc == root ? "root"
                            : bassPc == (root + pat[1]) % 12 ? "first" : "second";
                        return;
                    }
                }
            s.Class = "X";
            return;
        }
        s.Class = "X";   // 4+ distinct pitch classes always carry a dissonant pair in this repertory
    }

    public static int Ic(int d) { d = ((d % 12) + 12) % 12; return Math.Min(d, 12 - d); }

    /// <summary>Which triad members (0=root, 1=third, 2=fifth) sound more than once.</summary>
    public static (int rootCount, int thirdCount, int fifthCount) MemberCounts(Slice s)
    {
        int pat3 = s.Quality == "maj" || s.Quality == "aug" ? 4 : 3;
        int r = 0, t = 0, f = 0;
        foreach (var p in s.Pitches)
        {
            int rel = (((p % 12) - s.RootPc) % 12 + 12) % 12;
            if (rel == 0) r++;
            else if (rel == pat3) t++;
            else f++;
        }
        return (r, t, f);
    }

    public static List<TriadRun> BuildRuns(Movement mov, List<Slice> slices)
    {
        var runs = new List<TriadRun>();
        int i = 0;
        while (i < slices.Count)
        {
            if (!slices[i].IsTriad) { i++; continue; }
            int j = i;
            while (j + 1 < slices.Count && slices[j + 1].IsTriad && slices[j].ContiguousWith(slices[j + 1])) j++;
            var seg = slices.GetRange(i, j - i + 1);
            var run = new TriadRun
            {
                File = mov.RelPath,
                Start = seg[0].Start,
                End = seg[^1].End,
                SliceCount = seg.Count,
                DistinctRoots = seg.Select(s => s.RootPc).Distinct().Count(),
                ChordChanges = Enumerable.Range(1, seg.Count - 1)
                    .Count(k => seg[k].RootPc != seg[k - 1].RootPc || seg[k].Quality != seg[k - 1].Quality),
                MeanVoices = seg.Sum(s => (double)s.VoicesSounding * s.Dur) / seg.Sum(s => s.Dur),
                FirstSliceIndex = i,
            };
            if (i > 0)
                run.PrecedeClass = slices[i - 1].ContiguousWith(slices[i]) ? slices[i - 1].Class : "silence";
            if (j + 1 < slices.Count)
                run.FollowClass = slices[j].ContiguousWith(slices[j + 1]) ? slices[j + 1].Class : "silence";
            runs.Add(run);
            i = j + 1;
        }
        return runs;
    }

    /// <summary>Runs of triads tolerating brief non-triad interruptions: a chain may bridge over
    /// contiguous non-triad tissue totaling no more than maxBridge ticks at a time (a passing
    /// eighth does not break the block). Returns (start, end, net triad ticks) per tolerant run.</summary>
    /// <summary>Triad runs that survive a short non-triad interruption. The bridge is one
    /// SEMIMINIM: the documented intention is that a passing semiminim does not break a chordal
    /// block. It was written 96 ticks, a semiminim of the old 4/4 transcription and a fusa in
    /// original values — and fusae are 1.4% of the corpus, so the measurement collapsed onto the
    /// strict one and said nothing (ISS-164, the defect the issue calls known dead).</summary>
    public static List<(long Start, long End, long TriadTicks)> BuildTolerantRuns(List<Slice> slices, long maxBridge = NoteValue.Semiminim)
    {
        var runs = new List<(long, long, long)>();
        int i = 0;
        while (i < slices.Count)
        {
            if (!slices[i].IsTriad) { i++; continue; }
            long start = slices[i].Start, triadTicks = 0;
            int j = i;
            while (true)
            {
                triadTicks += slices[j].Dur;
                // try to extend: contiguous triad, or a short contiguous non-triad bridge then a triad
                if (j + 1 < slices.Count && slices[j].ContiguousWith(slices[j + 1]) && slices[j + 1].IsTriad) { j++; continue; }
                int k = j; long bridge = 0; bool bridged = false;
                while (k + 1 < slices.Count && slices[k].ContiguousWith(slices[k + 1]) && !slices[k + 1].IsTriad && bridge + slices[k + 1].Dur <= maxBridge)
                { k++; bridge += slices[k].Dur; }
                if (k > j && k + 1 < slices.Count && slices[k].ContiguousWith(slices[k + 1]) && slices[k + 1].IsTriad)
                { j = k + 1; bridged = true; }
                if (!bridged) break;
            }
            runs.Add((start, slices[j].End, triadTicks));
            i = j + 1;
        }
        return runs;
    }

    /// <summary>Texture over [from, to): attack events and voice density, computed from the slice stream.</summary>
    public static TextureMetrics Measure(List<Slice> slices, long from, long to)
    {
        var m = new TextureMetrics();
        long len = to - from;
        if (len < 384) return m;                    // window too short to say anything
        var events = new List<int>();
        double voiceTime = 0;
        foreach (var s in slices)
        {
            if (s.End <= from || s.Start >= to) continue;
            long ov = Math.Min(s.End, to) - Math.Max(s.Start, from);
            voiceTime += (double)s.VoicesSounding * ov;
            if (s.Attacks > 0 && s.Start >= from && s.Start < to) events.Add(s.Attacks);
        }
        m.Events = events.Count;
        m.AttackDensity = events.Count / (len / 768.0);
        m.MeanSimultaneity = events.Count > 0 ? events.Average() : 0;
        m.Simul3Share = events.Count > 0 ? events.Count(e => e >= 3) / (double)events.Count : 0;
        m.Simul4Share = events.Count > 0 ? events.Count(e => e >= 4) / (double)events.Count : 0;
        m.MeanVoices = voiceTime / len;
        m.Valid = events.Count > 0;
        return m;
    }
}
