using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

// The corpus source registry. Each source is one body of encoded music with one file format,
// one origin and one licence position. The analyzers never see any of this: they are handed
// List<Movement> and do not know or care where it came from.
//
// TO REMOVE A SOURCE: delete its reader file and delete its one line from
// CorpusRegistry.Readers below. Nothing else refers to it. This is deliberate — the kern
// corpus is held on John Miller's licensing agreement (recovered 2026-10-20; copy at
// Tools\PalestrinaCorpus\GatheredSourceMaterial\ArchivedLicence-2005\license.txt): non-commercial
// individual use, no redistribution. Should that position ever change, the reader is pulled
// and a manually collected corpus is pointed at the same folder.

/// <summary>What a corpus source is and where it stands. Stamped into the analysis report so
/// no committed number is ever anonymous about the encodings it was computed from.</summary>
public sealed record CorpusProvenance(
    string Name,
    string Description,
    string FilePattern,
    string SourceUrl,
    string LicenceStatus,
    bool Redistributable);

/// <summary>Reads one encoded movement into the corpus model. Implementations are the only
/// code in this tool that knows a file format.</summary>
public interface ICorpusReader
{
    CorpusProvenance Provenance { get; }

    /// <summary>Read one file. <paramref name="root"/> is the corpus root, used only to make
    /// the movement's relative path.</summary>
    Movement Read(string path, string root);
}

public static class CorpusRegistry
{
    // One line per source. Order decides nothing: files are dispatched by matching pattern.
    static readonly List<ICorpusReader> Readers = new()
    {
        new MidiCorpusReader(),
        new KernCorpusReader(),     // ISS-161 — delete this line and Kern.cs to remove it
    };

    public static IReadOnlyList<ICorpusReader> All => Readers;

    public static IEnumerable<string> Patterns => Readers.Select(r => r.Provenance.FilePattern);

    /// <summary>The reader whose pattern matches this file's extension, or null.</summary>
    public static ICorpusReader? ReaderFor(string path)
    {
        string ext = Path.GetExtension(path);
        foreach (var r in Readers)
            if (string.Equals(Path.GetExtension(r.Provenance.FilePattern), ext, StringComparison.OrdinalIgnoreCase))
                return r;
        return null;
    }

    /// <summary>Every file under root that some registered reader can read, in a stable order.</summary>
    public static List<string> CorpusFilesUnder(string root) =>
        Readers
            .SelectMany(r => Directory.EnumerateFiles(root, r.Provenance.FilePattern, SearchOption.AllDirectories))
            .Distinct()
            .OrderBy(f => f)
            .ToList();

    public static bool AnyCorpusFilesUnder(string root) =>
        Directory.Exists(root) && CorpusFilesUnder(root).Count > 0;
}

public static class CorpusLoader
{
    /// <summary>The corpus, with overlap between sources already resolved. THIS is what every
    /// consumer wants: two sources holding the same Mass would otherwise count it twice, and on
    /// 2026-08-15 the tension analyzer did exactly that — it called the raw loader and measured
    /// 312,850 slices where the merged corpus has 297,565, the five contested Masses counted in
    /// both encodings. Merging here rather than at each call site is what stops that recurring.
    /// Use <see cref="LoadWithMergeReport"/> when the merge decisions are needed too.</summary>
    public static List<Movement> LoadAll(string root) => LoadWithMergeReport(root).Kept;

    /// <summary>Load and merge, keeping the merge report — for the analyzer that publishes it.</summary>
    public static MergeResult LoadWithMergeReport(string root) => CorpusMerge.Apply(LoadRaw(root));

    /// <summary>Read every readable file under root, WITHOUT resolving overlap between sources.
    /// Each movement is stamped with the name of the source that produced it. Only the merge
    /// itself should call this — see <see cref="LoadAll"/>.</summary>
    public static List<Movement> LoadRaw(string root)
    {
        var movements = new List<Movement>();
        foreach (var file in CorpusRegistry.CorpusFilesUnder(root))
        {
            var reader = CorpusRegistry.ReaderFor(file);
            if (reader is null) continue;
            var mov = reader.Read(file, root);
            mov.Source = reader.Provenance.Name;
            // Stamped here rather than in each reader, so a new reader cannot forget it and
            // every report gets the same grouping (ISS-162).
            mov.AssignVoicePositions();
            movements.Add(mov);
        }
        return movements;
    }

    /// <summary>One line per source present in a loaded corpus, for the report header. States
    /// what was actually read rather than what is registered.</summary>
    public static List<string> DescribeSources(List<Movement> movements)
    {
        var lines = new List<string>();
        foreach (var g in movements.GroupBy(m => m.Source).OrderBy(g => g.Key))
        {
            var prov = CorpusRegistry.All.FirstOrDefault(r => r.Provenance.Name == g.Key)?.Provenance;
            int spelled = g.Count(m => m.HasSpelling);
            string spelling = spelled == 0 ? "no spelling"
                            : spelled == g.Count() ? "spelled"
                            : $"spelled in {spelled} of {g.Count()}";
            lines.Add(prov is null
                ? $"{g.Key}: {g.Count()} movements ({spelling})"
                : $"{prov.Name}: {g.Count()} movements ({spelling}) — {prov.Description}; {prov.LicenceStatus}");
        }
        return lines;
    }
}
