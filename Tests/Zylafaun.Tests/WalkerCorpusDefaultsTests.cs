using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D248/ISS-200 walker-defaults corpus measurement pipeline. These
    /// tests assert mechanics (determinism, scope integrity, sane shares) —
    /// they do NOT pin the measured musical values, which are his to review in
    /// the rendered report before any walker default changes.
    ///
    /// Setting the environment variable ZYLAFAUN_WALKER_DEFAULTS_REPORT to a
    /// file path makes the pipeline test also write the rendered markdown
    /// report there (the mechanism by which the report is produced for his
    /// review).
    /// </summary>
    public class WalkerCorpusDefaultsTests
    {
        // The measurement reads the ONE record type (D294 forty-fourth amendment,
        // 2026-10-24); the compiled-in catalogue is converted into it here.
        private static CantusChantCorpus? Catalogue()
        {
            var catalogue = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            return catalogue == null ? null : CantusChantCorpus.FromCatalogue(catalogue);
        }

        [Fact]
        public void Measure_ProducesGlobalPlusEightModeScopes_AndWritesReportWhenAsked()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WalkerCorpusMeasurementService.Measure(corpus);

            Assert.Equal(9, report.Scopes.Length);
            Assert.Equal("global", report.Scopes[0].Scope);
            for (int mode = 1; mode <= 8; mode++)
                Assert.Equal($"mode {mode}", report.Scopes[mode].Scope);

            // The global scope holds every known-mode melody the modes hold.
            Assert.Equal(
                report.Scopes.Skip(1).Sum(s => s.MelodyCount),
                report.Scopes[0].MelodyCount);
            Assert.True(report.Scopes[0].MelodyCount > 600);

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_WALKER_DEFAULTS_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, WalkerCorpusMeasurementService.RenderMarkdown(report));
        }

        [Fact]
        public void Measure_IsDeterministic()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var a = WalkerCorpusMeasurementService.Measure(corpus);
            var b = WalkerCorpusMeasurementService.Measure(corpus);

            Assert.Equal(
                WalkerCorpusMeasurementService.RenderMarkdown(a),
                WalkerCorpusMeasurementService.RenderMarkdown(b));
        }

        [Fact]
        public void GlobalScope_SharesAreCoherent()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var g = WalkerCorpusMeasurementService.Measure(corpus).Scopes[0];

            // Start-degree counts sum to the melody count.
            Assert.Equal(g.MelodyCount, g.StartDegrees.Sum(t => t.Count));

            // The step is the dominant non-repeat move and its proposed weight
            // carries the anchor.
            Assert.True(g.StepShareOfMoves > 0.5);
            Assert.Equal(3.0, g.ProposedIntervalWeights.Step, 3);
            Assert.True(g.ProposedIntervalWeights.Third < g.ProposedIntervalWeights.Step);
            Assert.True(g.ProposedIntervalWeights.Fourth < g.ProposedIntervalWeights.Third);

            // Figure tables exist for both configured lengths, and coverage is
            // a share.
            foreach (var len in WalkerCorpusMeasurementOptions.Default.FigureLengths)
            {
                Assert.True(g.Figures[len].Length > 0);
                Assert.InRange(g.FigureTableCoverage[len], 0.0, 1.0);
            }

            // Every measurable span category is present in the global scope.
            var categories = g.SpanCategories.Select(c => c.Category).ToHashSet();
            Assert.Contains("Opening", categories);
            Assert.Contains("Terminal", categories);
            Assert.Contains("Body", categories);
        }

        [Fact]
        public void ThinModes_AreMarkedFallbackToGlobal()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var report = WalkerCorpusMeasurementService.Measure(corpus);
            foreach (var s in report.Scopes.Skip(1))
                Assert.Equal(
                    s.MelodyCount >= report.Options.MinMelodiesPerMode,
                    s.Landable);
        }
    }
}
