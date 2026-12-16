namespace PalestrinaAnalysis;

/// <summary>Per-voice melodic interval grammar, leap behavior, and rhythm vocabulary.
/// Intervals are taken between consecutive notes INSIDE a phrase (never across a rest).</summary>
public static class MelodicAnalyzer
{
    public sealed class VoiceMelodics
    {
        public required string File, Voice;
        public int Rank;
        public string Position = "";     // outer-top / internal / outer-bottom — bucket on THIS, not Rank
        public List<int> Intervals = new();                        // signed semitones, within phrases
        public List<(int leap, int? next)> Leaps = new();          // |leap| >= 5, with following interval if any
        public List<(int a, int b)> ConsecSameDirLeaps = new();
        public List<int> PhraseFinalApproach = new();              // last interval of each phrase (>=2 notes)
        public List<(double durQ, string beatClass, double beat)> NoteRhythm = new();
        public List<(double a, double b)> DurBigrams = new();      // within phrases
        public int MinimSyncopes, EighthSyncopes, NoteCount;
    }

    public static VoiceMelodics Analyze(Movement mov, VoicePart v)
    {
        var r = new VoiceMelodics { File = mov.RelPath, Voice = v.Name, Rank = v.Rank, Position = v.Position, NoteCount = v.Notes.Count };
        foreach (var ph in v.Phrases)
        {
            for (int i = ph.StartIndex; i <= ph.EndIndex; i++)
            {
                var n = v.Notes[i];
                var loc = mov.Locate(n.OnTick);
                string bc = mov.BeatStrengthAt(n.OnTick);
                r.NoteRhythm.Add((n.Dur / 192.0, bc, loc.Beat));
                if (mov.IsTactusSyncope(n.OnTick, n.Dur)) r.MinimSyncopes++;
                if (bc == "off-quarter" && n.Dur >= 192) r.EighthSyncopes++;
                if (i > ph.StartIndex)
                {
                    int d = n.Pitch - v.Notes[i - 1].Pitch;
                    r.Intervals.Add(d);
                    r.DurBigrams.Add((v.Notes[i - 1].Dur / 192.0, n.Dur / 192.0));
                    if (Math.Abs(d) >= 5)
                        r.Leaps.Add((d, i < ph.EndIndex ? v.Notes[i + 1].Pitch - n.Pitch : null));
                    if (i > ph.StartIndex + 1)
                    {
                        int p = v.Notes[i - 1].Pitch - v.Notes[i - 2].Pitch;
                        if (Math.Abs(p) >= 3 && Math.Abs(d) >= 3 && Math.Sign(p) == Math.Sign(d))
                            r.ConsecSameDirLeaps.Add((p, d));
                    }
                }
            }
            if (ph.NoteCount >= 2)
                r.PhraseFinalApproach.Add(v.Notes[ph.EndIndex].Pitch - v.Notes[ph.EndIndex - 1].Pitch);
        }
        return r;
    }

    public static string IntervalName(int d)
    {
        int a = Math.Abs(d);
        string name = a switch
        {
            0 => "repeat", 1 or 2 => "step", 3 or 4 => "third", 5 => "fourth", 6 => "tritone",
            7 => "fifth", 8 => "minor 6th", 9 => "major 6th", 10 or 11 => "seventh", 12 => "octave",
            _ => $">{a}",
        };
        return a == 0 ? name : (d > 0 ? name + " up" : name + " down");
    }

    /// <summary>The three voice-position buckets, in registral order, for report rows.</summary>
    public static readonly string[] PositionOrder = { "outer-top", "internal", "outer-bottom" };

    // GroupOfRank(rank) => "Soprano" / "Countertenor" / "Tenor" / "Bass" lived here until
    // 2026-08-16 and was the whole of ISS-162: it named the old MIDI corpus's channel scheme,
    // which identifies no voice function on a corpus running 2 to 8 voices per movement. Bucket
    // on VoicePart.Position instead. Nothing should reintroduce a rank-to-name map.
}
