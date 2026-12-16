namespace PalestrinaAnalysis;

/// <summary>Soprano–bass CONTRARY motion by phrase and by movement (2026-10-29) — item C2 of the
/// counterpoint thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`: the C94 third amendment names
/// contrary motion to a named partner the commoner relational goal ("the soprano moving in
/// contrary motion to the bass"), and the planner needs its rate over a goal's span.
///
/// THE READING (each choice named, so it can be changed):
/// - THE PAIR is the top and bottom voice by mean pitch (§3.0's outer-top and outer-bottom); the
///   pair of the written top and bottom staves (<see cref="VoicePart.ScoreIndex"/>) is counted
///   beside it, by movement. Movements of two voices or more.
/// - A TRANSITION is §8.2's (<see cref="ParallelAnalyzer"/>, the same loop): at every note boundary
///   of either voice where both sound, the pair's dyad changes; a rest in either voice breaks the
///   chain, a restruck pitch is no change. OBLIQUE = one voice changes pitch; BOTH MOVED = both do,
///   and then CONTRARY = opposite directions (EXPANDING = the top up, the bottom down), or similar:
///   a parallel imperfect consonance (a third, folded, after a third or a sixth after a sixth,
///   major or minor — §8.2's ordinary sense, not section 10's same-size count), a parallel perfect
///   interval, or other similar motion.
/// - A transition belongs to the frame holding its tick. THE FRAMES: each PHRASE of the top voice
///   (§22's, four notes or more, first onset to last note's end) — the span of a goal on the
///   soprano; each SPAN between structural cadences (§22's arrivals, as in §29); the MOVEMENT.
/// - A frame's CONTRARY SHARE = contrary ÷ both-moved; the report tables it for frames with four
///   both-moved transitions or more (fewer give shares of 0, ⅓, ½ … that are noise), and counts
///   the rest.</summary>
public static class OuterContrary
{
    public sealed class Row
    {
        public required string File, Frame, Upper, Lower;
        public int VoiceCount, Measure, Transitions, Oblique, BothMoved, Contrary, Expanding, Parallel36, ParallelPerfect, OtherSimilar;
        public long StartTick, EndTick;
        public bool Cadence;
        public double Share => BothMoved == 0 ? double.NaN : Contrary / (double)BothMoved;
    }

    /// <summary>One both-sounding dyad change of a pair, at its tick.</summary>
    public readonly record struct Move(long Tick, bool Oblique, bool Contrary, bool Expanding, bool Parallel36, bool ParallelPerfect);

    /// <summary>The pair's transitions, by exactly <see cref="ParallelAnalyzer"/>'s loop.</summary>
    public static List<Move> Moves(VoicePart up, VoicePart lo)
    {
        var moves = new List<Move>();
        var ticks = new SortedSet<long>();
        foreach (var x in up.Notes) { ticks.Add(x.OnTick); ticks.Add(x.OffTick); }
        foreach (var x in lo.Notes) { ticks.Add(x.OnTick); ticks.Add(x.OffTick); }
        (int u, int l)? prev = null;
        foreach (var t in ticks)
        {
            var nu = up.NoteAt(t); var nl = lo.NoteAt(t);
            if (nu == null || nl == null) { prev = null; continue; }
            var cur = (u: nu.Pitch, l: nl.Pitch);
            if (prev == null) { prev = cur; continue; }
            if (cur == prev.Value) continue;
            int du = cur.u - prev.Value.u, dl = cur.l - prev.Value.l;
            if (du == 0 || dl == 0) { moves.Add(new Move(t, true, false, false, false, false)); prev = cur; continue; }
            int ivPrev = ((Math.Abs(prev.Value.u - prev.Value.l) % 12) + 12) % 12, ivCur = ((Math.Abs(cur.u - cur.l) % 12) + 12) % 12;
            bool same = Math.Sign(du) == Math.Sign(dl);
            bool par = same && ivPrev == ivCur;
            // the ORDINARY sense (his ruling 2026-10-24, §8.2): any third after any third, any sixth
            // after any sixth; section 10's own Parallel3/Parallel6 count only same-size pairs
            bool imperfect = same && ((ivPrev is 3 or 4 && ivCur is 3 or 4) || (ivPrev is 8 or 9 && ivCur is 8 or 9));
            moves.Add(new Move(t, false, !same, !same && du > 0, imperfect,
                par && (ivCur == 7 || (ivCur == 0 && !(cur.u == cur.l && prev.Value.u == prev.Value.l)))));
            prev = cur;
        }
        return moves;
    }

    static void Add(Row r, Move m)
    {
        r.Transitions++;
        if (m.Oblique) { r.Oblique++; return; }
        r.BothMoved++;
        if (m.Contrary) { r.Contrary++; if (m.Expanding) r.Expanding++; }
        else if (m.Parallel36) r.Parallel36++;
        else if (m.ParallelPerfect) r.ParallelPerfect++;
        else r.OtherSimilar++;
    }

    public static void Analyze(Movement mov, IEnumerable<long> arrivals, IReadOnlySet<long> cadencePhraseStarts, List<Row> rows)
    {
        var vs = mov.Voices;
        int n = vs.Count;
        if (n < 2) return;
        var up = vs[0]; var lo = vs[n - 1];
        var moves = Moves(up, lo);
        Row New(string frame, long a, long b, VoicePart u, VoicePart l) => new()
        {
            File = mov.RelPath, Frame = frame, Upper = u.Name, Lower = l.Name, VoiceCount = n,
            Measure = mov.Locate(a).Measure, StartTick = a, EndTick = b,
        };

        long start = vs.Min(v => v.Notes[0].OnTick), end = mov.LastOffTick;
        var whole = New("movement", start, end, up, lo);
        foreach (var m in moves) Add(whole, m);
        rows.Add(whole);

        var byScore = vs.OrderBy(v => v.ScoreIndex).ToList();
        var written = New("movement, written pair", start, end, byScore[0], byScore[n - 1]);
        foreach (var m in Moves(byScore[0], byScore[n - 1])) Add(written, m);
        rows.Add(written);

        foreach (var ph in up.Phrases.Where(p => p.NoteCount >= 4))
        {
            var r = New("top voice's phrase", ph.StartTick, ph.EndTick, up, lo);
            r.Cadence = cadencePhraseStarts.Contains(ph.StartTick);
            foreach (var m in moves) if (m.Tick >= ph.StartTick && m.Tick < ph.EndTick) Add(r, m);
            rows.Add(r);
        }

        var bounds = new List<long> { start };
        bounds.AddRange(arrivals.Where(t => t > start && t < end).Distinct().OrderBy(t => t));
        bounds.Add(end);
        for (int k = 0; k + 1 < bounds.Count; k++)
        {
            var r = New("span between cadences", bounds[k], bounds[k + 1], up, lo);
            foreach (var m in moves) if (m.Tick >= bounds[k] && m.Tick < bounds[k + 1]) Add(r, m);
            rows.Add(r);
        }
    }
}
