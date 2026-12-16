using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

namespace Zylafaun.Tests
{
    /// <summary>
    /// ISS-189 mechanics: the engine and the calibration harness. These tests
    /// pin alignment and determinism, NOT the musical numbers — the calibration
    /// table goes to him, and he rules which classes count.
    ///
    /// Setting ZYLAFAUN_FLAT_CALIBRATION to a file path makes the harness test
    /// write the rendered markdown calibration report there.
    /// </summary>
    public class FlatInferenceCalibrationTests
    {
        [Fact]
        public void StrippingMarks_NeverChangesNoteEmission()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            foreach (var m in corpus.Melodies)
            {
                if (string.IsNullOrWhiteSpace(m.Raw)) continue;
                // Reference from a FRESH parse of the original: the stored
                // snapshot of the four punctuated-clef entries is still empty.
                var reference = CantusMelodyParser.Parse(m.MelodyId, m.Mode, m.Raw, m.Genre);
                var stripped = CantusMelodyParser.Parse(
                    m.MelodyId, m.Mode, FlatInferenceCalibration.StripFlatMarks(m.Raw), m.Genre);
                Assert.True(stripped.RelativeSteps.SequenceEqual(reference.RelativeSteps),
                    $"{m.MelodyId}: stripping flat marks changed the degree emission");
            }
        }

        [Fact]
        public void Infer_ReportsEveryBNote_AndOnlyBNotes()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            foreach (var m in corpus.Melodies.Where(m => m.IsFullMelody()
                && !string.IsNullOrWhiteSpace(m.Raw)).Take(400))
            {
                int final = m.Mode switch
                {
                    1 or 2 => 3, 3 or 4 => 4, 5 or 6 => 5, 7 or 8 => 6, _ => 3
                };
                int bCount = m.RelativeSteps.Count(d => (((d + final) % 7) + 7) % 7 == 1);

                var inferred = FlatInferenceEngine.Infer(m);
                Assert.Equal(bCount, inferred.Length);
                Assert.All(inferred, b =>
                    Assert.Equal(1, (((m.RelativeSteps[b.NoteIndex] + final) % 7) + 7) % 7));
            }
        }

        [Fact]
        public void Strong_RequiresAFigure_AndCountsAsInferredFlat()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            foreach (var m in corpus.Melodies.Where(m => m.IsFullMelody()
                && !string.IsNullOrWhiteSpace(m.Raw)).Take(400))
            {
                foreach (var b in FlatInferenceEngine.Infer(m))
                {
                    if (b.Class == FlatInferenceClass.Strong)
                        Assert.True(b.Evidence.HasFlag(FlatEvidence.TritoneLeap)
                            || b.Evidence.HasFlag(FlatEvidence.OutlinedTritone)
                            || b.Evidence.HasFlag(FlatEvidence.UpperNeighborAboveLa));
                    // D233: Strong is the consumed class; nothing below it counts.
                    Assert.Equal(b.Class == FlatInferenceClass.Strong,
                        b.Class.CountsAsInferredFlat());
                }
            }
        }

        [Fact]
        public void Calibration_RunsDeterministically_AndWritesReportWhenAsked()
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus == null) return;

            var report = FlatInferenceCalibration.Run(corpus);

            string? path = Environment.GetEnvironmentVariable("ZYLAFAUN_FLAT_CALIBRATION");
            if (!string.IsNullOrWhiteSpace(path))
            {
                File.WriteAllText(path, FlatInferenceCalibration.RenderMarkdown(report));
            }

            Assert.True(report.MarkedEntries >= 100,
                $"expected >=100 marked entries, got {report.MarkedEntries}");
            Assert.True(report.MarkedFlats > 0 && report.BNotes >= report.MarkedFlats);
            Assert.Equal(5, report.RuleLines.Length);
            Assert.Equal(2, report.ClassLines.Length);

            var again = FlatInferenceCalibration.Run(corpus);
            Assert.Equal(
                FlatInferenceCalibration.RenderMarkdown(report),
                FlatInferenceCalibration.RenderMarkdown(again));
        }
    }
}
