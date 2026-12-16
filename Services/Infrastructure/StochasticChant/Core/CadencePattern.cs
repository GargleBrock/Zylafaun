using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public sealed class CadencePattern
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;

        public IReadOnlyList<int> DegreeSequence { get; init; } = new List<int>();

        public int AllowedOrnamentPrefixLength { get; init; }

        public int PreferredApproachDirection { get; init; }

        /// <summary>
        /// Which modal structural tone this cadence pattern resolves to.
        /// Used by <see cref="CadenceDetectionTable"/> and <see cref="CadenceDetector"/>
        /// to classify detected cadences as final or tenor arrivals.
        /// Default: <see cref="CadenceTarget.Final"/>.
        /// </summary>
        public CadenceTarget Target { get; init; } = CadenceTarget.Final;

        public float Weight { get; init; } = 1.0f;

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                error = "Cadence Id cannot be empty";
                return false;
            }

            if (Id.Contains(' '))
            {
                error = "Cadence Id must not contain spaces";
                return false;
            }

            if (DegreeSequence == null || DegreeSequence.Count < 2)
            {
                error = "DegreeSequence must contain at least 2 degrees";
                return false;
            }

            if (Weight <= 0)
            {
                error = "Weight must be positive";
                return false;
            }

            if (AllowedOrnamentPrefixLength < 0)
            {
                error = "AllowedOrnamentPrefixLength cannot be negative";
                return false;
            }

            if (PreferredApproachDirection < -1 || PreferredApproachDirection > 1)
            {
                error = "PreferredApproachDirection must be -1, 0, or 1";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public int TotalLength => DegreeSequence.Count + AllowedOrnamentPrefixLength;

        public int FinalDegree => DegreeSequence[DegreeSequence.Count - 1];
    }
}
