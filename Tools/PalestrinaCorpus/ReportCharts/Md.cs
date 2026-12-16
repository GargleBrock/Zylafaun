using System.Globalization;
using System.Text.RegularExpressions;

namespace ReportCharts;

/// <summary>A section of one report: its heading line exactly as written (the build script places
/// the chart under that line) and its body.</summary>
sealed class Section
{
    public required string Heading;
    /// <summary>The lines up to the next heading of any level.</summary>
    public required List<string> Body;
    /// <summary>The lines up to the next heading of the same or a higher level (subsections included).</summary>
    public required List<string> Deep;
}

/// <summary>One report, read as lines. The reports are the analyzers' own deterministic output, so
/// each chart reads the very numbers printed beside it; a section or line that is not found makes
/// that one chart fail with a message, never the build.</summary>
sealed class Doc
{
    public readonly string Name;
    readonly string[] lines;

    public Doc(string path)
    {
        Name = Path.GetFileName(path);
        lines = File.ReadAllLines(path);
        if (lines.Length > 0) lines[0] = lines[0].TrimStart('﻿');
    }

    static int Level(string l) => l.StartsWith('#') ? l.TakeWhile(c => c == '#').Count() : 0;

    /// <summary>The section whose heading text (after the #s) starts with the prefix; it must be the only one.</summary>
    public Section Sec(string prefix)
    {
        var hits = Enumerable.Range(0, lines.Length).Where(i => Level(lines[i]) > 0 && lines[i].TrimStart('#', ' ').StartsWith(prefix, StringComparison.Ordinal)).ToList();
        if (hits.Count == 0) throw new InvalidOperationException($"no heading starting \"{prefix}\"");
        if (hits.Count > 1) throw new InvalidOperationException($"{hits.Count} headings start \"{prefix}\"");
        int h = hits[0], lv = Level(lines[h]);
        var body = new List<string>(); var deep = new List<string>();
        int k = h + 1;
        for (; k < lines.Length && Level(lines[k]) == 0; k++) body.Add(lines[k]);
        for (k = h + 1; k < lines.Length && (Level(lines[k]) == 0 || Level(lines[k]) > lv); k++) deep.Add(lines[k]);
        return new Section { Heading = lines[h], Body = body, Deep = deep };
    }
}

static class P
{
    public static double D(string s) => double.Parse(s.Replace(",", "").Replace("−", "-").TrimEnd('%').Trim(), CultureInfo.InvariantCulture);

    /// <summary>Every plain number in the text (no thousands separators expected).</summary>
    public static List<double> Nums(string s) =>
        Regex.Matches(s, @"(?<![\w.])-?\d+(?:\.\d+)?").Select(m => D(m.Value)).ToList();

    /// <summary>The first line that contains the marker.</summary>
    public static string Line(IEnumerable<string> body, string marker) =>
        body.FirstOrDefault(l => l.Contains(marker, StringComparison.Ordinal)) ?? throw new InvalidOperationException($"no line with \"{marker}\"");

    /// <summary>The ten numbers after the marker in its line (a decile row), stopping at "med".</summary>
    public static double[] Dec(IEnumerable<string> body, string marker)
    {
        var l = Line(body, marker);
        var rest = l[(l.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        int m = rest.IndexOf("med", StringComparison.Ordinal);
        if (m >= 0) rest = rest[..m];
        var n = Nums(rest);
        if (n.Count < 10) throw new InvalidOperationException($"\"{marker}\": {n.Count} numbers, not 10");
        return n.Take(10).ToArray();
    }

    /// <summary>key=value pairs (the value optionally a percentage) after the marker in its line.</summary>
    public static List<(string K, double V)> Kv(IEnumerable<string> body, string marker)
    {
        var l = Line(body, marker);
        var rest = l[(l.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..].Replace(">=", "≥").Replace("<=", "≤");
        return Regex.Matches(rest, @"([^,=;:]+?)=(-?[\d.]+)%?").Select(m => (m.Groups[1].Value.Trim(), D(m.Groups[2].Value))).ToList();
    }

    /// <summary>All matches of a regex over the lines, as their groups.</summary>
    public static List<string[]> Rows(IEnumerable<string> body, string pattern) =>
        body.Select(l => Regex.Match(l, pattern)).Where(m => m.Success).Select(m => m.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray()).ToList();

    /// <summary>The index-th pipe table of the body: its data rows as trimmed cells (header and rule dropped).</summary>
    public static List<string[]> Pipe(IEnumerable<string> body, int index = 0)
    {
        var tables = new List<List<string[]>>();
        List<string[]>? cur = null;
        foreach (var l in body)
        {
            if (l.TrimStart().StartsWith('|'))
            {
                var cells = l.Trim().Trim('|').Split('|').Select(c => c.Trim().Replace("**", "")).ToArray();
                if (cur == null) { cur = new List<string[]>(); tables.Add(cur); }
                cur.Add(cells);
            }
            else cur = null;
        }
        if (index >= tables.Count) throw new InvalidOperationException($"pipe table {index} not found ({tables.Count} present)");
        return tables[index].Where((r, i) => i != 0 && !r.All(c => c.Length == 0 || c.All(ch => ch == '-' || ch == ':'))).ToList();
    }

    /// <summary>A pitch name such as Bb2 or F#4 as a MIDI number.</summary>
    public static int Midi(string name)
    {
        var m = Regex.Match(name, @"^([A-G])(#|b)?(-?\d)$");
        if (!m.Success) throw new InvalidOperationException($"not a pitch: {name}");
        int pc = "C D EF G A B".IndexOf(m.Groups[1].Value[0]) + (m.Groups[2].Value == "#" ? 1 : m.Groups[2].Value == "b" ? -1 : 0);
        return 12 * (int.Parse(m.Groups[3].Value) + 1) + pc;
    }

    public static string NoteName(int midi) => new[] { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" }[((midi % 12) + 12) % 12] + (midi / 12 - 1);

    public static string Pos(string p) => p switch
    {
        "outer-top" => "Top voice",
        "internal" => "Inner voices",
        "outer-bottom" => "Bottom voice",
        "all positions" => "All voices",
        _ => p,
    };

    /// <summary>Readable wording for the analyzer's hyphenated class names.</summary>
    public static string H(string s) => (" " + Regex.Replace(s, @"(?<=[A-Za-z0-9])-(?=[A-Za-z0-9])", " "))
        .Replace(" 5th", " fifth").Replace(" 4th", " fourth").Replace(" 8ve", " octave").Replace(" 3rd", " third").Replace("(-", "(−").Trim();

    /// <summary>Tick values in semitones: every 6 (a tritone) on a narrow scale, every octave on a wide one.</summary>
    public static List<double> SemiTicks(IEnumerable<double> vals, double? include = null)
    {
        var v = vals.Where(x => !double.IsNaN(x)).ToList();
        if (include is { } inc) v.Add(inc);
        double step = v.Max() - v.Min() > 30 ? 12 : 6;
        var t = new List<double>();
        for (double x = Math.Floor(v.Min() / step) * step; x <= Math.Ceiling(v.Max() / step) * step + 1e-9; x += step) t.Add(x);
        return t;
    }

    public static readonly string[] Tenths = Enumerable.Range(0, 10).Select(k => $"{k * 10}–{k * 10 + 10}%").ToArray();
}
