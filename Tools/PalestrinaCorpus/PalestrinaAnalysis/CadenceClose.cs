namespace PalestrinaAnalysis;

/// <summary>The cadence close by voice position (2026-10-28) — item A4 of the counterpoint
/// thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`: at each cadence arrival, what each voice
/// closes on against the cadence's final — the final itself, its octave, the fifth, the third —
/// for the cadence planner, which always closes the top voice on the cadence tone an octave up.
///
/// THE READING (each choice named, so it can be changed):
/// - The cadences are handed in by the caller: the report's structural cadences — every
///   suspension cadence, and every plain stepwise arrival that ends a kernel voice's phrase or
///   is followed by a full stop — one per instant (<see cref="CadenceAnalyzer"/>).
/// - A voice's CLOSE is the note it sounds at the arrival instant (the note sounding at T+1, the
///   battery's own convention). A voice with no note there is RESTING.
/// - The cadence's FINAL is the pitch class it resolves to (the battery's ResolutionPc), not the
///   mode's final. Where the close is that pitch class, its octave is read against the
///   REFERENCE: the pitch the tenorizans arrives on, or, in the form with no tenorizans, the
///   pitch the cantizans arrives on.
/// - A close ENDS THE VOICE'S PHRASE when that note is the last of the voice's phrase.</summary>
public static class CadenceClose
{
    public sealed class Row
    {
        public required string File, Voice, Position, Slot, Role, Class, Reference;
        public int VoiceCount, VoiceIndex, Measure, Pitch, RelPc, FromReference;
        public long Tick;
        public bool Suspension, Resting, EndsPhrase;
    }

    public static readonly string[] ClassOrder =
    {
        "final: is the reference voice", "final: unison with it", "final: octave(s) above it",
        "final: octave(s) below it", "fifth", "third (major)", "third (minor)", "other", "resting",
    };

    public static void Analyze(Movement mov, IEnumerable<CadenceEvent> resolved, List<Row> rows, ref int noTenorizans)
    {
        var vs = mov.Voices;
        int n = vs.Count;
        foreach (var ev in resolved.OrderBy(e => e.T))
        {
            var refVoice = ev.Tenorizans ?? ev.Cantizans;
            var refNote = refVoice?.NoteAt(ev.T + 1);
            if (ev.Tenorizans == null) noTenorizans++;
            int measure = mov.Locate(ev.T).Measure;
            for (int i = 0; i < n; i++)
            {
                var v = vs[i];
                string role = v == ev.Cantizans ? "cantizans" : v == ev.Tenorizans ? "tenorizans" : "other voice";
                int idx = v.IndexOfNoteAt(ev.T + 1);
                var row = new Row
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position,
                    Slot = n == 4 ? "SATB"[i].ToString() : "", Role = role,
                    Reference = ev.Tenorizans != null ? "tenorizans" : "cantizans",
                    VoiceCount = n, VoiceIndex = i, Measure = measure, Tick = ev.T,
                    Suspension = ev.Susp != SuspensionKind.None, Class = "resting",
                };
                if (idx < 0) { row.Resting = true; rows.Add(row); continue; }
                int p = v.Notes[idx].Pitch;
                row.Pitch = p;
                row.RelPc = ((p - ev.ResolutionPc) % 12 + 12) % 12;
                row.EndsPhrase = v.PhraseOfNoteIndex(idx)?.EndIndex == idx;
                row.FromReference = refNote == null ? 0 : p - refNote.Pitch;
                row.Class = row.RelPc switch
                {
                    0 when v == refVoice => "final: is the reference voice",
                    0 when refNote == null || row.FromReference == 0 => "final: unison with it",
                    0 when row.FromReference > 0 => "final: octave(s) above it",
                    0 => "final: octave(s) below it",
                    7 => "fifth",
                    4 => "third (major)",
                    3 => "third (minor)",
                    _ => "other",
                };
                rows.Add(row);
            }
        }
    }
}
