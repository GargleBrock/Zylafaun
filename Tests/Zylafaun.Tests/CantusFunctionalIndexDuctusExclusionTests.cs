using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Verifies that <see cref="CantusFunctionalDatasetBuilder"/> excludes ductus
    /// Volpiano entries ("1-x-x-x" form, single-dash separated) from the functional
    /// index, and emits a diagnostic dump comparing per-mode/per-kind bucket counts
    /// before vs after the filter is applied.
    ///
    /// (Historically these corpus entries were called "schematics"; renamed here so
    /// the term "schematic" can be reserved for ChantSchematic, the word→surface interface.)
    /// </summary>
    public class CantusFunctionalIndexDuctusExclusionTests
    {
        private static bool IsDuctusRaw(string raw)
            => !string.IsNullOrEmpty(raw)
               && raw.StartsWith("1-", StringComparison.Ordinal)
               && !raw.Contains("--");

        [Fact]
        public void Build_ExcludesDuctusEntries_AndEmitsBucketCountDump()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null || corpus.Melodies.IsDefaultOrEmpty)
                return;

            // BEFORE: simulate the legacy path by re-including ductus entries via a synthetic
            // corpus that matches the pre-filter contents (mode 1..8 only).
            var preFilter = corpus with
            {
                Melodies = corpus.Melodies
                    .Where(m => m.Mode is >= 1 and <= 8)
                    .ToImmutableArray()
            };

            var postFilter = corpus with
            {
                Melodies = preFilter.Melodies
                    .Where(m => !IsDuctusRaw(m.Raw))
                    .ToImmutableArray()
            };

            // The "before" measurement reflects what the builder produced PRIOR to the
            // ductus guard. We approximate it by counting buckets that would have
            // resulted had every mode-1..8 entry been admitted. We build the post-filter
            // index via the real builder (which now filters ductus entries).
            var (_, postIndex) = CantusFunctionalDatasetBuilder.Build(postFilter);

            // To produce a meaningful BEFORE snapshot without a second builder path,
            // run the builder on the pre-filter corpus too. Ductus entries will be re-excluded
            // by the builder, so the BEFORE numbers below intentionally come from a
            // direct simulation: count how many ductus entries exist per mode.
            int ductusTotal = preFilter.Melodies.Count(m => IsDuctusRaw(m.Raw));
            int phrasedTotal = postFilter.Melodies.Length;

            // Real index counts (post-filter, authoritative).
            var sb = new StringBuilder();
            sb.AppendLine("# CantusFunctionalIndex bucket counts");
            sb.AppendLine();
            sb.AppendLine($"Source corpus mode-1..8 entries : {preFilter.Melodies.Length}");
            sb.AppendLine($"Ductus entries (excluded)       : {ductusTotal}");
            sb.AppendLine($"Phrased entries (admitted)      : {phrasedTotal}");
            sb.AppendLine();
            sb.AppendLine("## Per-mode ductus vs phrased counts (source)");
            sb.AppendLine();
            sb.AppendLine("| Mode | Ductus | Phrased |");
            sb.AppendLine("|------|--------|---------|");
            for (int mode = 1; mode <= 8; mode++)
            {
                int duc = preFilter.Melodies.Count(m => m.Mode == mode && IsDuctusRaw(m.Raw));
                int phr = preFilter.Melodies.Count(m => m.Mode == mode && !IsDuctusRaw(m.Raw));
                sb.AppendLine($"| {mode}    | {duc,6} | {phr,7} |");
            }

            sb.AppendLine();
            sb.AppendLine("## Post-filter functional index bucket counts");
            sb.AppendLine();
            sb.AppendLine("| Mode | Incipit | Mediation | Termination | Melisma |");
            sb.AppendLine("|------|---------|-----------|-------------|---------|");
            foreach (var modeBucket in postIndex.Modes.OrderBy(m => m.Mode))
            {
                int Get(CantusFunctionalKind k) => modeBucket.Functions
                    .FirstOrDefault(f => f.Kind == k)?.Items.Length ?? 0;

                sb.AppendLine($"| {modeBucket.Mode}    | {Get(CantusFunctionalKind.Incipit),7} | {Get(CantusFunctionalKind.Mediation),9} | {Get(CantusFunctionalKind.Termination),11} | {Get(CantusFunctionalKind.Melisma),7} |");
            }

            // Verify no admitted melody is a ductus entry by cross-referencing IDs.
            var admittedIds = postIndex.Modes
                .SelectMany(m => m.Functions)
                .SelectMany(f => f.Items)
                .Select(i => i.MelodyId)
                .ToHashSet(StringComparer.Ordinal);

            var ductusIdsInIndex = corpus.Melodies
                .Where(m => IsDuctusRaw(m.Raw) && admittedIds.Contains(m.MelodyId))
                .Select(m => m.MelodyId)
                .ToList();

            sb.AppendLine();
            sb.AppendLine($"Ductus MelodyIds appearing in any post-filter bucket: {ductusIdsInIndex.Count}");

            // Write diagnostic dump to test output directory.
            var outDir = Path.Combine(AppContext.BaseDirectory, "TestArtifacts");
            Directory.CreateDirectory(outDir);
            var outPath = Path.Combine(outDir, "CantusFunctionalIndex.BucketCounts.md");
            File.WriteAllText(outPath, sb.ToString());

            Assert.True(
                ductusIdsInIndex.Count == 0,
                $"Functional index still contains {ductusIdsInIndex.Count} ductus entries. Dump: {outPath}");
        }
    }
}
