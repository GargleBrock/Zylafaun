using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>Authentic vs plagal modal family.</summary>
    public enum ModalFamily
    {
        Authentic,
        Plagal,
    }

    /// <summary>
    /// One of the eight modes as represented in CHANT_MODAL_DUCTUS_CATALOGUE_V0_1.
    /// Carries the modal framework constants (final, tenor, privileged structural pitches)
    /// AND the per-function ductus inventories that will be drawn from during selection.
    ///
    /// The six per-function lists are explicit (not a dictionary) because each modal function
    /// has slightly different downstream consumers (initium elaborator, terminatio elaborator,
    /// etc.) and the explicit shape makes the catalogue translation literal and reviewable.
    /// </summary>
    public sealed class Mode
    {
        /// <summary>Mode number 1-8 (odd = authentic, even = plagal).</summary>
        public int Number { get; init; }

        public ModalFamily ModalFamily { get; init; }

        /// <summary>The finalis (resting tone) of the mode.</summary>
        public DiatonicPitch Final { get; init; }

        /// <summary>The reciting tone (tenor / dominant / tuba).</summary>
        public DiatonicPitch Tenor { get; init; }

        /// <summary>
        /// Diatonic-degree distance from <see cref="Final"/> up to <see cref="Tenor"/>.
        /// Stored explicitly because the relationship is mode-defining (e.g., authentic modes
        /// classically span a fifth final-to-tenor; plagal modes a third) and downstream
        /// elaborators consult it directly rather than recomputing.
        /// </summary>
        public int FinalToTenorInterval { get; init; }

        /// <summary>
        /// Pitches that the catalogue marks as structurally privileged for this mode
        /// (final, tenor, modal pole, characteristic neighbor, etc.). Used by the
        /// PhraseBody elaborator to bias prolongation toward modally significant tones.
        /// </summary>
        public IReadOnlyList<DiatonicPitch> PrivilegedStructuralPitches { get; init; } = new List<DiatonicPitch>();

        // ── Per-function ductus inventories ──
        // Explicit per-function lists rather than a Dictionary<ModalFunction, ...> because
        // each function has a different downstream elaborator with a different signature.

        public IReadOnlyList<Ductus> InitiumDuctus { get; init; } = new List<Ductus>();
        public IReadOnlyList<Ductus> TenorDuctus { get; init; } = new List<Ductus>();
        public IReadOnlyList<Ductus> FlexDuctus { get; init; } = new List<Ductus>();
        public IReadOnlyList<Ductus> MediatioDuctus { get; init; } = new List<Ductus>();
        public IReadOnlyList<Ductus> PhraseBodyDuctus { get; init; } = new List<Ductus>();
        public IReadOnlyList<Ductus> TerminatioDuctus { get; init; } = new List<Ductus>();

        /// <summary>
        /// Optional differentia labels (psalm-tone endings) historically associated with this mode.
        /// Empty / null when the catalogue entry has no differentia data, which is common for
        /// non-psalm-tone genres.
        /// </summary>
        public IReadOnlyList<string>? Differentiae { get; init; }

        /// <summary>
        /// Optional dictionary keyed by historical mediant-cadence label (e.g., "v") to its
        /// attested ductus. Null when the catalogue entry does not carry mediant attestations.
        /// Reserved for richer corpus-driven matching; not consumed by Phase 1 selection.
        /// </summary>
        public IReadOnlyDictionary<string, Ductus>? AttestedMediantCadences { get; init; }

        /// <summary>Convenience accessor used by the selector and tests.</summary>
        public IReadOnlyList<Ductus> GetDuctus(ModalFunction function) => function switch
        {
            ModalFunction.Initium => InitiumDuctus,
            ModalFunction.Tenor => TenorDuctus,
            ModalFunction.Flex => FlexDuctus,
            ModalFunction.Mediatio => MediatioDuctus,
            ModalFunction.PhraseBody => PhraseBodyDuctus,
            ModalFunction.Terminatio => TerminatioDuctus,
            _ => new List<Ductus>(),
        };
    }
}
