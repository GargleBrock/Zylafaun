namespace PalestrinaAnalysis;

// ---------------------------------------------------------------- ambitus ----

public sealed class AmbitusRow
{
    public required string File, Voice;
    public int Rank, Channel;
    public string Position = "";     // ISS-162: report on this, never on Rank
    public int Min, Max;
    public int Span => Max - Min;
    public double P05, P10, P50, P90, P95;   // duration-weighted percentile pitches
    public double TessituraWidth => P90 - P10;
    public long TotalDur;
}

public static class AmbitusAnalyzer
{
    public static AmbitusRow Analyze(Movement mov, VoicePart v)
    {
        var row = new AmbitusRow
        {
            File = mov.RelPath, Voice = v.Name, Rank = v.Rank, Channel = v.Channel, Position = v.Position,
            Min = v.Notes.Min(n => n.Pitch), Max = v.Notes.Max(n => n.Pitch),
            TotalDur = v.Notes.Sum(n => n.Dur),
        };
        var weighted = v.Notes.OrderBy(n => n.Pitch).ToList();
        row.P05 = Percentile(weighted, row.TotalDur, 0.05);
        row.P10 = Percentile(weighted, row.TotalDur, 0.10);
        row.P50 = Percentile(weighted, row.TotalDur, 0.50);
        row.P90 = Percentile(weighted, row.TotalDur, 0.90);
        row.P95 = Percentile(weighted, row.TotalDur, 0.95);
        return row;
    }

    static double Percentile(List<CorpusNote> sortedByPitch, long totalDur, double q)
    {
        long target = (long)(totalDur * q);
        long acc = 0;
        foreach (var n in sortedByPitch)
        {
            acc += n.Dur;
            if (acc >= target) return n.Pitch;
        }
        return sortedByPitch[^1].Pitch;
    }
}

// ----------------------------------------------------------- voice crossing ----

public sealed class CrossingEpisode
{
    public required string File;
    public required string UpperVoice, LowerVoice;
    public required string PairKind;          // equal | adjacent | non-adjacent
    public long StartTick, EndTick;
    public int MaxDepth;                      // deepest inversion in semitones
    public double PosInUpperPhrase = -1, PosInLowerPhrase = -1;
    public long Dur => EndTick - StartTick;
}

public sealed class PairCrossingStat
{
    public required string File, UpperVoice, LowerVoice, PairKind;
    public long BothSoundingTicks, InvertedTicks, UnisonTicks;
    public int Episodes;
}

public static class CrossingAnalyzer
{
    /// <summary>Two voices are an EQUAL-NAMED pair when the source gives them the same part name
    /// apart from a numeral — Cantus I and Cantus II, tenor and tenor 2. That is the relationship
    /// §8.1 reports on and the one that actually predicts crossing: equal voices share a register
    /// and interleave.
    ///
    /// This replaced a fixed list of rank tuples {(0,1),(2,3),(4,5),(6,7)} on 2026-08-16, ISS-162.
    /// Those tuples encoded the old MIDI corpus's channel scheme, where rank 0 and 1 really were
    /// the two Cantus parts. On the kern corpus ranks are dense and assigned by mean sounding
    /// pitch, so (0,1) meant nothing more than "the top two voices" and the bucket §8.1 published
    /// as "equal-named" was neither equal nor named — it was the 1st-2nd and 3rd-4th voice pairs
    /// of every movement.</summary>
    public static bool EqualNamed(string a, string b) => NormalizePartName(a) == NormalizePartName(b);

    /// <summary>A part name with its numeral, case, spacing and punctuation removed, so that
    /// "Cantus I" and "cantus2" compare equal. Roman numerals up to III and trailing digits are
    /// the only forms the two sources use.</summary>
    static string NormalizePartName(string name)
    {
        string s = new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        foreach (string suffix in new[] { "iii", "ii", "i", "3", "2", "1" })
            if (s.Length > suffix.Length && s.EndsWith(suffix, StringComparison.Ordinal))
                return s[..^suffix.Length];
        return s;
    }

    public static (List<CrossingEpisode>, List<PairCrossingStat>) Analyze(Movement mov)
    {
        var episodes = new List<CrossingEpisode>();
        var stats = new List<PairCrossingStat>();
        var voices = mov.Voices;
        for (int a = 0; a < voices.Count; a++)
        for (int b = a + 1; b < voices.Count; b++)
        {
            var up = voices[a]; var lo = voices[b];
            string kind = EqualNamed(up.Name, lo.Name) ? "equal-named"
                : b == a + 1 ? "adjacent" : "non-adjacent";
            var stat = new PairCrossingStat
            { File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name, PairKind = kind };

            var ticks = new SortedSet<long>();
            foreach (var n in up.Notes) { ticks.Add(n.OnTick); ticks.Add(n.OffTick); }
            foreach (var n in lo.Notes) { ticks.Add(n.OnTick); ticks.Add(n.OffTick); }
            var bounds = ticks.ToList();

            CrossingEpisode? cur = null;
            for (int i = 0; i + 1 < bounds.Count; i++)
            {
                long t = bounds[i], t2 = bounds[i + 1];
                var nu = up.NoteAt(t); var nl = lo.NoteAt(t);
                bool both = nu != null && nl != null;
                if (both)
                {
                    stat.BothSoundingTicks += t2 - t;
                    if (nu!.Pitch == nl!.Pitch) stat.UnisonTicks += t2 - t;
                    if (nu.Pitch < nl.Pitch)
                    {
                        stat.InvertedTicks += t2 - t;
                        if (cur == null)
                        {
                            cur = new CrossingEpisode
                            { File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name, PairKind = kind, StartTick = t };
                        }
                        cur.EndTick = t2;
                        cur.MaxDepth = Math.Max(cur.MaxDepth, nl.Pitch - nu.Pitch);
                        continue;
                    }
                }
                if (cur != null) { Finish(cur, up, lo); episodes.Add(cur); stat.Episodes++; cur = null; }
            }
            if (cur != null) { Finish(cur, up, lo); episodes.Add(cur); stat.Episodes++; }
            stats.Add(stat);
        }
        return (episodes, stats);
    }

    static void Finish(CrossingEpisode ep, VoicePart up, VoicePart lo)
    {
        long mid = (ep.StartTick + ep.EndTick) / 2;
        var pu = up.PhraseContaining(mid);
        var pl = lo.PhraseContaining(mid);
        if (pu != null) ep.PosInUpperPhrase = Math.Clamp(pu.PositionOf(mid), 0, 1);
        if (pl != null) ep.PosInLowerPhrase = Math.Clamp(pl.PositionOf(mid), 0, 1);
    }
}

// ----------------------------------------------------------------- extrema ----

public sealed class PhraseExtremaRow
{
    public required string File, Voice;
    public int Rank;
    public string Position = "";     // ISS-162: report on this, never on Rank
    public int PhraseIndex, NoteCount;
    public long StartTick, EndTick;
    public int MaxPitch, MinPitch;
    public int MaxTouches, MinTouches;
    public double MaxPosFirst, MaxPosLast, MinPosFirst, MinPosLast;
    public string MaxApproach = "", MaxDeparture = "";   // signed semitone interval or phrase-edge
    public string MinApproach = "", MinDeparture = "";
}

public sealed class MovementExtremaRow
{
    public required string File, Voice;
    public int Rank;
    public string Position = "";     // ISS-162: report on this, never on Rank
    public int MaxPitch, MaxTouches; public double MaxPos;
    public int MinPitch, MinTouches; public double MinPos;
    public int PhrasesTouchingMax, PhrasesTouchingMin, PhraseCount;
}

public static class ExtremaAnalyzer
{
    public static List<PhraseExtremaRow> PhraseRows(Movement mov, VoicePart v)
    {
        var rows = new List<PhraseExtremaRow>();
        for (int pi = 0; pi < v.Phrases.Count; pi++)
        {
            var ph = v.Phrases[pi];
            var notes = v.Notes.GetRange(ph.StartIndex, ph.NoteCount);
            int max = notes.Max(n => n.Pitch), min = notes.Min(n => n.Pitch);
            var maxIdx = Enumerable.Range(0, notes.Count).Where(i => notes[i].Pitch == max).ToList();
            var minIdx = Enumerable.Range(0, notes.Count).Where(i => notes[i].Pitch == min).ToList();
            var row = new PhraseExtremaRow
            {
                File = mov.RelPath, Voice = v.Name, Rank = v.Rank, Position = v.Position,
                PhraseIndex = pi, NoteCount = notes.Count,
                StartTick = ph.StartTick, EndTick = ph.EndTick,
                MaxPitch = max, MinPitch = min,
                MaxTouches = maxIdx.Count, MinTouches = minIdx.Count,
                MaxPosFirst = ph.PositionOf(notes[maxIdx[0]].OnTick),
                MaxPosLast = ph.PositionOf(notes[maxIdx[^1]].OnTick),
                MinPosFirst = ph.PositionOf(notes[minIdx[0]].OnTick),
                MinPosLast = ph.PositionOf(notes[minIdx[^1]].OnTick),
                MaxApproach = maxIdx[0] == 0 ? "phrase-initial" : (max - notes[maxIdx[0] - 1].Pitch).ToString("+0;-0"),
                MaxDeparture = maxIdx[^1] == notes.Count - 1 ? "phrase-final" : (notes[maxIdx[^1] + 1].Pitch - max).ToString("+0;-0"),
                MinApproach = minIdx[0] == 0 ? "phrase-initial" : (min - notes[minIdx[0] - 1].Pitch).ToString("+0;-0"),
                MinDeparture = minIdx[^1] == notes.Count - 1 ? "phrase-final" : (notes[minIdx[^1] + 1].Pitch - min).ToString("+0;-0"),
            };
            rows.Add(row);
        }
        return rows;
    }

    public static MovementExtremaRow MovementRow(Movement mov, VoicePart v)
    {
        int max = v.Notes.Max(n => n.Pitch), min = v.Notes.Min(n => n.Pitch);
        var maxNotes = v.Notes.Where(n => n.Pitch == max).ToList();
        var minNotes = v.Notes.Where(n => n.Pitch == min).ToList();
        long first = v.Notes[0].OnTick, last = v.Notes[^1].OnTick;
        double span = Math.Max(1, last - first);
        int phTouchMax = v.Phrases.Count(ph => v.Notes.GetRange(ph.StartIndex, ph.NoteCount).Any(n => n.Pitch == max));
        int phTouchMin = v.Phrases.Count(ph => v.Notes.GetRange(ph.StartIndex, ph.NoteCount).Any(n => n.Pitch == min));
        return new MovementExtremaRow
        {
            File = mov.RelPath, Voice = v.Name, Rank = v.Rank, Position = v.Position,
            MaxPitch = max, MaxTouches = maxNotes.Count, MaxPos = (maxNotes[0].OnTick - first) / span,
            MinPitch = min, MinTouches = minNotes.Count, MinPos = (minNotes[0].OnTick - first) / span,
            PhrasesTouchingMax = phTouchMax, PhrasesTouchingMin = phTouchMin, PhraseCount = v.Phrases.Count,
        };
    }
}
