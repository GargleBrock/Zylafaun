namespace PalestrinaAnalysis;

/// <summary>The contour CONDITIONED on the extremum (2026-10-29) — item B3 of the counterpoint
/// thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`, for the planner that derives a phrase's
/// contour class, first move and final approach from the peak it has drawn, where today it would
/// have to guess the derivation. It rides on section 22's rows (<see cref="PeakAboveFinal"/>):
/// the same phrases, the same peak and final, the same bins of peak − final, the same cadence test.
///
/// THE READING (each choice named, so it can be changed):
/// - THE PEAK'S PLACE is its FIRST touch, as a share of the phrase's elapsed time, first onset to
///   last onset (<see cref="Phrase.PositionOf"/>) — §3.3's measure and the contour script's. Its
///   PLACE CLASS is "first note" (the phrase begins on its peak), "last note" (the peak is first
///   touched on the last note), or else the tenth of the share, 0 = [0, 0.1) ... 9 = [0.9, 1).
///   The note-index share (ordinal / (count − 1)) is in the CSV, not tabled.
/// - THE CONTOUR CLASS is `phrase-contour-classes.pl`'s (2026-08-20), from the first pitch p0,
///   the last pL and the highest M: arch (p0 &lt; M, pL &lt; M), falls-from-first (p0 = M,
///   pL &lt; M), rises-to-last (pL = M, p0 &lt; M), level-ends (p0 = pL = M).
/// - THE FIRST MOVE is the direction of the phrase's first interval that is not a repeat: up,
///   down, or none (a phrase on one pitch).
/// - THE FINAL APPROACH is the interval from the second-last note to the last: repeat (0), step
///   (1–2 semitones) or leap (3 or more), each with its direction — §3.4's classes.
///
/// The definitions force some cells, and the report checks them: a phrase that begins on its peak
/// is falls-from-first or level-ends and moves first DOWN; a peak first touched on the last note
/// is rises-to-last; rises-to-last plus level-ends is exactly section 22's "0" bin; a final at the
/// peak is never approached from above, and a final one or two semitones below the peak is never
/// approached by a falling leap.</summary>
public static class ContourOnExtremum
{
    public sealed class Row
    {
        public required PeakAboveFinal.Row Base;
        public required string Contour, FirstMove, Approach, Place;
        public int ApproachSemis, PeakTouches;
        public double PeakTime, PeakIndexShare;
    }

    public static readonly string[] Contours = { "arch", "falls-from-first", "rises-to-last", "level-ends" };
    public static readonly string[] Approaches = { "repeat", "step down", "step up", "leap down", "leap up" };
    public static readonly string[] Places =
        new[] { "first note" }.Concat(Enumerable.Range(0, 10).Select(k => $"0.{k}-{(k == 9 ? "1.0" : $"0.{k + 1}")}")).Append("last note").ToArray();

    public static string ApproachOf(int d) =>
        d == 0 ? "repeat" : Math.Abs(d) <= 2 ? (d < 0 ? "step down" : "step up") : (d < 0 ? "leap down" : "leap up");

    /// <summary>Classifies the phrases of one movement. <paramref name="movRows"/> are section
    /// 22's rows for this movement; each is found again in its voice by its first onset.</summary>
    public static void Analyze(Movement mov, IEnumerable<PeakAboveFinal.Row> movRows, List<Row> rows)
    {
        foreach (var r in movRows)
        {
            var v = mov.Voices[r.VoiceIndex];
            var ph = v.Phrases.First(p => p.StartTick == r.StartTick && p.NoteCount == r.NoteCount);
            var notes = v.Notes.GetRange(ph.StartIndex, ph.NoteCount);
            int p0 = notes[0].Pitch, pl = notes[^1].Pitch, max = r.Peak;
            int iFirst = notes.FindIndex(x => x.Pitch == max);
            string contour = p0 == max && pl == max ? "level-ends" : p0 == max ? "falls-from-first" : pl == max ? "rises-to-last" : "arch";
            int first = 0;
            for (int k = 1; k < notes.Count && first == 0; k++) first = notes[k].Pitch - notes[k - 1].Pitch;
            int appr = pl - notes[^2].Pitch;
            double t = ph.PositionOf(notes[iFirst].OnTick);
            string place = iFirst == 0 ? "first note" : iFirst == notes.Count - 1 ? "last note" : Places[1 + Math.Min(9, (int)(t * 10))];
            rows.Add(new Row
            {
                Base = r, Contour = contour, FirstMove = first > 0 ? "up" : first < 0 ? "down" : "none",
                Approach = ApproachOf(appr), ApproachSemis = appr, Place = place,
                PeakTouches = notes.Count(x => x.Pitch == max), PeakTime = t,
                PeakIndexShare = iFirst / (double)(notes.Count - 1),
            });
        }
    }
}
