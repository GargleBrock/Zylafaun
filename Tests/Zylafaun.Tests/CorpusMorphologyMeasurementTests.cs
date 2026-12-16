using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D232 corpus morphology measurement pipeline. These tests assert
    /// mechanics (determinism, span integrity, sane groups) — they do NOT pin
    /// the measured musical values, which are his to review in the rendered
    /// report before any row reaches PhraseStructureLibrary.
    ///
    /// Setting the environment variable ZYLAFAUN_MORPHOLOGY_REPORT to a file
    /// path makes the pipeline test also write the rendered markdown report
    /// there (the mechanism by which the report is produced for his review).
    /// </summary>
    public class CorpusMorphologyMeasurementTests
    {
        // The measurement reads the ONE record type (D294 forty-fourth amendment,
        // 2026-10-24); the compiled-in catalogue is converted into it here.
        private static CantusChantCorpus? Catalogue()
        {
            var catalogue = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            return catalogue == null ? null : CantusChantCorpus.FromCatalogue(catalogue);
        }

        [Fact]
        public void Segmenter_SpansPartitionEveryMelody()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var options = CorpusMeasurementOptions.Default;
            var table = CadenceDetectionTable.CreateDefault();
            foreach (var melody in corpus.Records
                .Where(m => m.IsFullMelody() && m.Mode >= 1 && m.Mode <= 8
                    && !m.DegreesFromFinal.IsDefaultOrEmpty)
                .Take(300))
            {
                var spans = MorphologyCorpusPhraseSegmenter.Segment(melody, options, table);
                // Spans cover the melody exactly once, in order.
                int expected = 0;
                foreach (var span in spans)
                {
                    foreach (int idx in span.NoteIndices)
                    {
                        Assert.Equal(expected, idx);
                        expected++;
                    }
                }
                Assert.Equal(melody.DegreesFromFinal.Length, expected);
                Assert.All(spans, s => Assert.True(s.NoteIndices.Length > 0));
            }
        }

        [Fact]
        public void Measure_IsDeterministic()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var first = CorpusTemplateRowMeasurementService.Measure(corpus);
            var second = CorpusTemplateRowMeasurementService.Measure(corpus);

            Assert.Equal(
                CorpusTemplateRowMeasurementService.RenderMarkdown(first),
                CorpusTemplateRowMeasurementService.RenderMarkdown(second));
        }

        /// <summary>
        /// The drift guard for the D232 library write (approved 2026-08-25): the
        /// four corpus-measured rows in <c>PhraseStructureLibrary</c> must equal
        /// what the pipeline measures today, dimension by dimension (except
        /// Boundary, which the pipeline pins rather than measures — the library
        /// keeps hand values there), plus sequence, band, and anchors. A knob or
        /// corpus change that moves the measurement turns this red, forcing a
        /// deliberate re-approval instead of silent drift.
        /// </summary>
        [Fact]
        public void Library_MeasuredRows_MatchThePipelineOutput()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = CorpusTemplateRowMeasurementService.Measure(corpus);
            var rows = Zylafaun.Services.Generators.GregorianChant.Structure.Morphology
                .PhraseStructureLibrary.Rows;

            var pairs = new (CantusGenre Genre,
                Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.TemplateRow Row)[]
            {
                (CantusGenre.Alleluia, rows.First(r =>
                    r.Baseline.Preset == Services.Generators.GregorianChant.Structure.Morphology.MorphologyPresetKind.MelismaticRefrain)),
                (CantusGenre.Hymn, rows.First(r =>
                    r.Baseline.Preset == Services.Generators.GregorianChant.Structure.Morphology.MorphologyPresetKind.PatternedRepetition)),
                (CantusGenre.Antiphon, rows.First(r =>
                    r.Baseline.Preset == Services.Generators.GregorianChant.Structure.Morphology.MorphologyPresetKind.CompactModal)),
                (CantusGenre.BenedicamusDomino, rows.First(r =>
                    r.Baseline.CorpusGenre == Services.Generators.GregorianChant.Corpus.CorpusGenreTag.BenedicamusDomino)),
            };

            foreach (var (genre, row) in pairs)
            {
                var measured = report.Rows.FirstOrDefault(r => r.Genre == genre);
                Assert.True(measured is not null, $"{genre}: the pipeline proposes no row");

                foreach (var (dimension, expected) in new (string, string)[]
                {
                    ("Density", row.Baseline.Density.ToString()),
                    ("Ambitus", row.Baseline.Ambitus.ToString()),
                    ("Contour", row.Baseline.Contour.ToString()),
                    ("Recitation", row.Baseline.Recitation.ToString()),
                    ("Cadence", row.Baseline.Cadence.ToString()),
                    ("Ornament", row.Baseline.Ornament.ToString()),
                    ("Formula", row.Baseline.Formula.ToString()),
                    // Boundary deliberately excluded: unmeasured, hand values kept.
                    ("Repetition", row.Baseline.Repetition.ToString()),
                    ("Mode", row.Baseline.Mode.ToString()),
                })
                {
                    Assert.True(measured!.Dimensions[dimension].Value == expected,
                        $"{genre} {dimension}: library says {expected}, pipeline measures {measured.Dimensions[dimension].Value}");
                }

                Assert.True(measured!.BaseSequence.SequenceEqual(row.PhraseSequence),
                    $"{genre} sequence: library {string.Join("→", row.PhraseSequence)}, pipeline {string.Join("→", measured.BaseSequence)}");
                Assert.True(measured.MinPhrases == row.MinPhrases && measured.MaxPhrases == row.MaxPhrases,
                    $"{genre} band: library {row.MinPhrases}–{row.MaxPhrases}, pipeline {measured.MinPhrases}–{measured.MaxPhrases}");
                Assert.True(measured.SignatureAnchors.SequenceEqual(row.SignaturePhrases),
                    $"{genre} anchors: library [{string.Join(",", row.SignaturePhrases)}], pipeline [{string.Join(",", measured.SignatureAnchors)}]");
            }
        }

        [Fact]
        public void Measure_ProposesRowsForTheLargeGenres_AndWritesReportWhenAsked()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = CorpusTemplateRowMeasurementService.Measure(corpus);

            // Written first so a failing assertion still leaves the evidence.
            string? reportPath = Environment.GetEnvironmentVariable("ZYLAFAUN_MORPHOLOGY_REPORT");
            if (!string.IsNullOrWhiteSpace(reportPath))
            {
                File.WriteAllText(reportPath,
                    CorpusTemplateRowMeasurementService.RenderMarkdown(report));
            }

            Assert.True(report.MeasuredMelodies > 1000,
                $"expected >1000 measured melodies, got {report.MeasuredMelodies}");
            // The genres holding ≥ MinMelodiesPerRow FULL melodies. Kyrie,
            // Sanctus, Agnus Dei, and Gloria hold only ~10-note incipit tokens
            // and can propose no row.
            var genres = report.Rows.Select(r => r.Genre).ToHashSet();
            Assert.Contains(CantusGenre.Alleluia, genres);
            Assert.Contains(CantusGenre.Hymn, genres);
            Assert.Contains(CantusGenre.BenedicamusDomino, genres);
            Assert.Contains(CantusGenre.Antiphon, genres);
            Assert.DoesNotContain(CantusGenre.Kyrie, genres);

            foreach (var row in report.Rows)
            {
                Assert.True(row.MelodyCount >= report.Options.MinMelodiesPerRow);
                Assert.True(row.BaseSequence.Length >= 2,
                    $"{row.Genre}: base sequence has {row.BaseSequence.Length} kinds");
                Assert.True(row.MinPhrases >= 2 && row.MaxPhrases >= row.MinPhrases,
                    $"{row.Genre}: band {row.MinPhrases}–{row.MaxPhrases}");
                Assert.Equal(10, row.Dimensions.Count);
            }
        }
    }
}
