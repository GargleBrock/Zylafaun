using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The ISS-226 Phase-1 word-morphology measurement pipeline (D294 first
    /// amendment). These tests assert mechanics (determinism, population
    /// coherence, sane statistics machinery) — they do NOT pin the measured
    /// musical values, which are his to review in the rendered report before
    /// anything builds on them.
    ///
    /// Setting the environment variable ZYLAFAUN_WORD_MORPHOLOGY_REPORT to a
    /// file path makes the pipeline test also write the rendered markdown
    /// report there (the mechanism by which the report is produced for his
    /// review).
    /// </summary>
    public class WordMorphologyMeasurementTests
    {
        // The measurement reads the ONE record type (D294 forty-fourth amendment,
        // 2026-10-24); the compiled-in catalogue is converted into it here.
        private static CantusChantCorpus? Catalogue()
        {
            var catalogue = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            return catalogue == null ? null : CantusChantCorpus.FromCatalogue(catalogue);
        }

        private static CantusChantRecord Rec(string id, string genre, int mode, string raw, ImmutableArray<int> degrees)
            => CantusChantRecord.FromCatalogueEntry(new CantusMelodyEntry(id, genre, mode, raw, degrees));

        [Fact]
        public void Measure_ProducesRowsForMeasurableKinds_AndWritesReportWhenAsked()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);

            // Every measurable kind renders a global row plus the eight mode
            // rows plus the mode-0 annex.
            foreach (string kind in new[]
            {
                "Initium", "Tenor", "Body", "Mediatio", "InternalTermination",
                "InternalMelisma", "ChainedMelisma", "Termination", "Cauda", "TerminalMelismaAppendage"
            })
            {
                var rows = report.Rows.Where(r => r.Kind == kind).ToList();
                Assert.Equal(10, rows.Count);
                Assert.Equal("global", rows[0].Scope);
                for (int mode = 1; mode <= 8; mode++)
                    Assert.Equal($"mode {mode}", rows[mode].Scope);
                Assert.Equal("mode 0 annex", rows[9].Scope);

                // The global row pools exactly the eight mode rows.
                Assert.Equal(
                    rows.Skip(1).Take(8).Sum(r => r.UnitCount),
                    rows[0].UnitCount);
            }

            // The positional kinds actually populated.
            Assert.True(report.Rows.First(r => r.Kind == "Initium" && r.Scope == "global").UnitCount > 300);
            Assert.True(report.Rows.First(r => r.Kind == "Termination" && r.Scope == "global").UnitCount > 300);

            // Post-D295 the stored corpus is complete against the current
            // parser: no entry's fresh reparse may exceed its stored degrees.
            Assert.Equal(0, report.TruncatedExcluded);

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_WORD_MORPHOLOGY_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, WordMorphologyMeasurementService.RenderMarkdown(report));
        }

        [Fact]
        public void Measure_IsDeterministic()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var a = WordMorphologyMeasurementService.Measure(corpus);
            var b = WordMorphologyMeasurementService.Measure(corpus);

            Assert.Equal(
                WordMorphologyMeasurementService.RenderMarkdown(a),
                WordMorphologyMeasurementService.RenderMarkdown(b));
        }

        [Fact]
        public void Classification_UnitsStayInsideTheirMelody_AndSharesAreCoherent()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);

            foreach (var row in report.Rows)
            {
                Assert.True(row.MelodyCount <= row.UnitCount || row.UnitCount == 0);
                foreach (var bucket in row.ContourCounts)
                    Assert.True(bucket.Count >= 0);
                long contourTotal = row.ContourCounts.Sum(b => b.Count);
                Assert.Equal(row.UnitCount, contourTotal);
                Assert.InRange(row.RepercussionShare, 0.0, 1.0);
                Assert.InRange(row.TopShapeCoverage, 0.0, 1.0);
            }

            // C6 sanity: the interior-mark terminals land on the final for the
            // clear majority of scanned melodies (they are complete in Raw).
            if (report.InteriorMarkTerminalCount > 0)
                Assert.True(report.InteriorMarkTerminalOnFinal * 2 > report.InteriorMarkTerminalCount);
        }

        [Fact]
        public void Classification_InteriorFinalCloses_AreInternalTerminations_NotMediatios()
        {
            // D294 eleventh amendment (2026-10-18): a Mediatio never lands on
            // the final; an interior cadence-matched word that does is a
            // Termination unit interior to its melody, rendered as the
            // InternalTermination row. On the corpus: every InternalTermination
            // exit is the final, no Mediatio exit is, and the two rows together
            // are exactly the interior cadence-matched morphemes.
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);
            var mediatio = report.Rows.First(r => r.Kind == "Mediatio" && r.Scope == "global");
            var interior = report.Rows.First(r => r.Kind == "InternalTermination" && r.Scope == "global");

            Assert.True(mediatio.UnitCount > 0);
            Assert.True(interior.UnitCount > 0);
            Assert.DoesNotContain(mediatio.ExitHistogram, b => b.Value == 0);
            Assert.All(interior.ExitHistogram, b => Assert.Equal(0, b.Value));
            Assert.Equal("own landing", interior.EntryAnchorName);
            Assert.Equal("final", interior.ExitAnchorName);

            Assert.Equal(interior.UnitCount, report.InteriorCadenceLandingsOnFinal);
            Assert.Equal(mediatio.UnitCount,
                report.InteriorCadenceLandingsOnTenor + report.InteriorCadenceLandingsElsewhere);
        }

        [Fact]
        public void CadenceCellIndex_AgreesWithTheRows_AndWritesWhenAsked()
        {
            // His order 2026-10-21: every distinct Mediatio and Termination
            // shape by mode with its occurrences, and per-mode totals. The
            // totals must be the rows' own unit counts (same population, same
            // classification). Setting ZYLAFAUN_CADENCE_CELL_INDEX to a path
            // writes the rendered index there, with the authored cells checked
            // against it.
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);
            var index = CadenceCellIndexService.Build(corpus);
            Assert.Equal(8, index.Modes.Length);
            for (int mode = 1; mode <= 8; mode++)
            {
                var m = index.Modes[mode - 1];
                Assert.Equal(mode, m.Mode);
                Assert.Equal(report.Rows.First(r => r.Kind == "Mediatio" && r.Scope == $"mode {mode}").UnitCount, m.Mediatio.Units);
                Assert.Equal(report.Rows.First(r => r.Kind == "Termination" && r.Scope == $"mode {mode}").UnitCount, m.Termination.Units);
                Assert.Equal(report.Rows.First(r => r.Kind == "InternalTermination" && r.Scope == $"mode {mode}").UnitCount, m.InteriorTermination.Units);
                foreach (var kind in new[] { m.Mediatio, m.Termination, m.InteriorTermination })
                {
                    // Most frequent first; the last-N lists hold at most the
                    // kind's cadences and only N-note shapes.
                    Assert.True(kind.Words.Zip(kind.Words.Skip(1)).All(p => p.First.Count >= p.Second.Count));
                    Assert.True(kind.Last3.Sum(e => e.Count) <= kind.Units);
                    Assert.True(kind.Last4.Sum(e => e.Count) <= kind.Last3.Sum(e => e.Count));
                    Assert.All(kind.Last3, e => Assert.Equal(3, e.Degrees.Length));
                    Assert.All(kind.Last4, e => Assert.Equal(4, e.Degrees.Length));
                }
            }

            // A cell with repercussion counts sounds its repeats.
            var cell = new Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic.SyllableCell
            {
                FinalRelative = ImmutableArray.Create(4, 3, 4),
                RepercussionCounts = ImmutableArray.Create(2, 1, 1)
            };
            Assert.Equal(new[] { 4, 4, 3, 4 }, CadenceCellIndexService.SoundingDegreesOf(cell));

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_CADENCE_CELL_INDEX");
            if (!string.IsNullOrEmpty(path))
            {
                var catalog = new Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic.FunctionalCellSetStore().LoadAllMerged();
                File.WriteAllText(path, CadenceCellIndexService.RenderMarkdown(index, catalog));
            }
        }

        [Fact]
        public void Population_CutIncipits_AreExcludedByDefault()
        {
            // D294 thirty-fifth amendment (2026-10-23): a Schlager Alleluia
            // string that filled its 51-character incipit field (fewer than 5
            // trailing dashes) may stop inside its jubilus and leaves every
            // row; a padded string is complete and stays. The rule never
            // touches an id outside the Schlager prefix.
            var cut = Rec("msch999", "Al", 0,
                "g--ghk--kjjh--klkghggfgghggfhhkhijgghggfghijhhg----", ImmutableArray.Create(0, 1, 2));
            var padded = Rec("msch998", "Al", 0,
                "a--ccd--dcdef--edffegfefedfhghgefegfde--------------", ImmutableArray.Create(0, 1, 2));
            var office = Rec("001216m1", "A", 1,
                "d--d--f---d--dC---f--g---ffh--h--5", ImmutableArray.Create(0, 1, 2));
            Assert.True(CorpusTruncationScan.IsCutIncipit(cut, "msch", 5));
            Assert.False(CorpusTruncationScan.IsCutIncipit(padded, "msch", 5));
            Assert.False(CorpusTruncationScan.IsCutIncipit(office, "msch", 5));

            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);
            Assert.True(report.CutIncipitsExcluded > 0);
            var kept = WordMorphologyMeasurementService.Measure(corpus,
                WordMorphologyMeasurementOptions.Default with { ExcludeCutIncipits = false });
            Assert.Equal(0, kept.CutIncipitsExcluded);
            Assert.Equal(report.ModeZeroMeasured + report.CutIncipitsExcluded, kept.ModeZeroMeasured);
            Assert.Equal(report.KnownModeMeasured, kept.KnownModeMeasured);
        }

        [Fact]
        public void Population_OffFinalEndings_AreExcludedByDefault()
        {
            // D294 twenty-sixth amendment (2026-10-21): a known-mode melody whose
            // last note is not the modal final leaves every row (default on),
            // so every Termination exit is the final; with the switch off the
            // off-final endings are back and counted as 0 excluded.
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WordMorphologyMeasurementService.Measure(corpus);
            Assert.True(report.OffFinalExcluded > 0);
            var termination = report.Rows.First(r => r.Kind == "Termination" && r.Scope == "global");
            Assert.All(termination.ExitHistogram, b => Assert.Equal(0, b.Value));

            var kept = WordMorphologyMeasurementService.Measure(corpus,
                WordMorphologyMeasurementOptions.Default with { ExcludeOffFinalEndings = false });
            Assert.Equal(0, kept.OffFinalExcluded);
            var keptTermination = kept.Rows.First(r => r.Kind == "Termination" && r.Scope == "global");
            Assert.True(keptTermination.UnitCount > termination.UnitCount);
            Assert.Contains(keptTermination.ExitHistogram, b => b.Value != 0);
        }

        [Fact]
        public void Classification_InteriorCadenceOnTheFinal_IsAnInteriorTermination()
        {
            // Mode 1 (final = d, tenor degree 4 = h), five text words:
            // [d f g h] [h g f e d] [f g h] [h g h] [h g f e d].
            // Word 1 ends the first span (9 notes) with the stepwise descent
            // 2-1-0 onto the final: an interior cadence cut landing ON the
            // final, so it is an interior Termination, not a Mediatio. Word 3
            // ends its span (6 notes) with 3-4, the stepwise ascent to the
            // tenor: a Mediatio landing on the tenor. Word 4 is the terminal
            // Termination (5 notes, above the tail-fold floor).
            var entry = Rec("g2", "", 1,
                "d--f--g--h---h--g--f--e--d---f--g--h---h--g--h---h--g--f--e--d",
                ImmutableArray.Create(0, 2, 3, 4, 4, 3, 2, 1, 0, 2, 3, 4, 4, 3, 4, 4, 3, 2, 1, 0));

            var classified = CorpusMorphemeKindClassifier.Classify(
                entry, WordMorphologyMeasurementOptions.Default,
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault());

            var interior = Assert.Single(classified.Units,
                u => u.Kind == MelodicSegmentKind.Termination && u.Interior);
            Assert.Equal(new[] { 4, 5, 6, 7, 8 }, interior.NoteIndices);

            var mediatio = Assert.Single(classified.Units, u => u.Kind == MelodicSegmentKind.Mediatio);
            Assert.False(mediatio.Interior);
            Assert.Equal(14, mediatio.NoteIndices[^1]);
            Assert.Equal(4, entry.DegreesFromFinal[mediatio.NoteIndices[^1]]);

            var terminal = Assert.Single(classified.Units,
                u => u.Kind == MelodicSegmentKind.Termination && !u.Interior);
            Assert.Equal(19, terminal.NoteIndices[^1]);
        }

        [Fact]
        public void Classification_Melismas_AreSyllableOverlays_AndChainsCrossWords()
        {
            // D294 fifteenth to twenty-second amendments (2026-10-19). Mode 1,
            // syllable lengths 1,1 | 6,1 | 4 | 4,1 | 1,1 (words split by "---"):
            // the 6-note syllable is an InternalMelisma unit of its own notes,
            // not its word; the two 4-note syllables either side of a word
            // boundary are one interior ChainedMelisma; the lone 6 is no chain.
            var interiorChain = Rec("m1", "", 1,
                "d--f---ghgfef--g---fgfe---dfed--f---e--d",
                ImmutableArray.Create(0, 2, 3, 4, 3, 2, 1, 2, 3, 2, 3, 2, 1, 0, 2, 1, 0, 2, 1, 0));
            var units = CorpusMorphemeKindClassifier.Classify(
                interiorChain, WordMorphologyMeasurementOptions.Default,
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault()).Units;

            var melisma = Assert.Single(units,
                u => u.Kind == MelodicSegmentKind.InternalMelisma && u.ChainPosition is null);
            Assert.Equal(new[] { 2, 3, 4, 5, 6, 7 }, melisma.NoteIndices);
            var chain = Assert.Single(units, u => u.ChainPosition is not null);
            Assert.Equal(Enumerable.Range(9, 8), chain.NoteIndices);
            Assert.Equal(2, chain.SyllableCount);
            Assert.Equal(MelismaChainPosition.Interior, chain.ChainPosition);

            // Raising the member threshold to 6 leaves no chain.
            var strict = CorpusMorphemeKindClassifier.Classify(
                interiorChain, WordMorphologyMeasurementOptions.Default with { ChainedMelismaMinSyllableNotes = 6 },
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault());
            Assert.DoesNotContain(strict.Units, u => u.ChainPosition is not null);

            // A chain whose last syllable is the melody's last is EndsMelody,
            // and that last syllable (6 notes) is not an InternalMelisma.
            var endingChain = Rec("m2", "", 1,
                "d--f---ghgfef--g---e--dfed--fgfedd",
                ImmutableArray.Create(0, 2, 3, 4, 3, 2, 1, 2, 3, 1, 0, 2, 1, 0, 2, 3, 2, 1, 0, 0));
            var ending = CorpusMorphemeKindClassifier.Classify(
                endingChain, WordMorphologyMeasurementOptions.Default,
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault()).Units;
            Assert.Single(ending, u => u.Kind == MelodicSegmentKind.InternalMelisma && u.ChainPosition is null);
            var last = Assert.Single(ending, u => u.ChainPosition is not null);
            Assert.Equal(MelismaChainPosition.EndsMelody, last.ChainPosition);
            Assert.Equal(Enumerable.Range(10, 10), last.NoteIndices);
        }

        [Fact]
        public void Classification_InitiumUnit_ExtendsToFirstTenorContact()
        {
            // Mode 1 (final = d, tenor degree 4 = h). Morphemes:
            // [d f] [g h g] [f] [h h h g] [f e d].
            // The first note on the axis (degree 4) sits in morpheme 1, and
            // the recitational run at morpheme 3 becomes a Tenor unit, so the
            // Initium unit spans morphemes 0..1 (5 notes); morpheme 2 is
            // interior; morpheme 4 is the Termination.
            var entry = Rec("g1", "", 1,
                "d--f---g--h--g---f---h--h--h--g---f--e--d",
                ImmutableArray.Create(0, 2, 3, 4, 3, 2, 4, 4, 4, 3, 2, 1, 0));

            var classified = CorpusMorphemeKindClassifier.Classify(
                entry, WordMorphologyMeasurementOptions.Default,
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault());

            var initium = classified.Units.Single(u => u.Kind == MelodicSegmentKind.Initium);
            Assert.Equal(5, initium.NoteIndices.Length);
            Assert.Equal(0, initium.NoteIndices[0]);

            // With the extension off, the Initium is the first morpheme alone.
            var single = CorpusMorphemeKindClassifier.Classify(
                entry, WordMorphologyMeasurementOptions.Default with { InitiumUnitExtendsToTenorContact = false },
                CorpusMeasurementOptions.Default, CadenceDetectionTable.CreateDefault());
            Assert.Equal(2, single.Units.Single(u => u.Kind == MelodicSegmentKind.Initium).NoteIndices.Length);
        }

        [Fact]
        public void StatisticsMachinery_MatchesKnownChiSquareValues_AndHolmIsMonotone()
        {
            // Chi-square survival at classic critical values.
            Assert.Equal(0.05, ModeDependenceStatistics.ChiSquareSurvival(3.841, 1), 3);
            Assert.Equal(0.05, ModeDependenceStatistics.ChiSquareSurvival(11.070, 5), 3);
            Assert.Equal(1.0, ModeDependenceStatistics.ChiSquareSurvival(0.0, 4), 6);

            // Holm: adjusted values are monotone over the sorted raw p's and
            // never smaller than the raw p.
            var raw = new[] { 0.01, 0.20, 0.03, double.NaN, 0.04 };
            var adjusted = ModeDependenceStatistics.HolmAdjust(raw);
            Assert.True(double.IsNaN(adjusted[3]));
            Assert.True(adjusted[0] >= raw[0]);
            Assert.True(adjusted[2] >= raw[2]);
            Assert.True(adjusted[1] >= adjusted[4] && adjusted[4] >= adjusted[2] && adjusted[2] >= adjusted[0]);

            // A flagrant difference tests significant; identical counts do not.
            var flat = new long[] { 50, 50, 50, 50 };
            var skew = new long[] { 5, 5, 5, 185 };
            var same = ModeDependenceStatistics.Test(flat, flat, 5.0);
            var diff = ModeDependenceStatistics.Test(skew, flat, 5.0);
            Assert.NotNull(same);
            Assert.NotNull(diff);
            Assert.True(same!.PValue > 0.99);
            Assert.True(diff!.PValue < 0.0001);
            Assert.True(diff.CramersV > 0.3);
        }
    }
}
