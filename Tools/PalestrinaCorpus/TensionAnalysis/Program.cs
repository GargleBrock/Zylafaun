using System.Globalization;
using System.Text;
using Zylafaun.Services.Analysis.Harmony;

namespace TensionAnalysis;

public static class Program
{
    public static void Main(string[] args)
    {
        ZylafaunHost.Install();
        try
        {
            if (args.Length > 0 && args[0] == "probe") Probe();
            else if (args.Length > 0 && args[0] == "diag") Diag.Run();
            else if (args.Length > 0 && args[0] == "triads") TriadScan.Run();
            else Run();
        }
        catch (DirectoryNotFoundException ex)
        {
            Console.Error.WriteLine(ex.Message);
            Environment.ExitCode = 1;
        }
    }

    // Separate method: the resolving hook must be installed before the runtime JITs any
    // body that mentions a Zylafaun type.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run()
    {
        var t0 = Environment.TickCount64;
        Corpus.Configure();
        Console.WriteLine($"analyzer: reading={Corpus.Profile.PairReading} floor={Corpus.Profile.DissonantDyadFloor} " +
                          $"slope={Corpus.Profile.DissonantDyadSlope} root={Corpus.Profile.PreferredRootMethod}");

        var movs = Corpus.Measure();
        Console.WriteLine($"{movs.Count} movements, {movs.Sum(m => m.Slices.Count):N0} slices, " +
                          $"{Corpus.AnalyzerRefusals} refusals, {(Environment.TickCount64 - t0) / 1000.0:F1}s");

        Directory.CreateDirectory(Corpus.OutDir);
        WriteSliceCsv(movs, Path.Combine(Corpus.OutDir, "tension_slices.csv"));
        WriteQuarterCsv(movs, Path.Combine(Corpus.OutDir, "tension_quarters.csv"));
        string md = Report.Build(movs);
        File.WriteAllText(Path.Combine(Corpus.OutDir, "TENSION_ANALYSIS.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {Corpus.OutDir}");
        PalestrinaAnalysis.CorpusPaths.PrintReportReminder();
    }

    static void WriteSliceCsv(List<MovementTension> movs, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,Start,DurTicks,Measure,Beat,BeatClass,MovementPos,Voices,Attacks,DistinctPitches,PcCount," +
                      "Class,Quality,Inversion,InBlock,Tension,Ceiling,Pitches");
        foreach (var m in movs)
            foreach (var s in m.Slices)
                sb.AppendLine(string.Join(",",
                    s.File, s.Start, s.Dur, s.Measure, s.Beat.ToString("F3", CultureInfo.InvariantCulture), s.BeatClass,
                    s.MovementPos.ToString("F4", CultureInfo.InvariantCulture), s.S.VoicesSounding, s.S.Attacks,
                    s.DistinctPitches, s.S.Pcs.Length, s.S.Class, s.S.Quality, s.S.Inversion, s.InStrictBlock,
                    double.IsNaN(s.Tension) ? "" : s.Tension.ToString("F3", CultureInfo.InvariantCulture),
                    Corpus.LimitFor(s.DistinctPitches).ToString("F3", CultureInfo.InvariantCulture),
                    string.Join(" ", s.S.Pitches)));
        File.WriteAllText(path, sb.ToString());
    }

    static void WriteQuarterCsv(List<MovementTension> movs, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("File,Quarter,Tension");
        foreach (var m in movs)
            for (int i = 0; i < m.QuarterSeries.Count; i++)
                sb.AppendLine($"{m.Mov.RelPath},{i},{m.QuarterSeries[i].ToString("F3", CultureInfo.InvariantCulture)}");
        File.WriteAllText(path, sb.ToString());
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Probe()
    {
        HarmonicAnalysisService.EnsureInitialized();
        var profile = DissonanceProfile.CreateDefault();
        Console.WriteLine($"profile: reading={profile.PairReading} floor={profile.DissonantDyadFloor} " +
                          $"slope={profile.DissonantDyadSlope} rootMethod={profile.PreferredRootMethod} " +
                          $"turbSlope={profile.TurbulenceScalingSlope}");

        var cMajor = HarmonicAnalysisService.CreateKeyFromPitchClass(0, "Major")!;
        var dDorian = HarmonicAnalysisService.CreateKeyFromPitchClass(2, "Dorian")!;
        var fSharpMin = HarmonicAnalysisService.CreateKeyFromPitchClass(6, "Minor")!;

        (string label, int[] midi)[] probes =
        {
            ("C major close      C4 E4 G4",      new[] { 60, 64, 67 }),
            ("C minor close      C4 Eb4 G4",     new[] { 60, 63, 67 }),
            ("C major 1st inv    E4 G4 C5",      new[] { 64, 67, 72 }),
            ("C minor 2nd inv    G4 C5 Eb5",     new[] { 67, 72, 75 }),
            ("4-voice C major    C3 G3 E4 C5",   new[] { 48, 55, 64, 72 }),
            ("octave             C4 C5",         new[] { 60, 72 }),
            ("m2 dyad            B3 C4",         new[] { 59, 60 }),
            ("m7 dyad            C4 Bb4",        new[] { 60, 70 }),
            ("P5 dyad            C4 G4",         new[] { 60, 67 }),
            ("M3 dyad            C4 E4",         new[] { 60, 64 }),
            ("4-3 suspension     G3 C4 E4 G4",   new[] { 55, 60, 64, 67 }),
            ("7-6 suspension     D3 C4 F4 A4",   new[] { 50, 60, 65, 69 }),
        };

        Console.WriteLine("\n{0,-32} {1,9} {2,9} {3,9}", "sonority", "C major", "D dorian", "F# minor");
        foreach (var (label, midi) in probes)
            Console.WriteLine("{0,-32} {1,9} {2,9} {3,9}",
                label, T(profile, midi, cMajor), T(profile, midi, dDorian), T(profile, midi, fSharpMin));

        // Spelling invariance over real corpus aggregations, not just textbook chords.
        Corpus.Configure();
        var movs = CorpusLoader.LoadAll(Corpus.Root);
        var sets = new List<int[]>();
        foreach (var mov in movs.Take(6))
            foreach (var s in SonorityAnalyzer.BuildSlices(mov))
                if (s.Pitches.Distinct().Count() >= 2) sets.Add(s.Pitches.Distinct().OrderBy(p => p).ToArray());
        int step = Math.Max(1, sets.Count / 400), n = 0, disagree = 0, threw = 0;
        for (int i = 0; i < sets.Count; i += step)
        {
            double a = Try(profile, sets[i], cMajor), b = Try(profile, sets[i], dDorian), c = Try(profile, sets[i], fSharpMin);
            if (double.IsNaN(a) || double.IsNaN(b) || double.IsNaN(c)) { threw++; continue; }
            n++;
            if (Math.Abs(a - b) > 1e-9 || Math.Abs(a - c) > 1e-9)
            {
                disagree++;
                Console.WriteLine($"  disagree [{string.Join(" ", sets[i])}] Cmaj={a:F3} Ddor={b:F3} F#min={c:F3}");
            }
        }
        Console.WriteLine($"\nspelling invariance over {n} real corpus aggregations: {disagree} disagreements, {threw} refusals");
    }

    static double Try(DissonanceProfile p, int[] midi, KeyDiatonic key)
    {
        try { return HarmonicAnalysisService.TotalTension(p, midi, key); } catch { return double.NaN; }
    }

    static string T(DissonanceProfile p, int[] midi, KeyDiatonic key)
    {
        double v = Try(p, midi, key);
        return double.IsNaN(v) ? "ERR" : v.ToString("F3");
    }
}
