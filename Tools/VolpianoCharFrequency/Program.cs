using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

var corpus = CantusGeneratedMelodyCorpusAccess.TryGetGeneratedMelodyCorpus();
if (corpus == null)
{
    Console.Error.WriteLine("Generated Cantus melody corpus not available.");
    Environment.Exit(2);
}

var all = corpus.Melodies.Where(m => !string.IsNullOrEmpty(m.Raw)).ToList();
var fullVol = all.Where(m => !VolpianoParser.IsDuctus(m.Raw)).ToList();
var ductus  = all.Where(m =>  VolpianoParser.IsDuctus(m.Raw)).ToList();

Console.WriteLine("Volpiano Corpus Character-Frequency Diagnostic");
Console.WriteLine("==============================================");
Console.WriteLine();
Console.WriteLine($"Total melody entries: {all.Count}");
Console.WriteLine($"  Full Volpiano:      {fullVol.Count}");
Console.WriteLine($"  Ductus:             {ductus.Count}");
Console.WriteLine();

PrintFrequencyTable("Full Volpiano segment", fullVol);
PrintFrequencyTable("Ductus segment",        ductus);
PrintOrnamentCandidates(fullVol);
PrintNineInvestigation(fullVol);
PrintLiquescentDistribution(fullVol);


// ──────────────────────────────────────────────────────────────────────────

static void PrintFrequencyTable(string label, List<CantusMelodyEntry> entries)
{
    Console.WriteLine(new string('-', 60));
    Console.WriteLine($"  {label} — character frequency (entire raw string)");
    Console.WriteLine(new string('-', 60));

    var counts = new Dictionary<char, int>();
    long total = 0;
    foreach (var e in entries)
    {
        foreach (char c in e.Raw)
        {
            counts[c] = counts.GetValueOrDefault(c) + 1;
            total++;
        }
    }

    if (total == 0) { Console.WriteLine("(no data)"); Console.WriteLine(); return; }

    Console.WriteLine($"Total characters: {total}");
    Console.WriteLine();
    Console.WriteLine("Char | Hex  | Count     |   %    | Category");
    Console.WriteLine("-----+------+-----------+--------+----------------------");

    foreach (var kv in counts.OrderByDescending(k => k.Value))
    {
        string display = kv.Key switch
        {
            ' ' => "SPC",
            '\t' => "TAB",
            '\n' => "LF",
            '\r' => "CR",
            _ => $" {kv.Key} "
        };
        double pct = 100.0 * kv.Value / total;
        Console.WriteLine($"{display,-4} | 0x{(int)kv.Key:X2} | {kv.Value,9} | {pct,6:F2}% | {Categorize(kv.Key)}");
    }
    Console.WriteLine();
}

static string Categorize(char c) => c switch
{
    '-'                            => "dash",
    '8' or '9'                     => "low-pitch (8=Gamma, 9=lowA per current parser)",
    '0' or '1' or '2' or '3' or '4'
    or '5' or '6' or '7'           => "barline/clef digit",
    ' ' or '\t' or '\n' or '\r'    => "whitespace",
    '.'                            => "period (lacuna or stray)",
    '&'                            => "ampersand (content terminator)",
    >= 'a' and <= 'h'              => "pitch (lower)",
    >= 'A' and <= 'H'              => "pitch (UPPER = liquescent)",
    'i' or 'I'                     => "skip-i (not a pitch)",
    >= 'j' and <= 's'              => "pitch (lower)",
    >= 'J' and <= 'S'              => "pitch (UPPER = liquescent)",
    >= 't' and <= 'z'              => "letter (not a pitch)",
    >= 'T' and <= 'Z'              => "letter (not a pitch)",
    _                              => "OTHER (ornament/special candidate)"
};

static bool IsKnownGlyph(char c) =>
    c == '-' ||
    c == '8' || c == '9' ||
    (c >= '0' && c <= '7') ||
    char.IsWhiteSpace(c) ||
    c == '.' || c == '&' ||
    (c >= 'a' && c <= 'z') ||
    (c >= 'A' && c <= 'Z');

static void PrintOrnamentCandidates(List<CantusMelodyEntry> fullVol)
{
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("  Ornament/special glyph candidates (full Volpiano)");
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("Characters that are NOT dash, pitch letter, skip-i, low-pitch digit,");
    Console.WriteLine("barline digit, whitespace, period, or ampersand. These are silently");
    Console.WriteLine("dropped by VolpianoParser.Tokenize and are the likely home of");
    Console.WriteLine("episema/oriscus/other ornament markers if any exist.");
    Console.WriteLine();

    var perChar = new Dictionary<char, (int Count, HashSet<string> Entries)>();
    foreach (var e in fullVol)
    {
        foreach (char c in e.Raw)
        {
            if (IsKnownGlyph(c)) continue;
            if (!perChar.TryGetValue(c, out var rec))
                rec = (0, new HashSet<string>());
            rec.Count++;
            rec.Entries.Add(e.MelodyId);
            perChar[c] = rec;
        }
    }

    if (perChar.Count == 0) { Console.WriteLine("(none — no ornament-candidate glyphs found)"); Console.WriteLine(); return; }

    Console.WriteLine("Char | Hex  | Count  | Entries | Sample IDs (first 5)");
    Console.WriteLine("-----+------+--------+---------+----------------------------------");
    foreach (var kv in perChar.OrderByDescending(k => k.Value.Count))
    {
        string samples = string.Join(", ", kv.Value.Entries.Take(5));
        Console.WriteLine($" {kv.Key}   | 0x{(int)kv.Key:X2} | {kv.Value.Count,6} | {kv.Value.Entries.Count,7} | {samples}");
    }
    Console.WriteLine();
}

static void PrintNineInvestigation(List<CantusMelodyEntry> fullVol)
{
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("  '9' investigation (full Volpiano, content only)");
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("VolpianoParser.MapPitch treats '9' as low-A pitch.");
    Console.WriteLine("Standard Volpiano-1 convention treats '9' as quilisma.");
    Console.WriteLine("This pass shows what '9' actually looks like in our corpus.");
    Console.WriteLine();

    int totalOccurrences = 0;
    int entriesWith = 0;
    var samples = new List<(string Id, string Context)>();
    const int contextRadius = 12;
    const int maxSamples = 12;

    foreach (var e in fullVol)
    {
        int contentStart = VolpianoParser.GetContentStart(e.Raw);
        // Stop at first space inside content (mirrors FindContentEnd's main terminator).
        int contentEnd = e.Raw.IndexOf(' ', contentStart);
        if (contentEnd < 0) contentEnd = e.Raw.Length;

        bool found = false;
        for (int i = contentStart; i < contentEnd; i++)
        {
            if (e.Raw[i] != '9') continue;
            totalOccurrences++;
            found = true;
            if (samples.Count < maxSamples)
            {
                int lo = Math.Max(contentStart, i - contextRadius);
                int hi = Math.Min(contentEnd, i + contextRadius + 1);
                string before = e.Raw.Substring(lo, i - lo);
                string after = e.Raw.Substring(i + 1, hi - (i + 1));
                samples.Add((e.MelodyId, $"{before}[9]{after}"));
            }
        }
        if (found) entriesWith++;
    }

    double pctEntries = fullVol.Count > 0 ? 100.0 * entriesWith / fullVol.Count : 0;
    Console.WriteLine($"Total '9' occurrences in content: {totalOccurrences}");
    Console.WriteLine($"Entries containing >=1 '9':       {entriesWith} ({pctEntries:F2}% of full-Vol)");
    Console.WriteLine();
    if (samples.Count > 0)
    {
        Console.WriteLine($"Sample contexts (first {samples.Count}, +-{contextRadius} chars):");
        foreach (var s in samples)
            Console.WriteLine($"  {s.Id}:  {s.Context}");
        Console.WriteLine();
    }
}

static void PrintLiquescentDistribution(List<CantusMelodyEntry> fullVol)
{
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("  Liquescent (uppercase pitch char) distribution (full Volpiano)");
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("VolpianoParser flags uppercase pitch chars as liquescent at the");
    Console.WriteLine("syllable level. This pass shows per-entry density.");
    Console.WriteLine();

    var perEntry = new List<(string Id, int Count)>();
    int totalLiq = 0;
    foreach (var e in fullVol)
    {
        int contentStart = VolpianoParser.GetContentStart(e.Raw);
        int contentEnd = e.Raw.IndexOf(' ', contentStart);
        if (contentEnd < 0) contentEnd = e.Raw.Length;

        int n = 0;
        for (int i = contentStart; i < contentEnd; i++)
        {
            char c = e.Raw[i];
            bool isUpperPitch =
                (c >= 'A' && c <= 'H') ||
                (c >= 'J' && c <= 'S');
            if (isUpperPitch) n++;
        }
        if (n > 0) { totalLiq += n; perEntry.Add((e.MelodyId, n)); }
    }

    int withAny = perEntry.Count;
    double pctEntries = fullVol.Count > 0 ? 100.0 * withAny / fullVol.Count : 0;
    Console.WriteLine($"Total uppercase-pitch occurrences: {totalLiq}");
    Console.WriteLine($"Entries with >=1 liquescent:       {withAny} ({pctEntries:F2}% of full-Vol)");
    Console.WriteLine();

    int b0 = fullVol.Count - withAny;
    int b1 = perEntry.Count(p => p.Count == 1);
    int b25 = perEntry.Count(p => p.Count >= 2 && p.Count <= 5);
    int b610 = perEntry.Count(p => p.Count >= 6 && p.Count <= 10);
    int bGt10 = perEntry.Count(p => p.Count > 10);
    Console.WriteLine("Per-entry liquescent-count buckets:");
    Console.WriteLine($"  0:     {b0} entries");
    Console.WriteLine($"  1:     {b1}");
    Console.WriteLine($"  2-5:   {b25}");
    Console.WriteLine($"  6-10:  {b610}");
    Console.WriteLine($"  >10:   {bGt10}");
    Console.WriteLine();

    if (perEntry.Count > 0)
    {
        Console.WriteLine("Top 10 entries by liquescent count:");
        foreach (var p in perEntry.OrderByDescending(x => x.Count).Take(10))
            Console.WriteLine($"  {p.Id,-12} {p.Count}");
        Console.WriteLine();
    }
}
