namespace PalestrinaAnalysis;

/// <summary>Crossings at the edges of the texture, and the gamut there (2026-10-28, his order:
/// "how and where voices cross above the soprano or below the bass, and ... the gamut of all
/// the voices, ... the distance between the topmost voice (the effective soprano voice) and the
/// effective bass voice, at the point of those crossings").
///
/// THE READING (each choice named, so it can be changed):
/// - THE SOPRANO and THE BASS are the top and bottom voices of the WRITTEN score order
///   (<see cref="VoicePart.ScoreIndex"/>), the crossing battery's frame (§17, ruling C55):
///   crossing is the disagreement between written and sounding order. Movements of three voices
///   or more.
/// - A CROSSING ABOVE THE SOPRANO is a maximal span in which the soprano sounds and ONE other
///   voice, the CROSSER, sounds strictly above it (a unison is not a crossing); below the bass
///   likewise. Two voices past the edge at once are two episodes. Time when the soprano or the
///   bass rests is not a crossing, whoever sounds highest or lowest then. The time shares count
///   the time ANY voice is past the edge, and class it by the voice furthest past.
/// - THE GAMUT at an instant is the highest sounding pitch minus the lowest — the effective
///   soprano to the effective bass — wherever two voices or more sound. It is kept
///   time-weighted for all the music, for the crossed time, and per episode at its first instant
///   and at the instant before it.
/// - HOW an episode begins: which of the two voices attacked at its first instant (the edge
///   voice moved past the crosser, the crosser moved past it, both, or one of them entered from a
///   rest); how it ends: which moved back, or which stopped. WHERE: §13's station (overlap
///   majority, the suspension-cadence arrivals §17 uses), the start's place in the edge voice's
///   phrase, and whether the crosser entered from a rest within a semibreve before.</summary>
public static class EdgeCrossing
{
    public static readonly string[] Sides = { "above the soprano", "below the bass" };

    public sealed class Episode
    {
        public required string File, Side, EdgeVoice, Crosser, Entry, Station;
        public string Exit = "";
        public int VoiceCount, CrosserScoreIndex, CrosserDistance, Measure, MaxDepth, Sounding;
        public bool EqualNamed, NearCrosserEntry;
        public long StartTick, EndTick;
        public int GamutBefore = -1, GamutAtStart, GamutMax, WrittenGamutAtStart = -1;
        public double PosInEdgePhrase = -1;

        /// <summary>How far inside the edge voice the crosser lies on average over the movement
        /// (duration-weighted mean pitches, semitones; positive = the crosser is normally the
        /// lower voice for a crossing above the soprano, the higher for one below the bass).
        /// Written names do not always follow register (§19's order check), so this separates a
        /// voice that normally lies inside crossing past the edge from two voices of one register
        /// interleaving.</summary>
        public double CrosserMeanGap;
        public bool InnerVoice => CrosserMeanGap >= InnerVoiceGap;
        public long Dur => EndTick - StartTick;
    }

    /// <summary>A crosser lying on average at least this far inside the edge voice (a minor third)
    /// is an INNER voice crossing; nearer, the two share a register.</summary>
    public const double InnerVoiceGap = 3.0;

    public sealed class Result
    {
        public readonly List<Episode> Episodes = new();
        public readonly long[] EdgeSounding = new long[2], Crossed = new long[2], CrossedEqual = new long[2], CrossedInner = new long[2];
        public readonly long[] FourVoiceEdge = new long[2], FourVoiceCrossed = new long[2];
        /// <summary>Who holds the texture's edge, over time with two voices or more sounding:
        /// the written edge voice itself, another voice because the edge voice rests, another
        /// voice because it crosses past the sounding edge voice.</summary>
        public readonly long[] EdgeHeldByWritten = new long[2], EdgeHeldWhileRest = new long[2], EdgeHeldByCrosser = new long[2];
        public readonly Dictionary<int, long> GamutAll = new(), GamutAbove = new(), GamutBelow = new(), GamutUncrossed = new();
        /// <summary>The written soprano minus the written bass, wherever both sound.</summary>
        public readonly Dictionary<int, long> WrittenGamutAll = new();
        public readonly Dictionary<string, long>[] EdgeByStation = { new(), new() }, CrossedByStation = { new(), new() };
        public int Movements;
        public readonly int[] MovementsWith = new int[2];
    }

    public static void Analyze(Movement mov, List<long> arrivals, Result r)
    {
        var byScore = mov.Voices.OrderBy(v => v.ScoreIndex).ToList();
        int n = byScore.Count;
        if (n < 3) return;
        r.Movements++;
        var edge = new[] { byScore[0], byScore[n - 1] };
        var meanPitch = byScore.Select(v => v.Notes.Sum(x => (double)x.Pitch * x.Dur) / Math.Max(1, v.Notes.Sum(x => x.Dur))).ToArray();

        var set = new SortedSet<long>();
        foreach (var v in byScore) foreach (var x in v.Notes) { set.Add(x.OnTick); set.Add(x.OffTick); }
        var bounds = set.ToList();

        // One episode per crossing VOICE: a second voice passing the edge while the first is still
        // past it opens its own episode, so each episode's crosser, register and length are one
        // voice's (the first version kept one episode per side and mislabelled long overlaps).
        var cur = new Episode?[2, n];
        int prevGamut = -1;
        long prevEnd = -1;
        var had = new bool[2];

        for (int i = 0; i + 1 < bounds.Count; i++)
        {
            long t = bounds[i], t2 = bounds[i + 1], dt = t2 - t;
            var sounding = new List<(int Idx, int Pitch)>();
            for (int k = 0; k < n; k++)
            {
                var x = byScore[k].NoteAt(t);
                if (x != null) sounding.Add((k, x.Pitch));
            }
            int gamut = sounding.Count >= 2 ? sounding.Max(s => s.Pitch) - sounding.Min(s => s.Pitch) : -1;
            var crossedNow = new bool[2];

            for (int side = 0; side < 2; side++)
            {
                int edgeIdx = side == 0 ? 0 : n - 1;
                var e = sounding.Where(s => s.Idx == edgeIdx).ToList();
                var others = sounding.Where(s => s.Idx != edgeIdx).ToList();
                if (sounding.Count >= 2)
                {
                    int extreme = side == 0 ? sounding.Max(s => s.Pitch) : sounding.Min(s => s.Pitch);
                    if (e.Count == 0) r.EdgeHeldWhileRest[side] += dt;
                    else if (e[0].Pitch == extreme) r.EdgeHeldByWritten[side] += dt;
                    else r.EdgeHeldByCrosser[side] += dt;
                }
                if (e.Count == 0)
                {
                    for (int k = 0; k < n; k++)
                        if (cur[side, k] != null) { Close(cur[side, k]!, edge[side], byScore[k], t, arrivals, r); cur[side, k] = null; }
                    continue;
                }
                int ep = e[0].Pitch;
                r.EdgeSounding[side] += dt;
                if (n == 4) r.FourVoiceEdge[side] += dt;
                foreach (var (st, tk) in Vocabulary.StationSplit(arrivals, t, t2))
                    r.EdgeByStation[side][st] = r.EdgeByStation[side].GetValueOrDefault(st) + tk;

                var past = others.Where(s => side == 0 ? s.Pitch > ep : s.Pitch < ep).ToList();
                for (int k = 0; k < n; k++)
                    if (cur[side, k] != null && !past.Any(s => s.Idx == k))
                    { Close(cur[side, k]!, edge[side], byScore[k], t, arrivals, r); cur[side, k] = null; }
                if (past.Count == 0) continue;
                crossedNow[side] = true;
                var c = side == 0 ? past.OrderByDescending(s => s.Pitch).ThenBy(s => s.Idx).First()
                                  : past.OrderBy(s => s.Pitch).ThenByDescending(s => s.Idx).First();
                r.Crossed[side] += dt;
                if (n == 4) r.FourVoiceCrossed[side] += dt;
                if (CrossingAnalyzer.EqualNamed(edge[side].Name, byScore[c.Idx].Name)) r.CrossedEqual[side] += dt;
                if ((side == 0 ? meanPitch[0] - meanPitch[c.Idx] : meanPitch[c.Idx] - meanPitch[n - 1]) >= InnerVoiceGap) r.CrossedInner[side] += dt;
                foreach (var (st, tk) in Vocabulary.StationSplit(arrivals, t, t2))
                    r.CrossedByStation[side][st] = r.CrossedByStation[side].GetValueOrDefault(st) + tk;

                foreach (var p in past)
                {
                    if (cur[side, p.Idx] == null)
                    {
                        var cv = byScore[p.Idx];
                        var bassNote = byScore[n - 1].NoteAt(t); var sopNote = byScore[0].NoteAt(t);
                        cur[side, p.Idx] = new Episode
                        {
                            File = mov.RelPath, Side = Sides[side], EdgeVoice = edge[side].Name, Crosser = cv.Name,
                            VoiceCount = n, CrosserScoreIndex = p.Idx,
                            CrosserDistance = side == 0 ? p.Idx : n - 1 - p.Idx,
                            Measure = mov.Locate(t).Measure, StartTick = t, Sounding = sounding.Count,
                            EqualNamed = CrossingAnalyzer.EqualNamed(edge[side].Name, cv.Name),
                            Entry = EntryShape(edge[side], cv, t),
                            Station = "",
                            GamutAtStart = gamut, GamutBefore = prevEnd == t ? prevGamut : -1,
                            WrittenGamutAtStart = sopNote != null && bassNote != null ? sopNote.Pitch - bassNote.Pitch : -1,
                            NearCrosserEntry = EnteredWithin(cv, t),
                            CrosserMeanGap = side == 0 ? meanPitch[0] - meanPitch[p.Idx] : meanPitch[p.Idx] - meanPitch[n - 1],
                            PosInEdgePhrase = edge[side].PhraseContaining(t) is Phrase ph ? Math.Clamp(ph.PositionOf(t), 0, 1) : -1,
                        };
                        had[side] = true;
                    }
                    var epi = cur[side, p.Idx]!;
                    epi.EndTick = t2;
                    epi.MaxDepth = Math.Max(epi.MaxDepth, Math.Abs(p.Pitch - ep));
                    epi.GamutMax = Math.Max(epi.GamutMax, gamut);
                }
            }

            var sopNow = sounding.Where(s => s.Idx == 0).ToList(); var basNow = sounding.Where(s => s.Idx == n - 1).ToList();
            if (sopNow.Count > 0 && basNow.Count > 0)
            {
                int wg = sopNow[0].Pitch - basNow[0].Pitch;
                r.WrittenGamutAll[wg] = r.WrittenGamutAll.GetValueOrDefault(wg) + dt;
            }
            if (gamut >= 0)
            {
                r.GamutAll[gamut] = r.GamutAll.GetValueOrDefault(gamut) + dt;
                if (crossedNow[0]) r.GamutAbove[gamut] = r.GamutAbove.GetValueOrDefault(gamut) + dt;
                if (crossedNow[1]) r.GamutBelow[gamut] = r.GamutBelow.GetValueOrDefault(gamut) + dt;
                if (!crossedNow[0] && !crossedNow[1]) r.GamutUncrossed[gamut] = r.GamutUncrossed.GetValueOrDefault(gamut) + dt;
            }
            prevGamut = gamut; prevEnd = t2;
        }
        for (int side = 0; side < 2; side++)
        {
            for (int k = 0; k < n; k++)
                if (cur[side, k] != null) { cur[side, k]!.Exit = "movement ends"; Finish(cur[side, k]!, arrivals, r); }
            if (had[side]) r.MovementsWith[side]++;
        }
    }

    static void Close(Episode ep, VoicePart edgeVoice, VoicePart crosser, long t, List<long> arrivals, Result r)
    {
        var en = edgeVoice.NoteAt(t); var cn = crosser.NoteAt(t);
        bool eAtt = en != null && en.OnTick == t, cAtt = cn != null && cn.OnTick == t;
        ep.Exit = en == null ? "edge voice stops"
            : cn == null ? "crosser stops"
            : eAtt && cAtt ? "both move"
            : eAtt ? "edge voice moves back"
            : cAtt ? "crosser moves back"
            : "another change";
        Finish(ep, arrivals, r);
    }

    static void Finish(Episode ep, List<long> arrivals, Result r)
    {
        ep.Station = StationOf(ep, arrivals);
        r.Episodes.Add(ep);
    }

    /// <summary>Which of the two voices attacked at the episode's first instant.</summary>
    static string EntryShape(VoicePart edgeVoice, VoicePart crosser, long t)
    {
        int ei = edgeVoice.IndexOfNoteAt(t), ci = crosser.IndexOfNoteAt(t);
        bool eAtt = ei >= 0 && edgeVoice.Notes[ei].OnTick == t;
        bool cAtt = ci >= 0 && crosser.Notes[ci].OnTick == t;
        bool eRest = eAtt && (ei == 0 || edgeVoice.Notes[ei - 1].OffTick < t);
        bool cRest = cAtt && (ci == 0 || crosser.Notes[ci - 1].OffTick < t);
        if (cRest) return "crosser enters from a rest";
        if (eRest) return "edge voice enters from a rest";
        return eAtt && cAtt ? "both move" : eAtt ? "edge voice moves past" : cAtt ? "crosser moves past" : "another change";
    }

    static bool EnteredWithin(VoicePart v, long start)
    {
        int k = v.IndexOfNoteAt(start);
        if (k < 0) return false;
        while (k > 0 && v.Notes[k - 1].OffTick == v.Notes[k].OnTick) k--;
        return start - v.Notes[k].OnTick <= NoteValue.Semibreve;
    }

    /// <summary>The station of an episode, the overlap majority over its span.</summary>
    public static string StationOf(Episode ep, List<long> arrivals) =>
        Vocabulary.StationSplit(arrivals, ep.StartTick, ep.EndTick)
            .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key;

    /// <summary>Value at quantile q of a time-weighted histogram.</summary>
    public static double Quantile(Dictionary<int, long> h, double q)
    {
        long total = h.Values.Sum();
        if (total == 0) return double.NaN;
        long target = (long)(total * q), acc = 0;
        foreach (var kv in h.OrderBy(k => k.Key))
        {
            acc += kv.Value;
            if (acc >= target) return kv.Key;
        }
        return h.Keys.Max();
    }
}
