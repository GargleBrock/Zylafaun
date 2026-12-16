namespace SonoritySequence;

/// <summary>One skeleton sonority entry (commission step 3): a maximal contiguous span over
/// which the skeleton's pitch-class set keeps one class. PauseBefore marks a general pause
/// (all voices silent) immediately before this entry; runs never join across one.</summary>
public sealed class Entry
{
    public required string Label;
    /// <summary>The class object behind the label — carries the root and the root-basis tag.
    /// Null only on an entry synthesized without a class lookup (none today).</summary>
    public SonorityClass? Class;
    public long Start, End;
    public long Dur => End - Start;
    /// <summary>How many times the class is STATED inside the entry: the count of distinct
    /// ticks in [Start, End) at which at least one skeleton voice sounds a real attack
    /// (substitution-split onsets excluded). An entry entered by a release alone still counts
    /// as one statement — it sounds. This is M2's counting unit: A–A = 2 statements.</summary>
    public int Statements = 1;
    public bool PauseBefore;
}

/// <summary>One period-2 oscillation chain (M1): a maximal alternation A-B-A-... of exactly two
/// classes, at least three entries long.</summary>
public sealed class OscillationChain
{
    public required string File, Mode, ClassA, ClassB, Variant;   // Variant: "plain" | "short-absorbed"
    public long StartTick;
    public int Length;                        // entries in the chain
    public int Repetitions => Length / 2;     // A-B-A-B = 2 per the commission's counting
}

/// <summary>One M4 exact immediate figure restatement on the actual surface.</summary>
public sealed class FigureRestatement
{
    public required string File, Mode, Voice, Position, Kind;   // Kind: "rest-group" | "window-3" | "window-4" | "window-5"
    public int NoteCount;         // notes in one statement of the figure
    public int Statements;        // consecutive identical statements, first included (A A = 2)
    public long StartTick;
    public int Measure;
}

/// <summary>One M5 literal polyphonic slice repetition on the actual surface.</summary>
public sealed class SliceRepeat
{
    public required string File, Mode, WindowName;
    public long Tick;
    public int Measure;
}

public static class Measures
{
    // ---------------------------------------------------------------- entries (step 3)

    public static List<Entry> BuildEntries(SkeletonResult sk)
    {
        var slices = SonorityAnalyzer.BuildSlices(sk.Skeleton);
        // Real attack ticks: skeleton onsets that are not substitution artifacts.
        var attacks = new SortedSet<long>();
        for (int vi = 0; vi < sk.Skeleton.Voices.Count; vi++)
            foreach (var n in sk.Skeleton.Voices[vi].Notes)
                if (!sk.SyntheticOnsets.Contains((vi, n.OnTick)))
                    attacks.Add(n.OnTick);

        var entries = new List<Entry>();
        Entry? cur = null;
        long prevEnd = -1;
        foreach (var s in slices)
        {
            var cls = Classing.Get(s.Pcs);
            bool pause = prevEnd >= 0 && s.Start > prevEnd;
            if (cur is not null && !pause && cls.Label == cur.Label)
                cur.End = s.End;
            else
            {
                if (cur is not null) Finish(cur, attacks);
                cur = new Entry { Label = cls.Label, Class = cls, Start = s.Start, End = s.End, PauseBefore = pause };
                entries.Add(cur);
            }
            prevEnd = s.End;
        }
        if (cur is not null) Finish(cur, attacks);
        return entries;
    }

    static void Finish(Entry e, SortedSet<long> attacks)
    {
        int n = attacks.GetViewBetween(e.Start, e.End - 1).Count;
        e.Statements = Math.Max(1, n);
    }

    /// <summary>The short-sonority rule, applied for M1/M2's second reading: an entry lasting
    /// less than a minim, standing between two entries of the same class with no general pause
    /// on either side, is absorbed — its neighbors merge into one entry whose statements are the
    /// two neighbors' statements summed (the short entry's own statements are discarded with it).
    /// Returns the rewritten list and how many entries were absorbed.</summary>
    public static (List<Entry> Entries, int Absorbed) ApplyShortRule(List<Entry> entries)
    {
        var list = entries.Select(e => new Entry
        {
            Label = e.Label, Class = e.Class, Start = e.Start, End = e.End,
            Statements = e.Statements, PauseBefore = e.PauseBefore,
        }).ToList();
        int absorbed = 0;
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 1; i + 1 < list.Count; i++)
            {
                if (list[i].Dur >= NoteValue.Minim) continue;
                if (list[i].PauseBefore || list[i + 1].PauseBefore) continue;
                if (list[i - 1].Label != list[i + 1].Label) continue;
                list[i - 1].End = list[i + 1].End;
                list[i - 1].Statements += list[i + 1].Statements;
                list.RemoveRange(i, 2);
                absorbed++;
                changed = true;
                break;
            }
        }
        return (list, absorbed);
    }

    // ---------------------------------------------------------------- M1 oscillation chains

    public static List<OscillationChain> Oscillations(Movement mov, List<Entry> entries, string variant)
    {
        var chains = new List<OscillationChain>();
        int segStart = 0;
        for (int i = 1; i <= entries.Count; i++)
        {
            if (i == entries.Count || entries[i].PauseBefore)
            {
                ScanSegment(mov, entries, segStart, i - 1, variant, chains);
                segStart = i;
            }
        }
        return chains;
    }

    static void ScanSegment(Movement mov, List<Entry> entries, int lo, int hi, string variant, List<OscillationChain> chains)
    {
        int i = lo;
        while (i < hi)
        {
            int j = i + 1;
            while (j + 1 <= hi && entries[j + 1].Label == entries[j - 1].Label) j++;
            int len = j - i + 1;
            if (len >= 3)
                chains.Add(new OscillationChain
                {
                    File = mov.RelPath, Mode = mov.Mode,
                    ClassA = entries[i].Label, ClassB = entries[i + 1].Label,
                    Variant = variant, StartTick = entries[i].Start, Length = len,
                });
            i = j;      // the last entry of this chain may start the next one
        }
    }

    // ---------------------------------------------------------------- root motion (his order 2026-08-19)

    /// <summary>One transition between adjacent skeleton entries, tagged by each endpoint's
    /// root basis so weak roots cannot launder into strong statistics. Motion is the directed
    /// pitch-class interval between the two roots; "up a 5th" is the same pitch-class motion
    /// as "down a 4th" (the labels state the convention). "no-root" marks a transition where
    /// an endpoint has no root to read — the analyzer chose none, or the endpoint is a
    /// tritone dyad, rootless in the Hindemith system.</summary>
    public static IEnumerable<(string TagA, string TagB, string Motion, bool StrongBoth)> RootMotions(List<Entry> entries)
    {
        for (int i = 1; i < entries.Count; i++)
        {
            if (entries[i].PauseBefore) continue;      // event-counted, never across a general pause
            var a = entries[i - 1].Class; var b = entries[i].Class;
            if (a is null || b is null) continue;
            string motion;
            if (a.RootPc < 0 || b.RootPc < 0 || a.RootBasis == "tritone-dyad" || b.RootBasis == "tritone-dyad")
                motion = "no-root";
            else
            {
                int d = ((b.RootPc - a.RootPc) % 12 + 12) % 12;
                motion = d switch
                {
                    0 => "same-root",
                    7 => "up-5th (down-4th)",
                    5 => "down-5th (up-4th)",
                    1 or 2 => "up-2nd",
                    10 or 11 => "down-2nd",
                    3 or 4 => "up-3rd",
                    8 or 9 => "down-3rd",
                    _ => "tritone",
                };
            }
            yield return (a.RootBasis, b.RootBasis, motion, a.StrongRoot && b.StrongRoot);
        }
    }

    // ---------------------------------------------------------------- M4 figure restatement (surface)

    public static List<FigureRestatement> FigureRestatements(Movement mov)
    {
        var found = new List<FigureRestatement>();
        foreach (var v in mov.Voices)
        {
            // Rest-delimited groups: a rest is any nonzero gap between consecutive notes.
            var groups = new List<(int Start, int Count)>();
            int gs = 0;
            for (int i = 1; i <= v.Notes.Count; i++)
            {
                if (i == v.Notes.Count || v.Notes[i].OnTick > v.Notes[i - 1].OffTick)
                {
                    groups.Add((gs, i - gs));
                    gs = i;
                }
            }

            // Immediate exact restatement of whole groups: same pitches, same rhythm.
            int g = 0;
            while (g < groups.Count)
            {
                int k = 1;
                while (g + k < groups.Count && GroupsEqual(v, groups[g], groups[g + k])) k++;
                if (k >= 2)
                    found.Add(new FigureRestatement
                    {
                        File = mov.RelPath, Mode = mov.Mode, Voice = v.Name, Position = v.Position,
                        Kind = "rest-group", NoteCount = groups[g].Count, Statements = k,
                        StartTick = v.Notes[groups[g].Start].OnTick,
                        Measure = mov.Locate(v.Notes[groups[g].Start].OnTick).Measure,
                    });
                g += k;
            }

            // Fixed windows of 3-5 notes INSIDE one rest-delimited group (a figure does not
            // cross a rest), for stretches the group reading cannot see.
            foreach (var (start, count) in groups)
                for (int n = 3; n <= 5; n++)
                {
                    int i = start;
                    while (i + 2 * n <= start + count)
                    {
                        int m = 1;
                        while (i + (m + 1) * n <= start + count && BlocksEqual(v, i, i + m * n, n)) m++;
                        if (m >= 2)
                        {
                            found.Add(new FigureRestatement
                            {
                                File = mov.RelPath, Mode = mov.Mode, Voice = v.Name, Position = v.Position,
                                Kind = $"window-{n}", NoteCount = n, Statements = m,
                                StartTick = v.Notes[i].OnTick,
                                Measure = mov.Locate(v.Notes[i].OnTick).Measure,
                            });
                            i += m * n;
                        }
                        else i++;
                    }
                }
        }
        return found;
    }

    static bool GroupsEqual(VoicePart v, (int Start, int Count) a, (int Start, int Count) b)
    {
        if (a.Count != b.Count) return false;
        return BlocksEqual(v, a.Start, b.Start, a.Count);
    }

    /// <summary>Exact restatement: same pitches (octave included), same durations, and the same
    /// internal onset spacing (rests inside the figure reproduced exactly).</summary>
    static bool BlocksEqual(VoicePart v, int i, int j, int n)
    {
        for (int k = 0; k < n; k++)
        {
            var a = v.Notes[i + k]; var b = v.Notes[j + k];
            if (a.Pitch != b.Pitch || a.Dur != b.Dur) return false;
            if (k > 0 && a.OnTick - v.Notes[i + k - 1].OnTick != b.OnTick - v.Notes[j + k - 1].OnTick)
                return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- M5 literal slice repetition (surface)

    public static List<SliceRepeat> SliceRepeats(Movement mov)
    {
        var found = new List<SliceRepeat>();
        var onsets = new SortedSet<long>();
        foreach (var v in mov.Voices) foreach (var n in v.Notes) onsets.Add(n.OnTick);

        foreach (var (name, len) in new[] { ("breve", NoteValue.Breve), ("semibreve", NoteValue.Semibreve) })
            foreach (long t in onsets)
            {
                if (t < len || t + len > mov.LastOffTick) continue;
                if (WindowsEqual(mov, t - len, t, len))
                    found.Add(new SliceRepeat
                    {
                        File = mov.RelPath, Mode = mov.Mode, WindowName = name,
                        Tick = t, Measure = mov.Locate(t).Measure,
                    });
            }
        return found;
    }

    /// <summary>Literal repeat: for every voice, the sounding content of [a, a+len) equals the
    /// sounding content of [b, b+len) — same pitches, same octaves, same onsets and durations
    /// relative to the window, boundary-crossing notes clipped identically on both sides. At
    /// least one voice must sound in the window.</summary>
    static bool WindowsEqual(Movement mov, long a, long b, long len)
    {
        bool any = false;
        foreach (var v in mov.Voices)
        {
            var sa = WindowSegments(v, a, len);
            var sb = WindowSegments(v, b, len);
            if (sa.Count != sb.Count) return false;
            for (int i = 0; i < sa.Count; i++)
                if (sa[i] != sb[i]) return false;
            if (sa.Count > 0) any = true;
        }
        return any;
    }

    static List<(long On, long Off, int Pitch, bool Attacked)> WindowSegments(VoicePart v, long t0, long len)
    {
        var segs = new List<(long, long, int, bool)>();
        // Voices are monophonic and sorted, so OffTicks ascend with OnTicks: binary-search the
        // first note that could overlap the window instead of scanning from the movement start.
        int lo = 0, hi = v.Notes.Count - 1, first = v.Notes.Count;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (v.Notes[mid].OffTick > t0) { first = mid; hi = mid - 1; }
            else lo = mid + 1;
        }
        for (int i = first; i < v.Notes.Count; i++)
        {
            var n = v.Notes[i];
            if (n.OnTick >= t0 + len) break;
            if (n.OffTick <= t0) continue;
            segs.Add((Math.Max(n.OnTick, t0) - t0, Math.Min(n.OffTick, t0 + len) - t0, n.Pitch, n.OnTick >= t0));
        }
        return segs;
    }
}
