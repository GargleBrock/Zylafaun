// -------------------------------------------------------------------------------------------------
// Symbolic Inference Arbiter - ZySymbol-Based Resource Arbitration
// Version: 1.0
// Purpose: Implements IInferenceArbiter with symbolic reasoning over published ZySymbol-value sets.
//          Replaces StubInferenceArbiter with actual musical knowledge inference.
// -------------------------------------------------------------------------------------------------
// Design: Abstractions publish ZySymbol-value sets as resources (Type="SymbolSet").
//         This arbiter collects those sets, performs symbolic reasoning (mode?scale, cadence?progression),
//         and derives "influences" (computed constraints) for surface generators to consume.
// -------------------------------------------------------------------------------------------------
// See: md files\SYMBOLS_BLACKBOARD_INFERENCE_EXAMINATION.md for design rationale
//      md files\BIDIRECTIONAL_FLOW_ARCHITECTURE.md for architectural context
// -------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Resources
{
    /// <summary>
    /// Symbolic inference arbiter that reasons over ZySymbol-value sets published by abstractions.
    /// Derives musical influences (scale, progression, density) from symbolic knowledge.
    /// </summary>
    public class SymbolicInferenceArbiter : IInferenceArbiter
    {
        /// <summary>
        /// Arbitrate conflicts and derive influences from resolved resources.
        /// </summary>
        public (IReadOnlyList<ResolvedResource>, IReadOnlyDictionary<string, object?>) Arbitrate(
            int channelIndex,
            Span segment,
            IReadOnlyList<ResolvedResource> resolvedLocalCandidates)
        {
            var influences = new Dictionary<string, object?>();

            // Gather ZySymbol sets from all local candidates
            var symbolSets = resolvedLocalCandidates
                .Where(r => r.Kind == ResourceKind.Foundation || r.Kind == ResourceKind.Structural)
                .Where(r => r.Payload is Dictionary<ZySymbol, object>)
                .Select(r => r.Payload as Dictionary<ZySymbol, object>)
                .Where(s => s != null)
                .ToList();

            if (symbolSets.Count == 0)
            {
                // No ZySymbol sets to reason over - return candidates unchanged
                return (resolvedLocalCandidates, influences);
            }

            // Merge ZySymbol sets (later sets override earlier sets)
            var mergedSymbols = new Dictionary<ZySymbol, object>();
            foreach (var symbolSet in symbolSets)
            {
                foreach (var kvp in symbolSet!)
                {
                    mergedSymbols[kvp.Key] = kvp.Value;
                }
            }

            // === SYMBOLIC REASONING ===

            // 1. Infer scale from Mode + Tonic
            if (mergedSymbols.TryGetValue(ZySymbol.Mode, out var modeObj) &&
                mergedSymbols.TryGetValue(ZySymbol.Tonic, out var tonicObj) &&
                modeObj is ZySymbol modeSymbol &&
                tonicObj is int tonic)
            {
                influences["Scale"] = InferScale(modeSymbol, tonic);
                influences["Mode"] = modeSymbol;
                influences["Tonic"] = tonic;
            }

            // 2. Infer harmonic progression from Cadence + Mode
            if (mergedSymbols.TryGetValue(ZySymbol.Cadence, out var cadenceObj))
            {
                var mode = mergedSymbols.GetValueOrDefault(ZySymbol.Mode, ZySymbol.Ionian);
                // Default progression for now (future: add specific cadence types)
                influences["Progression"] = InferDefaultProgression((ZySymbol)mode);
            }

            // 3. Pass through density/texture parameters
            if (mergedSymbols.TryGetValue(ZySymbol.TextureDensity, out var densityObj))
            {
                influences["Density"] = densityObj;
            }

            // 4. Infer tempo if present
            if (mergedSymbols.TryGetValue(ZySymbol.Tempo, out var tempoObj))
            {
                influences["Tempo"] = tempoObj;
            }

            // 5. Derive harmonic rhythm from phrase length (if Phrase ZySymbol present)
            if (mergedSymbols.ContainsKey(ZySymbol.Phrase))
            {
                // Default: 4 beats per chord (can be overridden by specific ZySymbol)
                influences["HarmonicRhythm"] = mergedSymbols.GetValueOrDefault(
                    ZySymbol.HarmonicRhythm,
                    new[] { 4, 4, 4, 4 } // Default: whole note chords
                );
            }

            // 6. Infer register/range constraints
            if (mergedSymbols.TryGetValue(ZySymbol.Register, out var registerObj))
            {
                influences["Register"] = registerObj;
            }

            // Return all candidates (no filtering) + derived influences
            return (resolvedLocalCandidates, influences);
        }

        /// <summary>
        /// Infer scale pitches from mode ZySymbol and tonic pitch.
        /// Returns array of MIDI pitches representing the scale.
        /// </summary>
        private int[] InferScale(ZySymbol mode, int tonic)
        {
            // Mode ? interval pattern (semitones from tonic)
            var intervals = mode switch
            {
                // Church modes
                ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { 0, 2, 4, 5, 7, 9, 11 },      // Major
                ZySymbol.Dorian or ZySymbol.Hypodorian => new[] { 0, 2, 3, 5, 7, 9, 10 },
                ZySymbol.Phrygian or ZySymbol.Hypophrygian => new[] { 0, 1, 3, 5, 7, 8, 10 },
                ZySymbol.Lydian or ZySymbol.Hypolydian => new[] { 0, 2, 4, 6, 7, 9, 11 },
                ZySymbol.Mixolydian or ZySymbol.Hypomixolydian => new[] { 0, 2, 4, 5, 7, 9, 10 },
                ZySymbol.Aeolian => new[] { 0, 2, 3, 5, 7, 8, 10 },     // Natural Minor
                ZySymbol.Locrian or ZySymbol.Hypolocrian => new[] { 0, 1, 3, 5, 6, 8, 10 },

                // Common scales
                ZySymbol.Major => new[] { 0, 2, 4, 5, 7, 9, 11 },
                ZySymbol.Minor => new[] { 0, 2, 3, 5, 7, 8, 10 },       // Natural Minor
                ZySymbol.HarmonicMinor => new[] { 0, 2, 3, 5, 7, 8, 11 },
                ZySymbol.MelodicMinor => new[] { 0, 2, 3, 5, 7, 9, 11 },

                // Pentatonic
                ZySymbol.MajorPentatonic => new[] { 0, 2, 4, 7, 9 },
                ZySymbol.MinorPentatonic => new[] { 0, 3, 5, 7, 10 },

                // Other
                ZySymbol.WholeTone => new[] { 0, 2, 4, 6, 8, 10 },
                ZySymbol.Chromatic => new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 },

                // Default to Ionian if unrecognized
                _ => new[] { 0, 2, 4, 5, 7, 9, 11 }
            };

            // Apply tonic transposition
            return intervals.Select(i => tonic + i).ToArray();
        }

        /// <summary>
        /// Infer default chord progression from mode symbol.
        /// Returns array of chord symbols (Roman numeral analysis).
        /// </summary>
        private string[] InferDefaultProgression(ZySymbol mode)
        {
            return mode switch
            {
                ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "IV", "V", "I" },
                ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "iv", "V", "i" },
                ZySymbol.Dorian or ZySymbol.Hypodorian => new[] { "i", "IV", "v", "i" },
                ZySymbol.Phrygian or ZySymbol.Hypophrygian => new[] { "i", "?II", "?VII", "i" },
                ZySymbol.Lydian or ZySymbol.Hypolydian => new[] { "I", "II", "V", "I" },
                ZySymbol.Mixolydian or ZySymbol.Hypomixolydian => new[] { "I", "?VII", "IV", "I" },
                _ => new[] { "I" } // Minimal default
            };
        }

        /// <summary>
        /// Infer chord progression from mode and cadence symbols.
        /// Returns array of chord symbols (Roman numeral analysis or chord names).
        /// </summary>
        private string[] InferProgression(ZySymbol mode, ZySymbol cadence)
        {
            // Cadence-specific progressions
            if (cadence == ZySymbol.Cadence)
            {
                return mode switch
                {
                    ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "IV", "V", "I" },
                    ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "iv", "V", "i" },
                    ZySymbol.Dorian or ZySymbol.Hypodorian => new[] { "i", "IV", "v", "i" },
                    ZySymbol.Phrygian or ZySymbol.Hypophrygian => new[] { "i", "?II", "v", "i" },
                    ZySymbol.Lydian or ZySymbol.Hypolydian => new[] { "I", "II", "V", "I" },
                    ZySymbol.Mixolydian or ZySymbol.Hypomixolydian => new[] { "I", "?VII", "IV", "I" },
                    _ => new[] { "I", "V", "I" } // Simplified default
                };
            }

            if (cadence == ZySymbol.Cadence)
            {
                return mode switch
                {
                    ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "IV", "I" },
                    ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "iv", "i" },
                    _ => new[] { "I", "IV", "I" }
                };
            }

            if (cadence == ZySymbol.Cadence)
            {
                return mode switch
                {
                    ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "V", "vi" },
                    ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "V", "VI" },
                    _ => new[] { "I", "V", "vi" }
                };
            }

            if (cadence == ZySymbol.Cadence)
            {
                return mode switch
                {
                    ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "V" },
                    ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "V" },
                    _ => new[] { "I", "V" }
                };
            }

            if (cadence == ZySymbol.Cadence)
            {
                // Phrygian cadence: typically iv6 - V in minor, or ?II - I
                return mode switch
                {
                    ZySymbol.Phrygian or ZySymbol.Hypophrygian => new[] { "iv", "V", "i" },
                    ZySymbol.Minor or ZySymbol.Aeolian => new[] { "?II", "I" },
                    _ => new[] { "?II", "I" }
                };
            }

            // Default progression (no specific cadence or unrecognized cadence)
            return mode switch
            {
                ZySymbol.Major or ZySymbol.Ionian or ZySymbol.Hypoionian => new[] { "I", "IV", "V", "I" },
                ZySymbol.Minor or ZySymbol.Aeolian => new[] { "i", "iv", "V", "i" },
                ZySymbol.Dorian or ZySymbol.Hypodorian => new[] { "i", "IV", "v", "i" },
                ZySymbol.Phrygian or ZySymbol.Hypophrygian => new[] { "i", "?II", "?VII", "i" },
                ZySymbol.Lydian or ZySymbol.Hypolydian => new[] { "I", "II", "V", "I" },
                ZySymbol.Mixolydian or ZySymbol.Hypomixolydian => new[] { "I", "?VII", "IV", "I" },
                _ => new[] { "I" } // Minimal default
            };
        }
    }
}
