using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PalestrinaAnalysis;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// The more-voices thread's measuring program (2026-12-27): pieces of four, five and six voices
/// composed as the app composes them, counted by the same reading as Palestrina's movements of
/// as many voices. Runs only when MORE_VOICES_OUT names the report file.
/// <para>MORE_VOICES_CORPUS a folder: Palestrina's movements are read (nothing is composed).</para>
/// <para>MORE_VOICES_CONFIGS "2/1;3/1;4/1": voices above and below the voice composed in the
/// melody's place; a leading "m" ("m3/1") = the agent applied over a melody standing in the score.
/// MORE_VOICES_STYLES "Palestrina;Lassus;Gesualdo". MORE_VOICES_SEEDS "1-2". MORE_VOICES_SECONDS,
/// MORE_VOICES_THREADS. MORE_VOICES_NOTES a folder: every piece's notes, one file a piece, so two
/// builds can be compared note for note. MORE_VOICES_SCORES a folder: every piece as a
/// composition file with its tree. MORE_VOICES_MODES "Dorian;HypoIonian": only these modes.</para>
/// <para>Composing has a time limit, so it is run on a build made with -p:Optimize=true
/// (obj\measure.sh); on an ordinary build most four-voice pieces run out of time.</para>
/// </summary>
public class MoreVoicesProbe
{
    private static string Env(string n, string d = "") => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : d;
    private static string F(double x, string f = "0.0") => x.ToString(f, CultureInfo.InvariantCulture);
    private readonly record struct N(double On, double Off, int P);

    private sealed class Tally
    {
        public int Pieces;
        public double Quarters, All, AllTriad, Pairs, Unison, AdjPairs, AdjUnison, Cross, Moves, Parallels;
        public double[] Sounding = new double[12];
        public double[] PlaceSounds = new double[12];
        public double[] PlaceMiddle = new double[12];
        public double[] PairUnison = new double[12], PairTime = new double[12], PairNear = new double[12], PairApart = new double[12];
        public List<int> Spans = new();
        public int Low = 127, High;
    }

    private static void Read(Tally t, List<List<N>> voices)
    {
        int n = voices.Count;
        if (n == 0) return;
        lock (t)
        {
            t.Pieces++;
            foreach (var v in voices)
            {
                int lo = v.Min(x => x.P), hi = v.Max(x => x.P);
                t.Low = Math.Min(t.Low, lo); t.High = Math.Max(t.High, hi); t.Spans.Add(hi - lo);
            }
            double Middle(List<N> v) => v.Select(x => x.P).OrderBy(p => p).ElementAt(v.Count / 2);
            var ord = voices.OrderByDescending(Middle).ToList();
            for (int i = 0; i < n; i++)
            {
                t.PlaceMiddle[i] += Middle(ord[i]);
                if (i + 1 >= n) continue;
                double apart = Middle(ord[i]) - Middle(ord[i + 1]);
                t.PairApart[i] += apart;
                if (apart <= 2) t.PairNear[i]++;
            }
            double end = ord.Max(v => v.Max(x => x.Off));
            var at = new int[n]; var prev = new int[n]; var idx = new int[n];
            Array.Fill(prev, -1);
            for (double q = 0; q < end; q += 1)
            {
                for (int i = 0; i < n; i++)
                {
                    while (idx[i] < ord[i].Count && ord[i][idx[i]].Off <= q + 0.001) idx[i]++;
                    at[i] = idx[i] < ord[i].Count && ord[i][idx[i]].On <= q + 0.001 ? ord[i][idx[i]].P : -1;
                    if (at[i] >= 0) t.PlaceSounds[i]++;
                }
                int s = at.Count(p => p >= 0);
                t.Quarters++; t.Sounding[Math.Min(s, 11)]++;
                if (s == n)
                {
                    t.All++;
                    var pcs = at.Select(p => p % 12).Distinct().ToArray();
                    if (pcs.Length == 3 && pcs.Any(r => pcs.Contains((r + 7) % 12) && (pcs.Contains((r + 3) % 12) || pcs.Contains((r + 4) % 12)))) t.AllTriad++;
                }
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                    {
                        if (at[a] < 0 || at[b] < 0) continue;
                        t.Pairs++;
                        if (at[a] == at[b]) t.Unison++;
                        if (b == a + 1)
                        {
                            t.AdjPairs++; t.PairTime[a]++;
                            if (at[a] == at[b]) { t.AdjUnison++; t.PairUnison[a]++; }
                            if (at[a] < at[b]) t.Cross++;
                        }
                        if (prev[a] < 0 || prev[b] < 0 || prev[a] == at[a] || prev[b] == at[b]) continue;
                        t.Moves++;
                        int before = Math.Abs(prev[a] - prev[b]) % 12, now = Math.Abs(at[a] - at[b]) % 12;
                        if (before == now && now is 0 or 7 && Math.Sign(at[a] - prev[a]) == Math.Sign(at[b] - prev[b]) && before == now) t.Parallels++;
                    }
                Array.Copy(at, prev, n);
            }
        }
    }

    private static IEnumerable<string> Lines(string label, Tally t, int n)
    {
        string P(double a, double b) => b <= 0 ? "-" : F(100 * a / b);
        if (t.Pieces == 0) { yield return label + " | none"; yield break; }
        t.Spans.Sort();
        yield return $"{label} | pieces {t.Pieces} | sounding at once "
            + string.Join(", ", Enumerable.Range(0, n + 1).Reverse().Select(k => $"{k}: {P(t.Sounding[k], t.Quarters)}"))
            + $" | complete triad while all sound {P(t.AllTriad, t.All)}% | neighbours on one pitch {P(t.AdjUnison, t.AdjPairs)}% | any two on one pitch {P(t.Unison, t.Pairs)}%"
            + $" | neighbours crossed {P(t.Cross, t.AdjPairs)}% | parallels per 1000 moves {(t.Moves <= 0 ? "-" : F(1000 * t.Parallels / t.Moves, "0.00"))}"
            + $" | lowest {t.Low} highest {t.High} | median span {t.Spans[t.Spans.Count / 2]}";
        yield return "    from the top, each place's middle pitch and share of the time it sounds: "
            + string.Join(", ", Enumerable.Range(0, n).Select(i => $"{F(t.PlaceMiddle[i] / t.Pieces)} {P(t.PlaceSounds[i], t.Quarters)}%"));
        yield return "    neighbouring places, middles apart / within a whole tone / on one pitch: "
            + string.Join(", ", Enumerable.Range(0, n - 1).Select(i => $"{i + 1}-{i + 2}: {F(t.PairApart[i] / t.Pieces)} / {P(t.PairNear[i], t.Pieces)}% / {P(t.PairUnison[i], t.PairTime[i])}%"));
    }

    // (length in quarter notes, MIDI pitch; 0 = a rest). Seventeen measures in D Dorian.
    private static readonly (int Length, int Pitch)[] Tune =
    {
        (1, 62), (1, 60), (2, 62), (2, 65), (1, 67), (1, 65), (2, 67), (2, 69), (1, 72), (1, 71), (2, 72), (2, 69), (2, 67),
        (1, 65), (1, 64), (2, 65), (2, 67), (1, 69), (1, 67), (4, 69), (2, 0), (2, 69), (1, 72), (1, 71), (2, 72), (2, 69), (1, 71), (1, 69),
        (2, 71), (2, 67), (1, 69), (1, 67), (2, 69), (2, 65), (2, 64), (2, 65), (1, 64), (1, 62), (4, 64), (4, 62),
    };

    private readonly record struct Config(bool OnAMelody, int Above, int Below)
    {
        public int Voices => Above + Below + 1;
        public override string ToString() => (OnAMelody ? "m" : "") + Above + "-" + Below;
    }

    private static CounterpointStyleAgentDefinition AgentFor(string style, Config c)
    {
        var agent = CounterpointAgentLibrary.Instance.All.First(a => a.Name == Env("MORE_VOICES_AGENT", "Friday the 13th, #1"));
        agent = agent with
        {
            TextureSection = agent.TextureSection.Select(t => t with { FreeVoicesAbove = c.Above, FreeVoicesBelow = c.Below }).ToList(),
            PlanSettings = (agent.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault) with
            {
                SoggettoSource = SoggettoSourceApproach.ChantParaphrase,
                WritingTechnique = WritingTechnique.ByLengthPitchTogether,
            },
        };
        return agent.StyleLabel == style ? agent
            : agent with { StyleLabel = style, UsesStylePresets = true, DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId };
    }

    private static (List<(string Voice, IReadOnlyList<VoiceEvent> Events)>? Voices, string Message) Compose(Config c, string style, int modeAt, bool plagal, long seed, SearchTimeGovernor governor, string? scoreFile = null)
    {
        var agent = AgentFor(style, c);
        if (!c.OnAMelody)
        {
            var modes = new[] { PolyphonyMode.Dorian, PolyphonyMode.Phrygian, PolyphonyMode.Lydian, PolyphonyMode.Mixolydian, PolyphonyMode.Aeolian, PolyphonyMode.Ionian };
            int[] degree = { 1, 2, 3, 4, 5, 0 };
            var r = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(agent, seed,
                Mode: new PolyphonyModeSignature(degree[modeAt], 0, modes[modeAt], plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic),
                Commissioner: new GregorianCantusFirmusCommissioner(), TimeGovernor: governor, CaptureAnnotations: false, AskAboutLastChord: false));
            if (!r.Success || r.Piece is not { } piece) return (null, r.Message.Split('\n')[0]);
            if (scoreFile is not null) CompositionFileService.Save(PieceAssembler.Assemble(piece, Path.GetFileNameWithoutExtension(scoreFile)).Composition, scoreFile);
            var voices = piece.Voices.Select(v => (v.Name, v.Events)).ToList();
            if (piece.CantusFirmus.Count > 0) voices.Add(("Cantus", piece.CantusFirmus));
            return (voices, "");
        }
        long crotchet = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4), at = 0;
        var melody = new List<VoiceEvent>();
        foreach (var (length, pitch) in Tune) { if (pitch > 0) melody.Add(new VoiceEvent(at * crotchet, length * crotchet, pitch)); at += length; }
        int bars = (int)(at / 4);
        var score = SpanTechniqueTrial.ScoreWith(bars, "Dorian", 62, 1, melody, null, "Melody", emptyAbove: c.Above, emptyBelow: c.Below);
        var span = new ChrononSpan(0, (ulong)bars * ChrononTime.CHRONONS_PER_WHOLE_NOTE);
        var generated = CounterpointAgentApplication.GeneratedVoicesOf(agent);
        var offers = CounterpointAgentApplication.StavesOf(score, span);
        var staves = CounterpointAgentApplication.DefaultStaves(generated, offers);
        var outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: offers.Single(o => o.HoldsNotesInSpan).Channel,
            timeGovernor: governor, captureAnnotations: false,
            voiceStaves: generated.Select((v, i) => new CounterpointAgentApplication.VoiceStaff(v, staves[i]!.Value)).ToList());
        if (!outcome.Success) return (null, outcome.Message.Split('\n')[0]);
        if (scoreFile is not null) CompositionFileService.Save(score, scoreFile);
        return (offers.Select(o => (o.Name, (IReadOnlyList<VoiceEvent>)CounterpointAgentApplication.EventsIn(score, o.Channel, span).ToList())).ToList(), "");
    }

    [Fact]
    public void Run()
    {
        string outPath = Env("MORE_VOICES_OUT");
        if (outPath.Length == 0) return;
        var report = new List<string>();
        if (Env("MORE_VOICES_CORPUS").Length > 0)
        {
            var all = CorpusLoader.LoadAll(Env("MORE_VOICES_CORPUS"));
            foreach (int n in new[] { 3, 4, 5, 6 })
            {
                var t = new Tally();
                foreach (var m in all.Where(m => m.Voices.Count(v => v.Notes.Count > 0) == n))
                    Read(t, m.Voices.Where(v => v.Notes.Count > 0).Select(v => v.Notes.Select(x => new N(x.OnTick / 192.0, x.OffTick / 192.0, x.Pitch)).OrderBy(x => x.On).ToList()).ToList());
                report.AddRange(Lines($"Palestrina, {n} voices", t, n));
                // The movements as text for the measuring programs beside the scores: voice|start|length|pitch,
                // in quarter notes, one folder a mode, as PieceMeasure and TechMeasure read them.
                if (Env("MORE_VOICES_NOTES") is { Length: > 0 } to)
                {
                    int number = 0;
                    foreach (var m in all.Where(m => m.Voices.Count(v => v.Notes.Count > 0) == n))
                    {
                        string folder = Path.Combine(to, "palestrina " + n, m.Mode is { Length: > 0 } mode ? mode : "none");
                        Directory.CreateDirectory(folder);
                        File.WriteAllLines(Path.Combine(folder, $"seed {++number}.txt"), m.Voices.Where(v => v.Notes.Count > 0).SelectMany((v, i) =>
                            v.Notes.Select(x => string.Create(CultureInfo.InvariantCulture, $"v{i + 1}|{x.OnTick / 192.0}|{(x.OffTick - x.OnTick) / 192.0}|{x.Pitch}"))));
                    }
                }
            }
            File.WriteAllLines(outPath, report);
            return;
        }
        StyleLibrary.Current.LoadFrom(StyleLibrary.DefaultFilePath, mayWrite: false);
        int[] seedRange = Env("MORE_VOICES_SEEDS", "1-2").Split('-').Select(int.Parse).ToArray();
        double seconds = double.Parse(Env("MORE_VOICES_SECONDS", "60"), CultureInfo.InvariantCulture);
        string notesTo = Env("MORE_VOICES_NOTES");
        if (notesTo.Length > 0) Directory.CreateDirectory(notesTo);
        var configs = Env("MORE_VOICES_CONFIGS", "2/1;3/1").Split(';').Select(c => (c, p: c.TrimStart('m').Split('/')))
            .Select(x => new Config(x.c.StartsWith('m'), int.Parse(x.p[0]), int.Parse(x.p[1]))).ToArray();
        string[] styles = Env("MORE_VOICES_STYLES", StyleSettingsPresets.Palestrina).Split(';');
        string[] modeNames = { "Dorian", "Phrygian", "Lydian", "Mixolydian", "Aeolian", "Ionian" };
        double crotchets = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0;
        var tallies = styles.SelectMany(s => configs.Select(c => (s, c))).ToDictionary(k => k, _ => new Tally());
        var results = new ConcurrentBag<(string Style, Config C, string Mode, long Seed, bool Ok, double Seconds, string Message)>();
        var work = (from seed in Enumerable.Range(seedRange[0], seedRange[^1] - seedRange[0] + 1)
                    from c in configs
                    from m in Enumerable.Range(0, c.OnAMelody ? 1 : 6)
                    from plagal in c.OnAMelody ? new[] { false } : new[] { false, true }
                    where Env("MORE_VOICES_MODES").Length == 0 || c.OnAMelody || Env("MORE_VOICES_MODES").Split(';').Contains((plagal ? "Hypo" : "") + modeNames[m])
                    from s in styles
                    select (s, c, m, plagal, seed: (long)seed)).ToList();
        Parallel.ForEach(Partitioner.Create(work, EnumerablePartitionerOptions.NoBuffering),
            new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("MORE_VOICES_THREADS", "28")) }, job =>
        {
            string mode = (job.plagal ? "Hypo" : "") + modeNames[job.m];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool ok = false; string message;
            try
            {
                var (voices, why) = Compose(job.c, job.s, job.m, job.plagal, job.seed,
                    new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                    Env("MORE_VOICES_SCORES") is { Length: > 0 } scores ? Path.Combine(Directory.CreateDirectory(scores).FullName, $"{job.s} {job.c} {mode} {job.seed}.zycomp") : null);
                message = why;
                if (voices is not null)
                {
                    ok = true;
                    if (notesTo.Length > 0)
                    {
                        var sb = new StringBuilder();
                        foreach (var (name, events) in voices)
                        {
                            sb.Append("V|").Append(name).Append('\n');
                            foreach (var e in events) sb.Append(e.StartChronons / crotchets).Append('|').Append(e.LengthChronons / crotchets).Append('|').Append(e.Pitch).Append('\n');
                        }
                        File.WriteAllText(Path.Combine(notesTo, $"{job.s} {job.c} {mode} {job.seed}.txt"), sb.ToString());
                    }
                    var read = voices.Where(v => v.Events.Count > 0).Select(v => v.Events
                        .Select(e => new N(e.StartChronons / crotchets, (e.StartChronons + e.LengthChronons) / crotchets, e.Pitch)).OrderBy(x => x.On).ToList()).ToList();
                    if (read.Count == job.c.Voices) Read(tallies[(job.s, job.c)], read);
                    else message = $"written with {read.Count} voices";
                }
            }
            catch (Exception ex) { message = "THREW " + ex.GetType().Name + ": " + ex.Message.Split('\n')[0] + " " + (ex.StackTrace ?? "").Split('\n')[0].Trim(); }
            results.Add((job.s, job.c, mode, job.seed, ok, clock.Elapsed.TotalSeconds, message));
        });
        foreach (string s in styles)
            foreach (var c in configs)
            {
                var mine = results.Where(r => r.Style == s && r.C == c).ToList();
                var times = mine.Where(r => r.Ok).Select(r => r.Seconds).OrderBy(x => x).ToList();
                report.Add($"{s}, {c.Voices} voices ({c}): written {times.Count} of {mine.Count}; median {(times.Count == 0 ? "-" : F(times[times.Count / 2]))} s, longest {(times.Count == 0 ? "-" : F(times[^1]))} s; not written: "
                    + string.Join(", ", mine.Where(r => !r.Ok).OrderBy(r => r.Mode).ThenBy(r => r.Seed).Select(r => $"{r.Mode} {r.Seed}")));
                report.AddRange(Lines("    " + s, tallies[(s, c)], c.Voices));
                foreach (var g in mine.Where(r => r.Message.Length > 0).GroupBy(r => r.Message.Length > 230 ? r.Message[..230] : r.Message).OrderByDescending(g => g.Count()).Take(5))
                    report.Add($"      {g.Count()} x {g.Key}");
            }
        File.WriteAllLines(outPath, report);
    }

    /// <summary>With MORE_VOICES_LEFTOVERS naming a report file: what a piece in one style leaves
    /// behind on its thread (every [ThreadStatic] field of the program that differs from a fresh
    /// thread's), and whether Gesualdo's piece after it is the same as on a fresh thread.</summary>
    [Fact]
    public void Leftovers()
    {
        string outPath = Env("MORE_VOICES_LEFTOVERS");
        if (outPath.Length == 0) return;
        StyleLibrary.Current.LoadFrom(StyleLibrary.DefaultFilePath, mayWrite: false);
        var c = new Config(false, 2, 1);
        var fields = typeof(Composition).Assembly.GetTypes().Where(t => !t.ContainsGenericParameters)
            .SelectMany(t => t.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
            .Where(f => f.IsDefined(typeof(ThreadStaticAttribute), false)).ToList();
        string Notes(string style, int mode) => string.Join("/", Compose(c, style, mode, false, 1, new SearchTimeGovernor(System.TimeSpan.FromSeconds(240), _ => false)).Voices!
            .Select(v => string.Join(" ", v.Events.Select(e => $"{e.StartChronons}:{e.LengthChronons}:{e.Pitch}"))));
        var report = new ConcurrentBag<string>();
        var alone = new ConcurrentDictionary<int, string>();
        void OnFreshThreads(IEnumerable<Action> work)
        {
            var threads = work.Select(w => new System.Threading.Thread(() => { try { w(); } catch (Exception ex) { report.Add("THREW " + ex); } }, 16 << 20)).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
        }
        OnFreshThreads(Enumerable.Range(0, 6).Select(m => (Action)(() => alone[m] = Notes("Gesualdo", m))));
        OnFreshThreads(new[] { "Palestrina", "Lassus", "Gesualdo" }.SelectMany(s => Enumerable.Range(0, 6).Select(m => (Action)(() =>
        {
            foreach (var f in fields) f.GetValue(null);
            var before = fields.ToDictionary(f => f, f => f.GetValue(null));
            Notes(s, m);
            var left = fields.Where(f => !Equals(before[f], f.GetValue(null))).Select(f => $"{f.DeclaringType!.Name}.{f.Name} = {f.GetValue(null)}").ToList();
            string after = Notes("Gesualdo", m);
            report.Add($"{s} {m}: Gesualdo after it {(after == alone[m] ? "the same" : "DIFFERENT")}; left behind: {string.Join("; ", left)}");
        }))));
        File.WriteAllLines(outPath, report.OrderBy(x => x));
    }
}
