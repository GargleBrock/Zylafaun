// ReportCharts (2026-10-29, his order "in the PDF, wherever possible, add graphs, histograms, etc.
// to clarify the numeric data for human consumption"): draws the report's charts from the three
// result documents and writes them, with a manifest naming the heading each one goes under, for
// Report\build-report-pdf.ps1 to place. Run by that script before every build, so a chart can
// never show other numbers than the text beside it.
//
//   dotnet run --project Tools/PalestrinaCorpus/ReportCharts -- <Results folder> <output folder>
//
// Each chart reads its section's printed lines. A chart whose section or line is missing is
// skipped with a message; the build goes on without it.

using System.Text;
using System.Text.RegularExpressions;
using ReportCharts;
using static ReportCharts.P;

if (args.Length < 2) { Console.Error.WriteLine("usage: ReportCharts <Results folder> <output folder>"); return 2; }
string results = args[0], outDir = args[1];
Directory.CreateDirectory(outDir);
foreach (var f in Directory.GetFiles(outDir, "*.svg")) File.Delete(f);

var A = new Doc(Path.Combine(results, "PALESTRINA_ANALYSIS.md"));
var T = new Doc(Path.Combine(results, "TENSION_ANALYSIS.md"));
var S = new Doc(Path.Combine(results, "SONORITY_SEQUENCE_ANALYSIS.md"));

var manifest = new StringBuilder();
int made = 0, failed = 0;
void Add(Doc d, string heading, Func<Section, string> build)
{
    try
    {
        var sec = d.Sec(heading);
        string svg = build(sec), file = $"chart_{++made:000}.svg";
        File.WriteAllText(Path.Combine(outDir, file), svg, new UTF8Encoding(false));
        manifest.Append(d.Name).Append('\t').Append(sec.Heading).Append('\t').Append(file).Append('\n');
    }
    catch (Exception e) { failed++; Console.WriteLine($"  skipped: {d.Name} \"{heading}\": {e.Message}"); }
}

string Pc(double v) => Svg.Pct(v);
string Cnt(double v) => v.ToString("N0");
string N1(double v) => v.ToString("0.#");
string N2(double v) => v.ToString("0.##");
List<(string, double)> Top(IEnumerable<(string, double)> xs, int n) => xs.OrderByDescending(x => x.Item2).Take(n).ToList();
const string RangeKey = "Bar: the 10th to the 90th percentile; dot: the median.";
string[] positions = { "outer-top", "internal", "outer-bottom" };

// ===================================================================== PALESTRINA_ANALYSIS.md

// ---- 1. Cadences
Add(A, "Suspension cadences — exact form", s =>
{
    var kv = Kv(s.Body, "suspension type:");
    var names = new Dictionary<string, string> { ["SevenSix"] = "7–6", ["TwoThree"] = "2–3", ["FourThree"] = "4–3" };
    return Forms.HBars("Suspension cadences by type of suspension", $"Number of cadences ({Cnt(kv.Sum(x => x.V))} in all).",
        kv.Select(x => (names.GetValueOrDefault(x.K, x.K) + " suspension", x.V)).ToList(), Cnt);
});
Add(A, "Cantizans ornament figures", s =>
{
    var r = Rows(s.Body, @"^\s+(\[[^\]]*\])\s+x(\d+)").Select(g => (g[0], D(g[1])));
    return Forms.HBars("The cantizans's figures between the suspension and the arrival", "The ten commonest. Each figure lists semitones relative to the final : duration in eighths.", Top(r, 10), Cnt);
});
Add(A, "Motion of the lowest voice into a suspension cadence", s =>
{
    var r = Rows(s.Body, @"^\s+([a-z][\w\-()+]*)\s+(\d+)\s*$").Select(g => (H(g[0]), D(g[1])));
    return Forms.HBars("How the lowest voice moves into a suspension cadence", "Number of cadences; the ten commonest motions.", Top(r, 10), Cnt);
});
Add(A, "Sonority at the arrival", s =>
{
    var r = Rows(s.Body.TakeWhile(l => !l.StartsWith("most frequent")), @"^\s+([a-z0-9\-]+)\s+(\d+)\s*$").Select(g => (H(g[0]), D(g[1]))).ToList();
    return Forms.HBars("The sonority at a suspension cadence's arrival", "Number of cadences by what sounds above the final.", r, Cnt);
});
Add(A, "Evaded preparations", s =>
{
    var r = Rows(s.Body, @"^\s+(\S+)\s+(\d+)\s*$").Select(g => (H(g[0]), D(g[1])));
    return Forms.HBars("How a prepared cadence is evaded", "Number of evaded preparations; the twelve commonest ways.", Top(r, 12), Cnt);
});

// ---- 2. Ambitus
Add(A, "By voice position", s =>
{
    var r = Rows(s.Body, @"^\s+(outer-top|internal|outer-bottom)\s+\d+\s+(\d+) \[\d+\.\.\d+\]\s+(\S+)\s+\.\.\s+(\S+)\s+(\d+)");
    var rows = r.Select(g => ($"{Pos(g[0])} ({g[2]}–{g[3]})", (double)Midi(g[2]), double.NaN, (double)Midi(g[3]))).ToList();
    var ticks = new List<double>(); for (int m = 36; m <= 84; m += 12) ticks.Add(m);
    return Forms.Ranges("The whole corpus's range for each voice position", "From the lowest note any such voice sings to the highest, over all 1,319 movements.",
        rows, v => NoteName((int)Math.Round(v)), "pitch (C2 … C6)", customTicks: ticks, medianText: false);
});

// ---- 3. Voice crossings
Add(A, "3. Voice crossings", s =>
{
    var series = new List<(string, double[])>();
    string? kind = null;
    foreach (var l in s.Deep)
    {
        var m = Regex.Match(l, @"^pair kind (.+?)\s*:");
        if (m.Success) kind = m.Groups[1].Value.Trim();
        else if (kind != null && l.Contains("position in upper voice's phrase")) series.Add(($"{kind} pairs", Dec(new[] { l }, "decile % of episodes):")));
    }
    return Forms.Lines("Where crossing episodes begin in the upper voice's phrase", "% of episodes starting in each tenth of the upper voice's phrase, by kind of voice pair.",
        Tenths, series, N1, "% of episodes");
});

// ---- 4. Extrema
foreach (var (what, marker) in new[] { ("highest", "position of maximum (first touch), decile %:"), ("lowest", "position of minimum (first touch), decile %:") })
    Add(A, "4. Extrema", s =>
    {
        var series = positions.Select(p => (Pos(p), Dec(A.Sec($"{p} phrases").Body, marker))).ToList();
        return Forms.Lines($"Where the phrase's {what} note first falls", $"% of phrases (four notes or more) whose {what} note is first reached in each tenth of the phrase's time.",
            Tenths, series, N1, "% of phrases");
    });
foreach (var ext in new[] { "maximum", "minimum" })
    Add(A, "4. Extrema", s =>
    {
        var rows = new List<(string, double[]?)>();
        foreach (var p in positions)
        {
            var body = A.Sec($"{p} phrases").Body;
            rows.Add((Pos(p), null));
            foreach (var dir in new[] { "approach to", "departure from" })
            {
                var kv = Kv(body, $"{dir} {ext}:").ToDictionary(x => x.K, x => x.V);
                double edge = kv.GetValueOrDefault("phrase-initial") + kv.GetValueOrDefault("phrase-final");
                rows.Add((dir == "approach to" ? "  approached" : "  left", new[] { kv.GetValueOrDefault("step"), kv.GetValueOrDefault("third"), kv.GetValueOrDefault("leap≥4th"), edge }));
            }
        }
        return Forms.Stacked($"How the phrase's {(ext == "maximum" ? "highest" : "lowest")} note is approached and left",
            "Share of phrases by the interval into and out of the note; \"the phrase's edge\" means the note begins or ends the phrase.",
            rows, new[] { "step", "third", "leap of a 4th or more", "the phrase's edge" });
    });
Add(A, "Successive outer-top phrase maxima", s =>
    Forms.Columns("Where the movement's highest phrase falls among the top voice's phrases", "% of movements, by the tenth of the voice's phrase sequence holding its highest phrase (first touch).",
        Tenths, Dec(s.Body, "phrase sequence, decile %:"), N1, "% of movements"));

// ---- 5. Triads and texture
var sonGloss = new Dictionary<string, string> { ["T"] = "T — complete triad", ["X"] = "X — dissonant sonority", ["D-imperfect"] = "D-imperfect — third or sixth", ["D-open"] = "D-open — bare fifth or fourth", ["U"] = "U — one pitch class", ["D-dissonant"] = "D-dissonant — dissonant dyad" };
Add(A, "Sonority inventory (share of total sounding time)", s =>
{
    var r = Rows(s.Body, @"^\s+(T|X|D-imperfect|D-open|U|D-dissonant)\s+([\d.]+)%").Select(g => (sonGloss[g[0]], D(g[1]))).ToList();
    return Forms.HBars("What sounds: the share of sounding time by sonority class", "Every instant of the corpus classed by the sonority sounding then.", r, Pc);
});
Add(A, "Slice-level succession", s =>
{
    var r = Rows(s.Body, @"^\s+(\S+)\s+->\s+(.*?)\s+\(n=\d+\)");
    string[] cols = { "T", "X", "D-imperfect", "D-open", "D-dissonant", "U", "silence" };
    var v = r.Select(g => { var kv = Regex.Matches(g[1], @"([\w\-]+)=([\d.]+)%").ToDictionary(m => m.Groups[1].Value, m => D(m.Groups[2].Value)); return cols.Select(c => kv.TryGetValue(c, out var x) ? x : 0).ToArray(); }).ToArray();
    return Forms.Heat("Where each sonority class goes next", "Row = the class sounding now; each row gives the % of its changes that go to each class.",
        r.Select(g => g[0]).ToList(), new[] { "T", "X", "D-imp.", "D-open", "D-diss.", "U", "silence" }, v, N1, rowHead: "from", colHead: "to");
});
Add(A, "Triad-to-triad root motion", s =>
{
    var r = Rows(s.Body, @"^\s{4}((?:up|down).*?)\s{2,}([\d.]+)%").Select(g => (g[0].Trim(), D(g[1]))).ToList();
    return Forms.HBars("How the root moves from one complete triad to the next", "Share of contiguous root changes.", r, Pc);
});
Add(A, "Probability that a struck sonority is a complete triad", s =>
{
    var r = Rows(s.Body, @"^\s*(\d\+?) voice\(s\) attacking:\s+([\d.]+)%");
    return Forms.Columns("The more voices strike together, the likelier a complete triad", "% of struck sonorities that are complete triads, by the number of voices attacking at once.",
        r.Select(g => g[0] + (g[0] == "1" ? " voice" : " voices")).ToList(), r.Select(g => D(g[1])).ToList(), N1, "% complete triads");
});
Add(A, "Openings and movement profile", s =>
    Forms.Columns("Complete triads through the movement", "Share of each tenth of the movement's sounding time held by complete triads: the opening is thinner.",
        Tenths, Dec(s.Body, "per movement decile:"), N1, "% of sounding time"));

// ---- 6. Dissonance
Add(A, "6. Dissonance treatment grammar", s =>
{
    var r = Rows(s.Body, @"^\s+([a-z\-]+)\s+(\d+)\s+[\d.]+\s+([\d.]+)%\s+([\d.]+)%\s+([\d.]+)%");
    return Forms.Stacked("Where each kind of dissonance falls in the bar", "Share of each kind's events by metric position (number of events in brackets).",
        r.Select(g => ($"{H(g[0])} ({Cnt(D(g[1]))})", (double[]?)new[] { D(g[2]), D(g[3]), D(g[4]) })).ToList(), new[] { "strong quarter", "weak quarter", "off the quarter" });
});

// ---- 7. Melodic intervals
Add(A, "7. Melodic interval grammar", s =>
{
    var r = Rows(s.Body, @"^\s+(outer-top|internal|outer-bottom)\s+\d+\s+(.*)$");
    return Forms.Stacked("Melodic intervals by voice position", "Share of each position's intervals within phrases. The bottom voice leaps far more than the others.",
        r.Select(g => { var n = Nums(g[1]); return (Pos(g[0]), (double[]?)new[] { n[0], n[1], n[2], n[3], n[4], n[5] + n[6] + n[7] + n[8] }); }).ToList(),
        new[] { "repeat", "step", "third", "fourth", "fifth", "sixth, octave or more" });
});

// ---- 8. Rhythm
Add(A, "8. Rhythm vocabulary and syncopation", s =>
{
    var names = new Dictionary<double, string> { [0.5] = "fusa (½ quarter)", [1] = "semiminim (1)", [2] = "minim (2)", [3] = "dotted minim (3)", [4] = "semibreve (4)", [6] = "dotted semibreve (6)", [8] = "breve (8)", [12] = "dotted breve (12)", [16] = "long (16)" };
    var r = Rows(s.Body, @"^\s+([\d.]+)q\s+([\d.]+)% /\s+([\d.]+)%").OrderBy(g => D(g[0])).ToList();
    return Forms.GroupedHBars("Note values: share of notes and share of sounding time", "Quarters in brackets. Minims are the commonest notes; semibreves hold the most time.",
        r.Select(g => names.GetValueOrDefault(D(g[0]), g[0] + "q")).ToList(), new[] { "% of notes", "% of sounding time" }, r.Select(g => new[] { D(g[1]), D(g[2]) }).ToArray(), Pc);
});

// ---- 9. Imitation
Add(A, "9. Imitation structure", s =>
{
    var l = Line(s.Body, "lag between successive entries");
    var r = Regex.Matches(l[l.IndexOf("most common", StringComparison.Ordinal)..], @"(\d+)q x(\d+)").Select(m => (D(m.Groups[1].Value), D(m.Groups[2].Value))).OrderBy(x => x.Item1).ToList();
    return Forms.Columns("The time between successive entries in a point of imitation", "Number of entry pairs at the commonest lags, in quarters (4 = a semibreve, 8 = a breve).",
        r.Select(x => x.Item1 + " q").ToList(), r.Select(x => x.Item2).ToList(), Cnt, "entry pairs");
});
Add(A, "9. Imitation structure", s =>
{
    var l = Line(s.Body, "entry pitch interval");
    var r = Regex.Matches(l[(l.IndexOf(':') + 1)..], @"([^,]+?)\s([\d.]+)%").Select(m => (m.Groups[1].Value.Trim(), D(m.Groups[2].Value))).ToList();
    return Forms.HBars("The interval between imitating entries", "Share of paired entries by the pitch interval between them, folded to the octave.", r, Pc);
});

// ---- 10. Motion types
Add(A, "10. Motion types and parallel intervals", s =>
{
    var l = Line(s.Body, "of both-moved:");
    var r = Regex.Matches(l[(l.IndexOf(':') + 1)..], @"([^,]+?)\s([\d.]+)%").Select(m => (m.Groups[1].Value.Trim(), D(m.Groups[2].Value))).ToList();
    return Forms.HBars("How two voices move when both move", "All voice pairs. Parallels here count only same-size intervals (a major third after a major third); the ordinary-sense figures are in the heuristics, §8.2.", r, Pc);
});
Add(A, "10. Motion types and parallel intervals", s =>
{
    var kv = Kv(s.Body, "length distribution:");
    return Forms.Columns("Chains of parallel thirds and sixths stay short", "Number of chains of each length (same-size parallels, section 10's rule).",
        kv.Select(x => x.K + " moves").ToList(), kv.Select(x => x.V).ToList(), Cnt, "chains");
});

// ---- 11-12
Add(A, "12. Cadential rhythm", s =>
{
    var kv = Kv(s.Body, "gap histogram (quarters):").OrderBy(x => D(x.K.Split('-', '+')[0])).ToList();
    return Forms.Columns("The time between suspension cadences", "Number of gaps between successive suspension-cadence arrivals, in quarters.",
        kv.Select(x => x.K + " q").ToList(), kv.Select(x => x.V).ToList(), Cnt, "gaps");
});

// ---- 13. Sonority refinements
Add(A, "Mode, not final", s =>
{
    var r = Rows(s.Body, @"^\s+([A-Z][a-z]+)\s+(\d+)\s+(\d+)\s+\S").GroupBy(g => g[0]).Select(g => (g.Key, D(g.First()[1]))).ToList();
    return Forms.HBars("Movements by mode", "Mode = the final with the key signature.", r, Cnt);
});
Add(A, "Bare 5ths/4ths (D-open)", s =>
    Forms.Columns("Bare fifths and fourths belong to the opening", "Share of each tenth of the movement's sounding time held by bare fifths or fourths.",
        Tenths, Dec(s.Body, "sounding time:"), N1, "% of sounding time"));

// ---- 14. Body saturation
Add(A, "Corpus-level coverage", s =>
{
    var r = Rows(s.Body, @"^\s+(\d)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+\d+ / \d+");
    return Forms.Lines("How much of a line's body lies inside a recurring figure", "Share of body tones inside a figure that recurs in the movement, by the figure's length in tones.",
        r.Select(g => g[0] + " tones").ToList(),
        new[] { ("same contour", r.Select(g => D(g[5])).ToArray()), ("same contour and rhythm", r.Select(g => D(g[2])).ToArray()), ("the five commonest figures only", r.Select(g => D(g[3])).ToArray()) },
        N1, "% of body tones", yLo: 0, yHi: 100);
});

// ---- 15. Position within the inter-cadence span
Add(A, "Table 1 — duration mix by position", s =>
{
    var r = Rows(s.Body, @"^\s+dec (\d)\s+\d+\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)\s+([\d.]+)").Take(10).ToList();
    return Forms.Stacked("Note values through the span between cadences", "Share of notes in each tenth of the span, written reading.",
        r.Select(g => (Tenths[int.Parse(g[0])], (double[]?)new[] { D(g[1]), D(g[2]), D(g[3]), D(g[4]) })).ToList(), new[] { "semibreve or longer", "minim", "semiminim", "fusa" });
});
Add(A, "Table 2 — minim syncopes", s =>
{
    var dl = s.Body.Where(l => l.TrimStart().StartsWith("decile:")).Take(2).Select(l => Dec(new[] { l }, "decile:")).ToList();
    return Forms.Lines("Minim syncopes through the span between cadences", "Syncopes per 100 notes in each tenth of the span.",
        Tenths, new[] { ("written reading", dl[0]), ("ties merged", dl[1]) }, N1, "per 100 notes");
});
Add(A, "Table 4 — rests before entries", s =>
{
    string[] keys = { "≤minim", "semibreve", "breve", "longer", "movement-opening" };
    var rows = new List<(string, double[]?)>();
    foreach (var (lab, mk) in new[] { ("all entries", "all entries"), ("imitative entries", "imitative entries"), ("free entries", "free entries") })
    {
        var kv = Regex.Matches(Line(s.Body, mk).Replace("<=", "≤"), @"(\S+?)=([\d.]+)%").ToDictionary(m => m.Groups[1].Value, m => D(m.Groups[2].Value));
        rows.Add((lab, keys.Select(k => kv.GetValueOrDefault(k)).ToArray()));
    }
    return Forms.Stacked("The rest before a voice enters", "Share of entries by the length of the rest before them; imitative entries wait longer.",
        rows, new[] { "a minim or less", "a semibreve", "a breve", "longer", "the movement's opening" });
});
Add(A, "Table 4 — rests before entries", s =>
    Forms.Columns("Where entries fall in the span between cadences", "Share of all entries in each tenth of the span.", Tenths, Dec(s.Body, "(decile share of all entries):"), N1, "% of entries"));
Add(A, "Table 6 — texture density", s =>
{
    var d = Dec(s.Body, "decile:");
    return Forms.Lines("The texture thickens towards the cadence", "Mean number of voices sounding in each tenth of the span (time-weighted; silence counts as none).",
        Tenths, new[] { ("voices sounding", d) }, N2, "voices", yLo: Math.Floor(d.Min() * 2) / 2 - 0.5, yHi: Math.Ceiling(d.Max() * 2) / 2 + 0.5);
});
Add(A, "Table 7 — crotchet-episode", s =>
    Forms.Columns("Runs of quick notes thin out before the cadence", "Episodes of three or more semiminims or shorter, per 100 notes, in each tenth of the span.",
        Tenths, Dec(s.Body, "(episodes per 100 notes):"), N1, "per 100 notes"));

// ---- 16. Diminished triad
Add(A, "Scale degree relative to the movement's final", s =>
    Forms.HBars("Diminished triads by the root's degree above the final", "Share of diminished-triad runs, by semitones from the final up to the triad's root.",
        Kv(s.Body, "triad root:").Select(x => (x.K.TrimStart('+') + " semitones", x.V)).Where(x => x.V >= 0.1).ToList(), Pc));
Add(A, "How each tritone tone is approached and left", s =>
    Forms.HBars("How the diminished triad's tritone resolves", "Share of diminished-triad runs by what the two tritone tones do next.",
        Kv(s.Body, "resolution of the pair:").Select(x => (H(x.K), x.V)).ToList(), Pc));

// ---- 17. Vertical sonority vocabulary
var figName = new Dictionary<string, string>();
Add(A, "17a. The census", s =>
{
    var r = Rows(s.Body, @"^\s+([\d,]+)\s{2,}(\S.*?)\s{2,}(\d+)\s+([\d.]+)%\s+\d+").ToList();
    foreach (var g in r) figName.TryAdd(g[0], g[1]);
    return Forms.HBars("The commonest sonorities above the lowest voice", "Share of sounding time; the figure (semitones above the bass) in brackets. The fifteen commonest.",
        r.Take(15).Select(g => ($"{g[1]}  [{g[0]}]", D(g[3]))).ToList(), Pc);
});
Add(A, "17b. Each figure by the scale degree", s =>
{
    var r = Rows(s.Body, @"^\s+([\d,]+)\s+((?:[\d.]+\s+){11}[\d.]+)\s*$").Take(10).ToList();
    return Forms.Heat("Where each sonority stands: the lowest voice's degree above the final", "Share of each figure's time by the bass's degree (semitones above the final). The ten commonest figures.",
        r.Select(g => figName.TryGetValue(g[0], out var n) ? $"{n} [{g[0]}]" : g[0]).ToList(), Enumerable.Range(0, 12).Select(i => i.ToString()).ToList(),
        r.Select(g => Nums(g[1]).ToArray()).ToArray(), v => v.ToString("0"), rowHead: "figure", colHead: "degree of the bass above the final");
});
Add(A, "17c. Each figure by formal station", s =>
{
    var r = Rows(s.Body, @"^\s+([\d,]+)\s+((?:[\d.]+%\s+){5}[\d.]+%)\s*$").Take(12).ToList();
    return Forms.Heat("Each sonority's share of the music at each station of the phrase", "% of each station's sounding time. The 5/4 suspension sonority owns the suspension station; the major triad owns the arrival.",
        r.Select(g => figName.TryGetValue(g[0], out var n) ? $"{n} [{g[0]}]" : g[0]).ToList(), new[] { "opening", "body", "approach", "suspension", "arrival", "after last" },
        r.Select(g => Nums(g[1]).ToArray()).ToArray(), N1, rowHead: "figure", colHead: "station");
});

// ---- 18. Melodic values
Add(A, "18d. Interval by value", s =>
{
    var r = Rows(s.Body.SkipWhile(l => !l.StartsWith("conditioning: shorter")).Skip(1).TakeWhile(l => !l.StartsWith("conditioning:")),
        @"^\s+(fusa|semiminim|minim|semibreve|breve\+)\s+\d+\s+(.*)$");
    return Forms.Stacked("Melodic interval by note value", "Share of intervals by the shorter of the two notes: fusas and semiminims move by step, longer notes leap.",
        r.Select(g => { var n = Nums(g[1]); return (g[0], (double[]?)new[] { n[0], n[1], n[2], n[3], n[4], n[5] + n[6] + n[7] + n[8] }); }).ToList(),
        new[] { "repeat", "step", "third", "fourth", "fifth", "sixth, octave or more" });
});

// ---- 19. Crossing in score order
Add(A, "19a. Prevalence", s =>
{
    var names = new Dictionary<string, string> { ["pooled"] = "all score-neighbor pairs", ["internal/internal"] = "two inner voices", ["internal/outer-bottom"] = "inner voice over the bass", ["outer-top/internal"] = "top voice over an inner voice" };
    var r = Rows(s.Body, @"^\s+(pooled|\S+/\S+)\s+crossed\s+([\d.]+)%\s+unison\s+([\d.]+)%\s+written order\s+([\d.]+)%\s+of\s+(\d+)").Where(g => D(g[4]) >= 100).ToList();
    return Forms.Stacked("How much of the time neighboring voices are crossed", "Share of the time both voices sound, by score-neighbor pair.",
        r.Select(g => (names.GetValueOrDefault(g[0], g[0]), (double[]?)new[] { D(g[1]), D(g[2]), D(g[3]) })).ToList(), new[] { "crossed", "in unison", "in written order" });
});
Add(A, "19b. Episode duration", s =>
    Forms.HBars("How long a crossing lasts", "Share of crossing episodes of score-neighbor pairs, by length.",
        Rows(s.Body, @"^\s+(up to a minim|minim to semibreve|semibreve to breve|longer than a breve)\s+([\d.]+)%").Select(g => (g[0], D(g[1]))).ToList(), Pc));
Add(A, "19e. Station conditioning", s =>
    Forms.HBars("Crossing is the same at every station of the phrase", "Share of score-neighbor pairs' both-sounding time that is crossed, within each station.",
        Rows(s.Body, @"^\s+(opening|body|approach|suspension|arrival|after-last-arrival)\s+crossed\s+([\d.]+)%").Select(g => (H(g[0]), D(g[1]))).ToList(), Pc));

// ---- 20. Paired passages
Add(A, "20b. Which pairs", s =>
{
    var names = new Dictionary<string, string> { ["all pairs"] = "all pairs", ["top-adjacent"] = "neighbors at the top", ["inner-adjacent"] = "neighbors inside", ["bottom-adjacent"] = "neighbors at the bottom", ["outer"] = "top and bottom voice", ["top-skip"] = "one voice apart, from the top", ["inner-skip"] = "one voice apart, inside" };
    return Forms.HBars("How much of a pair's time is spent in a paired passage", "Share of each kind of pair's both-sounding time inside a passage of parallel thirds or sixths.",
        Rows(s.Body, @"^\s+(all pairs|top-adjacent|inner-adjacent|bottom-adjacent|outer|top-skip|inner-skip)\s+\d+\s+\d+\s+[\d.]+\s+([\d.]+)%").Select(g => (names[g[0]], D(g[1]))).ToList(), Pc);
});
Add(A, "20c. How long", s =>
{
    var r = Rows(s.Body, @"^\s+(\d+(?:-\d+)?)\s+(\d+)\s+[\d.]+%");
    return Forms.Columns("How long a paired passage lasts", "Number of passages by length in minim beats (three is the shortest).", r.Select(g => g[0]).ToList(), r.Select(g => D(g[1])).ToList(), Cnt, "passages");
});

// ---- 21. Compass against the tenor
Add(A, "21a. Relative to the tenor", s =>
{
    var rows = new List<(string, double, double, double)>();
    string grp = "";
    foreach (var l in s.Body)
    {
        var m = Regex.Match(l, @"^\s{2}(\S.*?)?\s+(low - tenor low|high - tenor high)\s+n\s+\d+\s+med\s+(-?[\d.]+)\s+deciles\s+(.*)$");
        if (!m.Success) continue;
        if (m.Groups[1].Success && m.Groups[1].Value.Trim().Length > 0) grp = m.Groups[1].Value.Trim();
        var dd = Nums(m.Groups[4].Value);
        string who = grp is "outer-top" or "outer-bottom" ? Pos(grp) : grp.Replace("internal", "Inner voice");
        rows.Add(($"{who}: {(m.Groups[2].Value.StartsWith("low") ? "lowest" : "highest")} note", dd[0], D(m.Groups[3].Value), dd[8]));
    }
    return Forms.Ranges("Each voice's compass against the tenor's", $"Semitones from the tenor's lowest (highest) note to the voice's, per movement. {RangeKey}",
        rows, v => v.ToString("+0;−0;0"), "semitones from the tenor's (12 = an octave)", refLine: (0, "the tenor"), customTicks: SemiTicks(rows.SelectMany(r => new[] { r.Item2, r.Item4 })));
});

// ---- 22-24. Peak, final, close
Add(A, "22. The phrase peak above", s =>
{
    const string pat = @"^\s+(\S.*?)\s+n\s+\d+\s+med\s+[\d.]+\s+0\s+([\d.]+)%\s+1-2\s+([\d.]+)%\s+3-4\s+([\d.]+)%\s+5-7\s+([\d.]+)%\s+8\+\s+([\d.]+)%";
    var rows = new List<(string, double[]?)> { ("By voice position", null) };
    rows.AddRange(Rows(A.Sec("22a.").Body, pat).Select(g => ("  " + Pos(g[0]), (double[]?)g.Skip(1).Select(D).ToArray())));
    rows.Add(("At a cadence, by the voice's role", null));
    rows.AddRange(Rows(A.Sec("22c.").Body, pat).Select(g => ("  " + g[0], (double[]?)g.Skip(1).Select(D).ToArray())));
    return Forms.Stacked("How far the phrase's peak lies above its last note", "Share of phrases by peak minus final, in semitones. The tenorizans never ends on its peak; the cantizans often does.",
        rows, new[] { "0 (ends on the peak)", "1–2", "3–4", "5–7", "8 or more" });
});
Add(A, "23a. By voice position", s =>
{
    var dl = s.Body.Where(l => l.Contains("% of finals per tenth of the compass")).Select(l => Dec(new[] { l }, "floor to ceiling:")).ToList();
    return Forms.Lines("Where the phrase's last note sits in the voice's range", "% of phrases whose last note falls in each tenth of the voice's compass for the movement, floor to ceiling.",
        Tenths, positions.Select((p, i) => (Pos(p), dl[i])).ToList(), N1, "% of phrases");
});
Add(A, "24a. By voice position", s =>
{
    var r = Rows(s.Body, @"^\s+(outer-top|internal|outer-bottom)\s+\d+\s+(.*)$");
    return Forms.Stacked("What each voice sings at the cadence's arrival", "Share of voice-arrivals at the 16,707 structural cadences. \"The final\" is the cadence's own final; the reference is the tenorizans's note.",
        r.Select(g => { var n = Nums(g[1]); return (Pos(g[0]), (double[]?)new[] { n[0], n[1], n[2], n[3], n[4], n[5] + n[6], n[7], n[8] }); }).ToList(),
        new[] { "the final, as the reference voice", "the final, in unison with it", "the final, an octave above", "the final, an octave below", "the fifth", "a third", "another note", "resting" });
});

// ---- 25-27
Add(A, "25. Successive phrase minima", s =>
{
    var b = A.Sec("25a.").Body; var t = A.Sec("25b.").Body;
    double bf = Dec(b, "first touch, decile %:")[0], tf = Dec(t, "first touch, decile %:")[0];
    return Forms.Lines("The bass comes back to its floor in the last phrase", $"% of movements by the tenth of the voice's phrase sequence in which its extreme phrase is touched for the LAST time. At the first touch the two are alike: the first tenth holds {Pc(bf)} (bass) and {Pc(tf)} (top voice).",
        Tenths, new[] { ("the top voice's highest phrase", Dec(t, "last touch, decile %:")), ("the bass's lowest phrase", Dec(b, "last touch, decile %:")) },
        N1, "% of movements", colors: new[] { 0, 2 });
});
Add(A, "26. The movement ceiling and floor", s =>
{
    var rows = new List<(string, double, double, double)>();
    bool on = false;
    foreach (var l in s.Body)
    {
        if (Regex.IsMatch(l, @"^\s{2}\S")) { on = l.Contains("all modes"); continue; }
        var m = Regex.Match(l, @"^\s{4}(outer-top|internal|outer-bottom)\s+\d+\s+(.*)$");
        if (!on || !m.Success) continue;
        var n = Nums(m.Groups[2].Value);
        rows.Add(($"{Pos(m.Groups[1].Value)}: highest note", n[1], n[0], n[9]));
        rows.Add(($"{Pos(m.Groups[1].Value)}: lowest note", n[11], n[10], n[19]));
    }
    return Forms.Ranges("Each voice's highest and lowest note in the movement, against the final", $"Semitones above the final (the lowest note of the closing sonority). {RangeKey}",
        rows, v => v.ToString("+0;−0;0"), "semitones above the final (12 = an octave)", refLine: (0, "the final"), customTicks: SemiTicks(rows.SelectMany(r => new[] { r.Item2, r.Item4 }), 0));
});
Add(A, "26. The movement ceiling and floor", s =>
{
    var rows = new List<(string, double, double, double)>();
    string mode = "";
    foreach (var l in s.Body)
    {
        var h = Regex.Match(l, @"^\s{2}(\w+) \((\d+) movements\)");
        if (h.Success) { mode = h.Groups[1].Value; continue; }
        var m = Regex.Match(l, @"^\s{4}outer-top\s+(\d+)\s+(.*)$");
        if (!m.Success || mode is "" or "unclassified" or "unknown" || D(m.Groups[1].Value) < 20) continue;
        var n = Nums(m.Groups[2].Value);
        rows.Add(($"{mode} ({m.Groups[1].Value} movements)", n[1], n[0], n[9]));
    }
    return Forms.Ranges("The top voice's highest note above the final, by mode", $"Semitones; 24 = two octaves. {RangeKey}", rows, v => v.ToString("+0;−0;0"), "semitones above the final",
        customTicks: SemiTicks(rows.SelectMany(r => new[] { r.Item2, r.Item4 })));
});
Add(A, "27d. The gamut", s =>
{
    var r = Rows(s.Body, @"^\s+(all sounding time, 2\+ voices|no edge crossing|crossed above the soprano|crossed below the bass|written soprano minus bass)\s+med\s+(-?\d+)\s+deciles\s+(.*?)\s+\(");
    var rows = r.Select(g => { var dd = Nums(g[2]); return (g[0], dd[0], D(g[1]), dd[8]); }).ToList();
    return Forms.Ranges("The distance from the highest sounding note to the lowest", $"Semitones, time-weighted, wherever two voices or more sound. {RangeKey}",
        rows, v => v.ToString("0"), "semitones (12 = an octave, 24 = two)", customTicks: SemiTicks(rows.SelectMany(x => new[] { x.Item2, x.Item4 }), 0));
});

// ---- 28. Contour from the peak
List<(string Grp, string Row, List<double> N)> Blocks(IEnumerable<string> body, string rowPat)
{
    var res = new List<(string, string, List<double>)>();
    string grp = "";
    foreach (var l in body)
    {
        var h = Regex.Match(l, @"^\s{2}(all positions|outer-top|internal|outer-bottom) \(\d+ phrases\)");
        if (h.Success) { grp = h.Groups[1].Value; continue; }
        var m = Regex.Match(l, rowPat);
        if (m.Success && grp != "") res.Add((grp, m.Groups[1].Value, Nums(m.Groups[2].Value)));
    }
    return res;
}
string PlaceLabel(string row) => row switch
{
    "first note" => "first note",
    "last note" => "last note",
    _ => Tenths[(int)Math.Round(D(row.Split('-')[0]) * 10)],
};
Add(A, "28b. The peak's place", s =>
{
    var b = Blocks(s.Body, @"^\s{4}(first note|0\.\d-\d\.\d|last note)\s+\d+\s+(.*)$").Where(x => x.Grp == "all positions").ToList();
    return Forms.Columns("Where the phrase's peak is first reached", "% of phrases by the peak's place: on the first note, in each tenth of the phrase's time, or on the last note.",
        b.Select(x => PlaceLabel(x.Row)).ToList(), b.Select(x => x.N[0]).ToList(), N1, "% of phrases");
});
Add(A, "28b. The peak's place", s =>
{
    var b = Blocks(s.Body, @"^\s{4}(0\.\d-\d\.\d|last note)\s+\d+\s+(.*)$");
    var xs = b.Where(x => x.Grp == "outer-top").Select(x => PlaceLabel(x.Row)).ToList();
    return Forms.Lines("The later the peak, the less often the phrase opens by rising", "% of phrases whose first move is upward, by where the peak is first reached. (A phrase that begins on its peak always opens downward, so it is left out.)",
        xs, positions.Select(p => (Pos(p), b.Where(x => x.Grp == p).Select(x => x.N[5]).ToArray())).ToList(), N1, "% opening upward", yLo: 0, yHi: 100);
});
Add(A, "28c. The final approach", s =>
{
    var b = Blocks(s.Body, @"^\s{4}(0|1-2|3-4|5-7|8\+)\s+\d+\s+(.*)$");
    var rows = new List<(string, double[]?)>();
    foreach (var p in new[] { "outer-top", "outer-bottom" })
    {
        rows.Add(($"{Pos(p)}: peak minus final", null));
        rows.AddRange(b.Where(x => x.Grp == p).Select(x => ("  " + (x.Row == "0" ? "0 (ends on the peak)" : x.Row + " semitones"), (double[]?)x.N.Take(5).ToArray())));
    }
    return Forms.Stacked("How the phrase reaches its last note, by how high the peak stands above it", "Share of phrases by the last interval. A low peak is approached from below, a high one from above.",
        rows, new[] { "repeat", "step down", "step up", "leap down", "leap up" });
});

// ---- 29. Texture's extreme
Add(A, "29. Which voice sings", s =>
{
    var found = new List<(string Side, string Frame, double[] V)>();
    foreach (var (sec, frame) in new[] { ("29a.", "in the whole movement"), ("29b.", "in each of the voice's phrases"), ("29c.", "between two cadences") })
    {
        string side = "";
        foreach (var l in A.Sec(sec).Body)
        {
            var h = Regex.Match(l, @"^\s{2}the (ceiling|floor) \(");
            if (h.Success) { side = h.Groups[1].Value; continue; }
            var m = Regex.Match(l, @"^\s{4}all\s+\d+\s+([\d.]+)%\s+([\d.]+)%\s+([\d.]+)%\s+([\d.]+)%");
            if (m.Success && side != "") found.Add((side, frame, m.Groups.Cast<Group>().Skip(1).Select(g => D(g.Value)).ToArray()));
        }
    }
    var rows = new List<(string, double[]?)>();
    foreach (var (side, head) in new[] { ("ceiling", "The highest note — does the top voice sing it?"), ("floor", "The lowest note — does the bottom voice sing it?") })
    {
        rows.Add((head, null));
        rows.AddRange(found.Where(f => f.Side == side).Select(f => ("  " + f.Frame, (double[]?)f.V)));
    }
    return Forms.Stacked("Who sings the texture's highest and lowest note", "Share of frames by who owns the extreme: the top voice (for the highest note) or the bottom voice (for the lowest), alone or with another voice.",
        rows, new[] { "that voice alone", "that voice and another", "another voice only", "that voice resting" });
});

// ---- 30. Outer-pair contrary motion
Add(A, "30a. Pooled", s =>
{
    var r = Rows(s.Body, @"^\s{4}outer pair, (all movements|[3-9]\+? voices)\s+transitions.*?contrary\s+([\d.]+)%.*?parallel imperfect\s+([\d.]+)%\s+other similar\s+([\d.]+)%");
    return Forms.Stacked("How the soprano and bass move when both move", "Share of the outer pair's both-moved transitions. Thirds and sixths counted in the ordinary sense.",
        r.Select(g => (g[0], (double[]?)new[] { D(g[1]), D(g[2]), D(g[3]) })).ToList(), new[] { "contrary", "parallel thirds or sixths", "other similar motion" });
});
Add(A, "30b. Each phrase of the top voice", s =>
{
    var rows = new List<(string, double, double, double)>();
    string? lab = null;
    foreach (var l in s.Body)
    {
        var h = Regex.Match(l, @"^\s{4}(all|3 voices|4 voices|5 voices|6\+ voices|ending at a cadence|not)\s+frames");
        if (h.Success) { lab = h.Groups[1].Value; continue; }
        var m = Regex.Match(l, @"4\+: contrary share med ([\d.]+)\s+deciles ((?:[\d.]+\s+){8}[\d.]+)");
        if (m.Success && lab != null) { var dd = Nums(m.Groups[2].Value); rows.Add((lab == "all" ? "all phrases" : lab == "not" ? "not ending at a cadence" : lab, dd[0], D(m.Groups[1].Value), dd[8])); lab = null; }
    }
    return Forms.Ranges("The contrary share of the soprano–bass motion, phrase by phrase", $"Per phrase of the top voice with four or more both-moved transitions. {RangeKey}",
        rows, v => v.ToString("0.00"), "share of both-moved transitions that are contrary", refLine: (0.5, "half"));
});

// ===================================================================== TENSION_ANALYSIS.md
Add(T, "1. The tension distribution", s =>
{
    var r = Pipe(s.Body, 1).Where(c => c[3].EndsWith('%')).ToList();
    return Forms.Columns("Sonorities above the stable ceiling, by the number of distinct tones", "% of the time at each tone count spent above the ceiling (11.5).",
        r.Select(c => c[0] + " tones").ToList(), r.Select(c => D(c[3])).ToList(), N1, "% above the ceiling");
});
Add(T, "2. Tension by the corpus analyzer's own sonority class", s =>
{
    var r = Pipe(s.Body, 0);
    return Forms.Ranges("Tension by sonority class", $"The tension of each class's sounding time. {RangeKey}",
        r.Select(c => (sonGloss.GetValueOrDefault(c[0], c[0]), D(c[3]), D(c[4]), D(c[5]))).ToList(), v => v.ToString("0.#"), "tension", refLine: (11.5, "stable ceiling 11.5"));
});
Add(T, "3. Tension and the metric grid", s =>
    Forms.HBars("Time above the stable ceiling, by metric position", "% of each beat class's sounding time with tension above 11.5.",
        Pipe(s.Body, 0).Select(c => (c[0], D(c[5]))).ToList(), Pc));
Add(T, "3. Tension and the metric grid", s =>
{
    var r = Pipe(s.Body, 1);
    return Forms.Columns("The more voices strike together, the more stable the sonority", "% of struck sonorities at or below the stable ceiling, by voices attacking together.",
        r.Select(c => c[0] + (c[0] == "1" ? " voice" : " voices")).ToList(), r.Select(c => D(c[3])).ToList(), N1, "% stable");
});
Add(T, "4. Tension across the movement", s =>
{
    var r = Pipe(s.Body, 0);
    return Forms.Lines("Mean tension through the movement", "Each tenth of the movement; the opening is low, then the level holds.",
        Tenths, new[] { ("mean tension", r.Select(c => D(c[1])).ToArray()) }, N1, "tension", yLo: 0);
});
Add(T, "4. Tension across the movement", s =>
{
    var r = Pipe(s.Body, 1);
    return Forms.Lines("Tension in the first and last twelve quarters", "Mean over the movements, silence counted as 0; the close is counted back from the last sounding quarter.",
        r.Select(c => c[0]).ToList(), new[] { ("from the first quarter", r.Select(c => D(c[1])).ToArray()), ("back from the last quarter", r.Select(c => D(c[4])).ToArray()) },
        N1, "tension", yLo: 0, colors: new[] { 0, 1 });
});
Add(T, "5. Tension across the span between cadences", s =>
{
    var r = Pipe(s.Body, 0);
    return Forms.Columns("Tension rises through the span towards the cadence", "Mean tension in each tenth of the span between two suspension cadences.",
        Tenths, r.Select(c => D(c[1])).ToList(), N1, "tension", refLine: (11.5, "stable ceiling 11.5"));
});
Add(T, "6. The cadence", s =>
{
    var r = Pipe(s.Body, 0);
    int arr = r.FindIndex(c => c[0] == "+0");
    return Forms.Columns("Tension quarter by quarter around the cadence", "Mean tension of each quarter relative to the arrival (0, the dark column); the suspension sits three and four quarters before it.",
        r.Select(c => c[0].Replace("+0", "0")).ToList(), r.Select(c => D(c[1])).ToList(), N1, "tension", highlight: arr, refLine: (11.5, "stable ceiling 11.5"));
});
Add(T, "8. How fast tension moves", s =>
{
    var r = Pipe(s.Body, 0);
    var lags = s.Body.First(l => l.StartsWith("| lag")).Trim().Trim('|').Split('|').Skip(1).Select(c => c.Trim()).ToList();
    return Forms.Columns("Tension repeats at the minim", "Autocorrelation of the quarter-by-quarter tension at each lag: the even lags (minims) are high.",
        lags, r[0].Skip(1).Select(D).ToList(), N2, "correlation");
});
Add(T, "9b. What each dissonance figure costs", s =>
    Forms.HBars("The tension each dissonance figure brings", "Mean tension of the sonorities sounding during each figure.",
        Pipe(s.Body, 0).Select(c => (H(c[0]), D(c[3]))).OrderByDescending(x => x.Item2).ToList(), N1));
Add(T, "9c. The tension curve as a small state machine", s =>
{
    var r = Pipe(s.Body, 1);
    return Forms.Heat("How tension moves between bands", "Row = the band now; each row gives the % of next slices in each band. Open < 2, imperfect 2–5, triadic 5–11.5, charged 11.5–20, acute > 20.",
        r.Select(c => c[0]).ToList(), new[] { "open", "imperfect", "triadic", "charged", "acute" }, r.Select(c => c.Skip(1).Select(D).ToArray()).ToArray(), v => v.ToString("0"), rowHead: "from", colHead: "to");
});
Add(T, "10. Is the tension level a style constant", s =>
{
    var means = Pipe(s.Body, 0).Where(c => c.Length >= 4 && Regex.IsMatch(c[2], @"^[\d.]+$")).Select(c => D(c[2])).ToList();
    double lo = Math.Floor(means.Min() * 2) / 2, hi = Math.Ceiling(means.Max() * 2) / 2;
    var bins = new List<(string, double)>();
    for (double a = lo; a < hi; a += 0.5) bins.Add(($"{a:0.0}", means.Count(m => m >= a && m < a + 0.5)));
    return Forms.Columns("The Masses' mean tension", $"Number of Masses ({means.Count}) by mean tension, in bins half a unit wide (the label is the bin's lower edge).",
        bins.Select(b => b.Item1).ToList(), bins.Select(b => b.Item2).ToList(), Cnt, "Masses");
});
Add(T, "11. Tension and how many voices", s =>
{
    var r = Pipe(s.Body, 0);
    return Forms.Columns("Tension rises with the number of voices sounding", "Mean tension by voices sounding.", r.Select(c => c[0]).ToList(), r.Select(c => D(c[2])).ToList(), N1, "tension");
});

// ===================================================================== SONORITY_SEQUENCE_ANALYSIS.md
Add(S, "1. The class census", s =>
    Forms.HBars("The commonest sonorities after the dissonance reduction", "Share of the skeleton's sounding time, as the harmonic analyzer names them.",
        Pipe(s.Body, 0).Select(c => (c[0], D(c[1]))).ToList(), Pc));
Add(S, "2. M1", s =>
{
    var r = Pipe(s.Deep, 0);
    return Forms.Columns("Two sonorities alternating: how long the chain runs", "Number of A–B–A… chains by length in entries (plain variant).",
        r.Select(c => c[0]).ToList(), r.Select(c => D(c[2])).ToList(), Cnt, "chains");
});
Add(S, "3. M2", s =>
{
    var a = Pipe(s.Deep, 0); var b = Pipe(s.Deep, 1);
    double[] Fold(List<string[]> t) { var v = t.Take(4).Select(c => D(c[2])).ToList(); v.Add(Math.Max(0, 100 - v.Sum())); return v.ToArray(); }
    var fa = Fold(a); var fb = Fold(b);
    return Forms.GroupedHBars("How often one sonority is restated before the next", "Share of skeleton entries by the number of attacks inside them.",
        new[] { "1 attack", "2 attacks", "3 attacks", "4 attacks", "5 or more" }, new[] { "plain", "short sonorities absorbed" }, Enumerable.Range(0, 5).Select(i => new[] { fa[i], fb[i] }).ToArray(), Pc);
});
Add(S, "4. M3", s =>
    Forms.HBars("Harmonic rhythm: how long each sonority lasts", "Share of skeleton entries by duration.",
        Pipe(s.Body, 0).Select(c => (c[0].Replace("under-half-minim", "under a semiminim").Replace("half-to-minim", "semiminim to minim").Replace("3sm", "dotted minim")
            .Replace("3minims", "dotted semibreve").Replace("-or-more", " or more").Replace("-to-", " to "), D(c[2]))).ToList(), Pc));
Add(S, "7. Root motion between skeleton entries", s =>
    Forms.HBars("How the root moves between sonorities", "Strong-rooted endpoints only; share of transitions.",
        Pipe(s.Body, 1).Select(c => (c[0], D(c[2]))).ToList(), Pc));

File.WriteAllText(Path.Combine(outDir, "manifest.tsv"), manifest.ToString(), new UTF8Encoding(false));

// --sheets: contact sheets of six charts each, two columns at print width, for looking the charts over.
if (args.Length > 2 && args[2] == "--sheets")
{
    var svgs = Directory.GetFiles(outDir, "chart_*.svg").OrderBy(f => f, StringComparer.Ordinal).ToList();
    for (int i = 0, p = 1; i < svgs.Count; i += 6, p++)
    {
        var sb = new StringBuilder("<html><body style=\"margin:0;background:#fff;display:grid;grid-template-columns:680px 680px;gap:24px 30px;padding:16px;width:1420px\">\n");
        foreach (var f in svgs.Skip(i).Take(6))
            sb.Append($"<div><div style=\"font:11px monospace;color:#c00\">{Path.GetFileName(f)}</div>{File.ReadAllText(f)}</div>\n");
        File.WriteAllText(Path.Combine(outDir, $"sheet_{p:00}.html"), sb.Append("</body></html>").ToString(), new UTF8Encoding(false));
    }
}
Console.WriteLine($"charts: {made} written, {failed} skipped -> {outDir}");
return 0;
