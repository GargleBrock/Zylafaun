using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    /// <summary>
    /// Mechanical, position-only descriptors derived from a <see cref="CentoFragment"/>'s
    /// <see cref="CentoFragment.Degrees"/> sequence. Used by <see cref="CentoFragmentPicker"/>
    /// to rank candidates against a <see cref="CentoSelectionContext"/>.
    ///
    /// <para>
    /// <b>Scope discipline (load-bearing):</b> Every field here must be derivable purely
    /// from the degree sequence (and, where unavoidable, the fragment's <see cref="CentoFragment.Mode"/>
    /// number). Nothing here may encode a musicological claim about the fragment's role,
    /// "incipit-ness", "initium-ness", modal establishment, cadential strength, or any
    /// property the upstream <see cref="Corpus.CantusFunctionalSegmenter"/> cannot
    /// reliably supply. The corpus's <see cref="Corpus.CantusFunctionalKind"/> labels are
    /// positional artifacts of segmentation, not musicological guarantees, and the
    /// descriptor layer must not pretend otherwise.
    /// </para>
    /// </summary>
    public readonly record struct CentoFragmentDescriptors(
        int OpeningDegree,
        int ClosingDegree,
        int OpeningInterval,
        int ClosingInterval,
        int Length,
        int MinDegree,
        int MaxDegree)
    {
        /// <summary>
        /// Compute descriptors from a degree sequence. For an empty sequence, returns
        /// a zeroed descriptor — callers should treat empty fragments as unrankable.
        /// </summary>
        public static CentoFragmentDescriptors From(ImmutableArray<int> degrees)
        {
            if (degrees.IsDefaultOrEmpty)
                return default;

            int opening = degrees[0];
            int closing = degrees[degrees.Length - 1];
            int openingInterval = degrees.Length >= 2 ? degrees[1] - degrees[0] : 0;
            int closingInterval = degrees.Length >= 2 ? degrees[degrees.Length - 1] - degrees[degrees.Length - 2] : 0;

            int min = degrees[0];
            int max = degrees[0];
            for (int i = 1; i < degrees.Length; i++)
            {
                int d = degrees[i];
                if (d < min) min = d;
                if (d > max) max = d;
            }

            return new CentoFragmentDescriptors(
                OpeningDegree: opening,
                ClosingDegree: closing,
                OpeningInterval: openingInterval,
                ClosingInterval: closingInterval,
                Length: degrees.Length,
                MinDegree: min,
                MaxDegree: max);
        }

        /// <summary>
        /// Convenience overload that pulls the degree sequence off the fragment.
        /// </summary>
        public static CentoFragmentDescriptors From(CentoFragment fragment)
            => From(fragment.Degrees);
    }
}
