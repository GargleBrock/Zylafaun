using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (SUSPENSION_PROFILE_CORPUS set to a corpus root; output
/// SUSPENSION_PROFILE_OUT): the measurement asked for before planning suspensions as a
/// two-voice figure (2026-11-02, his "I would say yes, but don't you need to measure the
/// corpus first?"). Over the §4 grammar's held suspensions, all movements and the
/// four-voice ones apart: which voice holds and which strikes, by position; the interval
/// struck and the interval resolved to; the striking voice at the resolution; the metric
/// place; the preparation's and the dissonance's lengths; how the held note was
/// approached; the share at a detected cadence; the spacing between suspensions; chains.
/// </summary>
public class SuspensionProfileProbe
{
    internal sealed class Profile
    {
        public int Movements, Suspensions;
        public double Semibreves;
        public readonly Dictionary<string, Dictionary<string, int>> Tables = new();
        public readonly List<double> Gaps = new();

        public void Add(string table, string key)
        {
            if (!Tables.TryGetValue(table, out var t)) Tables[table] = t = new Dictionary<string, int>();
            t[key] = t.GetValueOrDefault(key) + 1;
        }
    }

    private static string Position(Movement mov, int voiceIndex)
        => voiceIndex == 0 ? "top" : voiceIndex == mov.Voices.Count - 1 ? "bottom" : "inner";

    private static bool Dissonant(int a, int b, int lowest)
    {
        int lo = Math.Min(a, b), hi = Math.Max(a, b), ic = (hi - lo) % 12;
        return ic is 1 or 2 or 10 or 11 || (ic is 5 or 6 && lo == lowest);
    }

    private static string IntervalName(int ic) => ic switch
    {
        0 => "unison/8ve", 1 or 2 => "2nd/9th", 3 or 4 => "3rd", 5 => "4th", 6 => "tritone",
        7 => "5th", 8 or 9 => "6th", _ => "7th",
    };

    [Fact]
    public void ProfileTheCorpusSuspensions()
    {
        string? root = Environment.GetEnvironmentVariable("SUSPENSION_PROFILE_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("SUSPENSION_PROFILE_OUT") ?? "suspension-profile.md";

        var all = new Profile();
        var four = new Profile();
        long semibreve = 4 * NoteValue.Tpq;

        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            foreach (var v in mov.Voices) v.BuildPhrases(NoteValue.Semiminim);   // the analyzer's phrase gap
            var targets = mov.Voices.Count == 4 ? new[] { all, four } : new[] { all };
            var events = DissonanceAnalyzer.Analyze(mov);
            var cadences = CadenceAnalyzer.Analyze(mov);
            var cadenceBySusp = new Dictionary<long, CadenceEvent>();
            foreach (var c in cadences) if (c.SuspOnset >= 0) cadenceBySusp[c.SuspOnset] = c;
            var arrivals = cadences.Select(c => c.T).OrderBy(t => t).ToList();
            var suspended = events.Where(e => !e.Struck && e.Kind == "suspension" && e.VoiceIndex >= 0 && e.NoteIndex >= 0)
                .ToList();
            var suspendedNotes = suspended.Select(e => (e.VoiceIndex, e.NoteIndex)).ToHashSet();

            foreach (var p in targets)
            {
                p.Movements++;
                p.Semibreves += mov.LastOffTick / (double)semibreve;
                var ticks = suspended.Select(e => e.Tick).Distinct().OrderBy(t => t).ToList();
                for (int k = 1; k < ticks.Count; k++) p.Gaps.Add((ticks[k] - ticks[k - 1]) / (double)semibreve);
            }

            foreach (var e in suspended)
            {
                var voice = mov.Voices[e.VoiceIndex];
                var n = voice.Notes[e.NoteIndex];
                long t = e.Tick;
                int lowest = int.MaxValue;
                foreach (var ov in mov.Voices) if (ov.NoteAt(t) is { } s && s.Pitch < lowest) lowest = s.Pitch;

                // The striker: a voice attacking at t, dissonant with the held tone (the lowest such).
                int strikerIndex = -1; CorpusNote? strike = null;
                for (int vi = 0; vi < mov.Voices.Count; vi++)
                {
                    if (vi == e.VoiceIndex) continue;
                    var s = mov.Voices[vi].NoteAt(t);
                    if (s == null || s.OnTick != t || !Dissonant(s.Pitch, n.Pitch, lowest)) continue;
                    if (strike == null || s.Pitch < strike.Pitch) { strike = s; strikerIndex = vi; }
                }
                var res = e.NoteIndex + 1 < voice.Notes.Count && voice.Notes[e.NoteIndex + 1].OnTick == n.OffTick
                    ? voice.Notes[e.NoteIndex + 1] : null;

                foreach (var p in targets)
                {
                    p.Suspensions++;
                    string held = Position(mov, e.VoiceIndex);
                    string striker = strikerIndex < 0 ? "none attacking" : Position(mov, strikerIndex);
                    p.Add("held voice", held);
                    p.Add("striking voice", striker);
                    p.Add("held voice -> striking voice", $"{held} held, {striker} strikes");
                    p.Add("held tone over the lowest voice", n.Pitch == lowest ? "held tone IS the lowest" : IntervalName((n.Pitch - lowest) % 12));
                    if (strike != null)
                    {
                        bool above = n.Pitch > strike.Pitch;
                        int ic = Math.Abs(n.Pitch - strike.Pitch) % 12;
                        string struck = (above ? "held above: " : "held below: ") + IntervalName(ic);
                        p.Add("interval struck (held against striker)", struck);
                        // the striker at the resolution: still sounding, or moved
                        if (res != null)
                        {
                            var strikerNow = mov.Voices[strikerIndex].NoteAt(res.OnTick);
                            p.Add("the striking voice at the resolution",
                                strikerNow == null ? "silent" : ReferenceEquals(strikerNow, strike) ? "still holding its strike" : "has moved");
                            if (strikerNow != null)
                                p.Add("struck -> resolved (against the striker then)",
                                    $"{struck} -> {IntervalName(Math.Abs(res.Pitch - strikerNow.Pitch) % 12)}");
                        }
                    }
                    p.Add("metric place of the dissonance", e.BeatClass);
                    p.Add("preparation (held note before the strike), minims",
                        Bucket((t - n.OnTick) / (double)(2 * NoteValue.Tpq)));
                    p.Add("dissonance length, minims", Bucket(e.DurTicks / (double)(2 * NoteValue.Tpq)));
                    p.Add("resolution note length, minims", res == null ? "no joined resolution" : Bucket((res.OffTick - res.OnTick) / (double)(2 * NoteValue.Tpq)));
                    // how the held note was approached
                    string approach = "rest or first";
                    if (e.NoteIndex > 0 && voice.Notes[e.NoteIndex - 1].OffTick == n.OnTick)
                    {
                        int d = n.Pitch - voice.Notes[e.NoteIndex - 1].Pitch;
                        approach = d == 0 ? "same pitch" : d is 1 or 2 ? "step up" : d is -1 or -2 ? "step down"
                            : d > 0 ? "leap up" : "leap down";
                    }
                    p.Add("approach to the held note", approach);
                    p.Add("held note struck on", n.OnTick % semibreve == 0 ? "a semibreve onset" : n.OnTick % (2 * NoteValue.Tpq) == 0 ? "the weak minim" : "off the minim grid");
                    // cadence
                    if (cadenceBySusp.TryGetValue(t, out var cad) || cadenceBySusp.TryGetValue(n.OnTick, out cad))
                        p.Add("at a detected cadence", cad.Evaded
                            ? "the detector's EVADED class (a held 4th or 7th resolved down by step, no arrival within a breve)"
                            : cad.PhraseFinal ? "an arriving cadence's suspension, phrase-final" : "an arriving cadence's suspension, not phrase-final");
                    else
                    {
                        int ix = arrivals.BinarySearch(t);
                        if (ix < 0) ix = ~ix;
                        double toNext = ix < arrivals.Count ? (arrivals[ix] - t) / (double)semibreve : double.PositiveInfinity;
                        p.Add("at a detected cadence", toNext <= 2 ? "not its suspension, a cadence within 2 semibreves" : "no cadence within 2 semibreves");
                    }
                    // chains: the resolution note itself suspended
                    p.Add("chain", res != null && suspendedNotes.Contains((e.VoiceIndex, e.NoteIndex + 1)) ? "its resolution is suspended in turn" : "not chained onward");
                }
            }
        }

        var sb = new StringBuilder();
        foreach (var (name, p) in new[] { ("ALL MOVEMENTS", all), ("FOUR-VOICE MOVEMENTS", four) })
        {
            sb.AppendLine($"## {name}: {p.Movements} movements, {p.Semibreves:0} semibreves, {p.Suspensions} suspensions ({100.0 * p.Suspensions / p.Semibreves:0.0} per 100 semibreves)");
            sb.AppendLine();
            foreach (var (table, counts) in p.Tables)
            {
                int total = counts.Values.Sum();
                sb.AppendLine($"{table}:");
                foreach (var kv in counts.OrderByDescending(kv => kv.Value).Take(14))
                    sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.0}%)");
                sb.AppendLine();
            }
            var g = p.Gaps.OrderBy(x => x).ToList();
            double Q(double q) => g.Count == 0 ? 0 : g[(int)Math.Min(g.Count - 1, Math.Floor(q * g.Count))];
            sb.AppendLine($"gap between successive suspension onsets (any voice), semibreves: p10 {Q(0.1):0.##}, p25 {Q(0.25):0.##}, median {Q(0.5):0.##}, p75 {Q(0.75):0.##}, p90 {Q(0.9):0.##}; "
                + $"within one semibreve {100.0 * g.Count(x => x <= 1) / Math.Max(1, g.Count):0.0}%");
            sb.AppendLine();
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// The suspension figure planner's tables (2026-11-02, RULINGS C105: plan the
    /// suspension itself as a two-voice figure at the corpus's rate, voices, intervals
    /// and spacing). Run by hand: FIGURE_TABLES_CORPUS a corpus root, FIGURE_TABLES_OUT
    /// the output. Per voice count: the rate; the held and striking voices by position;
    /// the interval struck, split by held above and held below; and the gap from one
    /// suspension's strike to the next in whole semibreves (0 = struck together).
    /// </summary>
    [Fact]
    public void ProfileTheFigurePlanTables()
    {
        string? root = Environment.GetEnvironmentVariable("FIGURE_TABLES_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("FIGURE_TABLES_OUT") ?? "figure-tables.md";
        long semibreve = 4 * NoteValue.Tpq;
        var byCount = new SortedDictionary<int, Profile>();

        foreach (var mov in CorpusLoader.LoadAll(root))
        {
            if (!byCount.TryGetValue(mov.Voices.Count, out var p)) byCount[mov.Voices.Count] = p = new Profile();
            p.Movements++;
            p.Semibreves += mov.LastOffTick / (double)semibreve;
            var suspended = DissonanceAnalyzer.Analyze(mov)
                .Where(e => !e.Struck && e.Kind == "suspension" && e.VoiceIndex >= 0 && e.NoteIndex >= 0)
                .OrderBy(e => e.Tick).ToList();
            for (int k = 1; k < suspended.Count; k++)
                p.Add("gap to the next strike, whole semibreves",
                    Math.Round((suspended[k].Tick - suspended[k - 1].Tick) / (double)semibreve).ToString("00"));
            foreach (var e in suspended)
            {
                var n = mov.Voices[e.VoiceIndex].Notes[e.NoteIndex];
                long t = e.Tick;
                int lowest = int.MaxValue;
                foreach (var ov in mov.Voices) if (ov.NoteAt(t) is { } s && s.Pitch < lowest) lowest = s.Pitch;
                int strikerIndex = -1; CorpusNote? strike = null;
                for (int vi = 0; vi < mov.Voices.Count; vi++)
                {
                    if (vi == e.VoiceIndex) continue;
                    var s = mov.Voices[vi].NoteAt(t);
                    if (s == null || s.OnTick != t || !Dissonant(s.Pitch, n.Pitch, lowest)) continue;
                    if (strike == null || s.Pitch < strike.Pitch) { strike = s; strikerIndex = vi; }
                }
                p.Suspensions++;
                string held = Position(mov, e.VoiceIndex);
                string striker = strikerIndex < 0 ? "none attacking" : Position(mov, strikerIndex);
                p.Add("held voice -> striking voice", $"{held} held, {striker} strikes");
                p.Add("held voice -> striking voice, by voice number (0 = top)", $"{e.VoiceIndex} held, {(strikerIndex < 0 ? "none" : strikerIndex.ToString())} strikes");
                if (strike != null)
                {
                    bool above = n.Pitch > strike.Pitch;
                    int ic = Math.Abs(n.Pitch - strike.Pitch) % 12;
                    p.Add(above ? "interval struck, held above" : "interval struck, held below", $"{IntervalName(ic)} ({ic})");
                }
                p.Add("dissonance on a semibreve onset", t % semibreve == 0 ? "yes" : "no");
            }
        }

        var sb = new StringBuilder();
        foreach (var (count, p) in byCount)
        {
            sb.AppendLine($"## {count} VOICES: {p.Movements} movements, {p.Semibreves:0} semibreves, {p.Suspensions} suspensions ({100.0 * p.Suspensions / Math.Max(1, p.Semibreves):0.00} per 100 semibreves)");
            sb.AppendLine();
            foreach (var (table, counts) in p.Tables)
            {
                int total = counts.Values.Sum();
                sb.AppendLine($"{table} (n {total}):");
                var rows = table.StartsWith("gap") ? counts.OrderBy(kv => kv.Key) : counts.OrderByDescending(kv => kv.Value);
                foreach (var kv in rows.Take(40))
                    sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.00}%)");
                sb.AppendLine();
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>
    /// The clausula kernel's placement (2026-11-02, RULINGS C104: plan the two-voice
    /// cadence with its suspension inside phrases as well as at their ends, as often as in
    /// the corpus; the defaults match the corpus). Run by hand: KERNEL_PROFILE_CORPUS a
    /// corpus root, KERNEL_PROFILE_OUT the output. Four-voice movements. Per detected
    /// cadence (CadenceAnalyzer): its form, its place (movement-final, phrase-final,
    /// interior), the degree it converges on over the movement's final, the voices that
    /// carry it, the arrival's interval and metric place, the suspension and its timing,
    /// and the spacing between arrivals.
    /// </summary>
    [Fact]
    public void ProfileTheCadenceKernels()
    {
        string? root = Environment.GetEnvironmentVariable("KERNEL_PROFILE_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("KERNEL_PROFILE_OUT") ?? "kernel-profile.md";
        var p = new Profile();
        foreach (var mov in CorpusLoader.LoadAll(root))
            if (mov.Voices.Count == 4) AddKernels(p, mov);
        File.WriteAllText(outPath, KernelReport("FOUR-VOICE MOVEMENTS", p));
    }

    private static string Degree(int semitones) => semitones switch
    {
        0 => "final", 1 => "minor 2nd", 2 => "2nd", 3 => "minor 3rd", 4 => "major 3rd", 5 => "4th",
        6 => "tritone", 7 => "5th", 8 => "minor 6th", 9 => "major 6th", 10 => "minor 7th", _ => "major 7th",
    };

    internal static void AddKernels(Profile p, Movement mov)
    {
        long semibreve = NoteValue.Semibreve, minim = NoteValue.Minim;
        foreach (var v in mov.Voices) if (v.Phrases.Count == 0) v.BuildPhrases(NoteValue.Semiminim);   // the analyzer's phrase gap
        p.Movements++;
        p.Semibreves += mov.LastOffTick / (double)semibreve;
        var cadences = CadenceAnalyzer.Analyze(mov);
        var arrivals = new List<(long T, string Place)>();
        foreach (var c in cadences)
        {
            string form = c.Evaded ? "evaded" : c.Tenorizans is null ? "bassizans-only (4-3 over the bass's leap)" : "cantizans + tenorizans";
            p.Add("form", form);
            if (c.Evaded)
            {
                p.Add("evaded: what the lower voice does next", c.EvasionKind);
                p.Add("evaded: suspension", c.Susp.ToString());
                continue;
            }
            p.Suspensions++;   // here: kernels counted
            string place = c.MovementFinal ? "movement-final" : c.PhraseFinal ? "phrase-final" : "interior";
            arrivals.Add((c.T, place));
            p.Add("place", place);
            string placeGroup = place == "interior" ? "interior" : "phrase or movement end";
            p.Add("suspension, " + placeGroup, c.Susp.ToString());
            p.Add("suspension, all", c.Susp.ToString());
            if (mov.FinalPc >= 0)
                p.Add("converges on (over the movement's final), " + placeGroup,
                    Degree(CadenceAnalyzer.Mod12(c.ResolutionPc - mov.FinalPc)));
            string Pos(VoicePart? v) => v is null ? "none" : Position(mov, mov.Voices.IndexOf(v));
            p.Add("cantizans (rises into the arrival, carries the suspension) position", Pos(c.Cantizans));
            p.Add("tenorizans (falls into the arrival) position", Pos(c.Tenorizans));
            p.Add("cantizans / tenorizans pair", $"{Pos(c.Cantizans)} / {Pos(c.Tenorizans)}");
            if (c.Susp != SuspensionKind.None)
                p.Add("cantizans / tenorizans pair, with a suspension", $"{Pos(c.Cantizans)} / {Pos(c.Tenorizans)}");
            p.Add("cantizans sounds above the tenorizans", c.CantizansAbove ? "above" : "below");
            p.Add("cantizans rise into the arrival", c.CantizansRise == 1 ? "semitone" : "whole tone");
            if (c.Tenorizans is not null)
                p.Add("tenorizans fall into the arrival", c.TenorizansFall == 1 ? "semitone" : "whole tone");
            if (c.Cantizans?.NoteAt(c.T) is { } cn && c.Tenorizans?.NoteAt(c.T) is { } tn)
            {
                int iv = Math.Abs(cn.Pitch - tn.Pitch);
                p.Add("arrival interval between the two", iv == 0 ? "unison" : iv == 12 ? "octave" : iv == 24 ? "two octaves" : $"{iv} semitones");
            }
            p.Add("arrival metric place", c.T % semibreve == 0 ? "semibreve onset" : c.T % minim == 0 ? "weak minim" : "off the minim grid");
            if (c.Susp != SuspensionKind.None && c.SuspOnset >= 0)
            {
                p.Add("suspension onset metric place", c.SuspOnset % semibreve == 0 ? "semibreve onset" : c.SuspOnset % minim == 0 ? "weak minim" : "off the minim grid");
                p.Add("suspension onset to arrival, minims", Bucket((c.T - c.SuspOnset) / (double)minim));
                p.Add("dissonance length, minims", Bucket(c.SuspLen / (double)minim));
                p.Add("figure from the resolution to the arrival (semitones from the arrival tone : eighths)", c.OrnamentFigure == "" ? "(none)" : c.OrnamentFigure);
            }
            p.Add("arrival tied (cantizans reaches the tone before the arrival)", c.ArrivalTied ? "tied" : "struck");
            p.Add("bass motion into the arrival, " + placeGroup, c.BassMotion);
            p.Add("bass is a kernel voice", c.BassIsKernelVoice ? "yes" : "no");
            p.Add("sonority at the arrival, " + placeGroup, c.Sonority);
        }
        arrivals.Sort((a, b) => a.T.CompareTo(b.T));
        for (int k = 1; k < arrivals.Count; k++)
        {
            double gap = (arrivals[k].T - arrivals[k - 1].T) / (double)semibreve;
            if (gap > 0) p.Gaps.Add(gap);
        }
    }

    internal static string KernelReport(string name, Profile p)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"## {name}: {p.Movements} movements, {p.Semibreves:0} semibreves, {p.Suspensions} cadences arriving ({100.0 * p.Suspensions / Math.Max(1, p.Semibreves):0.0} per 100 semibreves)");
        sb.AppendLine();
        foreach (var (table, counts) in p.Tables)
        {
            int total = counts.Values.Sum();
            sb.AppendLine($"{table} (n {total}, {100.0 * total / Math.Max(1, p.Semibreves):0.0} per 100 semibreves):");
            foreach (var kv in counts.OrderByDescending(kv => kv.Value).Take(14))
                sb.AppendLine($"  {kv.Key}: {kv.Value} ({100.0 * kv.Value / total:0.0}%)");
            sb.AppendLine();
        }
        var g = p.Gaps.OrderBy(x => x).ToList();
        double Q(double q) => g.Count == 0 ? 0 : g[(int)Math.Min(g.Count - 1, Math.Floor(q * g.Count))];
        sb.AppendLine($"gap between successive arrivals (distinct ticks), semibreves: p10 {Q(0.1):0.##}, p25 {Q(0.25):0.##}, median {Q(0.5):0.##}, p75 {Q(0.75):0.##}, p90 {Q(0.9):0.##}; "
            + $"within one semibreve {100.0 * g.Count(x => x <= 1) / Math.Max(1, g.Count):0.0}%, within two {100.0 * g.Count(x => x <= 2) / Math.Max(1, g.Count):0.0}%");
        return sb.ToString();
    }

    private static string Bucket(double minims) => minims switch
    {
        < 0.75 => "under a minim",
        < 1.25 => "1",
        < 1.75 => "1.5",
        < 2.25 => "2",
        < 3.25 => "3",
        < 4.25 => "4",
        _ => "more than 4",
    };
}
