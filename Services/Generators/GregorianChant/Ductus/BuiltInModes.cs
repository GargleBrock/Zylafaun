using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// The eight mode descriptors per CHANT_MODAL_DUCTUS_CATALOGUE_V0_1.
    ///
    /// Phase 1 scope: the per-function ductus collections (Initium / Tenor / Flex / Mediatio /
    /// PhraseBody / Terminatio) are intentionally left empty here. The catalogue translation
    /// step populates them by producing fully-populated <see cref="Mode"/> instances; this
    /// file supplies only the modal framework constants (final, tenor, family, privileged
    /// pitches) that the catalogue itself does not redefine.
    ///
    /// Tenor assignments follow the post-11th-century convention (Mode 3 tenor on C, etc.).
    /// </summary>
    public static class BuiltInModes
    {
        // FinalToTenorInterval is in diatonic steps from final UP to tenor.

        public static Mode Mode1 { get; } = new()
        {
            Number = 1,
            ModalFamily = ModalFamily.Authentic,
            Final = DiatonicPitch.D,
            Tenor = DiatonicPitch.A,
            FinalToTenorInterval = 4,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.D, DiatonicPitch.F, DiatonicPitch.A,
            },
        };

        public static Mode Mode2 { get; } = new()
        {
            Number = 2,
            ModalFamily = ModalFamily.Plagal,
            Final = DiatonicPitch.D,
            Tenor = DiatonicPitch.F,
            FinalToTenorInterval = 2,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.D, DiatonicPitch.F, DiatonicPitch.A,
            },
        };

        public static Mode Mode3 { get; } = new()
        {
            Number = 3,
            ModalFamily = ModalFamily.Authentic,
            Final = DiatonicPitch.E,
            Tenor = DiatonicPitch.C,
            FinalToTenorInterval = 5,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.E, DiatonicPitch.G, DiatonicPitch.C,
            },
        };

        public static Mode Mode4 { get; } = new()
        {
            Number = 4,
            ModalFamily = ModalFamily.Plagal,
            Final = DiatonicPitch.E,
            Tenor = DiatonicPitch.A,
            FinalToTenorInterval = 3,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.E, DiatonicPitch.G, DiatonicPitch.A,
            },
        };

        public static Mode Mode5 { get; } = new()
        {
            Number = 5,
            ModalFamily = ModalFamily.Authentic,
            Final = DiatonicPitch.F,
            Tenor = DiatonicPitch.C,
            FinalToTenorInterval = 4,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.F, DiatonicPitch.A, DiatonicPitch.C,
            },
        };

        public static Mode Mode6 { get; } = new()
        {
            Number = 6,
            ModalFamily = ModalFamily.Plagal,
            Final = DiatonicPitch.F,
            Tenor = DiatonicPitch.A,
            FinalToTenorInterval = 2,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.F, DiatonicPitch.A, DiatonicPitch.C,
            },
        };

        public static Mode Mode7 { get; } = new()
        {
            Number = 7,
            ModalFamily = ModalFamily.Authentic,
            Final = DiatonicPitch.G,
            Tenor = DiatonicPitch.D,
            FinalToTenorInterval = 4,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.G, DiatonicPitch.B, DiatonicPitch.D,
            },
        };

        public static Mode Mode8 { get; } = new()
        {
            Number = 8,
            ModalFamily = ModalFamily.Plagal,
            Final = DiatonicPitch.G,
            Tenor = DiatonicPitch.C,
            FinalToTenorInterval = 3,
            PrivilegedStructuralPitches = new List<DiatonicPitch>
            {
                DiatonicPitch.G, DiatonicPitch.B, DiatonicPitch.C,
            },
        };

        /// <summary>The eight modes in order. Per-function ductus collections are empty here;
        /// catalogue translation produces enriched copies that are fed into <see cref="DuctusLibrary"/>.</summary>
        public static IReadOnlyList<Mode> All { get; } = new[]
        {
            Mode1, Mode2, Mode3, Mode4, Mode5, Mode6, Mode7, Mode8,
        };
    }
}
