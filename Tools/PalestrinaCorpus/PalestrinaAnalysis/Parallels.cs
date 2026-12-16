namespace PalestrinaAnalysis;

/// <summary>Motion types and parallel intervals per voice pair. A motion event = two consecutive
/// distinct dyad states of a pair where BOTH voices changed pitch. Intervals are folded mod 12,
/// so 10ths count with 3rds and 12ths with 5ths.</summary>
public sealed class PairMotionStats
{
    public required string File, Upper, Lower;
    public int Parallel3, Parallel4, Parallel6, Parallel5, Parallel8, ParallelUnison, ParallelOther;
    public int Similar, Contrary, BothMoved, Oblique;
    public int HiddenPerfect;                 // similar motion INTO a perfect interval with the upper voice leaping
    public List<(long tick, int iv, int pU, int pL)> PerfectParallels = new();
    public List<int> Parallel36RunLengths = new();
}

public static class ParallelAnalyzer
{
    public static List<PairMotionStats> Analyze(Movement mov)
    {
        var result = new List<PairMotionStats>();
        var voices = mov.Voices;
        for (int a = 0; a < voices.Count; a++)
            for (int b = a + 1; b < voices.Count; b++)
            {
                var up = voices[a]; var lo = voices[b];
                var st = new PairMotionStats { File = mov.RelPath, Upper = up.Name, Lower = lo.Name };

                var ticks = new SortedSet<long>();
                foreach (var n in up.Notes) { ticks.Add(n.OnTick); ticks.Add(n.OffTick); }
                foreach (var n in lo.Notes) { ticks.Add(n.OnTick); ticks.Add(n.OffTick); }

                (int u, int l)? prev = null;
                int run36 = 0;
                foreach (var t in ticks)
                {
                    var nu = up.NoteAt(t); var nl = lo.NoteAt(t);
                    if (nu == null || nl == null) { prev = null; EndRun(st, ref run36); continue; }
                    var cur = (u: nu.Pitch, l: nl.Pitch);
                    if (prev == null) { prev = cur; continue; }
                    if (cur == prev.Value) continue;
                    int du = cur.u - prev.Value.u, dl = cur.l - prev.Value.l;
                    if (du == 0 || dl == 0) { st.Oblique++; prev = cur; EndRun(st, ref run36); continue; }
                    st.BothMoved++;
                    // fold the ACTUAL sounding interval: crossed voices give a negative difference,
                    // and a crossed 4th must not read as a 5th
                    int ivPrev = Mod12(Math.Abs(prev.Value.u - prev.Value.l)), ivCur = Mod12(Math.Abs(cur.u - cur.l));
                    bool same = Math.Sign(du) == Math.Sign(dl);
                    if (same && ivPrev == ivCur)
                    {
                        switch (ivCur)
                        {
                            case 3 or 4: st.Parallel3++; run36++; break;
                            case 8 or 9: st.Parallel6++; run36++; break;
                            case 5: st.Parallel4++; EndRun(st, ref run36); break;
                            case 7: st.Parallel5++; st.PerfectParallels.Add((t, 7, cur.u, cur.l)); EndRun(st, ref run36); break;
                            case 0:
                                // literal unison doubling (two voices on one line) is a texture device,
                                // not the voice-leading event "parallel octaves" — count it apart
                                if (cur.u == cur.l && prev.Value.u == prev.Value.l) st.ParallelUnison++;
                                else { st.Parallel8++; st.PerfectParallels.Add((t, 0, cur.u, cur.l)); }
                                EndRun(st, ref run36);
                                break;
                            default: st.ParallelOther++; EndRun(st, ref run36); break;
                        }
                    }
                    else
                    {
                        if (same)
                        {
                            st.Similar++;
                            if ((ivCur == 7 || (ivCur == 0 && cur.u != cur.l)) && Math.Abs(du) > 2) st.HiddenPerfect++;
                        }
                        else st.Contrary++;
                        EndRun(st, ref run36);
                    }
                    prev = cur;
                }
                EndRun(st, ref run36);
                result.Add(st);
            }
        return result;
    }

    static void EndRun(PairMotionStats st, ref int run)
    {
        if (run >= 2) st.Parallel36RunLengths.Add(run);
        run = 0;
    }

    static int Mod12(int v) => ((v % 12) + 12) % 12;
}
