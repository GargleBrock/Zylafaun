using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (QUAVER_RUNS_FROM set), 2026-12-25, for the fit of Gesualdo's runs of
/// quick notes (ruling C204 fourth amendment). <c>LassusFitProbe</c> with LASSUS_FIT_BEFORE_QUAVERS
/// keeps each composed piece as it stands before its quavers; this writes the quavers into those pieces
/// again, in seconds, and saves them as that probe does, for the same measuring tools.
///   QUAVER_RUNS_FROM   the folder of the kept pieces
///   QUAVER_RUNS_OUT    the folder of the set
///   QUAVER_RUNS_SET    value=number;value=number, of the technique's settings (a shape: its name=number)
///   QUAVER_RUNS_SHAPES a file of shapes, name, tab, weight, in place of the shipped ones
///   QUAVER_RUNS_PACES  "kept": the sections halved as they were when the piece was composed, no pace chosen anew
///   QUAVER_RUNS_SEED   a number added to each piece's seed: the same pieces with their runs drawn again
///   QUAVER_RUNS_ENTRIES 1: beside each piece the notes of its imitation entries before and after the altered triads, and its sections with their paces
/// The closing passage sung again and the extension after the last cadence are not in these pieces.
/// </summary>
public class QuaverRunsProbe
{
    private sealed record Kept(long[][][] Voices, long[][][] Also, int[] Mode, long[][] Sections, long[][] Halved, long Seed);

    private static long[] Of(VoiceEvent e) => new long[] { e.StartChronons, e.LengthChronons, e.Pitch,
        (long)e.Role.Vocabulary, e.Role.CoarseRole, e.Role.Flags, e.Role.B3, e.Role.B4, e.Role.B5, e.Role.B6, e.Role.B7 };
    private static VoiceEvent Of(long[] n) => new(n[0], n[1], (int)n[2],
        new NoteRoleRecord((RoleVocabulary)n[3], (byte)n[4], (byte)n[5], (byte)n[6], (byte)n[7], (byte)n[8], (byte)n[9], (byte)n[10]));

    internal static void Keep(string path, IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> also,
        IReadOnlyCollection<int> mode, IReadOnlyList<(long Start, long End)> sections, IReadOnlyList<(long Start, long End)> halved, long seed)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new Kept(
            voices.Select(v => v.Select(Of).ToArray()).ToArray(), also.Select(v => v.Select(Of).ToArray()).ToArray(), mode.ToArray(),
            sections.Select(s => new[] { s.Start, s.End }).ToArray(), halved.Select(s => new[] { s.Start, s.End }).ToArray(), seed)));
    }

    [Fact]
    public void Write()
    {
        string from = Environment.GetEnvironmentVariable("QUAVER_RUNS_FROM") ?? "", to = Environment.GetEnvironmentVariable("QUAVER_RUNS_OUT") ?? "";
        if (from.Length == 0) return; // by-hand probe: suite self-skip
        object his = ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian", StyleLibrary.Gesualdo);
        foreach (string pair in (Environment.GetEnvironmentVariable("QUAVER_RUNS_SET") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            his = StyleValueTree.With(his, pair[..pair.LastIndexOf('=')].Trim(), pair[(pair.LastIndexOf('=') + 1)..].Trim());
        var s = (ByLengthPitchTogetherWritingSettings)his;
        if (Environment.GetEnvironmentVariable("QUAVER_RUNS_SHAPES") is { Length: > 0 } file)
            s = s with { QuaverRunShapeWeights = File.ReadAllLines(file).Where(l => l.Contains('\t')).ToDictionary(l => l.Split('\t')[0], l => double.Parse(l.Split('\t')[1], CultureInfo.InvariantCulture)) };
        var shares = new QuaverShares(s.OneQuaverShare, s.TwoQuaversShare, s.FourQuaversShare, s.RepeatedQuaverShare, s.DissonantQuaverShare);
        var runShares = new QuaverRunShares(s.QuaverRunsPerHundredCrotchets, s.AnsweredRunShare, s.RunAnswersTogetherShare,
            s.RunAnswerCountWeights, s.RunAnswerDelayWeights, s.QuaverRunShapeWeights, s.BackAndForthBesideRunWeight);
        long semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE; double crotchet = semibreve / 4.0;

        long again = long.Parse(Environment.GetEnvironmentVariable("QUAVER_RUNS_SEED") is { Length: > 0 } added ? added : "0", CultureInfo.InvariantCulture);
        var files = Directory.GetFiles(from, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        var told = new string[files.Length]; var written = new string[files.Length];
        Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var kept = JsonSerializer.Deserialize<Kept>(File.ReadAllText(files[i]))!;
            kept = kept with { Seed = kept.Seed + again };
            IReadOnlyList<IReadOnlyList<VoiceEvent>> voices = kept.Voices.Select(v => (IReadOnlyList<VoiceEvent>)v.Select(Of).ToList()).ToList();
            var also = kept.Also.Select(v => (IReadOnlyList<VoiceEvent>)v.Select(Of).ToList()).ToList();
            var sections = kept.Sections.Select(p => (Start: p[0], End: p[1])).ToList();
            var halved = kept.Halved.Select(p => (Start: p[0], End: p[1])).ToList();
            // QUAVER_RUNS_PACES=kept: the sections halved when the piece was composed, and quavers in all the others.
            List<(long Start, long End)> quick = sections.Where(p => !halved.Any(h => p.Start >= h.Start && p.Start < h.End)).ToList(), quickHalved = halved;
            string told2 = "";
            var pacesChosen = new List<(long Start, long End, string Pace)>();
            var stops = new List<SoundingPart>();
            var fullStops = FullStopLengths.Find(voices, sections, semibreve).ToList();
            List<SoundingPart> StopsWith(IReadOnlyList<(long Start, long End)> at) => FullStopLengths.Choose(voices, fullStops, at, s.FullStopLengthWeights, s.RestAfterFullStopWeights, kept.Seed, semibreve);
            if (Environment.GetEnvironmentVariable("QUAVER_RUNS_PACES") != "kept")
            {
                double Of3(int pace) => s.SectionPaceWeights[SectionPaces.Names[pace]];
                var paces = SectionPaces.Choose(voices, sections, kept.Mode, new SectionPaceShares(Of3(0), Of3(1), Of3(2), s.PaceChangeShare, s.PieceBeginsSlowShare, s.SlowMeasuresAtTheEnd),
                    kept.Seed, semibreve, sections.Max(p => p.End), mayBeHalved: true, fullStops: StopsWith(Array.Empty<(long, long)>()));
                halved = paces.Where(p => p.Halved is not null).Select(p => p.Halved!.Value).ToList();
                quick = paces.Where(p => p.Pace == SectionPace.WithQuavers && p.Halved is null).Select(p => (p.Start, p.End)).ToList();
                quickHalved = paces.Where(p => p.Pace == SectionPace.WithQuavers && p.Halved is not null).Select(p => p.Halved!.Value).ToList();
                (voices, int joined) = PassingNotesJoined.Write(voices, also, paces.Where(p => p.Pace == SectionPace.InCrotchets && p.Halved is not null).Select(p => p.Halved!.Value).ToList(), semibreve);
                pacesChosen = paces.Select(p => (p.Start, p.End, p.Pace.ToString())).ToList();
                stops = StopsWith(halved);
                told2 = " | paces " + string.Concat(paces.Select(p => "SCQ"[(int)p.Pace])) + $", joined {joined}";
            }
            List<SoundingPart> Sounding() => SoundingTime.AtHalf(halved).Concat(stops).OrderBy(p => p.Start).ToList();
            List<AlteredTriad> altered = new();
            var chromatic = new ChromaticShares(s.ChromaticSuccessionsPerHundredCrotchets, s.ChromaticSuccessionWeights,
                s.AlteredTriadWeights, s.FirstTriadLengthWeights, s.SecondTriadLengthWeights, s.ChromaticWritingByPaceWeights,
                s.HalfStepSlidesPerHundredCrotchets, s.HalfStepSlideWeights, s.ChromaticWritingNearCadenceShares);
            var figureShares = ByLengthPitchTogetherWriting.QuickFiguresOf(s);
            var figures = new List<WrittenRun>();
            double soundingCrotchets = SoundingTime.Mapped(voices.SelectMany(v => v).Max(e => e.StartChronons + e.LengthChronons), Sounding()) / crotchet;
            var figureClock = System.Diagnostics.Stopwatch.StartNew();
            if (quick.Count + quickHalved.Count > 0)
                (voices, figures) = QuickFigureWriting.Write(voices, also, kept.Mode, figureShares, kept.Seed, QuaverRunWriting.Stretches(quickHalved, quick, semibreve, halved.Concat(fullStops.Select(f => (f.Chord, f.Next))).ToList()), soundingCrotchets);
            told2 += $" | quick figures: {figures.Select(f => f.Passing).Distinct().Count()} points, {figures.Count} statements, asked {figureShares.PointsPer100Crotchets * soundingCrotchets / 100:0.0}, {figureClock.Elapsed.TotalSeconds:0.0} s";
            var beforeTriads = voices;
            if (chromatic.Any) (voices, altered) = ChromaticTriadWriting.Write(voices, also, kept.Mode, chromatic, kept.Seed, semibreve, Sounding(), figures) is var (c, a) ? (c, a) : default;
            List<WrittenRun>? runs = null;
            var afterTriads = voices;
            if (runShares.Any && quick.Count + quickHalved.Count > 0)
                (voices, runs) = QuaverRunWriting.Write(voices, also, kept.Mode, runShares, kept.Seed,
                    QuaverRunWriting.Stretches(quickHalved, quick, semibreve),
                    soundingCrotchets, figures);
            var (made, tally) = QuaverWriting.WriteAsItSounds(voices, also, kept.Mode, shares, kept.Seed, semibreve, sections, quickHalved, s.SemiquaverShare, runs is null && figures.Count == 0 ? null : (runs ?? new()).Concat(figures).ToList(), quick);
            if (stops.Count > 0) { voices = made; stops = StopsWith(halved); }
            var sounding = Sounding();
            // Ruling C204 twenty-eighth amendment: last of all, the dissonances that voices leap into.
            var leaptClock = System.Diagnostics.Stopwatch.StartNew();
            (made, var leapt) = LeaptDissonanceWriting.Write(made, also, kept.Mode, ByLengthPitchTogetherWriting.LeaptDissonancesOf(s), kept.Seed, semibreve, sounding,
                (runs ?? new()).Concat(figures).ToList(), fullStops.Select(f => (f.Chord, f.Next)).ToList());
            told2 += $" | leapt into {leapt.Count(l => !l.AfterRest)}, after a rest {leapt.Count(l => l.AfterRest)}, {leaptClock.Elapsed.TotalSeconds:0.0} s: "
                + string.Join(", ", leapt.Select(l => string.Create(CultureInfo.InvariantCulture, $"v{l.Voice + 1} at {SoundingTime.Mapped(l.Start, sounding) / crotchet:0.##}")));
            if (FullStopLengths.LastChord(made, sounding, s.FullStopLengthWeights, kept.Seed, semibreve) is { } lastChord) sounding.Add(lastChord);
            var text = new StringBuilder();
            for (int v = 0; v < made.Count; v++)
                foreach (var e in SoundingTime.Mapped(made[v], sounding))
                    text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"voice {v + 1}|{e.StartChronons / crotchet:0.######}|{e.LengthChronons / crotchet:0.######}|{e.Pitch}"));
            string name = Path.GetFileNameWithoutExtension(files[i]); int cut = name.IndexOf(" seed ", StringComparison.Ordinal);
            string folder = Path.Combine(to, name[..cut]);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, name[(cut + 1)..] + ".txt"), text.ToString());
            if (Environment.GetEnvironmentVariable("QUAVER_RUNS_ENTRIES") == "1") WriteEntries(Path.Combine(folder, name[(cut + 1)..]), beforeTriads, afterTriads, pacesChosen, sounding, crotchet);
            var passings = (runs ?? new()).GroupBy(r => r.Passing).ToList();
            written[i] = string.Join("\n", (runs ?? new()).Concat(figures.Select(f => f with { Passing = -1 - f.Passing, Shape = new RunShape("figure " + string.Join(' ', f.Shape.Lengths) + ": " + string.Join(' ', f.Shape.Moves), f.Shape.Lengths, f.Shape.Moves) })).Select(r => $"{name}\t{r.Passing}\t{r.Voice + 1}\t{SoundingTime.Mapped(r.Start, sounding) / crotchet:0.##}\t{r.Shape.Name}"));
            told[i] = $"{name}: {clock.Elapsed.TotalSeconds:0.0} s | triads altered {altered.Count}, notes {altered.Sum(a => a.NotesAltered)} | runs {runs?.Count ?? 0}, in answered shapes {passings.Where(p => p.Count() > 1).Sum(p => p.Count())} | "
                + $"groups: {tally.One} single, {tally.Two} of two, {tally.Four} of four, {tally.Repeated} repeated" + told2;
        });
        File.WriteAllLines(Path.Combine(to, "report.txt"), told);
        File.WriteAllLines(Path.Combine(to, "runs written.tsv"), written.Where(w => w.Length > 0));
    }
    // QUAVER_RUNS_ENTRIES=1. "entries": voice, start as it sounds, start as composed, length as composed, pitch planned,
    // pitch after the altered triads at the same moment, point, ordinal in the point, state before, first note of its entry.
    // "sections": start and end as they sound, pace.
    private static void WriteEntries(string path, IReadOnlyList<IReadOnlyList<VoiceEvent>> before, IReadOnlyList<IReadOnlyList<VoiceEvent>> after,
        List<(long Start, long End, string Pace)> paces, IReadOnlyList<SoundingPart> sounding, double crotchet)
    {
        var entries = new List<string>();
        for (int v = 0; v < before.Count; v++)
            foreach (var e in before[v])
            {
                if (Zylafaun.Services.Generators.Counterpoint.NoteRoles.CounterpointNoteRole.Read(e.Role)?.Entry is not { } entry || entry.Ordinal < 0) continue;
                long end = e.StartChronons + e.LengthChronons;
                var there = after[v].Where(n => n.StartChronons < end && n.StartChronons + n.LengthChronons > e.StartChronons).Select(n => n.Pitch).ToList();
                entries.Add(string.Create(CultureInfo.InvariantCulture, $"{v + 1}\t{SoundingTime.Mapped(e.StartChronons, sounding) / crotchet:0.###}\t{e.StartChronons / crotchet:0.###}\t{e.LengthChronons / crotchet:0.###}\t{e.Pitch}\t{string.Join(' ', there)}\t{entry.Point}\t{entry.Ordinal}\t{entry.State}"));
            }
        File.WriteAllLines(path + " entries.tsv", entries);
        File.WriteAllLines(path + " sections.tsv", paces.Select(p => string.Create(CultureInfo.InvariantCulture,
            $"{SoundingTime.Mapped(p.Start, sounding) / crotchet:0.###}\t{SoundingTime.Mapped(p.End, sounding) / crotchet:0.###}\t{p.Pace}")));
    }
}
