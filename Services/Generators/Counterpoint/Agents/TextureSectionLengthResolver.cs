using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// Resolves the lengths of an agent's texture units over the texture section a
    /// caller hands it (the settled length semantics, ISS-088):
    ///
    ///   • an explicit per-unit length list → read top-to-bottom, one per unit;
    ///   • no list + a single texture → the whole duration IS that texture's length;
    ///   • no list + several textures → the configured relative weights divide the
    ///     duration.
    ///
    /// CHRONONS ONLY. The design's "list of seconds" is a wall-clock convenience of
    /// the caller: converting seconds to chronons needs the tempo, which only the
    /// caller/blackboard knows — so this resolver takes the list already converted.
    /// Division is exact and deterministic: integer lengths sum precisely to the
    /// duration (largest-remainder rounding, earlier unit wins ties).
    /// </summary>
    public static class TextureSectionLengthResolver
    {
        /// <summary>
        /// The resolved chronon length of each texture unit, in texture-section order.
        /// </summary>
        /// <param name="textureSection">The agent's configured texture units (their
        /// <see cref="TextureUnitEntry.Weight"/>s are the relative shares).</param>
        /// <param name="durationChronons">The texture-section duration the caller hands
        /// the agent. Ignored when <paramref name="perUnitLengths"/> is supplied.</param>
        /// <param name="perUnitLengths">Optional explicit lengths (chronons), one per
        /// unit, read top-to-bottom. Must match the unit count exactly.</param>
        public static IReadOnlyList<ulong> Resolve(
            IReadOnlyList<TextureUnitEntry> textureSection,
            ulong durationChronons,
            IReadOnlyList<ulong>? perUnitLengths = null)
        {
            if (textureSection is null) throw new ArgumentNullException(nameof(textureSection));
            if (textureSection.Count == 0) return Array.Empty<ulong>();

            if (perUnitLengths is not null)
            {
                if (perUnitLengths.Count != textureSection.Count)
                    throw new ArgumentException(
                        $"Explicit length list has {perUnitLengths.Count} entries for {textureSection.Count} texture units; they must match.",
                        nameof(perUnitLengths));
                return perUnitLengths.ToArray();
            }

            if (textureSection.Count == 1)
                return new[] { durationChronons };

            double totalWeight = textureSection.Sum(u => Math.Max(0.0, u.Weight));
            if (totalWeight <= 0)
            {
                // Degenerate weights: divide evenly rather than fail — the timeline
                // normalizes weights, so this only occurs on hand-built texture sections.
                var even = new ulong[textureSection.Count];
                ulong share = durationChronons / (ulong)textureSection.Count;
                for (int i = 0; i < even.Length; i++) even[i] = share;
                even[0] += durationChronons - share * (ulong)textureSection.Count;
                return even;
            }

            // Largest-remainder: floor each share, then hand the leftover chronons
            // to the units with the largest fractional parts (earlier unit on ties).
            var floors = new ulong[textureSection.Count];
            var remainders = new (double Fraction, int Index)[textureSection.Count];
            ulong assigned = 0;
            for (int i = 0; i < textureSection.Count; i++)
            {
                double exact = durationChronons * (Math.Max(0.0, textureSection[i].Weight) / totalWeight);
                floors[i] = (ulong)Math.Floor(exact);
                remainders[i] = (exact - Math.Floor(exact), i);
                assigned += floors[i];
            }

            ulong leftover = durationChronons - assigned;
            foreach (var (_, index) in remainders
                         .OrderByDescending(r => r.Fraction)
                         .ThenBy(r => r.Index))
            {
                if (leftover == 0) break;
                floors[index]++;
                leftover--;
            }

            return floors;
        }
    }
}
