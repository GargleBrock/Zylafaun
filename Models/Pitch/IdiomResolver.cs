using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Models.Resources;
using Zylafaun.Models.Resources.Pitch;

namespace Zylafaun.Models.Pitch
{
    public static class IdiomResolver
    {
        /// <summary>
        /// Resolve the single active Idiom for a schematic segment.
        /// 
        /// Current phase: assumes at most one Idiom exists and uses a reasonable default otherwise.
        /// </summary>
        public static Idiom ResolveSingleOrDefault(ChannelSchematic schematic)
        {
            if (schematic == null) throw new ArgumentNullException(nameof(schematic));

            if (TryGetSingle(schematic.Foundation, out var a))
                return a;

            return IdiomDefaults.DefaultCMajorLike();
        }

        public static bool TryGetSingle(ResolvedResource? foundation, out Idiom idiom)
        {
            idiom = IdiomDefaults.DefaultCMajorLike();

            if (foundation?.Payload is IdiomResource ar)
            {
                idiom = ar.Idiom;
                return true;
            }

            if (foundation?.Payload is Idiom a3)
            {
                idiom = a3;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Stub for future work: resolve all Idiom selections affecting the schematic.
        /// 
        /// Intended future behavior:
        /// - return 1+ selections
        /// - exactly one selection is dominant
        /// - the rest are lateral/channel-scoped
        /// </summary>
        public static IReadOnlyList<IdiomSelection> ResolveSelections(ChannelSchematic schematic)
            => throw new NotSupportedException("Multi-Idiom support is not implemented yet.");

        /// <summary>
        /// Stub for future work: resolve a dominant Idiom plus lateral selections.
        /// </summary>
        public static (IdiomSelection Dominant, ImmutableArray<IdiomSelection> Lateral) ResolveDominantAndLateral(ChannelSchematic schematic)
            => throw new NotSupportedException("Multi-Idiom support is not implemented yet.");
    }
}
