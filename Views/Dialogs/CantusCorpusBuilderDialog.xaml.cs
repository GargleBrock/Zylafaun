using System.Windows;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Dialog for Cantus corpus analysis and derived dataset tools.
    ///
    /// NOTE: This dialog performs only local, offline processing. All internet-access
    /// (Cantus Index scraping) was moved out of this solution into the standalone
    /// CantusCorpusScraper tool (E:\ZylaphonX\CantusCorpusScraper) so the app ships with
    /// no outbound network code. The melodies.json source corpus is bundled in
    /// Resources/CantusIndex/. This dialog retains:
    /// - License attribution (CC BY-NC-SA 4.0 from cantusindex.org)
    /// - Derived functional dataset generation
    /// - Reparse generated corpus functionality
    /// - Mode inference controls
    /// </summary>
    public partial class CantusCorpusBuilderDialog : DialogLiteWindow
    {
        private CancellationTokenSource? _cts;

        private readonly SharedSettingsStore _settingsStore = new();
        private SharedSettings _settings = new();

        public CantusCorpusBuilderDialog()
        {
            InitializeComponent();

            LoadSettingsIntoUi();

            TxtUnknownModeCount.Text = string.Empty;
            TxtInferredModeCount.Text = string.Empty;

            Closing += CantusCorpusBuilderDialog_Closing;

            SetIdleUi();
        }

        private void LoadSettingsIntoUi()
        {
            _settings = _settingsStore.Load();
            SldInferenceThreshold.Value = Math.Clamp(_settings.CantusModeInferenceConfidenceThreshold, 0.0, 1.0);
        }

        private void PersistThresholdFromUi()
        {
            _settings.CantusModeInferenceConfidenceThreshold = Math.Clamp(SldInferenceThreshold.Value, 0.0, 1.0);
            _settingsStore.Save(_settings);
        }

        private void SldInferenceThreshold_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!IsInitialized)
                return;

            PersistThresholdFromUi();
        }

        private void CantusCorpusBuilderDialog_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            try
            {
                _cts?.Cancel();
            }
            catch
            {
            }
        }

        private static string GetDefaultCorpusPath()
        {
            var projectDir = TryFindProjectRoot(Environment.CurrentDirectory)
                             ?? TryFindProjectRoot(AppContext.BaseDirectory)
                             ?? Environment.CurrentDirectory;

            return Path.Combine(projectDir, "Resources", "CantusIndex", "melodies.json");
        }

        private static string? TryFindProjectRoot(string startPath)
        {
            if (string.IsNullOrWhiteSpace(startPath))
                return null;

            string? dir = startPath;
            if (File.Exists(dir))
                dir = Path.GetDirectoryName(dir);

            while (!string.IsNullOrWhiteSpace(dir))
            {
                try
                {
                    if (Directory.EnumerateFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly).Any())
                        return dir;
                }
                catch
                {
                }

                dir = Path.GetDirectoryName(dir);
            }

            return null;
        }

        private async void BtnRebuildDerived_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null)
                return;

            var corpusPath = GetDefaultCorpusPath();
            if (string.IsNullOrWhiteSpace(corpusPath) || !File.Exists(corpusPath))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, $"Corpus file not found: {corpusPath}", "Cantus Corpus Tools", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            BtnRebuildDerived.IsEnabled = false;
            BtnReparseGenerated.IsEnabled = false;
            BtnCancel.Content = "Cancel";
            TxtStatus.Text = "Running...";

            PersistThresholdFromUi();

            _cts = new CancellationTokenSource();

            try
            {
                await RebuildDerivedInternalAsync(corpusPath);
                TxtStatus.Text = "Completed";
                BtnCancel.Content = "Close";
            }
            catch (OperationCanceledException)
            {
                TxtStatus.Text = "Canceled";
                AppendLog("Canceled");
                BtnCancel.Content = "Close";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Error";
                AppendLog(ex.Message);
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, ex.Message, "Cantus Corpus Tools", MessageBoxButton.OK, MessageBoxImage.Error);
                BtnCancel.Content = "Close";
            }
            finally
            {
                try
                {
                    _cts?.Dispose();
                }
                catch
                {
                }

                _cts = null;

                BtnRebuildDerived.IsEnabled = true;
                BtnReparseGenerated.IsEnabled = true;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Close";
            }
        }

        private async void BtnReparseGenerated_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null)
                return;

            BtnRebuildDerived.IsEnabled = false;
            BtnReparseGenerated.IsEnabled = false;
            BtnAnalyzeIncipits.IsEnabled = false;
            BtnCancel.Content = "Cancel";
            TxtStatus.Text = "Reparsing...";
            Progress.Value = 0;
            Progress.IsIndeterminate = true;

            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            var progressHandler = new Progress<string>(msg =>
            {
                Dispatcher.Invoke(() => AppendLog(msg));
            });

            try
            {
                int count = await Task.Run(() =>
                {
                    var repoRoot = Zylafaun.Services.Infrastructure.RepositoryRootLocator.FindRepositoryRoot(AppContext.BaseDirectory);
                    return CantusDerivedCodegenService.ReparseGeneratedCorpus(repoRoot, token, progressHandler);
                }, token);

                Dispatcher.Invoke(() =>
                {
                    TxtStatus.Text = "Completed";
                    AppendLog($"Reparsed {count} melody entries with corrected Volpiano parser.");
                    AppendLog($"Updated Generated/Cantus/GeneratedCantusMelodyCorpus.cs");
                    AppendLog($"Generated analysis reports in Generated/Cantus/");
                    Progress.Value = 100;
                    BtnCancel.Content = "Close";
                });
            }
            catch (OperationCanceledException)
            {
                TxtStatus.Text = "Canceled";
                AppendLog("Canceled");
                BtnCancel.Content = "Close";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Error";
                AppendLog(ex.Message);
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, ex.Message, "Cantus Corpus Tools", MessageBoxButton.OK, MessageBoxImage.Error);
                BtnCancel.Content = "Close";
            }
            finally
            {
                try
                {
                    _cts?.Dispose();
                }
                catch
                {
                }

                _cts = null;
                Progress.IsIndeterminate = false;

                BtnRebuildDerived.IsEnabled = true;
                BtnReparseGenerated.IsEnabled = true;
                BtnAnalyzeIncipits.IsEnabled = true;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Close";
            }
        }

        private Task RebuildDerivedInternalAsync(string corpusPath)
        {
            return Task.Run(() =>
            {
                if (_cts == null)
                    throw new InvalidOperationException("No active operation.");

                _cts.Token.ThrowIfCancellationRequested();

                var outDir = Path.GetDirectoryName(Path.GetFullPath(corpusPath)) ?? Environment.CurrentDirectory;
                var stem = Path.GetFileNameWithoutExtension(corpusPath);

                var annotatedPath = Path.Combine(outDir, $"{stem}.annotated.json");
                var indexPath = Path.Combine(outDir, $"{stem}.functionalIndex.json");

                Dispatcher.Invoke(() =>
                {
                    AppendLog("Rebuilding functional datasets from embedded corpus...");
                    Progress.Value = 0;
                });

                var confidence = Math.Clamp(_settings.CantusModeInferenceConfidenceThreshold, 0.0, 1.0);

                var sourceCorpus = CantusMelodyCorpusLoader.LoadFromJsonFile(corpusPath);
                var unknownBefore = sourceCorpus.Melodies.Count(m => m.Mode is < 1 or > 8);

                Dispatcher.Invoke(() =>
                {
                    TxtUnknownModeCount.Text = unknownBefore.ToString();
                    TxtInferredModeCount.Text = string.Empty;
                    AppendLog($"Mode inference candidates (unknown modes): {unknownBefore}");
                });

                var model = CantusModeFeatureModelBuilder.Build(sourceCorpus);
                var inference = new CantusHeuristicModeInferenceService(model);

                CantusFunctionalDatasetBuilder.CantusDerivedBuildStats builtStats =
                    CantusFunctionalDatasetBuilder.WriteToFiles(corpusPath, annotatedPath, indexPath, modeInference: inference, confidenceThreshold: confidence);

                var inferenceStats = builtStats.ModeInference;

                Dispatcher.Invoke(() =>
                {
                    Progress.Value = 100;

                    TxtUnknownModeCount.Text = unknownBefore.ToString();
                    TxtInferredModeCount.Text = inferenceStats.AssignedModes.ToString();

                    AppendLog($"Mode inference: processedUnknown={inferenceStats.ProcessedUnknownModes}, assigned={inferenceStats.AssignedModes} (threshold={confidence:F2})");
                    AppendLog($"Wrote annotated corpus: {annotatedPath}");
                    AppendLog($"Wrote functional index: {indexPath}");

                    if (builtStats.SegmentationFailures > 0)
                    {
                        Zylafaun.Views.Dialogs.HouseMessageBox.Show(this,
                            $"Derived dataset rebuild completed with {builtStats.SegmentationFailures} segmentation failures (entries skipped).",
                            "Cantus Corpus Tools",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    }
                });

                var repoRoot = Zylafaun.Services.Infrastructure.RepositoryRootLocator.FindRepositoryRoot(AppContext.BaseDirectory);

                var inferredCorpus = CantusModeInferenceApplier.ApplyInferredModes(sourceCorpus, inference, confidence);

                var builtIndex = CantusFunctionalIndexLoader.LoadFromJsonFile(indexPath);

                CantusDerivedCodegenService.WriteGeneratedSources(repoRoot, sourceCorpus, inferredCorpus, builtIndex);

                Dispatcher.Invoke(() =>
                    AppendLog($"Wrote generated C# embeddings to: {Path.Combine(repoRoot, "Generated", "Cantus")}"));
            });
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null)
            {
                BtnCancel.IsEnabled = false;
                _cts.Cancel();
                return;
            }

            Close();
        }

        private void SetIdleUi()
        {
            TxtStatus.Text = "Idle";
            Progress.Value = 0;
            TxtLog.Text = string.Empty;
            TxtUnknownModeCount.Text = string.Empty;
            TxtInferredModeCount.Text = string.Empty;
            BtnRebuildDerived.IsEnabled = true;
            BtnReparseGenerated.IsEnabled = true;
            BtnAnalyzeIncipits.IsEnabled = true;
            BtnCancel.IsEnabled = true;
            BtnCancel.Content = "Close";
        }

        private void AppendLog(string message)
        {
            var line = $"[{DateTime.Now:HH:mm:ss}] {message}";

            if (TxtLog.Text.Length == 0)
                TxtLog.Text = line;
            else
                TxtLog.Text += Environment.NewLine + line;

            TxtLog.ScrollToEnd();
        }

        private async void BtnAnalyzeIncipits_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null)
                return;

            BtnRebuildDerived.IsEnabled = false;
            BtnReparseGenerated.IsEnabled = false;
            BtnAnalyzeIncipits.IsEnabled = false;
            TxtStatus.Text = "Analyzing incipits...";

            _cts = new CancellationTokenSource();

            try
            {
                await Task.Run(() => AnalyzeIncipitsInternal());
                TxtStatus.Text = "Completed";
            }
            catch (OperationCanceledException)
            {
                TxtStatus.Text = "Canceled";
                AppendLog("Canceled");
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "Error";
                AppendLog(ex.Message);
            }
            finally
            {
                try { _cts?.Dispose(); } catch { }
                _cts = null;

                BtnRebuildDerived.IsEnabled = true;
                BtnReparseGenerated.IsEnabled = true;
                BtnAnalyzeIncipits.IsEnabled = true;
                BtnCancel.IsEnabled = true;
                BtnCancel.Content = "Close";
            }
        }

        private void AnalyzeIncipitsInternal()
        {
            var corpus = Zylafaun.Generated.Cantus.GeneratedCantusMelodyCorpus.Get();

            // Filter to full melodies only (exclude ductus templates)
            var fullMelodies = corpus.Melodies
                .Where(m => m.Mode is >= 1 and <= 8)
                .Where(m => m.IsFullMelody())
                .ToList();

            Dispatcher.Invoke(() => AppendLog($"Analyzing incipits for {fullMelodies.Count} full melodies (ductus entries excluded)"));

            // Analyze first 5 notes distance from final for each mode
            var incipitStats = new Dictionary<int, List<int[]>>(); // mode -> list of first-5-notes arrays

            foreach (var melody in fullMelodies)
            {
                if (melody.RelativeSteps.Length < 5)
                    continue;

                var first5 = melody.RelativeSteps.Take(5).ToArray();

                if (!incipitStats.TryGetValue(melody.Mode, out var list))
                {
                    list = new List<int[]>();
                    incipitStats[melody.Mode] = list;
                }
                list.Add(first5);
            }

            // Modal theory reference (reciting tones / dominants)
            var dominants = new Dictionary<int, int>
            {
                { 1, 4 },  // Mode 1: A (5th above D)
                { 2, 2 },  // Mode 2: F (3rd above D)
                { 3, 5 },  // Mode 3: C (originally B, shifted - 6th above E)
                { 4, 3 },  // Mode 4: A (4th above E)
                { 5, 4 },  // Mode 5: C (5th above F)
                { 6, 2 },  // Mode 6: A (3rd above F)
                { 7, 4 },  // Mode 7: D (5th above G)
                { 8, 3 },  // Mode 8: C (4th above G)
            };

            var modeNames = new Dictionary<int, string>
            {
                { 1, "Protus authentic (D)" },
                { 2, "Protus plagal (D)" },
                { 3, "Deuterus authentic (E)" },
                { 4, "Deuterus plagal (E)" },
                { 5, "Tritus authentic (F)" },
                { 6, "Tritus plagal (F)" },
                { 7, "Tetrardus authentic (G)" },
                { 8, "Tetrardus plagal (G)" },
            };

            // Compute statistics per position per mode
            Dispatcher.Invoke(() =>
            {
                AppendLog("");
                AppendLog("=== INCIPIT STATISTICS (First 5 Notes Distance from Final) ===");
                AppendLog("Values are scale degrees relative to final (0). Dominant/reciting tone shown for reference.");
                AppendLog("");

                foreach (var mode in incipitStats.Keys.OrderBy(k => k))
                {
                    var melodies = incipitStats[mode];
                    var dominant = dominants[mode];
                    AppendLog($"MODE {mode} - {modeNames[mode]} | Dominant: {dominant} | N={melodies.Count}");

                    // Focus on position 1 (opening pitch) - most relevant for your hypotheses
                    var openingValues = melodies.Select(m => m[0]).ToList();
                    var total = openingValues.Count;

                    // Top 3 most common opening pitches with percentages
                    var top3 = openingValues.GroupBy(v => v)
                        .OrderByDescending(g => g.Count())
                        .Take(3)
                        .Select(g => $"{g.Key} ({g.Count()}, {100.0 * g.Count() / total:F1}%)")
                        .ToList();

                    // Check tonic (0) and dominant frequency
                    var tonicCount = openingValues.Count(v => v == 0);
                    var dominantCount = openingValues.Count(v => v == dominant);
                    var fifthCount = openingValues.Count(v => v == 4); // 5th above final

                    AppendLog($"  Opening pitch (Position 1):");
                    AppendLog($"    Top 3: {string.Join(", ", top3)}");
                    AppendLog($"    Tonic (0): {tonicCount} ({100.0 * tonicCount / total:F1}%)");
                    AppendLog($"    Dominant ({dominant}): {dominantCount} ({100.0 * dominantCount / total:F1}%)");
                    if (dominant != 4)
                        AppendLog($"    Fifth (4): {fifthCount} ({100.0 * fifthCount / total:F1}%)");

                    // Full distribution for position 1
                    var freqDist = openingValues.GroupBy(v => v)
                        .OrderByDescending(g => g.Count())
                        .Select(g => $"{g.Key}:{g.Count()}")
                        .ToList();
                    AppendLog($"    Full distribution: {string.Join(", ", freqDist)}");

                    // Brief summary of positions 2-5
                    AppendLog($"  Positions 2-5 (modal degrees at each position):");
                    for (int pos = 1; pos < 5; pos++)
                    {
                        var values = melodies.Select(m => m[pos]).ToList();
                        var modeVal = values.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key;
                        var modePercent = 100.0 * values.Count(v => v == modeVal) / values.Count;
                        AppendLog($"    Pos {pos + 1}: mode={modeVal} ({modePercent:F1}%), range=[{values.Min()},{values.Max()}]");
                    }
                    AppendLog("");
                }

                // Summary observations
                AppendLog("=== SUMMARY OBSERVATIONS ===");
                AppendLog("Comparing empirical data to modal theory predictions:");
                foreach (var mode in incipitStats.Keys.OrderBy(k => k))
                {
                    var melodies = incipitStats[mode];
                    var openingValues = melodies.Select(m => m[0]).ToList();
                    var total = openingValues.Count;
                    var dominant = dominants[mode];

                    var tonicPct = 100.0 * openingValues.Count(v => v == 0) / total;
                    var dominantPct = 100.0 * openingValues.Count(v => v == dominant) / total;
                    var fifthPct = 100.0 * openingValues.Count(v => v == 4) / total;

                    var topPitch = openingValues.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key;
                    var topPct = 100.0 * openingValues.Count(v => v == topPitch) / total;

                    string observation;
                    if (topPitch == 0)
                        observation = $"Tonic-centric ({tonicPct:F0}%)";
                    else if (topPitch == dominant)
                        observation = $"Dominant-centric ({dominantPct:F0}%)";
                    else if (topPitch == 4)
                        observation = $"Fifth-centric ({fifthPct:F0}%)";
                    else
                        observation = $"Degree {topPitch} dominant ({topPct:F0}%)";

                    AppendLog($"  Mode {mode}: {observation} | Tonic:{tonicPct:F0}% Dom:{dominantPct:F0}% 5th:{fifthPct:F0}%");
                }

                Progress.Value = 100;
            });
        }

        /// <summary>The chrome "?" opens this dialog's help page.</summary>
        protected override void OnHelpRequested() =>
            Zylafaun.Views.Help.HelpService.Show("cantus-corpus-builder", this);
    }
}
