using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// One distinct cadence shape in one mode — degrees from the modal final — with
/// how often the measured corpus has it and in how many melodies.
/// </summary>
public sealed record CadenceShapeEntry(ImmutableArray<int> Degrees, int Count, int MelodyCount)
{
    public string Key => KeyOf(Degrees);
    public static string KeyOf(IEnumerable<int> degrees) => string.Join(",", degrees);
}

/// <summary>
/// One cadence kind in one mode, three ways: the whole cadence WORDS; the LAST
/// THREE notes before and including the landing, and the LAST FOUR — both read
/// from the melody's note sequence whatever the word boundaries, so a short
/// cadence word is completed from the word before it. The last-N lists hold
/// only cadences with at least N notes available. Most frequent first.
/// </summary>
public sealed record CadenceKindIndex(
    string Kind,
    ImmutableArray<CadenceShapeEntry> Words,
    ImmutableArray<CadenceShapeEntry> Last3,
    ImmutableArray<CadenceShapeEntry> Last4)
{
    public int Units => Words.Sum(e => e.Count);
}

/// <summary>One mode's index: Mediatio, Termination ending the melody, interior Termination.</summary>
public sealed record CadenceModeIndex(
    int Mode,
    CadenceKindIndex Mediatio,
    CadenceKindIndex Termination,
    CadenceKindIndex InteriorTermination);

public sealed record CadenceCellIndex(
    WordMorphologyMeasurementOptions Options,
    int KnownModeMelodies,
    ImmutableArray<CadenceModeIndex> Modes);

/// <summary>
/// His order of 2026-10-21: an index of every distinct Termination and
/// Mediatio word of the corpus, sorted by mode, each with its number of
/// occurrences, and per mode the total number of Mediatio and Termination
/// units — so the authored cells can be checked against the corpus; the
/// melody-ending and interior terminations as separate lists; and, beside the
/// word lists, the last three and last four notes of every cadence whether
/// those lie inside one word or span two. Built from the same classified
/// units and the same population as the word-morphology rows (D294
/// twenty-fourth to twenty-sixth amendments); aggregate counts only (D288).
/// </summary>
public static class CadenceCellIndexService
{
    private const string MediatioKind = "Mediatio";
    private const string TerminationKind = "Termination ending the melody";
    private const string InteriorKind = "Interior termination";

    private sealed class ShapeAccumulator
    {
        public int Count;
        public HashSet<string> Melodies { get; } = [];
    }

    private sealed class KindAccumulator
    {
        public Dictionary<string, (ImmutableArray<int> Degrees, ShapeAccumulator Acc)> Words { get; } = [];
        public Dictionary<string, (ImmutableArray<int> Degrees, ShapeAccumulator Acc)> Last3 { get; } = [];
        public Dictionary<string, (ImmutableArray<int> Degrees, ShapeAccumulator Acc)> Last4 { get; } = [];
    }

    public static CadenceCellIndex Build(
        CantusChantCorpus corpus,
        WordMorphologyMeasurementOptions? options = null)
    {
        if (corpus is null) throw new ArgumentNullException(nameof(corpus));
        var opt = options ?? WordMorphologyMeasurementOptions.Default;
        var pop = WordMorphologyMeasurementService.PopulationOf(corpus, opt);
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();

        var accs = new Dictionary<(int Mode, string Kind), KindAccumulator>();
        KindAccumulator Acc(int mode, string kind)
        {
            if (!accs.TryGetValue((mode, kind), out var a)) accs[(mode, kind)] = a = new KindAccumulator();
            return a;
        }

        foreach (var melody in pop.KnownMode)
        {
            var classified = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            var degrees = melody.DegreesFromFinal;
            foreach (var unit in classified.Units)
            {
                if (unit.ChainPosition is not null) continue;
                string? kind = unit.Kind switch
                {
                    MelodicSegmentKind.Mediatio => MediatioKind,
                    MelodicSegmentKind.Termination => unit.Interior ? InteriorKind : TerminationKind,
                    _ => null
                };
                if (kind is null) continue;

                var acc = Acc(melody.Mode, kind);
                Add(acc.Words, unit.NoteIndices.Select(i => degrees[i]).ToImmutableArray(), melody.ChantId);
                int landing = unit.NoteIndices[^1];
                if (landing >= 2) Add(acc.Last3, LastNotes(degrees, landing, 3), melody.ChantId);
                if (landing >= 3) Add(acc.Last4, LastNotes(degrees, landing, 4), melody.ChantId);
            }
        }

        var modes = ImmutableArray.CreateBuilder<CadenceModeIndex>();
        for (int mode = 1; mode <= 8; mode++)
        {
            modes.Add(new CadenceModeIndex(
                mode,
                KindIndex(MediatioKind, Acc(mode, MediatioKind)),
                KindIndex(TerminationKind, Acc(mode, TerminationKind)),
                KindIndex(InteriorKind, Acc(mode, InteriorKind))));
        }
        return new CadenceCellIndex(opt, pop.KnownMode.Count, modes.ToImmutable());
    }

    private static ImmutableArray<int> LastNotes(ImmutableArray<int> degrees, int landing, int n)
        => [.. degrees.Skip(landing - n + 1).Take(n)];

    private static void Add(
        Dictionary<string, (ImmutableArray<int> Degrees, ShapeAccumulator Acc)> table,
        ImmutableArray<int> degrees, string melodyId)
    {
        string key = CadenceShapeEntry.KeyOf(degrees);
        if (!table.TryGetValue(key, out var entry)) table[key] = entry = (degrees, new ShapeAccumulator());
        entry.Acc.Count++;
        entry.Acc.Melodies.Add(melodyId);
    }

    private static CadenceKindIndex KindIndex(string kind, KindAccumulator acc)
        => new(kind, Entries(acc.Words), Entries(acc.Last3), Entries(acc.Last4));

    private static ImmutableArray<CadenceShapeEntry> Entries(
        Dictionary<string, (ImmutableArray<int> Degrees, ShapeAccumulator Acc)> table)
        => [.. table.Values
            .Select(v => new CadenceShapeEntry(v.Degrees, v.Acc.Count, v.Acc.Melodies.Count))
            .OrderByDescending(e => e.Count)
            .ThenBy(e => e.Degrees.Length)
            .ThenBy(e => e.Key, StringComparer.Ordinal)];

    /// <summary>
    /// The cell's degrees as they sound: each degree repeated by its
    /// repercussion count, so a cell [4,3,4] with counts [2,1,1] reads 4,4,3,4
    /// and compares with a corpus word note for note.
    /// </summary>
    public static ImmutableArray<int> SoundingDegreesOf(SyllableCell cell)
    {
        if (cell.RepercussionCounts.IsDefaultOrEmpty || cell.RepercussionCounts.Length != cell.FinalRelative.Length)
            return cell.FinalRelative;
        var sounding = ImmutableArray.CreateBuilder<int>();
        for (int i = 0; i < cell.FinalRelative.Length; i++)
            for (int r = 0; r < Math.Max(1, cell.RepercussionCounts[i]); r++)
                sounding.Add(cell.FinalRelative[i]);
        return sounding.ToImmutable();
    }

    public static string RenderMarkdown(CadenceCellIndex index, IEnumerable<FunctionalCellSet> catalog)
    {
        if (index is null) throw new ArgumentNullException(nameof(index));
        var sets = (catalog ?? []).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("# Cadence cell index — every distinct Mediatio and Termination of the corpus, by mode");
        sb.AppendLine();
        sb.AppendLine($"Generated {DateTime.Now:yyyy-MM-dd} by `CadenceCellIndexService` from the embedded Cantus corpus:");
        sb.AppendLine($"{index.KnownModeMelodies} known-mode melodies, the same population as `WORD_MORPHOLOGY_ROWS.md`");
        sb.AppendLine($"(ExcludeTruncatedMelodies = {index.Options.ExcludeTruncatedMelodies}, ExcludeOffFinalEndings = {index.Options.ExcludeOffFinalEndings}, ExcludeCutIncipits = {index.Options.ExcludeCutIncipits}).");
        sb.AppendLine();
        sb.AppendLine("A shape is a run of degrees counted from the modal final (0 = the final, 4 = a fifth");
        sb.AppendLine("above it, -1 = the step below). Three cadence kinds: a MEDIATIO is an interior cadence");
        sb.AppendLine("word landing off the final (D294 eleventh amendment); a TERMINATION ENDING THE MELODY is");
        sb.AppendLine("the melody's last text word; an INTERIOR TERMINATION is an interior cadence word landing");
        sb.AppendLine("on the final (the InternalTermination row). Each kind is listed three ways: the whole");
        sb.AppendLine("cadence WORDS; the LAST 3 NOTES before and including the landing; the LAST 4 NOTES — the");
        sb.AppendLine("last-N lists are read from the melody's note sequence whatever the word boundaries, so a");
        sb.AppendLine("cadence word shorter than N is completed from the word before it (a cadence with fewer");
        sb.AppendLine("than N notes available is left out of that list). Aggregate counts only (D288); no");
        sb.AppendLine("melody is named.");
        sb.AppendLine();
        sb.AppendLine("The AUTHORED CELLS check compares each cell in the catalog (the built-in system sets");
        sb.AppendLine("and the user's saved sets, merged as the generator merges them) with the corpus, by the");
        sb.AppendLine("cell's sounding degrees (repercussion counts expanded): WORD = cadence words that are the");
        sb.AppendLine("cell note for note; LAST NOTES = cadences whose last notes are the cell, across words.");
        sb.AppendLine("A Mediatio cell is compared with the Mediatio lists; a phrase-final cell with both");
        sb.AppendLine("termination kinds, melody-ending / interior.");
        sb.AppendLine();

        sb.AppendLine("## Totals by mode");
        sb.AppendLine();
        sb.AppendLine("| mode | Mediatio | distinct | Termination ending the melody | distinct | Interior termination | distinct |");
        sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var m in index.Modes)
            sb.AppendLine($"| {m.Mode} | {m.Mediatio.Units} | {m.Mediatio.Words.Length} | {m.Termination.Units} | {m.Termination.Words.Length} | {m.InteriorTermination.Units} | {m.InteriorTermination.Words.Length} |");
        sb.AppendLine($"| all | {index.Modes.Sum(m => m.Mediatio.Units)} | {index.Modes.Sum(m => m.Mediatio.Words.Length)} " +
            $"| {index.Modes.Sum(m => m.Termination.Units)} | {index.Modes.Sum(m => m.Termination.Words.Length)} " +
            $"| {index.Modes.Sum(m => m.InteriorTermination.Units)} | {index.Modes.Sum(m => m.InteriorTermination.Words.Length)} |");
        sb.AppendLine();

        foreach (var m in index.Modes)
        {
            sb.AppendLine($"## Mode {m.Mode}");
            sb.AppendLine();
            RenderCellsCheck(sb, sets, m);
            foreach (var kind in new[] { m.Mediatio, m.Termination, m.InteriorTermination })
            {
                sb.AppendLine($"### {kind.Kind} — {kind.Units} units, {kind.Words.Length} distinct words");
                sb.AppendLine();
                RenderShapes(sb, "Whole words", kind.Words);
                RenderShapes(sb, $"Last 3 notes ({kind.Last3.Sum(e => e.Count)} cadences, {kind.Last3.Length} distinct)", kind.Last3);
                RenderShapes(sb, $"Last 4 notes ({kind.Last4.Sum(e => e.Count)} cadences, {kind.Last4.Length} distinct)", kind.Last4);
            }
        }
        return sb.ToString();
    }

    private static void RenderCellsCheck(StringBuilder sb, List<FunctionalCellSet> sets, CadenceModeIndex m)
    {
        var modeSets = sets.Where(s => s.Mode == m.Mode).OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
        sb.AppendLine("### Authored cells against the corpus");
        sb.AppendLine();
        if (modeSets.Count == 0)
        {
            sb.AppendLine("(no cell set for this mode in the catalog)");
            sb.AppendLine();
            return;
        }
        sb.AppendLine("| set | cell (sounding degrees) | weight | compared with | word | last notes | share of the kind's cadences ending so |");
        sb.AppendLine("|---|---|---:|---|---:|---:|---:|");
        foreach (var set in modeSets)
        {
            foreach (var cell in set.Cells)
            {
                var sounding = SoundingDegreesOf(cell);
                string key = CadenceShapeEntry.KeyOf(sounding);
                switch (set.Function)
                {
                    case CellFunction.Mediatio:
                        sb.AppendLine($"| {set.Id} | ({key}) | {cell.Weight:0.##} | Mediatio | {Exact(m.Mediatio, key)} | {LastNotes(m.Mediatio, sounding)} | {Share(m.Mediatio, sounding)} |");
                        break;
                    case CellFunction.PhraseFinal:
                        sb.AppendLine($"| {set.Id} | ({key}) | {cell.Weight:0.##} | Termination ending the melody / interior " +
                            $"| {Exact(m.Termination, key)} / {Exact(m.InteriorTermination, key)} " +
                            $"| {LastNotes(m.Termination, sounding)} / {LastNotes(m.InteriorTermination, sounding)} " +
                            $"| {Share(m.Termination, sounding)} / {Share(m.InteriorTermination, sounding)} |");
                        break;
                    default:
                        sb.AppendLine($"| {set.Id} | ({key}) | {cell.Weight:0.##} | {set.Function} (no corpus list) | — | — | — |");
                        break;
                }
            }
        }
        sb.AppendLine();
    }

    private static int Exact(CadenceKindIndex kind, string key)
        => kind.Words.Where(e => e.Key == key).Sum(e => e.Count);

    /// <summary>Cadences whose last notes, across words, are the cell: counted
    /// on the last-N list when the cell is 3 or 4 notes, otherwise as the tail
    /// of the whole words.</summary>
    private static int LastNotes(CadenceKindIndex kind, ImmutableArray<int> cell)
    {
        var list = cell.Length switch { 3 => kind.Last3, 4 => kind.Last4, _ => kind.Words };
        return cell.Length is 3 or 4
            ? list.Where(e => e.Key == CadenceShapeEntry.KeyOf(cell)).Sum(e => e.Count)
            : list.Where(e => EndsWith(e.Degrees, cell)).Sum(e => e.Count);
    }

    private static string Share(CadenceKindIndex kind, ImmutableArray<int> cell)
    {
        int units = cell.Length switch { 3 => kind.Last3.Sum(e => e.Count), 4 => kind.Last4.Sum(e => e.Count), _ => kind.Units };
        return units == 0 ? "—" : $"{100.0 * LastNotes(kind, cell) / units:F0} %";
    }

    private static bool EndsWith(ImmutableArray<int> word, ImmutableArray<int> cell)
    {
        if (cell.Length == 0 || cell.Length > word.Length) return false;
        for (int i = 0; i < cell.Length; i++)
            if (word[word.Length - cell.Length + i] != cell[i]) return false;
        return true;
    }

    private static void RenderShapes(StringBuilder sb, string title, ImmutableArray<CadenceShapeEntry> shapes)
    {
        sb.AppendLine($"#### {title}");
        sb.AppendLine();
        if (shapes.Length == 0)
        {
            sb.AppendLine("(none)");
            sb.AppendLine();
            return;
        }
        sb.AppendLine("| # | shape (degrees from the final) | notes | occurrences | melodies |");
        sb.AppendLine("|---:|---|---:|---:|---:|");
        int n = 0;
        foreach (var e in shapes)
        {
            n++;
            sb.AppendLine($"| {n} | ({e.Key}) | {e.Degrees.Length} | {e.Count} | {e.MelodyCount} |");
        }
        sb.AppendLine();
    }
}
