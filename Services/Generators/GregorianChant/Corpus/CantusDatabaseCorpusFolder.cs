using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>One downloaded source as the manifest records it (written by the scraper
    /// project's <c>sources</c> command).</summary>
    public sealed record CantusSourceManifestEntry(
        int SourceId,
        string Siglum,
        string Shelfmark,
        string HoldingInstitution,
        string Url,
        string File,
        string DownloadedAt,
        int ChantCount,
        int MelodyCount);

    /// <summary>The manifest beside the per-source CSV files.</summary>
    public sealed record CantusSourceManifest(
        string Source,
        string License,
        string Attribution,
        ImmutableArray<CantusSourceManifestEntry> Sources);

    /// <summary>
    /// Where the Cantus Database corpus lives and how it is read (D294 forty-fifth
    /// amendment, chant thread, 2026-10-24): ONE workspace folder outside every
    /// worktree, found through the environment variable, the default path when the
    /// variable is unset. It holds <c>manifest.json</c> and one CSV per source as the
    /// Cantus Database exports it (<c>/source/&lt;id&gt;/csv/</c>). The folder is a
    /// development input read by the measurement tests; the running application never
    /// reads it and the corpus is never shipped (D322, ISS-235, D393 first clarification).
    /// When the folder is absent, <see cref="TryLoad"/> returns null and the tests skip.
    /// </summary>
    public static class CantusDatabaseCorpusFolder
    {
        public const string EnvironmentVariable = "ZYLAFAUN_CANTUS_CORPUS";
        public const string DefaultPath = @"E:\ZylaphonX\Corpora\Cantus";
        public const string ManifestFileName = "manifest.json";

        public static string Resolve()
        {
            var v = Environment.GetEnvironmentVariable(EnvironmentVariable);
            return string.IsNullOrWhiteSpace(v) ? DefaultPath : v.Trim();
        }

        public static bool IsPresent(string? folder = null)
            => File.Exists(Path.Combine(folder ?? Resolve(), ManifestFileName));

        public static CantusChantCorpus? TryLoad(string? folder = null)
        {
            var f = folder ?? Resolve();
            return IsPresent(f) ? Load(f) : null;
        }

        public static CantusSourceManifest ReadManifest(string folder)
        {
            var path = Path.Combine(folder, ManifestFileName);
            var manifest = JsonSerializer.Deserialize<CantusSourceManifest>(File.ReadAllText(path))
                ?? throw new InvalidDataException($"The manifest at {path} is empty.");
            return manifest;
        }

        public static CantusChantCorpus Load(string folder)
        {
            var manifest = ReadManifest(folder);
            var records = ImmutableArray.CreateBuilder<CantusChantRecord>();
            foreach (var source in manifest.Sources.OrderBy(s => s.SourceId))
            {
                var path = Path.Combine(folder, source.File);
                if (!File.Exists(path)) continue;
                records.AddRange(ReadSourceCsv(File.ReadAllText(path), source.Siglum));
            }
            return new CantusChantCorpus(manifest.Source, manifest.License, records.ToImmutable());
        }

        /// <summary>The records of one source's CSV export. Column names as the Cantus
        /// Database writes them (2026-10-24): shelfmark, holding_institution, marginalia,
        /// folio, sequence, incipit, feast, service, genre, position, cantus_id, mode,
        /// finalis, differentia, differentiae_database, fulltext_standardized, fulltext_ms,
        /// syllabized_full_text, volpiano, image_link, melody_id, addendum, extra, node_id.</summary>
        public static IEnumerable<CantusChantRecord> ReadSourceCsv(string csvText, string siglum)
        {
            var rows = SimpleCsv.Parse(csvText);
            if (rows.Count < 2) yield break;

            var header = rows[0];
            int Col(string name) => Array.IndexOf(header, name);
            int folio = Col("folio"), sequence = Col("sequence"), feast = Col("feast"), service = Col("service"),
                genre = Col("genre"), cantusId = Col("cantus_id"), mode = Col("mode"), finalis = Col("finalis"),
                differentia = Col("differentia"), text = Col("fulltext_standardized"), textMs = Col("fulltext_ms"),
                textSyl = Col("syllabized_full_text"), volpiano = Col("volpiano"), nodeId = Col("node_id");

            static string Get(string[] row, int col) => col >= 0 && col < row.Length ? row[col].Trim() : "";

            for (int i = 1; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.Length <= 1) continue;

                string id = Get(row, nodeId);
                if (id.Length == 0) continue;
                string mark = Get(row, mode);
                int modeNumber = CantusModeMark.ModeOf(mark);
                bool transposed = CantusModeMark.IsTransposed(mark);
                string genreCode = Get(row, genre);
                string melody = Get(row, volpiano);
                int? seq = int.TryParse(Get(row, sequence), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : null;

                yield return new CantusChantRecord(
                    ChantId: id,
                    Database: CantusChantRecord.CantusDatabaseCode,
                    ChantLink: $"https://cantusdatabase.org/chant/{id}",
                    Source: siglum,
                    Folio: Get(row, folio),
                    Sequence: seq,
                    Feast: Get(row, feast),
                    Service: Get(row, service),
                    Genre: genreCode,
                    CantusId: Get(row, cantusId),
                    ModeMark: mark,
                    Mode: modeNumber,
                    Transposed: transposed,
                    Finalis: Get(row, finalis),
                    Differentia: Get(row, differentia),
                    Text: Get(row, text),
                    TextManuscript: Get(row, textMs),
                    TextSyllabified: Get(row, textSyl),
                    Volpiano: melody,
                    DegreesFromFinal: CantusChantDegrees.Compute(id, modeNumber, transposed, genreCode, melody));
            }
        }
    }
}
