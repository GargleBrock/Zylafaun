namespace PalestrinaAnalysis;

/// <summary>Voice-subset sectioning: spans where a fixed subset of the movement's voices is active.
/// A voice is ACTIVE around tick t when it sounds somewhere in one BAR either side of t — the
/// window bridges breaths so a phrase gap does not read as leaving the ensemble. The timeline is
/// sampled on a half-tactus grid; maximal constant-subset spans of two bars or longer are
/// reported as sections.
///
/// All three were bare tick literals (96 / 768 / 1536) chosen against the 4/4 transcription and
/// are doubled here to hold their musical meaning in original values (ISS-164).</summary>
public sealed class VoiceSubsetSpan
{
    public required string File;
    public long Start, End;
    public long Dur => End - Start;
    public int ActiveCount, TotalVoices;
    public required string ActiveRanks;       // e.g. "0+2+4"
    public required string RestingVoices;     // names
}

public static class SectionAnalyzer
{
    const long Grid = NoteValue.Semiminim;   // half the tactus
    const long Halo = NoteValue.Breve;       // one bar either side
    const long MinSpan = 2 * NoteValue.Breve;

    public static (List<VoiceSubsetSpan> Spans, double FullShare, double MinusOneShare, double SmallerShare)
        Analyze(Movement mov)
    {
        long t0 = mov.Voices.SelectMany(v => v.Notes).Min(n => n.OnTick);
        long t1 = mov.LastOffTick;
        int nv = mov.Voices.Count;

        var samples = new List<(long t, int mask)>();
        for (long t = t0; t < t1; t += Grid)
        {
            int mask = 0;
            for (int vi = 0; vi < nv; vi++)
                if (SoundsWithin(mov.Voices[vi], t - Halo, t + Halo)) mask |= 1 << vi;
            samples.Add((t, mask));
        }

        var spans = new List<VoiceSubsetSpan>();
        long fullT = 0, m1T = 0, smallT = 0;
        int i = 0;
        while (i < samples.Count)
        {
            int j = i;
            while (j + 1 < samples.Count && samples[j + 1].mask == samples[i].mask) j++;
            long s = samples[i].t, e = j + 1 < samples.Count ? samples[j + 1].t : t1;
            int mask = samples[i].mask;
            int cnt = System.Numerics.BitOperations.PopCount((uint)mask);
            long dur = e - s;
            if (cnt == nv) fullT += dur; else if (cnt == nv - 1) m1T += dur; else smallT += dur;
            if (cnt < nv && cnt > 0 && dur >= MinSpan)
            {
                spans.Add(new VoiceSubsetSpan
                {
                    File = mov.RelPath, Start = s, End = e,
                    ActiveCount = cnt, TotalVoices = nv,
                    ActiveRanks = string.Join("+", Enumerable.Range(0, nv).Where(v => (mask & (1 << v)) != 0).Select(v => mov.Voices[v].Rank)),
                    RestingVoices = string.Join(", ", Enumerable.Range(0, nv).Where(v => (mask & (1 << v)) == 0).Select(v => mov.Voices[v].Name)),
                });
            }
            i = j + 1;
        }
        long tot = t1 - t0;
        return (spans, (double)fullT / tot, (double)m1T / tot, (double)smallT / tot);
    }

    static bool SoundsWithin(VoicePart v, long from, long to)
    {
        // any note overlapping [from, to)
        int lo = 0, hi = v.Notes.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (v.Notes[mid].OnTick >= to) hi = mid - 1;
            else lo = mid + 1;
        }
        // hi = last note with OnTick < to
        return hi >= 0 && v.Notes[hi].OffTick > from
            || hi + 1 < v.Notes.Count && v.Notes[hi + 1].OnTick < to && v.Notes[hi + 1].OffTick > from;
    }
}
