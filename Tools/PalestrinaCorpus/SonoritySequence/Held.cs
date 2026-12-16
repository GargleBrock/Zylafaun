using System.Globalization;
using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// The held-sonority battery (mode "held", commissioned 2026-08-30 in the
// counterpoint thread; the palestrina thread owns the canonical recording of
// the numbers). Measure only; nothing here touches engine code.
//
// Two questions about long-held sonorities:
//   H1  What quality does the practice sustain? Every HELD SPAN — a maximal
//       time span of at least one semibreve during which no sounding voice
//       attacks and every sounding tone is sustained through the whole span
//       (voices may be resting) — is classed by the intervals its upper
//       voices stand at above the LOWEST sounding pitch, mod 12:
//         PERFECT-FRAME   any upper voice at 0 or 7
//         IMPERFECT-ONLY  every upper voice at 3, 4, 8 or 9
//         DISSONANT-HELD  otherwise
//       in two duration tiers (>= 1 semibreve, >= 1 breve), split by the
//       work's voice count. Within IMPERFECT-ONLY, the degenerate case of a
//       single pitch-class pair is counted separately.
//   H2  The COLLECTIVE HALT: an instant where every currently-sounding voice
//       attacks together (at least 3 sounding) and the sonority then stands
//       as a held span of at least one semibreve. Rate per 100 semibreves of
//       music, the same three-class split, and the final-breve-of-the-piece
//       share.
//
// Operational definitions, stated because they decide borderline cases:
//   - A held span is ONE SLICE of SonorityAnalyzer.BuildSlices with
//     Dur >= one semibreve. A slice is a maximal span of constant sounding
//     content, so an attack OR a release ends it. The release ending it is
//     the commission's own parenthetical — "every sounding tone is sustained
//     through it" — and is what keeps "the vertical sounding through it" a
//     single well-defined vertical.
//   - The classes are applied in the commissioned order: PERFECT-FRAME is
//     tested first, so a vertical holding both a perfect interval and a
//     dissonance above the lowest tone is PERFECT-FRAME. How many such
//     verticals exist is counted and reported, so the dissonance-first
//     reading stays recoverable from the report and from the CSV.
//   - A held span with ONE sounding voice has no vertical: it is counted as
//     SINGLE-TONE, kept in the CSV, and excluded from the three-class shares.
//   - Intervals are taken mod 12, so a twelfth is 7 (perfect) and a compound
//     fourth is 5 (lands in the DISSONANT-HELD residual), per the commission.
// ─────────────────────────────────────────────────────────────────────────────
static class Held
{
    sealed record SpanRow(string File, int VoiceCount, long Start, long Dur, string Class,
        int PcCount, int Lowest, string Intervals, bool PerfectAlsoDiss,
        bool Halt, bool FinalBreve, bool ReachesEnd, bool OpeningAttack);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var rows = new List<SpanRow>();
        var musicSb = new Dictionary<int, double>();      // voice count -> semibreves of music
        var movsByVc = new Dictionary<int, int>();

        int done = 0;
        foreach (var mov in movs)
        {
            int vc = mov.Voices.Count;
            long firstOn = mov.Voices.SelectMany(v => v.Notes).Min(n => n.OnTick);
            musicSb[vc] = musicSb.GetValueOrDefault(vc)
                + (mov.LastOffTick - firstOn) / (double)NoteValue.Semibreve;
            movsByVc[vc] = movsByVc.GetValueOrDefault(vc) + 1;

            foreach (var s in SonorityAnalyzer.BuildSlices(mov))
            {
                if (s.Dur < NoteValue.Semibreve) continue;
                string cls = ClassOf(s.Pitches, out bool alsoDiss, out string intervals);
                rows.Add(new SpanRow(mov.RelPath, vc, s.Start, s.Dur, cls,
                    s.Pcs.Length, s.Pitches[0], intervals, alsoDiss,
                    Halt: s.VoicesSounding >= 3 && s.Attacks == s.VoicesSounding,
                    FinalBreve: s.Start >= mov.LastOffTick - NoteValue.Breve,
                    ReachesEnd: s.End == mov.LastOffTick,
                    OpeningAttack: s.Start == firstOn && s.Attacks == s.VoicesSounding));
            }
            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{rows.Count:N0} held spans >= 1 semibreve, " +
                          $"{rows.Count(r => r.Dur >= NoteValue.Breve):N0} >= 1 breve, " +
                          $"{rows.Count(r => r.Halt):N0} collective halts");

        WriteCsv(rows);
        string md = BuildReport(rows, musicSb, movsByVc, movs);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "HELD_SONORITY_QUALITY.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    /// <summary>The commissioned classification, applied in the commissioned order.
    /// <paramref name="pitches"/> is the slice's sorted per-voice pitch list; upper-voice
    /// intervals are taken above pitches[0], mod 12. <paramref name="perfectAlsoDiss"/> is
    /// true only for a PERFECT-FRAME vertical that also holds an upper voice at a
    /// dissonant interval (1, 2, 5, 6, 10 or 11) — the overlap the report counts.</summary>
    static string ClassOf(int[] pitches, out bool perfectAlsoDiss, out string intervals)
    {
        perfectAlsoDiss = false;
        if (pitches.Length < 2) { intervals = ""; return "SINGLE-TONE"; }
        var iv = new int[pitches.Length - 1];
        for (int i = 1; i < pitches.Length; i++) iv[i - 1] = (pitches[i] - pitches[0]) % 12;
        Array.Sort(iv);
        intervals = string.Join(" ", iv);
        bool anyPerfect = false, anyDiss = false;
        foreach (int d in iv)
        {
            if (d is 0 or 7) anyPerfect = true;
            else if (d is not (3 or 4 or 8 or 9)) anyDiss = true;
        }
        if (anyPerfect) { perfectAlsoDiss = anyDiss; return "PERFECT-FRAME"; }
        return anyDiss ? "DISSONANT-HELD" : "IMPERFECT-ONLY";
    }

    static void WriteCsv(List<SpanRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,VoiceCount,StartQuarters,LengthQuarters,Class,PcCount,LowestPitch,Intervals");
        foreach (var r in rows)
            sb.AppendLine(string.Join(",", r.File, r.VoiceCount,
                (r.Start / (double)NoteValue.Tpq).ToString("0.####", CultureInfo.InvariantCulture),
                (r.Dur / (double)NoteValue.Tpq).ToString("0.####", CultureInfo.InvariantCulture),
                r.Class, r.PcCount, r.Lowest, r.Intervals));
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "held_sonorities.csv"), sb.ToString());
        Console.WriteLine("  wrote held_sonorities.csv");
    }

    static string VcLabel(int vc) => vc == 8 ? "8 (double-choir)" : vc.ToString();

    static string BuildReport(List<SpanRow> rows, Dictionary<int, double> musicSb,
        Dictionary<int, int> movsByVc, List<Movement> movs)
    {
        var vcs = musicSb.Keys.OrderBy(v => v).ToList();
        double totalSb = musicSb.Values.Sum();
        var sb = new StringBuilder();

        var all1 = rows;                                                  // >= 1 semibreve
        var all2 = rows.Where(r => r.Dur >= NoteValue.Breve).ToList();    // >= 1 breve
        var halts = rows.Where(r => r.Halt).ToList();

        sb.AppendLine("# Held sonorities — what quality the practice sustains, and the collective halt");
        sb.AppendLine();
        sb.AppendLine($"Generated by `Tools\\PalestrinaCorpus\\SonoritySequence held` over {movs.Count:N0} movements");
        sb.AppendLine("(1,318 kern + 1 curated-MIDI motet, the merged corpus every mode of this tool measures),");
        sb.AppendLine("2026-08-30. Commissioned in the counterpoint thread; measure only, nothing wired into");
        sb.AppendLine("the engine. Units: 192 ticks per transcription quarter; a semibreve is 4 quarters, a");
        sb.AppendLine("breve 8.");
        sb.AppendLine();

        sb.AppendLine("A HELD SPAN is a maximal time span with a constant set of sounding tones — no voice");
        sb.AppendLine("attacks in it and every sounding tone is sustained through the whole of it (a release");
        sb.AppendLine("ends it, because the vertical changes); voices may be resting. Operationally: one");
        sb.AppendLine("slice of the shared slice builder with duration >= 1 semibreve. Classes, by the");
        sb.AppendLine("upper voices' intervals above the LOWEST sounding pitch, mod 12, tested in this order:");
        sb.AppendLine();
        sb.AppendLine("- PERFECT-FRAME — any upper voice at 0 (octave/unison duplicate) or 7 above the lowest.");
        sb.AppendLine("- IMPERFECT-ONLY — every upper voice at 3, 4, 8 or 9 (thirds and sixths only).");
        sb.AppendLine("- DISSONANT-HELD — otherwise (some upper voice at 1, 2, 5, 6, 10 or 11, and no 0/7).");
        sb.AppendLine();
        sb.AppendLine("A span with one sounding voice has no vertical: counted as SINGLE-TONE, excluded from");
        sb.AppendLine("the three-class shares, kept in the CSV.");
        sb.AppendLine();

        // ── headline ──
        sb.AppendLine("## Headline");
        sb.AppendLine();
        AppendHeadlineTier(sb, ">= 1 semibreve", all1);
        AppendHeadlineTier(sb, ">= 1 breve", all2);
        int h = halts.Count;
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "- Collective halts (every sounding voice attacks together, >= 3 sounding, then a held" +
            " span >= 1 semibreve): {0:N0} events over {1:N0} semibreves of music — {2:F2} per 100" +
            " semibreves.", h, totalSb, 100.0 * h / totalSb));
        if (h > 0)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Halt verticals: PERFECT-FRAME {0:P1}, IMPERFECT-ONLY {1:P1} ({2:N0} events), " +
                "DISSONANT-HELD {3:P1}.",
                Share(halts, "PERFECT-FRAME"), Share(halts, "IMPERFECT-ONLY"),
                halts.Count(r => r.Class == "IMPERFECT-ONLY"), Share(halts, "DISSONANT-HELD")));
            int fin = halts.Count(r => r.FinalBreve);
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Halt position: {0:N0} ({1:P1}) begin in the FINAL breve of their movement " +
                "(the final-chord proxy); {2:N0} ({3:P1}) earlier — the mid-piece halts.",
                fin, fin / (double)h, h - fin, (h - fin) / (double)h));
        }
        sb.AppendLine();

        // ── H1 tables ──
        sb.AppendLine("## H1. Held-span quality by voice count");
        sb.AppendLine();
        sb.AppendLine("Shares are of the class-bearing spans (2+ voices sounding) in the row. \"IO pair\" =");
        sb.AppendLine("IMPERFECT-ONLY spans whose whole vertical is a single pitch-class pair (like C and E");
        sb.AppendLine("only, however doubled), with its share of the row's IMPERFECT-ONLY spans. single =");
        sb.AppendLine("SINGLE-TONE spans, outside the shares.");
        sb.AppendLine();
        AppendTierTable(sb, "Tier >= 1 semibreve", all1, vcs);
        AppendTierTable(sb, "Tier >= 1 breve", all2, vcs);

        // ── H2 table ──
        sb.AppendLine("## H2. The collective halt by voice count");
        sb.AppendLine();
        sb.AppendLine("Rate = events per 100 semibreves of that group's music (movement length = first onset");
        sb.AppendLine("to last release). final-brv = events beginning in the movement's final breve.");
        sb.AppendLine();
        sb.AppendLine("voices           | movements | semibreves | halts | /100 sb | PERFECT | IMPERF | DISSON | final-brv | earlier");
        sb.AppendLine("-----------------|-----------|------------|-------|---------|---------|--------|--------|-----------|--------");
        foreach (int vc in vcs)
            AppendHaltRow(sb, VcLabel(vc), halts.Where(r => r.VoiceCount == vc).ToList(),
                movsByVc[vc], musicSb[vc]);
        AppendHaltRow(sb, "ALL", halts, movsByVc.Values.Sum(), totalSb);
        sb.AppendLine();
        int reach = halts.Count(r => r.ReachesEnd);
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "Beside the attack-position proxy: {0:N0} halts ({1:P1}) have a span that REACHES the " +
            "movement's last release tick — the actual final chords, whatever their length.",
            reach, halts.Count > 0 ? reach / (double)halts.Count : 0));
        sb.AppendLine();
        int opening = halts.Count(r => r.OpeningAttack);
        if (opening > 0)
            sb.AppendLine($"{opening:N0} of the halts are the movement's OPENING attack instant (every voice's " +
                          "first tone, held a semibreve or more); they meet the definition and are counted above.");
        sb.AppendLine();

        // ── method notes ──
        sb.AppendLine("## Method notes");
        sb.AppendLine("- Slicing is the corpus analyzer's own (Sonorities.cs): boundaries at every attack and");
        sb.AppendLine("  release, so a held span is exactly one slice and its vertical is constant by");
        sb.AppendLine("  construction. Ties in the kern source are merged by the reader, so a tied long tone");
        sb.AppendLine("  is one note and opens no false boundary.");
        sb.AppendLine("- The class tests run in the commissioned order, PERFECT-FRAME first. A vertical with");
        sb.AppendLine("  a perfect interval AND a dissonance above the lowest tone (a held suspension over a");
        sb.AppendLine("  standing fifth, say) therefore lands in PERFECT-FRAME. Counted:");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "  {0:N0} of {1:N0} PERFECT-FRAME spans >= 1 semibreve ({2:P1}) also hold a dissonant upper",
            all1.Count(r => r.PerfectAlsoDiss), all1.Count(r => r.Class == "PERFECT-FRAME"),
            all1.Count(r => r.Class == "PERFECT-FRAME") > 0
                ? all1.Count(r => r.PerfectAlsoDiss) / (double)all1.Count(r => r.Class == "PERFECT-FRAME") : 0));
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "  voice ({0:N0} of {1:N0} at >= 1 breve; {2:N0} of {3:N0} among halts). Under a",
            all2.Count(r => r.PerfectAlsoDiss), all2.Count(r => r.Class == "PERFECT-FRAME"),
            halts.Count(r => r.PerfectAlsoDiss), halts.Count(r => r.Class == "PERFECT-FRAME")));
        sb.AppendLine("  dissonance-first reading these would be DISSONANT-HELD; the CSV's interval multiset");
        sb.AppendLine("  column lets either reading be recomputed.");
        sb.AppendLine("- Intervals are mod 12 above the lowest sounding pitch only; intervals between upper");
        sb.AppendLine("  voices are not examined (the commission's arithmetic). A compound fourth above the");
        sb.AppendLine("  lowest is 5 and lands in the DISSONANT-HELD residual.");
        sb.AppendLine("- The final-breve proxy cost nothing (movement end = last release tick), so it is");
        sb.AppendLine("  computed rather than skipped.");
        sb.AppendLine("- Deterministic, no sampling; the whole merged corpus.");
        sb.AppendLine();

        // ── limitations ──
        sb.AppendLine("## Limitations");
        sb.AppendLine("- A halt where one voice releases early (attacks together, but a tone stops short of");
        sb.AppendLine("  the semibreve) is NOT an event, because the held span ends at the release. The");
        sb.AppendLine("  count is of chords struck together and sustained intact.");
        sb.AppendLine("- The final-breve split keys on the event's ATTACK instant, per the commission: a");
        sb.AppendLine("  final chord held LONGER than a breve attacks before the final breve begins and is");
        sb.AppendLine("  counted \"earlier\", so that bucket undercounts long closes. The reaches-the-end");
        sb.AppendLine("  count above is the exact final-chord number.");
        sb.AppendLine("- SINGLE-TONE spans (one voice sounding a semibreve or more) are outside the");
        sb.AppendLine("  three-class shares; their count stands beside each row.");
        sb.AppendLine("- The 7-voice rows rest on 5 works; read them as anecdotes.");
        sb.AppendLine("- Voice count is the WORK's voice complement, not the number sounding in the span;");
        sb.AppendLine("  the CSV's interval multiset gives the sounding count per span (uppers + 1).");
        return sb.ToString();
    }

    static double Share(List<SpanRow> g, string cls)
    {
        int n = g.Count(r => r.Class != "SINGLE-TONE");
        return n == 0 ? 0 : g.Count(r => r.Class == cls) / (double)n;
    }

    static void AppendHeadlineTier(StringBuilder sb, string label, List<SpanRow> tier)
    {
        var classed = tier.Where(r => r.Class != "SINGLE-TONE").ToList();
        int io = classed.Count(r => r.Class == "IMPERFECT-ONLY");
        int pair = classed.Count(r => r.Class == "IMPERFECT-ONLY" && r.PcCount == 2);
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "- Held spans {0}: {1:N0} with 2+ voices sounding (+{2:N0} single-tone). PERFECT-FRAME " +
            "{3:P1}, IMPERFECT-ONLY {4:P1} ({5:N0}, of which {6:N0} a bare pitch-class pair), " +
            "DISSONANT-HELD {7:P1}.",
            label, classed.Count, tier.Count - classed.Count,
            Share(tier, "PERFECT-FRAME"), Share(tier, "IMPERFECT-ONLY"), io, pair,
            Share(tier, "DISSONANT-HELD")));
    }

    static void AppendTierTable(StringBuilder sb, string title, List<SpanRow> tier, List<int> vcs)
    {
        sb.AppendLine($"### {title}");
        sb.AppendLine();
        sb.AppendLine("voices           | spans  | PERFECT-FRAME | IMPERFECT-ONLY | DISSONANT-HELD | IO pair       | single");
        sb.AppendLine("-----------------|--------|---------------|----------------|----------------|---------------|-------");
        foreach (int vc in vcs)
            AppendTierRow(sb, VcLabel(vc), tier.Where(r => r.VoiceCount == vc).ToList());
        AppendTierRow(sb, "ALL", tier);
        sb.AppendLine();
    }

    static void AppendTierRow(StringBuilder sb, string label, List<SpanRow> g)
    {
        var classed = g.Where(r => r.Class != "SINGLE-TONE").ToList();
        int n = classed.Count;
        int pf = classed.Count(r => r.Class == "PERFECT-FRAME");
        int io = classed.Count(r => r.Class == "IMPERFECT-ONLY");
        int dh = classed.Count(r => r.Class == "DISSONANT-HELD");
        int pair = classed.Count(r => r.Class == "IMPERFECT-ONLY" && r.PcCount == 2);
        string Cell(int c) => n == 0 ? "—" :
            string.Format(CultureInfo.InvariantCulture, "{0:N0} ({1:P1})", c, c / (double)n);
        string pairCell = io == 0 ? "—" :
            string.Format(CultureInfo.InvariantCulture, "{0:N0} ({1:P0})", pair, pair / (double)io);
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "{0,-17}| {1,6:N0} | {2,13} | {3,14} | {4,14} | {5,13} | {6,6:N0}",
            label, n, Cell(pf), Cell(io), Cell(dh), pairCell, g.Count - n));
    }

    static void AppendHaltRow(StringBuilder sb, string label, List<SpanRow> g,
        int movements, double semibreves)
    {
        int n = g.Count;
        string Cell(string cls) => n == 0 ? "—" :
            string.Format(CultureInfo.InvariantCulture, "{0:P1}", g.Count(r => r.Class == cls) / (double)n);
        int fin = g.Count(r => r.FinalBreve);
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
            "{0,-17}| {1,9:N0} | {2,10:N0} | {3,5:N0} | {4,7:F2} | {5,7} | {6,6} | {7,6} | {8,9:N0} | {9,7:N0}",
            label, movements, semibreves, n, semibreves > 0 ? 100.0 * n / semibreves : 0,
            Cell("PERFECT-FRAME"), Cell("IMPERFECT-ONLY"), Cell("DISSONANT-HELD"), fin, n - fin));
    }
}
