using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D248 validation report: the reshaped walker's OUTPUT statistics
    /// measured against the same corpus statistics the defaults were landed
    /// from. Setting ZYLAFAUN_WALKER_VALIDATION_REPORT to a file path writes
    /// the rendered markdown there. The one assertion is a loose sanity band —
    /// the musical judgment of the numbers is his.
    /// </summary>
    [Collection("WalkerGolden")] // reads the ambient dials — keep serial
    public class WalkerCorpusValidationTests
    {
        // The measurement reads the ONE record type (D294 forty-fourth amendment,
        // 2026-10-24); the compiled-in catalogue is converted into it here.
        private static CantusChantCorpus? Catalogue()
        {
            var catalogue = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            return catalogue == null ? null : CantusChantCorpus.FromCatalogue(catalogue);
        }

        [Fact]
        public void WalkerOutput_TracksTheCorpusStatistics()
        {
            var corpus = Catalogue();
            if (corpus == null) return;

            var corpusReport = WalkerCorpusMeasurementService.Measure(corpus);
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.AppendLine("# Walker validation — output statistics vs the corpus (D248)");
            sb.AppendLine();
            sb.AppendLine("Sampled with the landed defaults: 200 seeds per (mode, kind) for the");
            sb.AppendLine("Opening, Tenor, and Termination kinds, 8-note words, ambient dials at");
            sb.AppendLine("their defaults. Corpus columns are the global scope of");
            sb.AppendLine("WALKER_CORPUS_DEFAULTS.md. Regenerate: run this test with env");
            sb.AppendLine("ZYLAFAUN_WALKER_VALIDATION_REPORT=<path>.");
            sb.AppendLine();
            sb.AppendLine("| mode | walker step share | corpus | walker third share | corpus | opening-figure share | corpus coverage | tenor-word axis share | dial |");
            sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|---:|");

            double globalWalkerStep = 0;
            var corpusGlobal = corpusReport.Scopes[0];
            var opening = WalkerParameters.Default.Opening;

            for (int mode = 1; mode <= 8; mode++)
            {
                var contract = ModalContract.Get(mode);
                var moves = new List<int>();
                int figureOpenings = 0, openingWords = 0;
                int tenorNotes = 0, tenorWordNotes = 0;

                var table = InitiumFigureTables.TableFor(
                    mode, opening.InitiumFigureLength,
                    opening.InitiumFigureMinCount, opening.InitiumFigureMinMelodiesPerMode);
                var figureSet = table.IsEmpty
                    ? new HashSet<string>()
                    : table.Figures.Select(f => string.Join(",", f.Degrees)).ToHashSet();

                foreach (var kind in new[]
                    { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination })
                {
                    for (int seed = 0; seed < 200; seed++)
                    {
                        var word = StochasticWordGenerator.Generate(
                            mode, kind, TextureState.SemiOrnate, null, 8, new Random(seed));
                        if (word.IsDefaultOrEmpty) continue;

                        for (int i = 1; i < word.Length; i++)
                            moves.Add(Math.Abs(word[i] - word[i - 1]));

                        if (kind == MelodicSegmentKind.Initium && word.Length >= 3)
                        {
                            openingWords++;
                            if (figureSet.Contains(string.Join(",", word.Take(3))))
                                figureOpenings++;
                        }
                        if (kind == MelodicSegmentKind.Tenor)
                        {
                            tenorWordNotes += word.Length;
                            tenorNotes += word.Count(d => d == contract.TenorDegree);
                        }
                    }
                }

                int nonRepeat = moves.Count(v => v != 0);
                double stepShare = nonRepeat == 0 ? 0 : (double)moves.Count(v => v == 1) / nonRepeat;
                double thirdShare = nonRepeat == 0 ? 0 : (double)moves.Count(v => v == 2) / nonRepeat;
                globalWalkerStep += stepShare;

                var scope = corpusReport.Scopes[mode];
                double corpusThird = 1.0; // derive corpus third share from its proposed weights
                if (scope.ProposedIntervalWeights.Step > 0)
                    corpusThird = scope.ProposedIntervalWeights.Third / scope.ProposedIntervalWeights.Step
                        * scope.StepShareOfMoves;

                sb.AppendLine(
                    $"| {mode} | {stepShare.ToString("P1", ci)} | {scope.StepShareOfMoves.ToString("P1", ci)} " +
                    $"| {thirdShare.ToString("P1", ci)} | {corpusThird.ToString("P1", ci)} " +
                    $"| {(openingWords == 0 ? 0 : (double)figureOpenings / openingWords).ToString("P1", ci)} " +
                    $"| {(table.IsEmpty ? 0 : scope.FigureTableCoverage[opening.InitiumFigureLength]).ToString("P1", ci)} " +
                    $"| {(tenorWordNotes == 0 ? 0 : (double)tenorNotes / tenorWordNotes).ToString("P1", ci)} " +
                    $"| {RepercussionParameters.Dial.ToString("F2", ci)} |");
            }

            sb.AppendLine();
            sb.AppendLine("Reading notes: the walker's Tenor-word axis share sits above the dial");
            sb.AppendLine("because the profile also starts and targets the tenor; the corpus");
            sb.AppendLine("recitation-span share (0.556) is the dial's source, not a per-word cap.");
            sb.AppendLine("The opening-figure share sits below the corpus coverage by the tritone");
            sb.AppendLine("fallback and pool clamping — except where a thin mode (mode 6) uses the");
            sb.AppendLine("GLOBAL figure table while its corpus-coverage column shows its own thin");
            sb.AppendLine("table's near-zero coverage. Judging the fit is his.");

            var path = Environment.GetEnvironmentVariable("ZYLAFAUN_WALKER_VALIDATION_REPORT");
            if (!string.IsNullOrEmpty(path))
                File.WriteAllText(path, sb.ToString());

            // Loose sanity band only: the walker's mean step share must sit within
            // 15 points of the corpus global — the wiring-died detector, not a fit
            // judgment.
            double meanStep = globalWalkerStep / 8;
            Assert.InRange(meanStep, corpusGlobal.StepShareOfMoves - 0.15, corpusGlobal.StepShareOfMoves + 0.15);
        }
    }
}
