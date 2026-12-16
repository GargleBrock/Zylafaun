using System;
using Zylafaun.Models.Pitch;

namespace Zylafaun.Models.Resources.Pitch
{
    /// <summary>
    /// Authoritative resource payload representing an Idiom pitch organization.
    /// 
    /// Weight determines precedence: higher weight = lower order number (Order 1 is highest priority).
    /// When weights are equal, CreationTime is used as a tiebreaker (earlier = higher precedence).
    /// 
    /// Order calculation (for up to 3 Idioms):
    /// - Order 1: Highest weight (or earliest if tied)
    /// - Order 2: Second highest weight
    /// - Order 3: Third highest weight
    /// 
    /// NOTE: Maximum 3 Idioms per composition.
    /// </summary>
    public sealed record IdiomResource(
        Idiom Idiom,
        double Weight = 1.0)
    {
        public double Weight { get; init; } = Weight is >= 0.0 and <= 1.0
            ? Weight
            : throw new ArgumentOutOfRangeException(nameof(Weight), "Weight must be between 0.0 and 1.0.");

        public DateTime CreationTime { get; init; } = DateTime.UtcNow;

        public override string ToString() => $"IdiomResource({Idiom}, Weight={Weight})";
    }
}
