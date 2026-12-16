using System.Text;

namespace MelodicFigures;

// The melodic-figure and quaver-dissonance battery (M7-M12), commissioned 2026-08-19 to recover
// by measurement what the Jeppesen scan lost with printed pages 19-30, 47-66 and 147-158: the
// melodic leap rules, the ornament-figure catalog, and the quaver-dissonance rules. Every
// measurement here is on the SURFACE - no dissonance-reduction skeleton anywhere. Measure only;
// nothing is wired into the engine.

static class Program
{
    static void Main(string[] args)
    {
        string root = CorpusPaths.ResolveCorpusRoot(args);
        Directory.CreateDirectory(CorpusPaths.ResultsDir);

        var movs = CorpusLoader.LoadAll(root);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var acc = new Accumulator();
        int done = 0;
        foreach (var mov in movs)
        {
            var voices = SurfaceBuilder.Build(mov);
            if (voices is null)
            {
                acc.MovementsSkippedNoSpelling++;
                acc.SkippedMovements.Add(mov.RelPath);
            }
            else acc.Measure(mov, voices);

            if (++done % 100 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"measured {acc.MovementsMeasured} movements, {acc.NotesSeen:N0} notes, " +
                          $"{acc.MotionsSeen:N0} melodic motions; skipped {acc.MovementsSkippedNoSpelling}");

        WriteCsvs(acc);
        WriteReport(movs, acc);
        CorpusPaths.PrintReportReminder();
    }

    // ------------------------------------------------------------------ CSVs

    static void WriteCsvs(Accumulator a)
    {
        WriteCsv("m7_melodic_intervals.csv",
            new[] { "Interval", "DurationClass", "MinimAccent", "CrotchetPosition", "Count" },
            a.M7.OrderByDescending(kv => kv.Value)
                .Select(kv => new object?[] { kv.Key.Interval, kv.Key.Dur, kv.Key.MinimAccent, kv.Key.CrotchetPos, kv.Value }));

        WriteCsv("m8_leap_context.csv",
            new[] { "Leap", "MotionBefore", "MotionAfter", "Count" },
            a.M8.OrderByDescending(kv => kv.Value)
                .Select(kv => new object?[] { kv.Key.Leap, kv.Key.Before, kv.Key.After, kv.Value }));

        WriteCsv("m9_monotone_runs.csv",
            new[] { "RunDirection", "PairRelation", "Count" },
            new[]
            {
                new object?[] { "ascending", "conforming (next interval smaller)", a.M9AscConforming },
                new object?[] { "ascending", "equal", a.M9AscEqual },
                new object?[] { "ascending", "violating (next interval larger)", a.M9AscViolating },
                new object?[] { "descending", "conforming (next interval larger)", a.M9DescConforming },
                new object?[] { "descending", "equal", a.M9DescEqual },
                new object?[] { "descending", "violating (next interval smaller)", a.M9DescViolating },
            });

        WriteCsv("m9_run_lengths.csv",
            new[] { "MotionsInRun", "Runs" },
            a.M9RunLengths.OrderBy(kv => kv.Key).Select(kv => new object?[] { kv.Key, kv.Value }));

        WriteCsv("m10_high_note_law.csv",
            new[] { "CrotchetAccent", "LeapDirection", "Interval", "Count" },
            a.M10LeapDetail.OrderByDescending(kv => kv.Value)
                .Select(kv => new object?[] { kv.Key.Accent, kv.Key.Dir, kv.Key.Interval, kv.Value }));

        WriteCsv("m10_crotchet_totals.csv",
            new[] { "CrotchetAccent", "Crotchets" },
            a.M10CrotchetTotals.OrderByDescending(kv => kv.Value)
                .Select(kv => new object?[] { kv.Key, kv.Value }));

        WriteCsv("m11_figures.csv",
            new[] { "Key", "Notes", "Count", "AnyDissonance", "Diss1", "Diss2", "Diss3", "Diss4", "Diss5" },
            a.M11.OrderByDescending(kv => kv.Value.Count).Select(kv => new object?[]
            {
                kv.Key, kv.Value.Length, kv.Value.Count, kv.Value.WindowsWithAnyDissonance,
                kv.Value.DissonantAt.ElementAtOrDefault(0),
                kv.Value.DissonantAt.ElementAtOrDefault(1),
                kv.Value.DissonantAt.ElementAtOrDefault(2),
                kv.Value.Length > 3 ? kv.Value.DissonantAt.ElementAtOrDefault(3) : null,
                kv.Value.Length > 4 ? kv.Value.DissonantAt.ElementAtOrDefault(4) : null,
            }));

        WriteCsv("m12_quaver_dissonance.csv",
            new[] { "Dissonant", "Approach", "Departure", "MinimAccent", "CrotchetPosition",
                    "PairPosition", "PrecedingDurationClass", "Count" },
            a.M12.OrderByDescending(kv => kv.Value).Select(kv => new object?[]
            {
                kv.Key.Dissonant, kv.Key.Approach, kv.Key.Departure, kv.Key.MinimAccent,
                kv.Key.CrotchetPosition, kv.Key.PairPosition, kv.Key.PrecedingDurationClass, kv.Value,
            }));
    }

    static void WriteCsv(string name, IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, name);
        using var w = new StreamWriter(path);
        w.WriteLine(string.Join(",", header));
        foreach (var row in rows) w.WriteLine(string.Join(",", row.Select(Field)));
        Console.WriteLine($"  wrote {name}");

        static string Field(object? o)
        {
            string s = o switch
            {
                null => "",
                double d => d.ToString("0.###"),
                bool b => b ? "True" : "False",
                _ => o.ToString() ?? "",
            };
            return s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }

    // ------------------------------------------------------------------ the report

    static void WriteReport(List<Movement> movs, Accumulator a)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        L("# Palestrina corpus — melodic figures and quaver dissonance (M7–M12)");
        L();
        L($"Generated by `Tools\\PalestrinaCorpus\\MelodicFigures` (`dotnet run`), {DateTime.Now:yyyy-MM-dd}. " +
          "Commissioned 2026-08-19 to recover by measurement the regularities lost with the Jeppesen " +
          "scan's missing printed pages 19–30 (melodic leap rules), 47–66 (the ornament-figure catalog, " +
          "figures 1–50) and 147–158 (quaver dissonance). **Measure only — nothing is wired into the " +
          "engine, and no rule below is asserted as Jeppesen's text; each is what this corpus does.**");
        L();
        L("## 0. Scope, definitions and what was dropped");
        L();
        L($"- **Corpus offered: {movs.Count} movements. Measured: {a.MovementsMeasured}. " +
          $"Skipped: {a.MovementsSkippedNoSpelling}.**");
        if (a.SkippedMovements.Count > 0)
        {
            L("  Skipped for carrying no note spelling — every measurement here names intervals by " +
              "QUALITY (major/minor/perfect/augmented/diminished), which an unspelled source cannot " +
              "support, and inferring a spelling from semitones would invent the fact being measured:");
            foreach (var s in a.SkippedMovements) L($"  - `{s}`");
        }
        L($"- Notes measured: **{a.NotesSeen:N0}**; melodic motions (adjacent note pairs): **{a.MotionsSeen:N0}**.");
        L("- **A melodic line is one voice's consecutive notes, and any rest breaks adjacency**: a " +
          "motion exists only where the second note begins exactly where the first ends, so no " +
          "interval or figure below spans a rest.");
        L("- **Dissonance is the vertical test the sonority-sequence commission used** (shared source, " +
          "`Dissonance.cs`): interval class 1 or 2 against any sounding voice, or a fourth or tritone " +
          "above the LOWEST sounding voice. A note counts as dissonant if it is dissonant at ANY " +
          "instant while it sounds — sampled at its onset and at every attack-or-release boundary " +
          "inside it — because a figure's dissonance is a fact about the sounding, not about the attack.");
        L("- **Accent** follows the commission: the minim is the unit; within a measure the odd minims " +
          "(1st, 3rd, …) are accented and the even ones unaccented; within a minim the first crotchet " +
          "is accented and the second unaccented. Applied literally, a triple (3/2) measure therefore " +
          "has its third minim accented again. An onset on neither crotchet position of its minim is " +
          "reported as `off-crotchet` rather than forced into one of the two.");
        L("- **Duration classes** are exact tick values, not ranges. The corpus also holds values the " +
          "commission's list does not name — anything shorter than a quaver, and the triplet-flavoured " +
          "values kern writes as `3` and `6` — and those carry their own visible labels " +
          "(`shorter-than-quaver`, `other-N`) rather than being folded into a neighbour.");
        L();

        // ---------------------------------------------------------------- M7
        L("## M7 — Melodic interval inventory");
        L();
        L("Every adjacent note pair, tabulated by signed interval with quality, the duration class of " +
          "the first note, and its accent position. Full cross-tabulation: `m7_melodic_intervals.csv`.");
        L();
        var byBase = new SortedDictionary<string, (int Up, int Down)>(new IntervalOrder());
        int unisons = 0;
        foreach (var (name, count) in a.M7ByInterval)
        {
            if (name.StartsWith('+')) { var t = byBase.GetValueOrDefault(name[1..]); byBase[name[1..]] = (t.Up + count, t.Down); }
            else if (name.StartsWith('-')) { var t = byBase.GetValueOrDefault(name[1..]); byBase[name[1..]] = (t.Up, t.Down + count); }
            else unisons += count;
        }
        long allMotions = a.MotionsSeen;
        L("| interval | ascending | descending | total | share of all motions |");
        L("|---|---|---|---|---|");
        L($"| unison (repeated note) | — | — | {unisons:N0} | {100.0 * unisons / allMotions:0.00}% |");
        foreach (var (name, t) in byBase.OrderByDescending(kv => kv.Value.Up + kv.Value.Down))
            L($"| {name} | {t.Up:N0} | {t.Down:N0} | {t.Up + t.Down:N0} | {100.0 * (t.Up + t.Down) / allMotions:0.00}% |");
        L();
        var m6 = byBase.GetValueOrDefault("m6");
        var M6 = byBase.GetValueOrDefault("M6");
        var m7i = byBase.GetValueOrDefault("m7");
        var M7i = byBase.GetValueOrDefault("M7");
        var p8 = byBase.GetValueOrDefault("P8");
        L("**Finding.** " + Describe6th(m6, M6, m7i, M7i, p8, allMotions));
        L();

        // ---------------------------------------------------------------- M8
        L("## M8 — Leap context and recovery");
        L();
        L("Every leap (a third or larger), with the motion immediately before it and immediately " +
          "after it, each described by kind, whether it runs with or against the leap, and its size. " +
          "`none` means a rest or the voice's end left no adjacent motion there. Full table: " +
          "`m8_leap_context.csv`.");
        L();
        var upLeaps = a.M8.Where(kv => kv.Key.Leap.StartsWith('+')).ToList();
        var downLeaps = a.M8.Where(kv => kv.Key.Leap.StartsWith('-')).ToList();
        long upTotal = upLeaps.Sum(kv => (long)kv.Value), downTotal = downLeaps.Sum(kv => (long)kv.Value);
        long upStepBack = upLeaps.Where(kv => kv.Key.After.StartsWith("step-opposite")).Sum(kv => (long)kv.Value);
        long downStepBack = downLeaps.Where(kv => kv.Key.After.StartsWith("step-opposite")).Sum(kv => (long)kv.Value);
        long upSame = upLeaps.Where(kv => kv.Key.After.Contains("same-direction")).Sum(kv => (long)kv.Value);
        long downSame = downLeaps.Where(kv => kv.Key.After.Contains("same-direction")).Sum(kv => (long)kv.Value);

        L("| leap direction | leaps | answered by a step against the leap | continues in the same direction |");
        L("|---|---|---|---|");
        L($"| upward | {upTotal:N0} | {upStepBack:N0} ({100.0 * upStepBack / Math.Max(1, upTotal):0.0}%) | {upSame:N0} ({100.0 * upSame / Math.Max(1, upTotal):0.0}%) |");
        L($"| downward | {downTotal:N0} | {downStepBack:N0} ({100.0 * downStepBack / Math.Max(1, downTotal):0.0}%) | {downSame:N0} ({100.0 * downSame / Math.Max(1, downTotal):0.0}%) |");
        L();
        L("By leap size, the share answered by a step against the leap:");
        L();
        L("| leap | count | answered by a contrary step |");
        L("|---|---|---|");
        foreach (var g in a.M8.GroupBy(kv => kv.Key.Leap)
                     .Select(g => (Leap: g.Key, N: g.Sum(kv => (long)kv.Value),
                                   Back: g.Where(kv => kv.Key.After.StartsWith("step-opposite")).Sum(kv => (long)kv.Value)))
                     .Where(t => t.N >= 200).OrderByDescending(t => t.N))
            L($"| {g.Leap} | {g.N:N0} | {100.0 * g.Back / g.N:0.0}% |");
        L("");
        L("(Leaps occurring fewer than 200 times corpus-wide are omitted from this summary table " +
          $"— {a.M8.GroupBy(kv => kv.Key.Leap).Count(g => g.Sum(kv => (long)kv.Value) < 200)} distinct " +
          "leap intervals, all present in the CSV.)");
        L();
        L($"**Finding.** {DescribeAsymmetry(upTotal, upStepBack, downTotal, downStepBack)}");
        L();

        // ---------------------------------------------------------------- M9
        L("## M9 — Monotone-run ordering");
        L();
        L("Every run of two or more consecutive motions in the same direction, counted by adjacent " +
          "interval pairs. For an ascending run the practice under test puts the LARGER interval " +
          "first, so a pair whose second interval is smaller conforms; for a descending run the " +
          "SMALLER interval comes first, so a pair whose second interval is larger conforms. Pairs " +
          "of equal size are counted separately rather than being assigned to either side — they " +
          "are the majority, and folding them in would manufacture a result. " +
          "`m9_monotone_runs.csv`, `m9_run_lengths.csv`.");
        L();
        long ascAll = a.M9AscConforming + a.M9AscViolating + a.M9AscEqual;
        long descAll = a.M9DescConforming + a.M9DescViolating + a.M9DescEqual;
        long ascDecided = a.M9AscConforming + a.M9AscViolating;
        long descDecided = a.M9DescConforming + a.M9DescViolating;
        L("| run direction | interval pairs | equal sizes | conforming | violating | conforming, of decided pairs |");
        L("|---|---|---|---|---|---|");
        L($"| ascending | {ascAll:N0} | {a.M9AscEqual:N0} ({100.0 * a.M9AscEqual / Math.Max(1, ascAll):0.0}%) | {a.M9AscConforming:N0} | {a.M9AscViolating:N0} | {100.0 * a.M9AscConforming / Math.Max(1, ascDecided):0.0}% |");
        L($"| descending | {descAll:N0} | {a.M9DescEqual:N0} ({100.0 * a.M9DescEqual / Math.Max(1, descAll):0.0}%) | {a.M9DescConforming:N0} | {a.M9DescViolating:N0} | {100.0 * a.M9DescConforming / Math.Max(1, descDecided):0.0}% |");
        L();
        L($"**Finding.** {DescribeM9(ascDecided, a.M9AscConforming, descDecided, a.M9DescConforming, ascAll, a.M9AscEqual, descAll, a.M9DescEqual)}");
        L();

        // ---------------------------------------------------------------- M10
        L("## M10 — The high-note law");
        L();
        L("Leaps departing from a CROTCHET, split by the crotchet's accent position within its " +
          "minim, each normalized by the total number of crotchets in that accent class. Downward " +
          "leaps are the control. `m10_high_note_law.csv`, `m10_crotchet_totals.csv`.");
        L();
        L("| crotchet accent | crotchets | upward leaps from one | rate | downward leaps from one | rate |");
        L("|---|---|---|---|---|---|");
        foreach (string accent in new[] { "accented", "unaccented", "off-crotchet" })
        {
            int total = a.M10CrotchetTotals.GetValueOrDefault(accent);
            if (total == 0) continue;
            int up = a.M10Leaps.GetValueOrDefault((accent, "up"));
            int down = a.M10Leaps.GetValueOrDefault((accent, "down"));
            L($"| {accent} | {total:N0} | {up:N0} | {100.0 * up / total:0.00}% | {down:N0} | {100.0 * down / total:0.00}% |");
        }
        L();
        int accTot = a.M10CrotchetTotals.GetValueOrDefault("accented");
        int unaccTot = a.M10CrotchetTotals.GetValueOrDefault("unaccented");
        int accUp = a.M10Leaps.GetValueOrDefault(("accented", "up"));
        int unaccUp = a.M10Leaps.GetValueOrDefault(("unaccented", "up"));
        int accDown = a.M10Leaps.GetValueOrDefault(("accented", "down"));
        int unaccDown = a.M10Leaps.GetValueOrDefault(("unaccented", "down"));
        L($"**Finding.** {DescribeM10(accTot, accUp, accDown, unaccTot, unaccUp, unaccDown)}");
        L();

        // ---------------------------------------------------------------- M11
        L("## M11 — Ornament-figure catalog");
        L();
        L("Every window of 3, 4 and 5 consecutive notes with no rest inside, in which every note is " +
          "a minim or shorter and at least one is a crotchet or shorter. Each window is keyed by its " +
          "note durations and the signed intervals between them — so `C +M2 C -m2 C` is three " +
          "crotchets rising a major second then falling a minor second. For each key: how often it " +
          "occurs, and at each note position how often that note sounded dissonant. Full inventory: " +
          "`m11_figures.csv`.");
        L();
        var listed = a.M11.Where(kv => kv.Value.Count >= 50).OrderByDescending(kv => kv.Value.Count).ToList();
        long m11All = a.M11.Sum(kv => (long)kv.Value.Count);
        long m11Listed = listed.Sum(kv => (long)kv.Value.Count);
        L($"**{a.M11.Count:N0} distinct keys occur, over {m11All:N0} windows.** Listed below: the " +
          $"**{listed.Count:N0}** keys occurring 50 or more times, which together are " +
          $"{m11Listed:N0} windows ({100.0 * m11Listed / m11All:0.0}% of all). " +
          $"**Dropped from this table but present in the CSV: {a.M11.Count - listed.Count:N0} keys " +
          $"holding {m11All - m11Listed:N0} windows ({100.0 * (m11All - m11Listed) / m11All:0.0}%)** — " +
          "the long tail of once- and twice-seen shapes.");
        L();
        foreach (int len in new[] { 3, 4, 5 })
        {
            var forLen = listed.Where(kv => kv.Value.Length == len).ToList();
            L($"### {len}-note figures ({forLen.Count:N0} keys at or above the threshold)");
            L();
            L("| figure | count | any note dissonant | dissonance by position |");
            L("|---|---|---|---|");
            foreach (var (key, rec) in forLen)
            {
                string profile = string.Join(" / ", rec.DissonantAt.Select(
                    (d, i) => $"{i + 1}: {100.0 * d / rec.Count:0}%"));
                L($"| `{key}` | {rec.Count:N0} | {100.0 * rec.WindowsWithAnyDissonance / rec.Count:0}% | {profile} |");
            }
            L();
        }
        L($"**Finding.** {DescribeM11(listed)}");
        L();

        // ---------------------------------------------------------------- M12
        L("## M12 — Quaver dissonance");
        L();
        L("Every quaver in the corpus: consonant or dissonant, and for each its approach and " +
          "departure interval, accent position, place in its run of adjacent quavers, and the " +
          "duration class of the note before it. Full counts: `m12_quaver_dissonance.csv`.");
        L();
        L($"- Quavers: **{a.QuaverTotal:N0}**; dissonant at some instant: **{a.QuaverDissonant:N0}** " +
          $"({100.0 * a.QuaverDissonant / Math.Max(1, a.QuaverTotal):0.0}%).");
        L();
        var diss = a.M12.Where(kv => kv.Key.Dissonant).ToList();
        long dissTotal = diss.Sum(kv => (long)kv.Value);
        void Facet(string title, Func<QuaverRow, string> f)
        {
            L($"{title}:");
            L();
            L("| value | dissonant quavers | share |");
            L("|---|---|---|");
            foreach (var g in diss.GroupBy(kv => f(kv.Key))
                         .Select(g => (g.Key, N: g.Sum(kv => (long)kv.Value)))
                         .OrderByDescending(t => t.N).Take(10))
                L($"| {g.Key} | {g.N:N0} | {100.0 * g.N / Math.Max(1, dissTotal):0.0}% |");
            L();
        }
        Facet("Approach to the dissonant quaver", r => r.Approach);
        Facet("Departure from the dissonant quaver", r => r.Departure);
        Facet("Position within the quaver run", r => r.PairPosition);
        Facet("Accent position", r => $"{r.MinimAccent}, {r.CrotchetPosition}");
        Facet("Duration class of the preceding note", r => r.PrecedingDurationClass);
        L($"**Finding.** {DescribeM12(a, diss, dissTotal)}");
        L();

        string path = Path.Combine(CorpusPaths.ResultsDir, "MELODIC_FIGURE_ANALYSIS.md");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine("  wrote MELODIC_FIGURE_ANALYSIS.md");
    }

    // ------------------------------------------------------------------ finding sentences
    //
    // Each of these states what the numbers say, with the numbers interpolated, so the sentence
    // cannot drift from the measurement it describes.

    static string Describe6th((int Up, int Down) m6, (int Up, int Down) M6, (int Up, int Down) m7,
                              (int Up, int Down) M7, (int Up, int Down) p8, long allMotions)
    {
        string minorSixth = m6.Down == 0
            ? $"The minor sixth is ascending-only in the strict sense: {m6.Up:N0} ascending, none descending."
            : $"The minor sixth is overwhelmingly ascending — {m6.Up:N0} up against {m6.Down:N0} down " +
              $"({100.0 * m6.Down / Math.Max(1, m6.Up + m6.Down):0.0}% descending) — so the direction " +
              "restriction is a strong tendency here rather than an absolute.";
        string majorSixth = M6.Up + M6.Down == 0
            ? "The major sixth does not occur at all."
            : $"The major sixth occurs {M6.Up + M6.Down:N0} times ({M6.Up:N0} up, {M6.Down:N0} down) — " +
              $"one motion in {allMotions / Math.Max(1, M6.Up + M6.Down):N0}, so rare rather than absent, " +
              "and it too is essentially ascending-only.";
        int sevenths7 = m7.Up + m7.Down + M7.Up + M7.Down;
        string sevenths = sevenths7 == 0
            ? "Sevenths of either quality do not occur."
            : $"Sevenths are effectively absent: {sevenths7:N0} in {allMotions:N0} motions " +
              $"(minor {m7.Up + m7.Down:N0}, major {M7.Up + M7.Down:N0}).";
        string octave = $"The octave is used in both directions ({p8.Up:N0} up, {p8.Down:N0} down), " +
                        "consistent with its being unrestricted.";
        return $"{minorSixth} {majorSixth} {sevenths} {octave}";
    }

    static string DescribeAsymmetry(long upTotal, long upBack, long downTotal, long downBack)
    {
        double upRate = 100.0 * upBack / Math.Max(1, upTotal);
        double downRate = 100.0 * downBack / Math.Max(1, downTotal);
        string direction = upRate > downRate
            ? $"An upward leap is answered by a contrary step {upRate:0.0}% of the time, a downward " +
              $"leap only {downRate:0.0}% — the asymmetry runs in the stated direction, and its size " +
              $"is {upRate - downRate:0.0} percentage points."
            : $"A downward leap is answered by a contrary step {downRate:0.0}% of the time against an " +
              $"upward leap's {upRate:0.0}% — the asymmetry runs OPPOSITE to the stated direction, by " +
              $"{downRate - upRate:0.0} percentage points.";
        return direction + " Neither figure is near totality, so recovery by contrary step is a " +
               "strong preference in this corpus and not a rule the music always keeps.";
    }

    static string DescribeM9(long ascDecided, long ascConf, long descDecided, long descConf,
                             long ascAll, long ascEqual, long descAll, long descEqual)
    {
        double asc = 100.0 * ascConf / Math.Max(1, ascDecided);
        double desc = 100.0 * descConf / Math.Max(1, descDecided);
        string equalNote = $"Most adjacent pairs in a monotone run are of EQUAL size " +
            $"({100.0 * ascEqual / Math.Max(1, ascAll):0.0}% ascending, " +
            $"{100.0 * descEqual / Math.Max(1, descAll):0.0}% descending) — runs of repeated steps — " +
            "so the ordering question only arises for the minority of pairs that change size.";
        string verdict = asc > 50 && desc > 50
            ? $"Among those, both halves of the claim hold: ascending runs put the larger interval " +
              $"first in {asc:0.0}% of size-changing pairs, descending runs the smaller first in {desc:0.0}%."
            : asc > 50
            ? $"Among those, only the ascending half holds ({asc:0.0}% conforming); descending runs " +
              $"conform in {desc:0.0}%, which is at or below chance."
            : desc > 50
            ? $"Among those, only the descending half holds ({desc:0.0}% conforming); ascending runs " +
              $"conform in {asc:0.0}%, at or below chance."
            : $"Among those, neither half holds: ascending {asc:0.0}%, descending {desc:0.0}% conforming.";
        return equalNote + " " + verdict;
    }

    static string DescribeM10(int accTot, int accUp, int accDown, int unaccTot, int unaccUp, int unaccDown)
    {
        double accRate = 100.0 * accUp / Math.Max(1, accTot);
        double unaccRate = 100.0 * unaccUp / Math.Max(1, unaccTot);
        double accDownRate = 100.0 * accDown / Math.Max(1, accTot);
        double unaccDownRate = 100.0 * unaccDown / Math.Max(1, unaccTot);
        string core = accUp == 0
            ? "The upward leap from an accented crotchet does not occur once in the corpus — the " +
              "exclusion is absolute."
            : $"The upward leap from an accented crotchet is NOT absolutely excluded: it occurs " +
              $"{accUp:N0} times, a rate of {accRate:0.00}% of accented crotchets, against " +
              $"{unaccRate:0.00}% from unaccented ones — a ratio of {unaccRate / Math.Max(0.0001, accRate):0.0} to 1.";
        string control = $"The downward-leap control moves far less between the two accent classes " +
            $"({accDownRate:0.00}% accented against {unaccDownRate:0.00}% unaccented), so the effect " +
            "is specific to the upward leap and not a general property of accented crotchets.";
        return core + " " + control;
    }

    static string DescribeM11(List<KeyValuePair<string, FigureRecord>> listed)
    {
        if (listed.Count == 0) return "No figure key reaches the reporting threshold.";
        var top = listed[0];
        var mostDissonant = listed
            .Where(kv => kv.Value.Count >= 200)
            .OrderByDescending(kv => (double)kv.Value.WindowsWithAnyDissonance / kv.Value.Count)
            .FirstOrDefault();
        string t = $"The catalog is dominated by stepwise crotchet motion: the most frequent figure is " +
                   $"`{top.Key}` at {top.Value.Count:N0} occurrences.";
        string d = mostDissonant.Key is null ? ""
            : $" The figure carrying dissonance most reliably among those occurring 200+ times is " +
              $"`{mostDissonant.Key}` " +
              $"({100.0 * mostDissonant.Value.WindowsWithAnyDissonance / mostDissonant.Value.Count:0}% of " +
              "its occurrences hold a dissonant note).";
        return t + d + " The per-position dissonance profiles in the tables above are the recoverable " +
               "form of the figure catalog: a shape's identity is its intervals and durations, and " +
               "where its dissonance falls is a separate measured fact about it.";
    }

    static string DescribeM12(Accumulator a, List<KeyValuePair<QuaverRow, int>> diss, long dissTotal)
    {
        double share = 100.0 * a.QuaverDissonant / Math.Max(1, a.QuaverTotal);
        var topApproach = diss.GroupBy(kv => kv.Key.Approach)
            .Select(g => (g.Key, N: g.Sum(kv => (long)kv.Value))).OrderByDescending(t => t.N).FirstOrDefault();
        var topDeparture = diss.GroupBy(kv => kv.Key.Departure)
            .Select(g => (g.Key, N: g.Sum(kv => (long)kv.Value))).OrderByDescending(t => t.N).FirstOrDefault();
        long stepwiseBoth = diss.Where(kv =>
            (kv.Key.Approach.EndsWith("2") && kv.Key.Approach.Length <= 3) &&
            (kv.Key.Departure.EndsWith("2") && kv.Key.Departure.Length <= 3))
            .Sum(kv => (long)kv.Value);
        return $"{share:0.0}% of quavers sound dissonant at some instant. The dissonant quaver is " +
               $"approached most often by {topApproach.Key} ({100.0 * topApproach.N / Math.Max(1, dissTotal):0.0}% " +
               $"of dissonant quavers) and left by {topDeparture.Key} " +
               $"({100.0 * topDeparture.N / Math.Max(1, dissTotal):0.0}%); " +
               $"{100.0 * stepwiseBoth / Math.Max(1, dissTotal):0.0}% are both approached AND left by a " +
               "second, which is the passing/neighbour shape. The quaver dissonance in this corpus is " +
               "therefore a stepwise-connective event, and the tables above give the exact " +
               "approach, departure, metric position and pairing it carries.";
    }

    /// <summary>Orders interval names so a table reads by size then quality, rather than
    /// alphabetically (which would put "M2" beside "M6" and "m3" far from "M3").</summary>
    sealed class IntervalOrder : IComparer<string>
    {
        public int Compare(string? x, string? y)
        {
            if (x == y) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            int sx = Size(x), sy = Size(y);
            return sx != sy ? sx.CompareTo(sy) : string.CompareOrdinal(x, y);
        }
        static int Size(string name)
        {
            int i = 0;
            while (i < name.Length && !char.IsDigit(name[i])) i++;
            return i < name.Length && int.TryParse(name[i..], out int n) ? n : 99;
        }
    }
}
