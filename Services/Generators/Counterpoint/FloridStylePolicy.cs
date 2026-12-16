using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// Which styles imply FLORID ORGANUM realization (FLORID_ORGANUM_CALLER_DESIGN
    /// §3.4): the sustained-tenor practices — a melismatic voice spun over held
    /// tenor notes — realize at <see cref="SpeciesLevel.Florid"/> with the
    /// medieval sonority vocabulary (the consonant fourth); every other style
    /// stays 1:1 until its own rhythm arrives. Labels must match the style
    /// catalog's (`DiatonicModalityStyleCatalog`); a test pins the pairing.
    /// Deployment-side policy, engine-pure (no UI references).
    /// </summary>
    public static class FloridStylePolicy
    {
        private static readonly HashSet<string> SustainedTenorStyles = new(StringComparer.Ordinal)
        {
            "Aquitanian polyphony",
            "Notre Dame polyphony",
        };

        /// <summary>The species a style's agent realizes at. Null/unknown labels
        /// (agents saved before styles persisted, or non-sustained-tenor styles)
        /// stay note-against-note.</summary>
        public static SpeciesLevel SpeciesFor(string? styleLabel) =>
            styleLabel is not null && SustainedTenorStyles.Contains(styleLabel)
                ? SpeciesLevel.Florid
                : SpeciesLevel.OneToOne;
    }
}
