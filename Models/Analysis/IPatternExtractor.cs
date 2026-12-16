// -------------------------------------------------------------------------------------------------
// Pattern Extraction Interfaces (STUB - Future Extension Point)
// Version: 1.0
// Status: Not Yet Implemented
// Purpose: Reserve extension points for bidirectional flow (surface ? deep structure analysis)
// -------------------------------------------------------------------------------------------------
// See: md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md for full design specification
// -------------------------------------------------------------------------------------------------

using System.Collections.Generic;

namespace Zylafaun.Models.Analysis
{
    /// <summary>
    /// FUTURE: Service to analyze surface events and extract reusable abstractions.
    /// This interface is a STUB to reserve the extension point. Implementation will come later.
    /// 
    /// Purpose: Enable reverse flow (surface ? deep structure) alongside current forward flow
    /// (deep structure ? surface). Allows system to learn from user-created material and reuse
    /// patterns throughout the composition with transformations (transpose, invert, retrograde).
    /// 
    /// Use Cases:
    /// - User enters melodic phrase via MIDI/piano roll ? extract as reusable Motif
    /// - User highlights measures ? find similar patterns elsewhere in composition
    /// - User requests variations ? apply transformations at abstract level
    /// 
    /// Design Principle: Non-destructive analysis. Surface events remain unchanged.
    /// Pattern extraction creates NEW deep structure nodes that reference original material.
    /// </summary>
    public interface IPatternExtractor
    {
        /// <summary>
        /// Extract structural pattern from surface events (STUB - returns null).
        /// 
        /// Future implementation will analyze:
        /// - Melodic: Interval sequences, contour shapes, ambitus
        /// - Rhythmic: Duration ratios, syncopation, metrical stress
        /// - Harmonic: Chord progressions, harmonic rhythm (if applicable)
        /// - Textural: Voice count, density
        /// 
        /// Returns null if:
        /// - Events are too sparse (fewer than minimum required notes)
        /// - No coherent pattern detected
        /// - Confidence score below threshold
        /// </summary>
        /// <param name="events">Surface events to analyze (ZyNote, ZyRest instances).</param>
        /// <param name="timeWindow">Chronon span containing events.</param>
        /// <param name="hints">Optional extraction preferences (which properties to analyze).</param>
        /// <returns>Deep structure node with ExtractedPattern payload, or null if no pattern found.</returns>
        DeepStructureNode? ExtractAbstraction(
            IEnumerable<ChannelEvent> events,
            Span timeWindow,
            ExtractionHints? hints = null
        );

        /// <summary>
        /// Find similar abstractions in the deep structure tree (STUB - returns empty list).
        /// 
        /// Future implementation will compare structural properties:
        /// - Interval sequences (allowing transposition if configured)
        /// - Rhythmic profiles (allowing tempo variation if configured)
        /// - Contour shapes (allowing inversion/retrograde if configured)
        /// 
        /// Returns similarity scores (0.0 = no match, 1.0 = exact match).
        /// </summary>
        /// <param name="pattern">Pattern to search for.</param>
        /// <param name="searchRoot">Deep structure node to search within (typically RootSheaf).</param>
        /// <param name="options">Search configuration (thresholds, allowed transformations).</param>
        /// <returns>List of matching nodes with similarity scores.</returns>
        IReadOnlyList<(DeepStructureNode Node, double Similarity)> FindSimilar(
            DeepStructureNode pattern,
            DeepStructureNode searchRoot,
            SimilarityOptions options
        );
    }

    /// <summary>
    /// Hints to guide pattern extraction behavior.
    /// </summary>
    public sealed record ExtractionHints(
        bool AnalyzeHarmony = true,
        bool AnalyzeRhythm = true,
        bool AnalyzeMelody = true,
        bool AnalyzeTexture = false,
        int MinPatternLength = 2,           // Minimum notes for a valid pattern
        double SignificanceThreshold = 0.7  // How "interesting" pattern must be (0.0-1.0)
    );

    /// <summary>
    /// Configuration for pattern similarity search.
    /// </summary>
    public sealed record SimilarityOptions(
        double Threshold = 0.8,              // Minimum similarity score to include in results
        bool AllowTransposition = true,      // Match patterns in different keys
        bool AllowInversion = false,         // Match melodic inversions (flipped intervals)
        bool AllowRetrograde = false,        // Match time-reversed patterns
        bool AllowRhythmicVariation = true,  // Match patterns with varied rhythms
        bool AllowModeShift = false          // Match patterns in different modes (Dorian?Phrygian)
    );

    /// <summary>
    /// Stub implementation (no-op). Replace with real implementation when ready.
    /// </summary>
    public sealed class StubPatternExtractor : IPatternExtractor
    {
        public DeepStructureNode? ExtractAbstraction(
            IEnumerable<ChannelEvent> events,
            Span timeWindow,
            ExtractionHints? hints = null)
        {
            // TODO: Implement pattern extraction
            // See: md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md for design
            return null;
        }

        public IReadOnlyList<(DeepStructureNode Node, double Similarity)> FindSimilar(
            DeepStructureNode pattern,
            DeepStructureNode searchRoot,
            SimilarityOptions options)
        {
            // TODO: Implement pattern similarity search
            // See: md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md for design
            return new List<(DeepStructureNode, double)>();
        }
    }
}
