using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The word-morphology library (D294 eighty-eighth amendment): the shipped versions read
    /// and hold their fingerprints, an edited table is caught, the newest version still
    /// matches what the measurement gives, and a development run writes a new version when
    /// <see cref="WordMorphologyLibraryBuilder.OutputPathVariable"/> names its file.
    /// </summary>
    public class WordMorphologyLibraryTests
    {
        private static readonly string[] CatalogueKinds =
            ["Initium", "Tenor", "Body", "Mediatio", "Termination", "InternalTermination", "InternalMelisma", "ChainedMelisma", "Cauda"];

        private static readonly string[] FolderKinds =
            ["WideBody", "HighOpening", "ConjunctiveClosure", "SoftDescentClosure", "FinalisLandingClosure", "EmphaticFinalisLandingClosure"];

        private static WordMorphologyLibrary Newest()
        {
            int? newest = WordMorphologyLibraryStore.NewestVersion();
            Assert.NotNull(newest);
            var read = WordMorphologyLibraryStore.Read(newest.Value);
            Assert.Null(read.Problem);
            return read.Library!;
        }

        [Fact]
        public void EveryKeptVersion_Reads_AndHoldsItsFingerprint()
        {
            var kept = WordMorphologyLibraryStore.KeptVersions();
            Assert.NotEmpty(kept);
            foreach (int v in kept)
            {
                var read = WordMorphologyLibraryStore.Read(v);
                Assert.True(read.Problem is null, $"version {v}: {read.Problem}");
                Assert.Equal(v, read.Library!.Version);
            }
        }

        [Fact]
        public void TheNewestVersion_HasARowForEveryMeasuredKind()
        {
            var lib = Newest();
            foreach (string kind in CatalogueKinds.Concat(FolderKinds))
                Assert.Contains(lib.Rows, r => r.Kind == kind && r.Mode == 0);

            var amen = Assert.Single(lib.Rows, r => r.Kind == "EmphaticFinalisLandingClosure");
            Assert.Equal(0, amen.Mode);
            Assert.NotEmpty(amen.Figures);
            Assert.All(lib.Rows.SelectMany(r => r.Figures), f => Assert.InRange(f.Degrees.Length, 1, 12));

            // Rows are kept in one order (kind, then mode), so the fingerprint is stable.
            var ordered = lib.Rows.OrderBy(r => r.Kind, StringComparer.Ordinal).ThenBy(r => r.Mode).ToList();
            Assert.Equal(ordered, lib.Rows);
        }

        [Fact]
        public void TheCadenceRows_CarryTheGregorianClosingFigures()
        {
            // Ninety-third amendment: the three-note closing figures, mode by mode, from the final.
            var lib = Newest();
            string[] cadenceKinds = ["Mediatio", "Termination", "InternalTermination"];
            foreach (var kind in cadenceKinds)
                for (int mode = 1; mode <= 8; mode++)
                {
                    var row = Assert.Single(lib.Rows, r => r.Kind == kind && r.Mode == mode);
                    Assert.NotEmpty(row.Figures);
                    Assert.Equal("final", row.FiguresCountedFrom);
                    Assert.All(row.Figures, f => Assert.Equal(3, f.Degrees.Length));
                    if (kind != "Mediatio") Assert.All(row.Figures, f => Assert.Equal(0, f.Degrees[^1]));
                }
            Assert.All(lib.Rows.Where(r => r.Mode == 0 && cadenceKinds.Contains(r.Kind)), r => Assert.Empty(r.Figures));
        }

        [Fact]
        public void TheShapeTables_AddUpToTheRowsWords()
        {
            var lib = Newest();
            foreach (var row in lib.Rows.Where(r => CatalogueKinds.Contains(r.Kind)))
            {
                // Every word of two or more notes has one first move, counted on the line "none";
                // every word adds once to its length band's ambitus table and once to the contour.
                double firstMoves = row.Shapes.MoveAfterMove[0].Sum(c => c.Weight);
                double ambitus = row.Shapes.AmbitusByLengthBand.Sum(b => b.Sum(c => c.Weight));
                double contour = row.Shapes.ContourByRangeGroup.Sum(g => g.Sum());
                Assert.Equal(row.Units, ambitus, 6);
                Assert.Equal(row.Units, contour, 6);
                Assert.InRange(firstMoves, 0, row.Units);
                Assert.Equal(6, row.Shapes.MoveAfterMove.Length);
                Assert.Equal(3, row.Shapes.ContourByRangeGroup.Length);
                // Within a step every word is Level (the contour rule's first case).
                Assert.All(row.Shapes.ContourByRangeGroup[0].Skip(1), w => Assert.Equal(0, w));
            }
        }

        [Fact]
        public void AnEditedTable_IsCaughtByTheFingerprint()
        {
            int newest = WordMorphologyLibraryStore.NewestVersion()!.Value;
            string source = Path.Combine(WordMorphologyLibraryStore.DefaultFolder, WordMorphologyLibraryStore.FileNameOf(newest));
            string folder = Path.Combine(Path.GetTempPath(), "zylafaun-wml-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string json = File.ReadAllText(source);
                // Change the first table weight in the file by one: the first [value,weight] pair.
                var m = Regex.Match(json, @"\[-?\d+,(\d+)");
                Assert.True(m.Success);
                string edited = json.Substring(0, m.Groups[1].Index)
                    + (int.Parse(m.Groups[1].Value) + 1)
                    + json.Substring(m.Groups[1].Index + m.Groups[1].Length);
                File.WriteAllText(Path.Combine(folder, WordMorphologyLibraryStore.FileNameOf(newest)), edited);

                var read = WordMorphologyLibraryStore.Read(newest, folder);
                Assert.Null(read.Library);
                Assert.Contains("fingerprint", read.Problem);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Fact]
        public void AMissingVersion_IsReportedNotRead()
        {
            var read = WordMorphologyLibraryStore.Read(999_999);
            Assert.Null(read.Library);
            Assert.NotNull(read.Problem);
        }

        /// <summary>
        /// The newest shipped version is what the measurement gives today. When this fails,
        /// the measurement has changed: write a NEW version (the development run below) and
        /// keep the old file — never edit a shipped one.
        /// </summary>
        [Fact]
        public void TheNewestVersion_MatchesTheMeasurement_AndADevelopmentRunWritesANewVersion()
        {
            var folder = CantusDatabaseCorpusFolder.TryLoad();
            if (folder == null) return; // the corpus folder is not on this machine
            var catalogue = CantusChantCorpus.FromCatalogue(CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus()!);

            string? path = Environment.GetEnvironmentVariable(WordMorphologyLibraryBuilder.OutputPathVariable);
            if (!string.IsNullOrEmpty(path))
            {
                var m = Regex.Match(Path.GetFileName(path), @"^word-morphology-library-v(\d+)\.json$");
                Assert.True(m.Success, "the output file must be named word-morphology-library-v{N}.json");
                var built = WordMorphologyLibraryBuilder.Build(catalogue, folder, int.Parse(m.Groups[1].Value),
                    accents: GregoBaseAccentList.TryLoad());
                File.WriteAllText(path, WordMorphologyLibraryBuilder.Serialize(built));
                return;
            }

            var lib = Newest();
            // D462 fourth amendment: the syllable tables read the books' accents from the GregoBase
            // corpus, which lives outside every tree as the Cantus folder does.
            var accents = GregoBaseAccentList.TryLoad();
            var rebuilt = WordMorphologyLibraryBuilder.Build(catalogue, folder, lib.Version, accents: accents);
            Assert.Equal(lib.Fingerprint, rebuilt.Fingerprint);
            // D294 ninety-seventh amendment: the register tables too.
            Assert.Equal(lib.RegisterFingerprint, rebuilt.RegisterFingerprint);
            // D462 fourth amendment: and the syllable tables, where the accent list is on this machine.
            if (accents is not null) Assert.Equal(lib.SyllablesFingerprint, rebuilt.SyllablesFingerprint);
        }
    }
}
