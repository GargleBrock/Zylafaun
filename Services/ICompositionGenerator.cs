using Zylafaun.Models;

namespace Zylafaun.Services
{
    /// <summary>
    /// Interface for all generators that create composition data.
    /// Generators write directly to the data model without triggering UI updates.
    /// </summary>
    public interface ICompositionGenerator
    {
        /// <summary>
        /// Name of this generator
        /// </summary>
        string GeneratorName { get; }

        /// <summary>
/// Generates content into the composition.
 /// This writes directly to the data structures (Composition, ChannelBar, events)
    /// without triggering view updates.
        /// </summary>
        /// <param name="composition">Target composition</param>
        /// <param name="context">Generation context with parameters</param>
        /// <param name="progress">Optional progress callback</param>
        /// <param name="cancellationToken">Cancellation token</param>
/// <returns>Generation result with statistics</returns>
        Task<GenerationResult> GenerateAsync(
     Composition composition, 
            GenerationContext context,
            IProgress<GenerationProgress>? progress = null,
    CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Context/parameters for a generation operation
    /// </summary>
    public class GenerationContext
    {
  /// <summary>
        /// Channels to generate into (surface and/or deep structure)
        /// </summary>
        public List<int> TargetChannels { get; set; } = new();

        /// <summary>
        /// Start measure (1-based)
        /// </summary>
        public int StartMeasure { get; set; } = 1;

        /// <summary>
        /// End measure (1-based, inclusive)
        /// </summary>
        public int EndMeasure { get; set; } = 1;

    /// <summary>
        /// Generator-specific parameters
/// </summary>
        public Dictionary<string, object> Parameters { get; set; } = new();

        /// <summary>
 /// Deep structure channel mappings (deep channel -> surface channels)
        /// </summary>
        public Dictionary<int, List<int>> DeepToSurfaceMappings { get; set; } = new();
    }

    /// <summary>
    /// Progress information during generation
    /// </summary>
    public class GenerationProgress
    {
        /// <summary>
  /// Current measure being processed
   /// </summary>
        public int CurrentMeasure { get; set; }

        /// <summary>
    /// Total measures to process
        /// </summary>
        public int TotalMeasures { get; set; }

     /// <summary>
  /// Events generated so far
  /// </summary>
  public int EventsGenerated { get; set; }

 /// <summary>
        /// Percentage complete (0-100)
        /// </summary>
        public double PercentComplete => TotalMeasures > 0 
      ? (CurrentMeasure / (double)TotalMeasures) * 100.0 
       : 0.0;

        /// <summary>
   /// Optional status message
        /// </summary>
        public string? StatusMessage { get; set; }
    }

    /// <summary>
    /// Result from a generation operation
    /// </summary>
    public class GenerationResult
    {
        /// <summary>
        /// Whether generation completed successfully
      /// </summary>
        public bool Success { get; set; }

      /// <summary>
      /// Total events generated
        /// </summary>
     public int EventsGenerated { get; set; }

        /// <summary>
   /// Measures affected
        /// </summary>
        public int MeasuresAffected { get; set; }

        /// <summary>
  /// Channels affected
        /// </summary>
        public int ChannelsAffected { get; set; }

        /// <summary>
        /// Generation time
    /// </summary>
        public System.TimeSpan Duration { get; set; }

        /// <summary>
     /// Error message if not successful
      /// </summary>
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Additional result data
        /// </summary>
        public Dictionary<string, object> AdditionalData { get; set; } = new();
    }
}
