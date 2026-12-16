namespace PalestrinaAnalysis;

/// <summary>Each voice's compass relative to the tenor's (2026-10-27) — item A1 of the
/// counterpoint thread's `CORPUS_MEASUREMENTS_WANTED_2026-10-27.md`, the register rule that
/// replaces the engine's "chant compass plus 7 semitones per stack" window.
///
/// THE READING (each choice named, so it can be changed):
/// - THE TENOR is the voice the source names tenor. Where several are (two tenors), the lowest
///   sounding of them — the same side the fallback takes. Where none is, the internal voice
///   nearest the bottom (the commission's fallback). A movement with no internal voice and no
///   voice named tenor has no tenor and is skipped. Each case is counted.
/// - A voice's COMPASS is its lowest and highest note in the movement, and its 80% band the
///   duration-weighted 10th and 90th percentile pitches — the §2 ambitus battery's own numbers
///   (<see cref="AmbitusAnalyzer"/>), so the two sections cannot disagree.
/// - Each other voice is grouped by its position (outer-top, outer-bottom) and, when internal,
///   by which side of the tenor it sits in registral order, so an altus and a baritone are not
///   pooled.
/// - THE FINAL is the lowest note of the movement's concluding sonority — a pitch, not a pitch
///   class: the note §1's final is read from. Mode is the movement's
///   <see cref="Movement.Mode"/>.</summary>
public static class VoiceCompass
{
    public sealed class Row
    {
        public required string File, Mode, Voice, Position, Group, Slot, TenorVoice, TenorRule, TenorPosition;
        public int VoiceCount, VoiceIndex, TenorIndex;
        public bool IsTenor;
        public int Low, High, TenorLow, TenorHigh, Final;
        public double P10, P90, TenorP10, TenorP90;
        public int LowVsTenor => Low - TenorLow;
        public int HighVsTenor => High - TenorHigh;
        public double P10VsTenor => P10 - TenorP10;
        public double P90VsTenor => P90 - TenorP90;
        public int LowVsFinal => Low - Final;
        public int HighVsFinal => High - Final;
    }

    public sealed class Result
    {
        public readonly List<Row> Rows = new();
        public int NamedOne, NamedSeveral, Fallback, Skipped;
        public readonly Dictionary<string, int> TenorPositions = new();
    }

    public const string Above = "internal above the tenor", Below = "internal below the tenor";
    public static readonly string[] GroupOrder = { "outer-top", Above, Below, "outer-bottom" };

    public static void Analyze(Movement mov, Result r)
    {
        var vs = mov.Voices;
        int n = vs.Count;
        var named = Enumerable.Range(0, n).Where(i => CrossingAnalyzer.EqualNamed(vs[i].Name, "tenor")).ToList();
        int t; string rule;
        if (named.Count == 1) { t = named[0]; rule = "named"; r.NamedOne++; }
        else if (named.Count > 1) { t = named.Max(); rule = "named, lowest of several"; r.NamedSeveral++; }
        else
        {
            var internals = Enumerable.Range(0, n).Where(i => vs[i].Position == "internal").ToList();
            if (internals.Count == 0) { r.Skipped++; return; }
            t = internals.Max(); rule = "fallback"; r.Fallback++;
        }
        r.TenorPositions[vs[t].Position] = r.TenorPositions.GetValueOrDefault(vs[t].Position) + 1;

        long lastOn = vs.SelectMany(v => v.Notes).Max(x => x.OnTick);
        int final = vs.Select(v => v.NoteAt(lastOn + 1)).Where(x => x != null).Min(x => x!.Pitch);

        var amb = vs.Select(v => AmbitusAnalyzer.Analyze(mov, v)).ToList();
        var ta = amb[t];
        for (int i = 0; i < n; i++)
        {
            var a = amb[i];
            string group = i == t ? "tenor"
                : vs[i].Position != "internal" ? vs[i].Position
                : i < t ? Above : Below;
            r.Rows.Add(new Row
            {
                File = mov.RelPath, Mode = mov.Mode, Voice = vs[i].Name, Position = vs[i].Position,
                Group = group, Slot = n == 4 && t == 2 ? "SATB"[i].ToString() : "",
                TenorVoice = vs[t].Name, TenorRule = rule, TenorPosition = vs[t].Position,
                VoiceCount = n, VoiceIndex = i, TenorIndex = t, IsTenor = i == t,
                Low = a.Min, High = a.Max, P10 = a.P10, P90 = a.P90,
                TenorLow = ta.Min, TenorHigh = ta.Max, TenorP10 = ta.P10, TenorP90 = ta.P90,
                Final = final,
            });
        }
    }
}
