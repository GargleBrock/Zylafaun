using System.Diagnostics;
using System.Windows;
using Zylafaun.Models;
using Zylafaun.Services.Generators;
using Zylafaun.Views;

namespace Zylafaun.Services
{
    /// <summary>
    /// Coordinates generator execution.
    /// Generators write directly to composition data structures.
    /// </summary>
    public class GenerationCoordinator
    {
        private readonly object _generationLock = new object();
        private bool _isGenerating = false;

        /// <summary>
        /// Executes a generator
        /// </summary>
        public async Task<GenerationResult> ExecuteGeneratorAsync(
            ICompositionGenerator generator,
            Composition composition,
            GenerationContext context,
            IProgress<GenerationProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            // Prevent concurrent generation
            lock (_generationLock)
            {
                if (_isGenerating)
                {
                    return new GenerationResult
                    {
                        Success = false,
                        ErrorMessage = "Another generation is already in progress"
                    };
                }
                _isGenerating = true;
            }

            Debug.WriteLine($"\n{'='.Repeat(80)}");
            Debug.WriteLine($"GENERATION COORDINATOR - STARTING");
            Debug.WriteLine($"{'='.Repeat(80)}");
            Debug.WriteLine($"  Generator: {generator.GeneratorName}");

            try
            {
                var totalStopwatch = Stopwatch.StartNew();

                var generationStopwatch = Stopwatch.StartNew();

                var result = await generator.GenerateAsync(composition, context, progress, cancellationToken);

                generationStopwatch.Stop();
                Debug.WriteLine($"[GENERATION COMPLETE: {generationStopwatch.Elapsed.TotalMilliseconds:F2}ms]");

                totalStopwatch.Stop();
                result.Duration = totalStopwatch.Elapsed;

                // TryShowCorpusLoadFailure(result);
                TryLogCantusCorpusToInspector(result);

                Debug.WriteLine($"\n{'='.Repeat(80)}");
                Debug.WriteLine($"GENERATION COORDINATOR - COMPLETE");
                Debug.WriteLine($"{'='.Repeat(80)}");
                Debug.WriteLine($"  Total Coordinator Time: {totalStopwatch.Elapsed.TotalMilliseconds:F2}ms");
                Debug.WriteLine($"  Generator Duration: {result.Duration.TotalMilliseconds:F2}ms");
                Debug.WriteLine($"  Success: {result.Success}");
                Debug.WriteLine($"  Events Generated: {result.EventsGenerated:N0}");
                Debug.WriteLine($"{'='.Repeat(80)}\n");

                return result;
            }
            finally
            {
                lock (_generationLock)
                {
                    _isGenerating = false;
                }
            }
        }

        /// <summary>
        /// Executes a material generator
        /// </summary>
        public async Task<ChantMaterialResult> ExecuteMaterialGeneratorAsync(
            IChantMaterialGenerator generator,
            GenerationContext context,
            IProgress<GenerationProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            lock (_generationLock)
            {
                if (_isGenerating)
                {
                    return ChantMaterialResult.Fail("Another generation is already in progress");
                }
                _isGenerating = true;
            }

            Debug.WriteLine($"\n{'='.Repeat(80)}");
            Debug.WriteLine("MATERIAL GENERATION COORDINATOR - STARTING");
            Debug.WriteLine($"{'='.Repeat(80)}");
            Debug.WriteLine($"  Generator: {generator.GeneratorName}");

            try
            {
                var totalStopwatch = Stopwatch.StartNew();

                var result = await generator.GenerateMaterialAsync(context, cancellationToken);

                totalStopwatch.Stop();

                // Best-effort: reuse existing inspector logging with the same keys.
                var bridge = new GenerationResult();
                foreach (var kvp in result.AdditionalData)
                    bridge.AdditionalData[kvp.Key] = kvp.Value;
                TryLogCantusCorpusToInspector(bridge);

                Debug.WriteLine($"\n{'='.Repeat(80)}");
                Debug.WriteLine("MATERIAL GENERATION COORDINATOR - COMPLETE");
                Debug.WriteLine($"{'='.Repeat(80)}");
                Debug.WriteLine($"  Total Coordinator Time: {totalStopwatch.Elapsed.TotalMilliseconds:F2}ms");
                Debug.WriteLine($"  Success: {result.Success}");
                Debug.WriteLine($"{'='.Repeat(80)}\n");

                return result;
            }
            finally
            {
                lock (_generationLock)
                {
                    _isGenerating = false;
                }
            }
        }

        private static void TryLogCantusCorpusToInspector(GenerationResult result)
        {
            try
            {
                var loaded = result.AdditionalData.TryGetValue("CantusCorpusLoaded", out var loadedObj) && loadedObj is bool b && b;

                var path = result.AdditionalData.TryGetValue("CantusCorpusPath", out var pathObj)
                    ? pathObj as string
                    : null;

                var usingPhrases = result.AdditionalData.TryGetValue("CantusCorpusPhrasesUsingCorpus", out var usingObj)
                    ? usingObj
                    : null;

                var totalPhrases = result.AdditionalData.TryGetValue("CantusCorpusPhraseCount", out var totalObj)
                    ? totalObj
                    : null;

                var melodyCount = result.AdditionalData.TryGetValue("CantusCorpusMelodyCount", out var countObj)
                    ? countObj
                    : null;

                var error = result.AdditionalData.TryGetValue("CantusCorpusLoadError", out var errorObj)
                    ? errorObj as string
                    : null;

                string msg;
                if (loaded)
                {
                    msg = $"Cantus corpus: loaded {(path ?? "(unknown path)")}";
                    if (melodyCount != null)
                        msg += $", melodies={melodyCount}";
                    if (usingPhrases != null && totalPhrases != null)
                        msg += $", phrasesUsingCorpus={usingPhrases}/{totalPhrases}";
                }
                else
                {
                    msg = path == null
                        ? "Cantus corpus: not loaded"
                        : $"Cantus corpus: not loaded (path={(path)})";

                    if (!string.IsNullOrWhiteSpace(error))
                        msg += $"; error={error}";
                }

                if (Application.Current?.Dispatcher != null)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        var window = Application.Current.MainWindow;
                        if (window is MainWindow mw)
                        {
                            mw.inspectorControl.AppendLog(msg);
                        }
                    });
                }
                else
                {
                    var window = Application.Current?.MainWindow;
                    if (window is MainWindow mw)
                    {
                        mw.inspectorControl.AppendLog(msg);
                    }
                }
            }
            catch
            {
                // Best-effort only.
            }
        }

        /// <summary>
        /// Checks if a generation is currently in progress
        /// </summary>
        public bool IsGenerating
        {
            get
            {
                lock (_generationLock)
                {
                    return _isGenerating;
                }
            }
        }
    }

    internal static class CharacterExtensions
    {
        public static string Repeat(this char c, int count) => new string(c, count);
    }
}
