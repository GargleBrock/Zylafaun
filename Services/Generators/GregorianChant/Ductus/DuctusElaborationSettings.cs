using System;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// User-tunable Ductus surface policy. Frequencies are percentages for allowing an
    /// otherwise legal exposed leap to remain audible instead of being absorbed into
    /// passing motion.
    /// </summary>
    public sealed class DuctusElaborationSettings
    {
        public const double DefaultThirdLeapFrequencyPercent = 65.0;
        public const double DefaultFourthLeapFrequencyPercent = 20.0;
        public const int DefaultPostLeapOppositeStepsRequired = 3;

        public double ThirdLeapFrequencyPercent { get; init; } = DefaultThirdLeapFrequencyPercent;

        public double FourthLeapFrequencyPercent { get; init; } = DefaultFourthLeapFrequencyPercent;

        public int PostLeapOppositeStepsRequired { get; init; } = DefaultPostLeapOppositeStepsRequired;

        public static DuctusElaborationSettings Default { get; } = new();

        public static DuctusElaborationSettings FromSharedSettings(SharedSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return new DuctusElaborationSettings
            {
                ThirdLeapFrequencyPercent = Math.Clamp(settings.DuctusThirdLeapFrequencyPercent, 0.0, 100.0),
                FourthLeapFrequencyPercent = Math.Clamp(settings.DuctusFourthLeapFrequencyPercent, 0.0, 100.0),
                PostLeapOppositeStepsRequired = Math.Clamp(settings.DuctusPostLeapOppositeStepsRequired, 0, 8),
            };
        }
    }
}
