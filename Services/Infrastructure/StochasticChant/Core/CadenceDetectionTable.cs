using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// A loadable table of cadence patterns used by <see cref="CadenceDetector"/>
    /// to recognize cadential arrivals in generated melodic entries.
    ///
    /// Two independently loadable lists:
    /// <list type="bullet">
    ///   <item><see cref="FinalCadences"/>: patterns resolving to the modal final (degree 0).</item>
    ///   <item><see cref="TenorCadences"/>: patterns resolving to the modal tenor/dominant.</item>
    /// </list>
    ///
    /// Per the Musical Playground philosophy, tables are data — not hardcoded theory.
    /// Users can replace, extend, or clear them.  <see cref="CreateDefault"/> provides
    /// historically-informed defaults as a starting point.
    /// </summary>
    public sealed class CadenceDetectionTable
    {
        /// <summary>
        /// Cadence patterns that resolve to the modal final (scale degree 0).
        /// Matched cadences receive phrase-level rest treatment (eighth note).
        /// </summary>
        public ImmutableArray<CadencePattern> FinalCadences { get; init; } =
            ImmutableArray<CadencePattern>.Empty;

        /// <summary>
        /// Cadence patterns that resolve to the modal tenor/dominant.
        /// The detector validates that the terminal pitch matches
        /// <see cref="Modal.ModalContract.TenorDegree"/> for the active mode.
        /// </summary>
        public ImmutableArray<CadencePattern> TenorCadences { get; init; } =
            ImmutableArray<CadencePattern>.Empty;

        /// <summary>
        /// Cadence patterns that resolve to a participatory pitch (non-structural
        /// tone permitted as a fallback terminal). Empty by default — when empty,
        /// the allocator's hardcoded participatory rule (default quarter,
        /// match-if-longer) applies. When populated, the detector matches against
        /// these patterns using the participatory pitch as the target tone (degree 0).
        /// </summary>
        /// <remarks>
        /// The "target tone" for participatory patterns is the actual landing pitch
        /// of the candidate terminal, not a fixed modal degree, because participatory
        /// pitches are not structurally fixed by the mode framework.
        /// </remarks>
        public ImmutableArray<CadencePattern> ParticipatoryCadences { get; init; } =
            ImmutableArray<CadencePattern>.Empty;

        /// <summary>
        /// Maximum number of trailing entries to scan for pattern matches.
        /// Derived from the longest pattern in either list.
        /// </summary>
        public int MaxScanLength { get; }

        public CadenceDetectionTable()
        {
            MaxScanLength = ComputeMaxScanLength(FinalCadences, TenorCadences, ParticipatoryCadences);
        }

        /// <summary>
        /// Creates a table with the given pattern lists.
        /// </summary>
        public CadenceDetectionTable(
            ImmutableArray<CadencePattern> finalCadences,
            ImmutableArray<CadencePattern> tenorCadences)
            : this(finalCadences, tenorCadences, ImmutableArray<CadencePattern>.Empty)
        {
        }

        /// <summary>
        /// Creates a table with the given pattern lists, including a participatory list.
        /// </summary>
        public CadenceDetectionTable(
            ImmutableArray<CadencePattern> finalCadences,
            ImmutableArray<CadencePattern> tenorCadences,
            ImmutableArray<CadencePattern> participatoryCadences)
        {
            FinalCadences = finalCadences;
            TenorCadences = tenorCadences;
            ParticipatoryCadences = participatoryCadences;
            MaxScanLength = ComputeMaxScanLength(finalCadences, tenorCadences, participatoryCadences);
        }

        /// <summary>
        /// Creates a default table with historically-informed cadence patterns.
        /// These are starting-point defaults — users retain full creative control.
        /// </summary>
        public static CadenceDetectionTable CreateDefault()
        {
            var finals = ImmutableArray.Create(
                new CadencePattern
                {
                    Id = "detect-direct-final",
                    Name = "Direct to Final",
                    DegreeSequence = new List<int> { 1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.0f,
                    Target = CadenceTarget.Final
                },
                new CadencePattern
                {
                    Id = "detect-stepwise-descent",
                    Name = "Stepwise Descent to Final",
                    DegreeSequence = new List<int> { 2, 1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.5f,
                    Target = CadenceTarget.Final
                },
                new CadencePattern
                {
                    Id = "detect-extended-descent",
                    Name = "Extended Descent to Final",
                    DegreeSequence = new List<int> { 3, 2, 1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.5f,
                    Target = CadenceTarget.Final
                },
                new CadencePattern
                {
                    Id = "detect-phrygian-approach",
                    Name = "Phrygian Approach (below)",
                    DegreeSequence = new List<int> { -1, 0 },
                    PreferredApproachDirection = -1,
                    Weight = 1.0f,
                    Target = CadenceTarget.Final
                },
                new CadencePattern
                {
                    Id = "detect-dip-resolve",
                    Name = "Dip Below and Resolve",
                    DegreeSequence = new List<int> { 2, 1, -1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.2f,
                    Target = CadenceTarget.Final
                },
                new CadencePattern
                {
                    Id = "detect-subfinal-resolve",
                    Name = "Subfinal Resolve",
                    DegreeSequence = new List<int> { 1, -1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.0f,
                    Target = CadenceTarget.Final
                });

            var tenors = ImmutableArray.Create(
                new CadencePattern
                {
                    Id = "detect-direct-tenor",
                    Name = "Direct to Tenor",
                    DegreeSequence = new List<int> { 1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.0f,
                    Target = CadenceTarget.Tenor
                },
                new CadencePattern
                {
                    Id = "detect-stepwise-tenor",
                    Name = "Stepwise Ascent to Tenor",
                    DegreeSequence = new List<int> { -1, 0 },
                    PreferredApproachDirection = -1,
                    Weight = 1.0f,
                    Target = CadenceTarget.Tenor
                },
                new CadencePattern
                {
                    Id = "detect-descent-to-tenor",
                    Name = "Descent to Tenor",
                    DegreeSequence = new List<int> { 2, 1, 0 },
                    PreferredApproachDirection = 1,
                    Weight = 1.5f,
                    Target = CadenceTarget.Tenor
                },
                new CadencePattern
                {
                    Id = "detect-ascent-to-tenor",
                    Name = "Ascent to Tenor",
                    DegreeSequence = new List<int> { -2, -1, 0 },
                    PreferredApproachDirection = -1,
                    Weight = 1.2f,
                    Target = CadenceTarget.Tenor
                });

            return new CadenceDetectionTable(finals, tenors);
        }

        private static int ComputeMaxScanLength(
            ImmutableArray<CadencePattern> finals,
            ImmutableArray<CadencePattern> tenors,
            ImmutableArray<CadencePattern> participatory)
        {
            int max = 0;
            foreach (var p in finals)
            {
                if (p.TotalLength > max) max = p.TotalLength;
            }
            foreach (var p in tenors)
            {
                if (p.TotalLength > max) max = p.TotalLength;
            }
            foreach (var p in participatory)
            {
                if (p.TotalLength > max) max = p.TotalLength;
            }
            return max;
        }
    }
}
