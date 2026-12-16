namespace PalestrinaAnalysis;

/// <summary>Which voice sings the TEXTURE's highest note, and its lowest (2026-10-29) — item B4
/// of the counterpoint thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`, for his factor that
/// with voice crossing the extremum belongs to the texture's edge, not to a slot (its plan §7.7).
/// This counts the extremum's OWNER, not the share of time a voice holds the top.
///
/// THE READING (each choice named, so it can be changed):
/// - Movements of two voices or more. THE EDGE VOICE is the top voice (outer-top) for the
///   ceiling and the bottom voice (outer-bottom) for the floor, by mean pitch (§3.0); the
///   WRITTEN edge voice, the top or bottom staff (<see cref="VoicePart.ScoreIndex"/>), is reported
///   beside it.
/// - A FRAME is a stretch of time; a voice SOUNDS in it when one of its notes overlaps it (a note
///   held in from before counts). The texture's CEILING in the frame is the highest pitch any
///   voice sounds there, its FLOOR the lowest; its OWNERS are every voice that sounds that pitch
///   in the frame.
/// - THREE FRAMES: (1) the whole MOVEMENT; (2) each PHRASE of the edge voice — §22's phrases of
///   four notes or more, the top voice's for the ceiling, the bottom voice's for the floor — from
///   its first onset to its last note's end; (3) each SPAN between structural cadences (§22's,
///   one per instant): the movement's first onset to the first arrival, arrival to arrival, the
///   last arrival to the movement's end.
/// - THE CLASS: the edge voice ALONE owns it; the edge voice AND another (both reach the pitch);
///   ANOTHER voice only; or, in a span, the edge voice SILENT (it sounds nowhere in the span).
///   Where another voice owns it without the edge voice, THE OTHER is the owner nearest the edge
///   by mean pitch; it is an INNER voice when it lies 3+ semitones inside the edge voice on
///   average (§17.8's test), otherwise a voice of the same register. BEYOND = how far the
///   texture's extreme lies past the edge voice's own extreme in the frame, in semitones.</summary>
public static class TextureEdgeOwner
{
    public static readonly string[] Sides = { "ceiling", "floor" };
    public static readonly string[] Classes = { "edge voice alone", "edge voice and another", "another voice only", "edge voice silent" };

    public sealed class Row
    {
        public required string File, Frame, Side, Class, Owners;
        public string OtherPosition = "";
        public int VoiceCount, Measure, Pitch, EdgePitch = -1, Beyond = -1;
        public long StartTick, EndTick;
        public bool OtherInner, WrittenEdgeOwns, WrittenIsEdge;
    }

    /// <summary>The highest and lowest pitch a voice sounds in [a, b); Any = false when it sounds nowhere there.</summary>
    static (bool Any, int Max, int Min) RangeIn(VoicePart v, long a, long b)
    {
        int lo = 0, hi = v.Notes.Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (v.Notes[mid].OffTick <= a) lo = mid + 1; else hi = mid; }
        int mx = int.MinValue, mn = int.MaxValue;
        bool any = false;
        for (int k = lo; k < v.Notes.Count && v.Notes[k].OnTick < b; k++)
        {
            any = true;
            mx = Math.Max(mx, v.Notes[k].Pitch);
            mn = Math.Min(mn, v.Notes[k].Pitch);
        }
        return (any, mx, mn);
    }

    public static void Analyze(Movement mov, IEnumerable<long> arrivals, List<Row> rows)
    {
        var vs = mov.Voices;
        int n = vs.Count;
        if (n < 2) return;
        var mean = vs.Select(v => v.Notes.Sum(x => (double)x.Pitch * x.Dur) / Math.Max(1, v.Notes.Sum(x => x.Dur))).ToArray();
        var byScore = vs.OrderBy(v => v.ScoreIndex).ToList();
        var writtenEdge = new[] { vs.IndexOf(byScore[0]), vs.IndexOf(byScore[n - 1]) };

        void Frame(string frame, int side, long a, long b)
        {
            int edge = side == 0 ? 0 : n - 1;
            var rs = vs.Select(v => RangeIn(v, a, b)).ToArray();
            var sounding = Enumerable.Range(0, n).Where(i => rs[i].Any).ToList();
            if (sounding.Count == 0) return;
            int Ext(int i) => side == 0 ? rs[i].Max : rs[i].Min;
            int ext = side == 0 ? sounding.Max(Ext) : sounding.Min(Ext);
            var owners = sounding.Where(i => Ext(i) == ext).ToList();
            bool edgeOwns = owners.Contains(edge);
            string cls = !rs[edge].Any ? "edge voice silent" : edgeOwns ? (owners.Count == 1 ? "edge voice alone" : "edge voice and another") : "another voice only";
            var row = new Row
            {
                File = mov.RelPath, Frame = frame, Side = Sides[side], Class = cls,
                Owners = string.Join(" ", owners.Select(i => vs[i].Name)),
                VoiceCount = n, Measure = mov.Locate(a).Measure, Pitch = ext, StartTick = a, EndTick = b,
                WrittenEdgeOwns = owners.Contains(writtenEdge[side]), WrittenIsEdge = writtenEdge[side] == edge,
            };
            if (rs[edge].Any) { row.EdgePitch = Ext(edge); row.Beyond = Math.Abs(ext - row.EdgePitch); }
            if (!edgeOwns)
            {
                int other = side == 0 ? owners.OrderByDescending(i => mean[i]).First() : owners.OrderBy(i => mean[i]).First();
                row.OtherPosition = vs[other].Position;
                row.OtherInner = Math.Abs(mean[edge] - mean[other]) >= EdgeCrossing.InnerVoiceGap;
            }
            rows.Add(row);
        }

        long start = vs.Min(v => v.Notes[0].OnTick), end = mov.LastOffTick;
        for (int side = 0; side < 2; side++) Frame("movement", side, start, end);

        for (int side = 0; side < 2; side++)
            foreach (var ph in vs[side == 0 ? 0 : n - 1].Phrases.Where(p => p.NoteCount >= 4))
                Frame("edge voice's phrase", side, ph.StartTick, ph.EndTick);

        var bounds = new List<long> { start };
        bounds.AddRange(arrivals.Where(t => t > start && t < end).Distinct().OrderBy(t => t));
        bounds.Add(end);
        for (int k = 0; k + 1 < bounds.Count; k++)
            for (int side = 0; side < 2; side++)
                Frame("span between cadences", side, bounds[k], bounds[k + 1]);
    }
}
