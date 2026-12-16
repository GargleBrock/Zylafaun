namespace MelodicFigures;

/// <summary>What one distinct M11 figure key was observed doing: how often it occurs, and at
/// each note position how often that note sounded dissonant.</summary>
public sealed class FigureRecord
{
    public required int Length;
    public int Count;
    public required int[] DissonantAt;      // one cell per note position
    public int WindowsWithAnyDissonance;
}

/// <summary>One M12 quaver observation, already reduced to the fields the commission names.</summary>
public readonly record struct QuaverRow(
    bool Dissonant, string Approach, string Departure, string MinimAccent,
    string CrotchetPosition, string PairPosition, string PrecedingDurationClass);

/// <summary>The six measurements, accumulated across the corpus. Every counter is a plain
/// dictionary keyed by the fact being counted, so a row of any table can be traced back to the
/// definition that produced it without reading the report.</summary>
public sealed class Accumulator
{
    // -------- M7: melodic interval inventory
    // (interval, duration class of the first note, minim accent, crotchet position) -> count
    public readonly Dictionary<(string Interval, string Dur, string MinimAccent, string CrotchetPos), int> M7 = new();
    public readonly Dictionary<string, int> M7ByInterval = new();

    // -------- M8: leap context and recovery
    // (leap interval, motion before, motion after) -> count
    public readonly Dictionary<(string Leap, string Before, string After), int> M8 = new();

    // -------- M9: monotone run ordering
    public int M9AscConforming, M9AscViolating, M9AscEqual;
    public int M9DescConforming, M9DescViolating, M9DescEqual;
    public readonly Dictionary<int, int> M9RunLengths = new();     // motions in the run -> count

    // -------- M10: the high-note law
    public readonly Dictionary<string, int> M10CrotchetTotals = new();    // accent class -> crotchets
    public readonly Dictionary<(string Accent, string Dir), int> M10Leaps = new();
    public readonly Dictionary<(string Accent, string Dir, string Interval), int> M10LeapDetail = new();

    // -------- M11: ornament-figure catalog
    public readonly Dictionary<string, FigureRecord> M11 = new();

    // -------- M12: quaver dissonance
    public readonly Dictionary<QuaverRow, int> M12 = new();
    public int QuaverTotal, QuaverDissonant;

    // -------- corpus bookkeeping
    public int MovementsMeasured, MovementsSkippedNoSpelling, NotesSeen, MotionsSeen;
    public readonly List<string> SkippedMovements = new();

    static void Bump<T>(Dictionary<T, int> d, T key) where T : notnull =>
        d[key] = d.TryGetValue(key, out int n) ? n + 1 : 1;

    public void Measure(Movement mov, List<SurfaceVoice> voices)
    {
        MovementsMeasured++;
        foreach (var v in voices)
        {
            NotesSeen += v.Notes.Count;
            MeasureM7(v);
            MeasureM8(v);
            MeasureM9(v);
            MeasureM10(v);
            MeasureM11(v);
            MeasureM12(v);
        }
    }

    // ------------------------------------------------------------------ M7

    void MeasureM7(SurfaceVoice v)
    {
        for (int i = 0; i < v.Notes.Count; i++)
        {
            if (v.MotionAfter[i] is not { } m) continue;
            MotionsSeen++;
            var a = m.From;
            Bump(M7, (m.Name, a.DurationClass, a.MinimAccent, a.CrotchetPosition));
            Bump(M7ByInterval, m.Name);
        }
    }

    // ------------------------------------------------------------------ M8

    /// <summary>How a neighbouring motion relates to the leap it flanks: its kind, whether it
    /// runs with or against the leap, and its size. "none" when a rest or the voice's end
    /// leaves no adjacent motion there.</summary>
    static string Relative(Motion? other, Motion leap)
    {
        if (other is null) return "none";
        if (other.GenericSteps == 0) return "repeat";
        string rel = Math.Sign(other.GenericSteps) == Math.Sign(leap.GenericSteps)
            ? "same-direction" : "opposite-direction";
        return $"{other.Kind}-{rel}-{other.Size + 1}";
    }

    void MeasureM8(SurfaceVoice v)
    {
        for (int i = 0; i < v.Notes.Count; i++)
        {
            if (v.MotionAfter[i] is not { } m || m.Size < 2) continue;      // leaps only
            Motion? before = i - 1 >= 0 ? v.MotionAfter[i - 1] : null;
            Motion? after = i + 1 < v.MotionAfter.Count ? v.MotionAfter[i + 1] : null;
            Bump(M8, (m.Name, Relative(before, m), Relative(after, m)));
        }
    }

    // ------------------------------------------------------------------ M9

    void MeasureM9(SurfaceVoice v)
    {
        int i = 0;
        while (i < v.MotionAfter.Count)
        {
            if (v.MotionAfter[i] is not { } first || first.GenericSteps == 0) { i++; continue; }
            int sign = Math.Sign(first.GenericSteps);
            int j = i;
            while (j + 1 < v.MotionAfter.Count
                   && v.MotionAfter[j + 1] is { } next
                   && Math.Sign(next.GenericSteps) == sign)
                j++;

            int runLength = j - i + 1;
            if (runLength >= 2)
            {
                Bump(M9RunLengths, runLength);
                for (int k = i; k < j; k++)
                {
                    int sizeA = v.MotionAfter[k]!.Size, sizeB = v.MotionAfter[k + 1]!.Size;
                    if (sizeA == sizeB) { if (sign > 0) M9AscEqual++; else M9DescEqual++; }
                    else if (sign > 0)
                    {
                        // ascending: the practice puts the LARGER interval first, so a
                        // decrease conforms and an increase violates
                        if (sizeB < sizeA) M9AscConforming++; else M9AscViolating++;
                    }
                    else
                    {
                        // descending: the SMALLER interval first, so an increase conforms
                        if (sizeB > sizeA) M9DescConforming++; else M9DescViolating++;
                    }
                }
            }
            i = j + 1;
        }
    }

    // ------------------------------------------------------------------ M10

    void MeasureM10(SurfaceVoice v)
    {
        for (int i = 0; i < v.Notes.Count; i++)
        {
            var n = v.Notes[i];
            if (n.DurationClass != "crotchet") continue;
            Bump(M10CrotchetTotals, n.CrotchetAccent);
            if (v.MotionAfter[i] is not { } m || m.Size < 2) continue;
            Bump(M10Leaps, (n.CrotchetAccent, m.Dir));
            Bump(M10LeapDetail, (n.CrotchetAccent, m.Dir, m.Name));
        }
    }

    // ------------------------------------------------------------------ M11

    void MeasureM11(SurfaceVoice v)
    {
        for (int len = 3; len <= 5; len++)
        {
            for (int start = 0; start + len - 1 < v.Notes.Count; start++)
            {
                bool ok = true;
                bool anyShort = false;
                for (int k = 0; k < len && ok; k++)
                {
                    var n = v.Notes[start + k];
                    if (n.Dur > NoteValue.Minim) ok = false;                 // minim or shorter
                    if (n.Dur <= NoteValue.Semiminim) anyShort = true;       // crotchet or shorter
                    if (k < len - 1 && v.MotionAfter[start + k] is null) ok = false;   // no rests
                }
                if (!ok || !anyShort) continue;

                var key = new System.Text.StringBuilder();
                for (int k = 0; k < len; k++)
                {
                    if (k > 0) key.Append(' ').Append(v.MotionAfter[start + k - 1]!.Name).Append(' ');
                    key.Append(v.Notes[start + k].DurationCode);
                }
                string k2 = key.ToString();
                if (!M11.TryGetValue(k2, out var rec))
                    M11[k2] = rec = new FigureRecord { Length = len, DissonantAt = new int[len] };
                rec.Count++;
                bool any = false;
                for (int k = 0; k < len; k++)
                    if (v.Notes[start + k].Dissonant) { rec.DissonantAt[k]++; any = true; }
                if (any) rec.WindowsWithAnyDissonance++;
            }
        }
    }

    // ------------------------------------------------------------------ M12

    void MeasureM12(SurfaceVoice v)
    {
        for (int i = 0; i < v.Notes.Count; i++)
        {
            var n = v.Notes[i];
            if (n.DurationClass != "quaver") continue;
            QuaverTotal++;
            if (n.Dissonant) QuaverDissonant++;

            Motion? inMotion = i - 1 >= 0 ? v.MotionAfter[i - 1] : null;
            Motion? outMotion = v.MotionAfter[i];

            // where this quaver sits in its run of adjacent quavers
            int runStart = i;
            while (runStart - 1 >= 0 && v.MotionAfter[runStart - 1] is not null
                   && v.Notes[runStart - 1].DurationClass == "quaver") runStart--;
            int runEnd = i;
            while (runEnd + 1 < v.Notes.Count && v.MotionAfter[runEnd] is not null
                   && v.Notes[runEnd + 1].DurationClass == "quaver") runEnd++;
            int runLength = runEnd - runStart + 1, posInRun = i - runStart + 1;
            string pairPosition = runLength switch
            {
                1 => "isolated",
                2 => posInRun == 1 ? "first-of-pair" : "second-of-pair",
                _ => $"run-of-{runLength}-position-{posInRun}",
            };

            Bump(M12, new QuaverRow(
                n.Dissonant,
                inMotion?.Name ?? "none",
                outMotion?.Name ?? "none",
                n.MinimAccent,
                n.CrotchetPosition,
                pairPosition,
                i - 1 >= 0 && v.MotionAfter[i - 1] is not null
                    ? v.Notes[i - 1].DurationClass : "none"));
        }
    }
}
