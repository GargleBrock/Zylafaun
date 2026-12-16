namespace PalestrinaAnalysis;

/// <summary>The phrase peak above the phrase's final note (2026-10-28) — item A2 of the
/// counterpoint thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`, for the planner's rule
/// that sets a voice's peak at least a step above any pinned tone after the peak window. The
/// same rows carry item A3 (the same day): where the phrase's final sits in the voice's compass
/// for the whole movement — its lowest and highest note, §2's ambitus numbers.
///
/// THE READING (each choice named, so it can be changed):
/// - A PHRASE is the analyzer's own (no rest of a semiminim or longer inside it), four notes or
///   more. Its PEAK is its highest pitch; its FINAL is its last note. Peak − final is in
///   semitones and never negative; 0 means the phrase ends on its highest pitch.
/// - The CADENCES are handed in by the caller: the report's structural cadences — every
///   suspension cadence, and every plain stepwise arrival that ends a kernel voice's phrase or
///   is followed by a full stop — one per instant. A phrase ENDS AT A CADENCE when the note
///   sounding at the arrival is the phrase's last note — the cadence battery's own phrase-final
///   test (<see cref="CadenceAnalyzer"/>), applied here to every voice, not only the two that
///   form the cadence. The voice's ROLE at that cadence is cantizans, tenorizans, or another
///   voice.</summary>
public static class PeakAboveFinal
{
    public sealed class Row
    {
        public required string File, Voice, Position, Slot, Role;
        public int VoiceCount, VoiceIndex, NoteCount, Peak, Final, Measure;
        public int VoiceLow, VoiceHigh;            // the voice's compass in the whole movement (A3)
        public long StartTick, EndTick;
        public bool Cadence, SuspensionCadence;
        public int PeakAboveFinal => Peak - Final;

        /// <summary>A3: semitones from the final up to the voice's movement ceiling; 0 = the
        /// phrase ends on the highest note the voice sings in the movement.</summary>
        public int CeilingAboveFinal => VoiceHigh - Final;

        /// <summary>A3: the final's place in the voice's movement compass, 0 = its lowest note,
        /// 1 = its highest; NaN for a voice that sings one pitch only.</summary>
        public double CompassShare => VoiceHigh == VoiceLow ? double.NaN : (Final - VoiceLow) / (double)(VoiceHigh - VoiceLow);

        /// <summary>A3: the phrase touches the voice's movement ceiling somewhere.</summary>
        public bool ReachesCeiling => Peak == VoiceHigh;
    }

    public static readonly string[] Bins = { "0", "1-2", "3-4", "5-7", "8+" };

    public static string BinOf(int d) => d == 0 ? "0" : d <= 2 ? "1-2" : d <= 4 ? "3-4" : d <= 7 ? "5-7" : "8+";

    public static void Analyze(Movement mov, IEnumerable<CadenceEvent> resolved, List<Row> rows)
    {
        var vs = mov.Voices;
        int n = vs.Count;

        // (voice index, phrase's last note index) → the cadence whose arrival it sounds at, and the role
        var atCadence = new Dictionary<(int, int), (CadenceEvent Ev, string Role)>();
        foreach (var ev in resolved.OrderBy(e => e.T))
            for (int i = 0; i < n; i++)
            {
                var v = vs[i];
                int idx = v.IndexOfNoteAt(ev.T + 1);
                if (idx < 0) idx = v.IndexOfNoteAt(ev.T);
                if (idx < 0) continue;
                var ph = v.PhraseOfNoteIndex(idx);
                if (ph == null || idx != ph.EndIndex) continue;
                string role = v == ev.Cantizans ? "cantizans" : v == ev.Tenorizans ? "tenorizans" : "other voice";
                atCadence.TryAdd((i, idx), (ev, role));
            }

        for (int i = 0; i < n; i++)
        {
            var v = vs[i];
            int low = v.Notes.Min(x => x.Pitch), high = v.Notes.Max(x => x.Pitch);
            foreach (var ph in v.Phrases.Where(p => p.NoteCount >= 4))
            {
                int peak = int.MinValue;
                for (int k = ph.StartIndex; k <= ph.EndIndex; k++) peak = Math.Max(peak, v.Notes[k].Pitch);
                bool cad = atCadence.TryGetValue((i, ph.EndIndex), out var hit);
                rows.Add(new Row
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position,
                    Slot = n == 4 ? "SATB"[i].ToString() : "",
                    VoiceCount = n, VoiceIndex = i, NoteCount = ph.NoteCount,
                    Peak = peak, Final = v.Notes[ph.EndIndex].Pitch, VoiceLow = low, VoiceHigh = high,
                    StartTick = ph.StartTick, EndTick = ph.EndTick, Measure = mov.Locate(ph.StartTick).Measure,
                    Cadence = cad, SuspensionCadence = cad && hit.Ev.Susp != SuspensionKind.None,
                    Role = cad ? hit.Role : "",
                });
            }
        }
    }
}
