using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Logs full provenance for every generated note.
    /// Supports debugging, tuning, and aesthetic refinement.
    /// Routes verbose output to Inspector panel.
    /// </summary>
    public class TraceLogger
    {
        private readonly List<GenerationTraceEntry> _entries = new();
        private readonly bool _verbose;
        private static Views.Inspector? _inspector;

        public TraceLogger(bool verbose = false)
        {
            _verbose = verbose;
        }

        /// <summary>
        /// Sets the Inspector instance for logging output.
        /// </summary>
        public static void SetInspector(Views.Inspector inspector)
        {
            _inspector = inspector;
        }

        /// <summary>
        /// Logs a non-step diagnostic event directly to the Inspector.
        /// Intended for fallback/tie-break instrumentation that occurs outside
        /// the per-step trace object lifecycle.
        /// </summary>
        public static void LogInspectorEvent(string category, string message)
        {
            var line = $"[InspectorEvent:{category}] {message}";
            Console.WriteLine(line);

            if (_inspector != null)
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    _inspector.AppendCategorized(category, message);
                });
            }
        }

        /// <summary>
        /// Logs a burst of diagnostic events as ONE Inspector update. Console gets
        /// one line per event exactly as <see cref="LogInspectorEvent"/> writes it;
        /// the Inspector receives the whole block in a single append, because
        /// per-line appends re-copy the grown log each time and dominate the wall
        /// time of any pass that emits dozens of findings (the chant grammar audit).
        /// </summary>
        public static void LogInspectorEventBatch(IReadOnlyList<(string Category, string Message)> events)
        {
            if (events == null || events.Count == 0)
                return;

            foreach (var (category, message) in events)
                Console.WriteLine($"[InspectorEvent:{category}] {message}");

            if (_inspector != null)
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    _inspector.AppendCategorizedLines(events);
                });
            }
        }

        /// <summary>
        /// Logs a generation step.
        /// </summary>
        public void LogStep(GenerationTraceEntry entry)
        {
            _entries.Add(entry);

            if (_verbose)
            {
                var formattedEntry = FormatEntry(entry);
                
                // Output to both console and Inspector
                Console.WriteLine(formattedEntry);
                
                // Route to Inspector if available
                if (_inspector != null)
                {
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        _inspector.AppendLog(formattedEntry);
                    });
                }
            }
        }

        /// <summary>
        /// Gets all logged entries.
        /// </summary>
        public IReadOnlyList<GenerationTraceEntry> GetEntries() => _entries.AsReadOnly();

        /// <summary>
        /// Clears all logged entries.
        /// </summary>
        public void Clear()
        {
            _entries.Clear();
        }

        /// <summary>
        /// Exports trace to formatted string.
        /// </summary>
        public string ExportTrace(TraceFormat format = TraceFormat.HumanReadable)
        {
            return format switch
            {
                TraceFormat.HumanReadable => ExportHumanReadable(),
                TraceFormat.Csv => ExportCsv(),
                TraceFormat.Json => ExportJson(),
                _ => throw new NotImplementedException($"Format {format} not implemented")
            };
        }

        private string FormatEntry(GenerationTraceEntry entry)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[Step {entry.StepIndex}] Phrase {entry.PhraseIndex}, Zone: {entry.Zone}");
            sb.AppendLine($"  Current: {entry.CurrentDegree}");
            sb.AppendLine($"  Candidates: {string.Join(", ", entry.CandidateDegrees)}");
            sb.AppendLine($"  Selected: {entry.SelectedDegree} (RNG: {entry.RngValue:F4})");
            
            if (entry.FeatureContributions.Count > 0)
            {
                sb.AppendLine("  Features:");
                foreach (var kvp in entry.FeatureContributions)
                {
                    sb.AppendLine($"    {kvp.Key}: {kvp.Value:F2}");
                }
            }

            sb.AppendLine($"  Final Score: {entry.FinalScore:F2}");
            sb.AppendLine($"  Probability: {entry.SelectionProbability:F4}");

            if (!string.IsNullOrEmpty(entry.Notes))
            {
                sb.AppendLine($"  Notes: {entry.Notes}");
            }

            return sb.ToString();
        }

        private string ExportHumanReadable()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== GREGORIAN CHANT GENERATION TRACE ===");
            sb.AppendLine($"Total Steps: {_entries.Count}");
            sb.AppendLine();

            foreach (var entry in _entries)
            {
                sb.AppendLine(FormatEntry(entry));
                sb.AppendLine();
            }

            return sb.ToString();
        }

        private string ExportCsv()
        {
            var sb = new StringBuilder();
            
            // Header
            sb.AppendLine("StepIndex,PhraseIndex,Zone,CurrentDegree,SelectedDegree,FinalScore,RngValue,SelectionProbability,LeapMode,HealingStatus");

            // Data rows
            foreach (var entry in _entries)
            {
                sb.AppendLine($"{entry.StepIndex},{entry.PhraseIndex},{entry.Zone},{entry.CurrentDegree}," +
                             $"{entry.SelectedDegree},{entry.FinalScore:F4},{entry.RngValue:F6}," +
                             $"{entry.SelectionProbability:F6},{entry.LeapConstraintMode},{entry.LeapHealingStatus}");
            }

            return sb.ToString();
        }

        private string ExportJson()
        {
            // Simple JSON serialization (could use System.Text.Json for proper implementation)
            var sb = new StringBuilder();
            sb.AppendLine("[");

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                sb.AppendLine("  {");
                sb.AppendLine($"    \"stepIndex\": {entry.StepIndex},");
                sb.AppendLine($"    \"phraseIndex\": {entry.PhraseIndex},");
                sb.AppendLine($"    \"zone\": \"{entry.Zone}\",");
                sb.AppendLine($"    \"currentDegree\": {entry.CurrentDegree},");
                sb.AppendLine($"    \"selectedDegree\": {entry.SelectedDegree},");
                sb.AppendLine($"    \"finalScore\": {entry.FinalScore:F4},");
                sb.AppendLine($"    \"rngValue\": {entry.RngValue:F6},");
                sb.AppendLine($"    \"selectionProbability\": {entry.SelectionProbability:F6},");
                sb.AppendLine($"    \"leapConstraintMode\": \"{entry.LeapConstraintMode}\",");
                sb.AppendLine($"    \"leapHealingStatus\": \"{entry.LeapHealingStatus}\"");
                sb.Append("  }");
                
                if (i < _entries.Count - 1)
                    sb.AppendLine(",");
                else
                    sb.AppendLine();
            }

            sb.AppendLine("]");
            return sb.ToString();
        }

        /// <summary>
        /// Gets summary statistics from the trace.
        /// </summary>
        public TraceSummary GetSummary()
        {
            if (_entries.Count == 0)
                return new TraceSummary();

            var summary = new TraceSummary
            {
                TotalSteps = _entries.Count,
                PhraseCount = 0,
                AverageScore = 0,
                StepCount = 0,
                LeapCount = 0,
                RepeatCount = 0
            };

            float totalScore = 0;
            int maxPhraseIndex = 0;

            foreach (var entry in _entries)
            {
                totalScore += entry.FinalScore;
                
                if (entry.PhraseIndex > maxPhraseIndex)
                    maxPhraseIndex = entry.PhraseIndex;

                int intervalSize = Math.Abs(entry.SelectedDegree - entry.CurrentDegree);
                if (intervalSize == 0)
                    summary.RepeatCount++;
                else if (intervalSize == 1)
                    summary.StepCount++;
                else
                    summary.LeapCount++;
            }

            summary.PhraseCount = maxPhraseIndex + 1;
            summary.AverageScore = totalScore / _entries.Count;

            return summary;
        }
    }

    /// <summary>
    /// Single trace entry for one generation step.
    /// </summary>
    public class GenerationTraceEntry
    {
        public int StepIndex { get; set; }
        public int PhraseIndex { get; set; }
        public PhraseZone Zone { get; set; }
        public int CurrentDegree { get; set; }
        public List<int> CandidateDegrees { get; set; } = new();
        public Dictionary<int, Dictionary<string, float>> FeatureContributions { get; set; } = new();
        public Dictionary<int, float> FinalScores { get; set; } = new();
        public Dictionary<int, float> NormalizedProbabilities { get; set; } = new();
        public double RngValue { get; set; }
        public int SelectedDegree { get; set; }
        public float FinalScore { get; set; }
        public float SelectionProbability { get; set; }
        public string LeapConstraintMode { get; set; } = "soft";
        public string LeapHealingStatus { get; set; } = "n/a";
        public string Notes { get; set; } = string.Empty;
    }

    /// <summary>
    /// Summary statistics from trace.
    /// </summary>
    public class TraceSummary
    {
        public int TotalSteps { get; set; }
        public int PhraseCount { get; set; }
        public float AverageScore { get; set; }
        public int StepCount { get; set; }
        public int LeapCount { get; set; }
        public int RepeatCount { get; set; }
    }

    /// <summary>
    /// Trace export formats.
    /// </summary>
    public enum TraceFormat
    {
        HumanReadable,
        Csv,
        Json
    }
}
