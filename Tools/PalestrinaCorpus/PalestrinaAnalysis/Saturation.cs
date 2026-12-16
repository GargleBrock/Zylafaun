namespace PalestrinaAnalysis;

/// <summary>Body saturation: the share of tones lying inside completed figure statements,
/// measured as recurring-shape coverage. Commissioned 2026-08-08 for the counterpoint
/// thread's C32 figure-vocabulary plan (its §7d, option 2): that plan's Phase B gate
/// measures this same share over generated output, and these numbers are the corpus
/// reference band in the same dimension.
///
/// A candidate figure is a window of n contiguous tones (n = 3..6; the 2-tone level was
/// measured during setup, found near-saturated, and dropped on his order 2026-08-08)
/// inside one phrase.
/// Its identity is (contour, rhythm). The contour is the sequence of SIGNED GENERIC
/// interval classes of its n-1 melodic intervals (unison; second = 1-2 semitones;
/// third = 3-4; fourth = 5; tritone = 6; fifth = 7; sixth = 8-9; seventh = 10-11;
/// octave = 12) — the working proxy for the engine's degree-offset transposition, which
/// preserves an interval's generic class while moving its semitone size. The rhythm is
/// the duration sequence; statements in exact 2:1 proportion are admitted as the same
/// figure (C32 §7b), and 2:1 links close transitively, so 1x and 4x forms joined through
/// a 2x form fall in one family. Windows whose intervals are all unisons are excluded:
/// a contourless repetition is recitation, not a figure.
///
/// A window is a COMPLETED STATEMENT when its figure recurs inside the same movement —
/// in a different voice, or in the same voice on a span of notes disjoint from it. The
/// disjointness requirement keeps a uniform run (an even scale ascent) from certifying
/// itself through its own shifted sub-windows, while genuine sequence restatement, which
/// abuts rather than overlaps, still counts.
///
/// The BODY of a phrase is its tones minus the first EntryHeadTones (the entry zone the
/// engine's imitation planner pins) and the last CadenceTailTones (the cadential
/// arrival). The engine's statement pricing acts on the body, so the body share is the
/// primary reference number.
///
/// Two modes per n: "exact" = contour plus rhythm (the C32 statement identity), and
/// "contour" = contour alone, which bounds how much the corpus's rhythm variation
/// (rhythm preserved in only 67.3% of paired entries) widens coverage past what exact
/// identity can see.</summary>
public static class SaturationAnalyzer
{
    public const int MinN = 3, MaxN = 6;
    // [DESIGNER] zone widths, flagged for his tuning in the runbook.
    public const int EntryHeadTones = 4;    // = the imitation subject's default tone count
    public const int CadenceTailTones = 2;  // the suspension-resolution pair
    public const int TopFamilies = 5;       // the closed-stock concentration measure

    public sealed class SaturationRow
    {
        public required string File;
        public int N;
        public required string Mode;        // "exact" | "contour"
        public int AllTones, AllCovered, BodyTones, BodyCovered, TopBodyCovered;
        public int CertifiedFamilies, CertifiedOccurrences;
    }

    public sealed class SaturationFigure
    {
        public required string File;
        public int N;
        public required string Contour;
        public required string RhythmQ;     // the family's fastest form, quarters
        public int Occurrences, Certified, Voices, FirstMeasure, CoveredTones;
    }

    sealed record Win(int VoiceIdx, int Start, long OnTick, string Contour, string RhythmKey, long[] Durs);

    static string ClassOf(int iv)
    {
        int a = Math.Abs(iv);
        string cls = a switch
        {
            0 => "1",
            1 or 2 => "2",
            3 or 4 => "3",
            5 => "4",
            6 => "t",
            7 => "5",
            8 or 9 => "6",
            10 or 11 => "7",
            12 => "8",
            _ => "x" + a,
        };
        return iv > 0 ? "+" + cls : iv < 0 ? "-" + cls : cls;
    }

    public static (List<SaturationRow> Rows, List<SaturationFigure> Figures) Analyze(Movement mov)
    {
        var rows = new List<SaturationRow>();
        var figures = new List<SaturationFigure>();

        var bodyMask = new bool[mov.Voices.Count][];
        int allTones = 0, bodyTones = 0;
        for (int vi = 0; vi < mov.Voices.Count; vi++)
        {
            var v = mov.Voices[vi];
            bodyMask[vi] = new bool[v.Notes.Count];
            allTones += v.Notes.Count;
            foreach (var ph in v.Phrases)
                for (int i = ph.StartIndex + EntryHeadTones; i <= ph.EndIndex - CadenceTailTones; i++)
                {
                    bodyMask[vi][i] = true;
                    bodyTones++;
                }
        }

        for (int n = MinN; n <= MaxN; n++)
        {
            var wins = new List<Win>();
            for (int vi = 0; vi < mov.Voices.Count; vi++)
            {
                var v = mov.Voices[vi];
                foreach (var ph in v.Phrases)
                    for (int s = ph.StartIndex; s + n - 1 <= ph.EndIndex; s++)
                    {
                        bool hasContour = false;
                        var toks = new string[n - 1];
                        for (int k = 1; k < n; k++)
                        {
                            int iv = v.Notes[s + k].Pitch - v.Notes[s + k - 1].Pitch;
                            if (iv != 0) hasContour = true;
                            toks[k - 1] = ClassOf(iv);
                        }
                        if (!hasContour) continue;
                        var durs = new long[n];
                        for (int k = 0; k < n; k++) durs[k] = v.Notes[s + k].Dur;
                        wins.Add(new Win(vi, s, v.Notes[s].OnTick, string.Join(" ", toks), string.Join(" ", durs), durs));
                    }
            }

            var buckets = wins.GroupBy(w => w.Contour).OrderBy(g => g.Key, StringComparer.Ordinal)
                              .Select(g => g.OrderBy(w => w.VoiceIdx).ThenBy(w => w.Start).ToList())
                              .ToList();

            // ---- contour-only mode: the bucket is the family
            var covC = mov.Voices.Select(v => new bool[v.Notes.Count]).ToArray();
            int famC = 0, occC = 0;
            foreach (var members in buckets)
            {
                int certified = CertifyAndCover(members, n, covC, coveredPositions: null);
                if (certified > 0) famC++;
                occC += certified;
            }
            rows.Add(BuildRow(mov.RelPath, n, "contour", allTones, bodyTones, covC, bodyMask, famC, occC, 0));

            // ---- exact mode: split each bucket by rhythm, union 2:1 forms
            var covE = mov.Voices.Select(v => new bool[v.Notes.Count]).ToArray();
            int famE = 0, occE = 0;
            var famStats = new List<(int Certified, int CoveredBody, string Contour, string Rhythm, List<(int Vi, int Idx)> BodyPos)>();
            foreach (var bucket in buckets)
            {
                var groups = bucket.GroupBy(w => w.RhythmKey).OrderBy(g => g.Key, StringComparer.Ordinal)
                                   .Select(g => g.ToList()).ToList();
                var keyIndex = new Dictionary<string, int>();
                for (int gi = 0; gi < groups.Count; gi++) keyIndex[groups[gi][0].RhythmKey] = gi;

                var parent = Enumerable.Range(0, groups.Count).ToArray();
                int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
                void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b); }
                for (int gi = 0; gi < groups.Count; gi++)
                {
                    string doubled = string.Join(" ", groups[gi][0].Durs.Select(d => d * 2));
                    if (keyIndex.TryGetValue(doubled, out int hj)) Union(gi, hj);
                }

                foreach (var comp in Enumerable.Range(0, groups.Count).GroupBy(Find).OrderBy(g => g.Key))
                {
                    var members = comp.SelectMany(gi => groups[gi])
                                      .OrderBy(w => w.VoiceIdx).ThenBy(w => w.Start).ToList();
                    var positions = new List<(int Vi, int Idx)>();
                    int certified = CertifyAndCover(members, n, covE, positions);
                    if (certified == 0) continue;
                    famE++;
                    occE += certified;

                    var bodyPos = positions.Where(p => bodyMask[p.Vi][p.Idx]).ToList();
                    var fastest = comp.Select(gi => groups[gi][0].Durs).OrderBy(d => d.Sum()).First();
                    string rhythmQ = string.Join(" ", fastest.Select(d => (d / 192.0).ToString("0.##")));
                    famStats.Add((certified, bodyPos.Count, members[0].Contour, rhythmQ, bodyPos));

                    if (n >= 3)
                        figures.Add(new SaturationFigure
                        {
                            File = mov.RelPath, N = n,
                            Contour = members[0].Contour, RhythmQ = rhythmQ,
                            Occurrences = members.Count, Certified = certified,
                            Voices = members.Select(w => w.VoiceIdx).Distinct().Count(),
                            FirstMeasure = mov.Locate(members.Min(w => w.OnTick)).Measure,
                            CoveredTones = positions.Count,
                        });
                }
            }

            var topBody = new HashSet<(int, int)>();
            foreach (var f in famStats.OrderByDescending(f => f.Certified).ThenByDescending(f => f.CoveredBody)
                                      .ThenBy(f => f.Contour, StringComparer.Ordinal).ThenBy(f => f.Rhythm, StringComparer.Ordinal)
                                      .Take(TopFamilies))
                foreach (var p in f.BodyPos) topBody.Add(p);
            rows.Add(BuildRow(mov.RelPath, n, "exact", allTones, bodyTones, covE, bodyMask, famE, occE, topBody.Count));
        }
        return (rows, figures);
    }

    /// <summary>Marks the tones of every certified member in cov, records their positions,
    /// and returns the number of certified members. Members must share one figure.</summary>
    static int CertifyAndCover(List<Win> members, int n, bool[][] cov, List<(int Vi, int Idx)>? coveredPositions)
    {
        int certified = 0;
        bool multiVoice = members.Select(w => w.VoiceIdx).Distinct().Skip(1).Any();
        int minStart = members[0].Start, maxStart = members[0].Start;
        if (!multiVoice)
            foreach (var w in members)
            {
                if (w.Start < minStart) minStart = w.Start;
                if (w.Start > maxStart) maxStart = w.Start;
            }
        var own = coveredPositions != null ? new HashSet<(int, int)>() : null;
        foreach (var w in members)
        {
            bool ok = multiVoice || minStart <= w.Start - n || maxStart >= w.Start + n;
            if (!ok) continue;
            certified++;
            for (int k = 0; k < n; k++)
            {
                cov[w.VoiceIdx][w.Start + k] = true;
                own?.Add((w.VoiceIdx, w.Start + k));
            }
        }
        if (own != null) coveredPositions!.AddRange(own);
        return certified;
    }

    static SaturationRow BuildRow(string file, int n, string mode, int allTones, int bodyTones,
        bool[][] cov, bool[][] bodyMask, int families, int occurrences, int topBodyCovered)
    {
        int allCov = 0, bodyCov = 0;
        for (int vi = 0; vi < cov.Length; vi++)
            for (int i = 0; i < cov[vi].Length; i++)
                if (cov[vi][i])
                {
                    allCov++;
                    if (bodyMask[vi][i]) bodyCov++;
                }
        return new SaturationRow
        {
            File = file, N = n, Mode = mode,
            AllTones = allTones, AllCovered = allCov,
            BodyTones = bodyTones, BodyCovered = bodyCov, TopBodyCovered = topBodyCovered,
            CertifiedFamilies = families, CertifiedOccurrences = occurrences,
        };
    }
}
