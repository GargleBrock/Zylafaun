namespace PalestrinaAnalysis;

/// <summary>Points of imitation, detected from phrase-entry heads.
/// An entry = the start of a phrase of >= 5 notes. Two entries match when their first 4
/// melodic intervals agree in direction and within one semitone in size (modal answers alter
/// exact sizes). Matching entries within a 6144-tick window (8 bars of the transcription's 4/4)
/// are clustered into one point of imitation.</summary>
public sealed class ImitationEntry
{
    public required string File, Voice;
    public int Rank;
    public long Tick; public int Pitch;
    public required int[] Head;               // first up-to-6 intervals
    public required double[] HeadDurs;        // first up-to-4 durations in quarters
    public int Cluster = -1;
}

public static class ImitationAnalyzer
{
    /// <summary>How far apart two entries may be and still belong to one point of imitation:
    /// EIGHT BARS, which is what heuristics §9 has always said it was. It was written 6144 ticks,
    /// eight bars of the old 4/4 transcription but only four bars of 4/2 (ISS-164).</summary>
    public const long Window = 8 * NoteValue.Breve;

    public static List<ImitationEntry> Entries(Movement mov)
    {
        var list = new List<ImitationEntry>();
        foreach (var v in mov.Voices)
            foreach (var ph in v.Phrases)
            {
                if (ph.NoteCount < 5) continue;
                var notes = v.Notes.GetRange(ph.StartIndex, ph.NoteCount);
                list.Add(new ImitationEntry
                {
                    File = mov.RelPath, Voice = v.Name, Rank = v.Rank,
                    Tick = notes[0].OnTick, Pitch = notes[0].Pitch,
                    Head = Enumerable.Range(1, Math.Min(6, notes.Count - 1)).Select(i => notes[i].Pitch - notes[i - 1].Pitch).ToArray(),
                    HeadDurs = notes.Take(4).Select(n => n.Dur / 192.0).ToArray(),
                });
            }
        list.Sort((a, b) => a.Tick.CompareTo(b.Tick));
        return list;
    }

    public static bool HeadsMatch(ImitationEntry a, ImitationEntry b)
    {
        if (a.Head.Length < 4 || b.Head.Length < 4) return false;
        for (int i = 0; i < 4; i++)
        {
            int x = a.Head[i], y = b.Head[i];
            if (Math.Sign(x) != Math.Sign(y)) return false;
            if (Math.Abs(Math.Abs(x) - Math.Abs(y)) > 1) return false;
        }
        return true;
    }

    public static bool RhythmMatch(ImitationEntry a, ImitationEntry b)
    {
        int n = Math.Min(3, Math.Min(a.HeadDurs.Length, b.HeadDurs.Length));
        for (int i = 0; i < n; i++)
            if (Math.Abs(a.HeadDurs[i] - b.HeadDurs[i]) > 0.01) return false;
        return n >= 3;
    }

    /// <summary>Assigns cluster ids; returns the number of clusters with >= 2 entries.</summary>
    public static int Cluster(List<ImitationEntry> entries)
    {
        var parent = Enumerable.Range(0, entries.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }

        for (int i = 0; i < entries.Count; i++)
            for (int j = i + 1; j < entries.Count && entries[j].Tick - entries[i].Tick <= Window; j++)
                if (HeadsMatch(entries[i], entries[j])) Union(i, j);

        var ids = new Dictionary<int, int>();
        foreach (var i in Enumerable.Range(0, entries.Count))
        {
            int root = Find(i);
            if (!ids.ContainsKey(root)) ids[root] = ids.Count;
            entries[i].Cluster = ids[root];
        }
        return entries.GroupBy(e => e.Cluster).Count(g => g.Count() >= 2);
    }
}
