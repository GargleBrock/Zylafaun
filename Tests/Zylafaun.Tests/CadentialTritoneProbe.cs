using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// His order of 2026-11-26 (C156 eighth amendment): "our defaults must bring us to Palestrina's
/// cadential use of the tritone." This measures, with one piece of code on Palestrina's movements
/// and on the program's pieces, what sounds at the PENULTIMATE MOMENT of every suspension cadence:
/// the moment just before the arrival, when the suspension has resolved to the leading note.
///
/// A SUSPENSION CADENCE is what the corpus tool's <see cref="CadenceAnalyzer"/> finds (not evaded,
/// with a suspension). At its penultimate moment the probe reads: how many voices sound; which
/// voice is lowest (the voice that steps down to the final, the voice with the leading note, or
/// another voice, and how that one goes into the arrival); whether the leading note stands a
/// tritone from another voice (that voice's note is called the PARTNER; in D, F, B it is the F);
/// whether the sounding notes are exactly a diminished triad, and with its third lowest; and, for
/// the leading note's tritone, how it begins, how long it sounds and where the partner goes.
///
/// CADENCE_TRITONE_OUT = the report file (the probe runs only when it is set);
/// CADENCE_TRITONE_CORPUS = the corpus folder (MEASURE_CORPUS_MODE and MEASURE_CORPUS_AMBITUS keep
/// one mode, as for every C152 measurement); CADENCE_TRITONE_HIS_VOICES = 4 (default) keeps his
/// four-voice movements, "all" keeps every movement; CADENCE_TRITONE_SETS = label=path;label=path,
/// the program's pieces as SilentFrameProbe's SILENT_FRAME_DUMP writes them.
/// </summary>
public class CadentialTritoneProbe
{
    /// <summary>One column of the report: its sections in order, each section's rows in order,
    /// and each row's value with its unit ("%" for a share, "" for a count).</summary>
    internal sealed class Column
    {
        public readonly List<string> Sections = new();
        public readonly Dictionary<string, List<string>> Rows = new(StringComparer.Ordinal);
        public readonly Dictionary<(string Section, string Row), (double Value, string Unit)> Values = new();

        public void Set(string section, string row, double value, string unit)
        {
            if (!Rows.TryGetValue(section, out var rows)) { Sections.Add(section); Rows[section] = rows = new List<string>(); }
            if (!rows.Contains(row)) rows.Add(row);
            Values[(section, row)] = (value, unit);
        }

        /// <summary>A tally as shares of <paramref name="of"/>, the largest first.</summary>
        public void Shares(string section, Dictionary<string, int> tally, int of)
        {
            foreach (var kv in tally.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal))
                Set(section, kv.Key, of == 0 ? double.NaN : 100.0 * kv.Value / of, "%");
        }
    }

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("CADENCE_TRITONE_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("CADENCE_TRITONE_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("CADENCE_TRITONE_SETS") ?? "";
        bool allVoiceCounts = Environment.GetEnvironmentVariable("CADENCE_TRITONE_HIS_VOICES") == "all";

        var columns = new List<(string Label, Column Figures)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => allVoiceCounts || m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina", Figures(his)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()))));
        }
        File.WriteAllText(outPath, Report(columns));
    }

    private const string StepsToFinal = "the voice that steps down to the final";
    private const string HasLeadingNote = "the voice with the leading note";

    internal static void Count(Dictionary<string, int> tally, string key) => tally[key] = tally.GetValueOrDefault(key) + 1;

    private static Column Figures(List<Movement> movements)
    {
        int pieces = 0, cadences = 0, unread = 0;
        double semibreves = 0;
        var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
        var sounding = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowest = new Dictionary<string, int>(StringComparer.Ordinal);
        int leadTritone = 0, anyTritone = 0, diminished = 0, diminishedThirdLowest = 0;
        var byLowest = new Dictionary<string, (int Has, int Of)>(StringComparer.Ordinal);
        var bySounding = new Dictionary<string, (int Has, int Of)>(StringComparer.Ordinal);
        var byKind = new Dictionary<string, (int Has, int Of)>(StringComparer.Ordinal);
        var partnerMove = new Dictionary<string, int>(StringComparer.Ordinal);
        var partnerVoice = new Dictionary<string, int>(StringComparer.Ordinal);
        var partnerPlace = new Dictionary<string, int>(StringComparer.Ordinal);
        var begun = new Dictionary<string, int>(StringComparer.Ordinal);
        var length = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowestUnder = new Dictionary<string, int>(StringComparer.Ordinal);
        var sonorityUnder = new Dictionary<string, int>(StringComparer.Ordinal);
        // 2026-11-27: the note lengths at the suspension cadence, for the question whether the
        // program may stage the suspension where the chant moves in minims.
        int withStepper = 0, dissonanceRead = 0, shortPenult = 0, preparationRead = 0;
        // 2026-11-27 (his "can we get any closer to Palestrina's numbers"): the degree each
        // suspension cadence falls on, and the closes whose stepping voice comes down a semitone.
        int onFinal = 0, stepperCadences = 0, semitoneFall = 0;
        var degree = new Dictionary<string, int>(StringComparer.Ordinal);
        var dissonancePlace = new Dictionary<string, int>(StringComparer.Ordinal);
        var preparationLength = new Dictionary<string, int>(StringComparer.Ordinal);
        var dissonanceLength = new Dictionary<string, int>(StringComparer.Ordinal);
        var penultLength = new Dictionary<string, int>(StringComparer.Ordinal);
        var antepenultLength = new Dictionary<string, int>(StringComparer.Ordinal);
        var bothLength = new Dictionary<string, int>(StringComparer.Ordinal);
        var dissonanceUnderShort = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            if (voices.Count == 0) continue;
            pieces++;
            semibreves += voices.Max(v => v.Notes[^1].OffTick) / (double)NoteValue.Semibreve;
            mov.AssignVoicePositions();
            foreach (var v in mov.Voices) if (v.Phrases.Count == 0) v.BuildPhrases(NoteValue.Semiminim);
            // The piece's final: the lowest tone of its last sonority (the corpus's own naming
            // of a movement's mode), for the degree each cadence falls on.
            long endTick = voices.Max(v => v.Notes[^1].OffTick) - 1;
            int lowestLast = voices.Select(v => IndexAt(v, endTick) is int k && k >= 0 ? v.Notes[k].Pitch : int.MaxValue).Min();
            int finalPc = lowestLast == int.MaxValue ? -1 : lowestLast % 12;
            var seen = new HashSet<long>();
            foreach (var e in CadenceAnalyzer.Analyze(mov))
            {
                if (e.Evaded || e.Susp == SuspensionKind.None || e.Cantizans is null || !seen.Add(e.T)) continue;
                long p = e.T - 1;
                var at = voices.Select(v => (Voice: v, Index: IndexAt(v, p))).Where(x => x.Index >= 0).ToList();
                int lead = at.FindIndex(x => ReferenceEquals(x.Voice, e.Cantizans));
                if (lead < 0 || at.Count < 2) { unread++; continue; }
                cadences++;

                string kind = e.Susp switch
                {
                    SuspensionKind.SevenSix => "7-6 (the leading note's voice above the voice that steps down)",
                    SuspensionKind.TwoThree => "2-3 (the leading note's voice below the voice that steps down)",
                    SuspensionKind.FourThree => "4-3 (over a lowest voice that leaps from the fifth)",
                    _ => "another suspension",
                };
                Count(kinds, kind);
                string count = at.Count switch { >= 4 => "four voices sound", 3 => "three voices sound", _ => "two voices sound" };
                Count(sounding, count);

                int Pitch((VoicePart Voice, int Index) x) => x.Voice.Notes[x.Index].Pitch;
                var low = at.OrderBy(Pitch).ThenBy(x => ReferenceEquals(x.Voice, e.Tenorizans) ? 0 : 1).First();
                string lowClass = ReferenceEquals(low.Voice, e.Tenorizans) ? StepsToFinal
                    : ReferenceEquals(low.Voice, e.Cantizans) ? HasLeadingNote
                    : "another voice, which " + Into(low.Voice, low.Index, e.T);
                Count(lowest, lowClass);

                int leadPitch = Pitch(at[lead]);
                var partners = at.Where((x, k) => k != lead && Math.Abs(Pitch(x) - leadPitch) % 12 == 6).ToList();
                bool has = partners.Count > 0;
                bool any = false;
                for (int a = 0; a < at.Count && !any; a++)
                    for (int b = a + 1; b < at.Count && !any; b++)
                        any = Math.Abs(Pitch(at[a]) - Pitch(at[b])) % 12 == 6;
                var pcs = at.Select(x => Pitch(x) % 12).Distinct().ToList();
                int root = pcs.Count == 3 ? pcs.FirstOrDefault(r => pcs.Contains((r + 3) % 12) && pcs.Contains((r + 6) % 12), -1) : -1;
                bool isDiminished = root >= 0;
                bool thirdLowest = isDiminished && Pitch(low) % 12 == (root + 3) % 12;

                if (has) leadTritone++;
                if (any) anyTritone++;
                if (isDiminished) diminished++;
                if (thirdLowest) diminishedThirdLowest++;
                void Split(Dictionary<string, (int Has, int Of)> d, string key)
                {
                    var c = d.GetValueOrDefault(key);
                    d[key] = (c.Has + (has ? 1 : 0), c.Of + 1);
                }
                Split(byLowest, lowClass);
                Split(bySounding, count);
                Split(byKind, kind);

                if (finalPc >= 0)
                {
                    int above = (((e.ResolutionPc - finalPc) % 12) + 12) % 12;
                    string degreeName = above switch
                    {
                        0 => "on the final",
                        7 => "on the fifth above the final",
                        5 => "on the fourth above the final",
                        1 or 2 => "on the second",
                        3 or 4 => "on the third",
                        8 or 9 => "on the sixth",
                        10 or 11 => "on the seventh",
                        _ => "on the tritone",
                    };
                    Count(degree, degreeName);
                    if (degreeName == "on the final") onFinal++;
                }
                if (e.Tenorizans is not null)
                {
                    stepperCadences++;
                    if (e.TenorizansFall == 1) semitoneFall++;
                }
                if (e.SuspLen > 0) { dissonanceRead++; Count(dissonanceLength, LengthClass(e.SuspLen)); }
                if (e.SuspOnset >= 0)
                {
                    long within = e.SuspOnset % NoteValue.Semibreve;
                    Count(dissonancePlace, within == 0 ? "at the start of a semibreve"
                        : within == NoteValue.Minim ? "at the semibreve's second minim" : "off the minim beat");
                    int held = IndexAt(e.Cantizans, e.SuspOnset);
                    if (held >= 0)
                    {
                        preparationRead++;
                        Count(preparationLength, LengthClass(e.SuspOnset - Onset(e.Cantizans, held)));
                    }
                }
                if (e.Tenorizans is VoicePart ten && IndexAt(ten, e.T) is int fin && fin > 0)
                {
                    withStepper++;
                    int pen = fin - 1;
                    long penLen = ten.Notes[pen].OffTick - Onset(ten, pen);
                    Count(penultLength, LengthClass(penLen));
                    int before = pen;
                    while (before > 0 && ten.Notes[before - 1].Pitch == ten.Notes[pen].Pitch
                           && ten.Notes[before].OnTick - ten.Notes[before - 1].OffTick < NoteValue.Fusa) before--;
                    before--;
                    bool joined = before >= 0 && ten.Notes[before + 1].OnTick - ten.Notes[before].OffTick <= NoteValue.Semiminim;
                    long anteLen = joined ? ten.Notes[before].OffTick - Onset(ten, before) : 0;
                    Count(antepenultLength, joined ? LengthClass(anteLen) : "a rest before the penultimate note");
                    Count(bothLength, penLen >= NoteValue.Semibreve && anteLen >= NoteValue.Semibreve
                        ? "both a semibreve or longer (where the program stages the suspension now)"
                        : penLen >= NoteValue.Semibreve ? "the penultimate a semibreve or longer, the one before shorter or a rest"
                        : penLen >= NoteValue.Minim ? "the penultimate a minim or longer, shorter than a semibreve"
                        : "the penultimate shorter than a minim");
                    if (penLen < NoteValue.Semibreve && e.SuspLen > 0)
                    {
                        shortPenult++;
                        Count(dissonanceUnderShort, LengthClass(e.SuspLen));
                    }
                }
                if (!has) continue;

                var partner = partners[0];
                var leadNote = e.Cantizans.Notes[at[lead].Index];
                long leadOn = Onset(e.Cantizans, at[lead].Index), partnerOn = Onset(partner.Voice, partner.Index);
                Count(partnerMove, "the partner " + Into(partner.Voice, partner.Index, e.T));
                Count(partnerVoice, ReferenceEquals(partner.Voice, e.Tenorizans) ? "the partner is in " + StepsToFinal
                    : ReferenceEquals(partner.Voice, low.Voice) ? "the partner is the lowest note"
                    : "the partner is in a voice above the lowest note");
                Count(partnerPlace, Pitch(partner) > leadNote.Pitch ? "the partner lies above the leading note" : "the partner lies below the leading note");
                Count(begun, leadOn > partnerOn ? "the leading note is struck while the partner already sounds"
                    : leadOn < partnerOn ? "the partner is struck while the leading note already sounds"
                    : "the two are struck together");
                long sounds = e.T - Math.Max(leadOn, partnerOn);
                Count(length, sounds <= NoteValue.Semiminim ? "a crotchet or less"
                    : sounds <= NoteValue.Minim ? "more than a crotchet, a minim at most" : "longer than a minim");
                Count(lowestUnder, lowClass);
                Count(sonorityUnder, thirdLowest ? "exactly a diminished triad, its third lowest"
                    : isDiminished ? "exactly a diminished triad, another note lowest"
                    : at.Count == 2 ? "the two notes alone" : "the tritone with other notes, no complete diminished triad");
            }
        }

        var c = new Column();
        const string s1 = "The suspension cadences";
        c.Set(s1, "Movements (the program: pieces)", pieces, "");
        c.Set(s1, "Suspension cadences read", cadences, "");
        c.Set(s1, "Suspension cadences a movement (the program: a piece)", pieces == 0 ? double.NaN : (double)cadences / pieces, "");
        c.Set(s1, "Semibreves a movement (the program: a piece)", pieces == 0 ? double.NaN : semibreves / pieces, "");
        c.Set(s1, "Suspension cadences in 100 semibreves", semibreves == 0 ? double.NaN : 100.0 * cadences / semibreves, "");
        c.Set(s1, "Cadences with the leading note's tritone in 100 semibreves", semibreves == 0 ? double.NaN : 100.0 * leadTritone / semibreves, "");
        c.Shares(s1, kinds, cadences);
        c.Shares("How many voices sound at the penultimate moment", sounding, cadences);
        c.Shares("Which voice is lowest at the penultimate moment", lowest, cadences);
        const string s4 = "The tritone at the penultimate moment (shares of the suspension cadences)";
        c.Set(s4, "The leading note stands a tritone from another voice", Share(leadTritone, cadences), "%");
        c.Set(s4, "Such cadences a movement (the program: a piece)", pieces == 0 ? double.NaN : (double)leadTritone / pieces, "");
        c.Set(s4, "The sounding notes are exactly a diminished triad", Share(diminished, cadences), "%");
        c.Set(s4, "Exactly a diminished triad with its third lowest", Share(diminishedThirdLowest, cadences), "%");
        c.Set(s4, "Any two voices stand a tritone apart", Share(anyTritone, cadences), "%");
        void Splits(string section, Dictionary<string, (int Has, int Of)> d)
        {
            foreach (var kv in d.OrderByDescending(kv => kv.Value.Of).ThenBy(kv => kv.Key, StringComparer.Ordinal))
                c.Set(section, kv.Key, Share(kv.Value.Has, kv.Value.Of), "%");
        }
        Splits("The leading note's tritone, by the lowest voice (share of the cadences with that lowest voice)", byLowest);
        Splits("The leading note's tritone, by the voices sounding (share of the cadences with that many)", bySounding);
        Splits("The leading note's tritone, by the suspension (share of the cadences of that kind)", byKind);
        c.Shares("Cadences with the leading note's tritone: which voice is lowest", lowestUnder, leadTritone);
        c.Shares("Cadences with the leading note's tritone: what sounds", sonorityUnder, leadTritone);
        c.Shares("Cadences with the leading note's tritone: how the tritone begins", begun, leadTritone);
        c.Shares("Cadences with the leading note's tritone: how long it sounds before the arrival", length, leadTritone);
        c.Shares("Cadences with the leading note's tritone: where the partner lies", partnerPlace, leadTritone);
        c.Shares("Cadences with the leading note's tritone: which voice holds the partner", partnerVoice, leadTritone);
        c.Shares("Cadences with the leading note's tritone: where the partner goes at the arrival", partnerMove, leadTritone);
        c.Set("Note lengths: cadences read", "Suspension cadences with a voice that steps down to the final", withStepper, "");
        c.Set("Note lengths: cadences read", "Suspension cadences whose dissonance length is read", dissonanceRead, "");
        c.Shares("Note lengths: how long the suspension's dissonance sounds", dissonanceLength, dissonanceRead);
        const string sd = "Where the suspension cadences fall (the degree above the piece's final)";
        c.Set(sd, "Suspension cadences on the final, a movement (the program: a piece)", pieces == 0 ? double.NaN : (double)onFinal / pieces, "");
        c.Set(sd, "Suspension cadences on another degree, a movement (the program: a piece)", pieces == 0 ? double.NaN : (double)(cadences - onFinal) / pieces, "");
        c.Shares(sd, degree, cadences);
        const string sp = "The close whose stepping voice comes down a semitone (the Phrygian close)";
        c.Set(sp, "Share of the suspension cadences with a stepping voice", Share(semitoneFall, stepperCadences), "%");
        c.Set(sp, "Such cadences a movement (the program: a piece)", pieces == 0 ? double.NaN : (double)semitoneFall / pieces, "");
        c.Shares("Note lengths: where the suspension's dissonance begins", dissonancePlace, dissonancePlace.Values.Sum());
        c.Shares("Note lengths: how long the suspended note sounds before it becomes the dissonance (its preparation)", preparationLength, preparationRead);
        c.Shares("Note lengths: the stepping voice's penultimate note (the one before the final)", penultLength, withStepper);
        c.Shares("Note lengths: the stepping voice's note before its penultimate", antepenultLength, withStepper);
        c.Shares("Note lengths: the stepping voice's last two notes before the final", bothLength, withStepper);
        c.Set("Note lengths: where the stepping voice's penultimate note is shorter than a semibreve", "Such cadences", shortPenult, "");
        c.Shares("Note lengths: where the stepping voice's penultimate note is shorter than a semibreve", dissonanceUnderShort, shortPenult);
        c.Set("Not read", "Cadences whose leading-note voice does not sound just before the arrival", unread, "");
        return c;
    }

    /// <summary>A length named in note values (a dotted note falls in the class above its plain value).</summary>
    private static string LengthClass(long ticks) => ticks switch
    {
        <= NoteValue.Semiminim => "a crotchet or less",
        <= NoteValue.Minim => "more than a crotchet, a minim at most",
        < NoteValue.Semibreve => "more than a minim, less than a semibreve",
        NoteValue.Semibreve => "a semibreve",
        _ => "longer than a semibreve",
    };

    internal static double Share(int part, int of) => of == 0 ? double.NaN : 100.0 * part / of;

    /// <summary>The index of the note of <paramref name="v"/> sounding at <paramref name="tick"/>, or -1.</summary>
    internal static int IndexAt(VoicePart v, long tick)
    {
        int lo = 0, hi = v.Notes.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var n = v.Notes[mid];
            if (tick < n.OnTick) hi = mid - 1;
            else if (tick >= n.OffTick) lo = mid + 1;
            else return mid;
        }
        return -1;
    }

    /// <summary>When the pitch of note <paramref name="i"/> began to sound: a note struck again
    /// on the same pitch with less than a quaver's rest before it continues the earlier one.</summary>
    internal static long Onset(VoicePart v, int i)
    {
        while (i > 0 && v.Notes[i - 1].Pitch == v.Notes[i].Pitch && v.Notes[i].OnTick - v.Notes[i - 1].OffTick < NoteValue.Fusa) i--;
        return v.Notes[i].OnTick;
    }

    /// <summary>How the voice goes from its note <paramref name="i"/>, sounding just before the
    /// arrival <paramref name="t"/>, into the arrival.</summary>
    internal static string Into(VoicePart v, int i, long t)
    {
        var n = v.Notes[i];
        if (n.OffTick > t) return "sounds on";
        if (i + 1 >= v.Notes.Count || v.Notes[i + 1].OnTick - n.OffTick > NoteValue.Semiminim) return "rests";
        return (v.Notes[i + 1].Pitch - n.Pitch) switch
        {
            0 => "sounds on",
            -1 => "goes down a semitone",
            -2 => "goes down a tone",
            1 => "goes up a semitone",
            2 => "goes up a tone",
            -7 or 5 => "leaps from the fifth (down a fifth or up a fourth)",
            -3 or -4 => "goes down a third",
            3 or 4 => "goes up a third",
            > 0 => "leaps up otherwise",
            _ => "leaps down otherwise",
        };
    }

    internal static string Report(List<(string Label, Column Figures)> columns, string? heading = null)
    {
        var sb = new StringBuilder();
        if (heading is not null) sb.AppendLine(heading);
        else
        {
            sb.AppendLine("# The tritone at the cadence: Palestrina's suspension cadences and the program's");
            sb.AppendLine();
            sb.AppendLine("Written by `CadentialTritoneProbe`. The penultimate moment is the moment just before the");
            sb.AppendLine("cadence's arrival, when the suspension has resolved to the leading note. The partner is the");
            sb.AppendLine("note of another voice that stands a tritone from the leading note. Each deviation is the");
            sb.AppendLine("column's figure against the first column's, in percent of the first column's.");
        }
        if (columns.Count == 0) return sb.ToString();
        var first = columns[0].Figures;
        var sections = new List<string>();
        foreach (var col in columns) foreach (string s in col.Figures.Sections) if (!sections.Contains(s)) sections.Add(s);
        foreach (string section in sections)
        {
            sb.AppendLine();
            sb.AppendLine("## " + section);
            sb.AppendLine();
            sb.Append("| Figure | ").Append(columns[0].Label).Append(" |");
            for (int k = 1; k < columns.Count; k++) sb.Append(' ').Append(columns[k].Label).Append(" | deviation |");
            sb.AppendLine();
            sb.Append("|---|---|");
            for (int k = 1; k < columns.Count; k++) sb.Append("---|---|");
            sb.AppendLine();
            var rows = new List<string>();
            foreach (var col in columns)
                if (col.Figures.Rows.TryGetValue(section, out var r)) foreach (string row in r) if (!rows.Contains(row)) rows.Add(row);
            foreach (string row in rows)
            {
                sb.Append("| ").Append(row).Append(" | ").Append(Cell(first, section, row)).Append(" |");
                bool hasFirst = first.Values.TryGetValue((section, row), out var f);
                for (int k = 1; k < columns.Count; k++)
                {
                    bool hasOwn = columns[k].Figures.Values.TryGetValue((section, row), out var own);
                    double mine = hasOwn ? own.Value : 0.0;
                    string dev = !hasFirst || f.Value == 0 || double.IsNaN(f.Value) || double.IsNaN(mine) ? "n/a"
                        : (100.0 * (mine - f.Value) / f.Value).ToString("+0;-0;0") + "%";
                    sb.Append(' ').Append(Cell(columns[k].Figures, section, row)).Append(" | ").Append(dev).Append(" |");
                }
                sb.AppendLine();
            }
        }
        return sb.ToString();
    }

    private static string Cell(Column c, string section, string row)
    {
        if (!c.Values.TryGetValue((section, row), out var v)) return "0";
        if (double.IsNaN(v.Value)) return "n/a";
        return v.Unit == "%" ? v.Value.ToString("0.0") + "%" : v.Value.ToString("0.##");
    }
}
