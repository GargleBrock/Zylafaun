using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// A skeletal sequence of structural pitch events representing one modal-function shape
    /// (Initium, Tenor, Flex, Mediatio, PhraseBody, or Terminatio), per
    /// CHANT_MODAL_DUCTUS_CATALOGUE_V0_1.
    ///
    /// Each ductus is later elaborated into few or many notes per event according to the
    /// required texture; this type carries only the skeleton plus selection metadata,
    /// not the elaborated melody.
    ///
    /// Domain notes (why these fields exist):
    /// <list type="bullet">
    ///   <item><see cref="Offsets"/> are diatonic-degree offsets from <see cref="Target"/>
    ///         (target-relative, NOT final-relative as in legacy <c>CadencePattern.DegreeSequence</c>).</item>
    ///   <item><see cref="AbsoluteSkeleton"/> is used only when the catalogue entry is
    ///         pitch-fixed (e.g., a psalm-tone formula tied to a specific reciting tone);
    ///         most entries leave it null and rely on <see cref="Offsets"/> + <see cref="Target"/>.</item>
    ///   <item><see cref="GenreTags"/> empty list means "no genre information available;
    ///         applicable to any genre" (sentinel-equivalent to <see cref="GenreTag.AllChantGenres"/>).</item>
    ///   <item><see cref="ObligationTags"/> is reserved for the obligation/fulfillment subsystem
    ///         and is not consumed in Phase 1.</item>
    /// </list>
    /// </summary>
    public sealed class Ductus
    {
        /// <summary>Identifier; must be non-empty and contain no spaces (underscores allowed).</summary>
        public string Id { get; init; } = string.Empty;

        /// <summary>Human-readable name for UI / debugging.</summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>Mode number 1-8 (authentic odd, plagal even).</summary>
        public int ModeNumber { get; init; }

        /// <summary>Which modal function this ductus realizes.</summary>
        public ModalFunction ModalFunction { get; init; }

        /// <summary>
        /// Diatonic-degree offsets from <see cref="Target"/>. The last element resolves to the target
        /// (offset 0) for terminatio/mediatio/flex; for initium the LAST element is the arrival.
        /// </summary>
        public IReadOnlyList<int> Offsets { get; init; } = new List<int>();

        /// <summary>
        /// The structural pitch the ductus resolves to (or, for initium, arrives at).
        /// Null means "use the modal-function default for this mode" (resolved by the selector
        /// against the active <c>ModeProfile</c>).
        /// </summary>
        public DiatonicPitch? Target { get; init; }

        /// <summary>
        /// Pitch-fixed skeleton, used only when the source attests an absolute pitch sequence
        /// (e.g., a specific psalm-tone). When non-null this overrides <see cref="Offsets"/>
        /// during realization, but selection still uses the offsets/target metadata.
        /// </summary>
        public IReadOnlyList<DiatonicPitch>? AbsoluteSkeleton { get; init; }

        public EvidenceClass EvidenceClass { get; init; } = EvidenceClass.ScholarlyFunctional;

        /// <summary>
        /// Genre applicability filter. Empty list = universal (no genre information);
        /// otherwise the ductus is selectable only when the active genre is in this list
        /// (or when the selector is invoked with a null genre).
        /// </summary>
        public IReadOnlyList<GenreTag> GenreTags { get; init; } = new List<GenreTag>();

        /// <summary>
        /// True if neumatic elaborators are permitted to expand the skeleton further
        /// (e.g., add passing tones, neighbor figures); false locks the realization to
        /// note-per-event, used for source-attested formulae.
        /// </summary>
        public bool Expandable { get; init; } = true;

        /// <summary>Selection weight; must be positive.</summary>
        public float Weight { get; init; } = 1.0f;

        /// <summary>
        /// Reserved for the obligation/fulfillment subsystem. Not consumed in Phase 1;
        /// catalogue translation may populate it for forward compatibility.
        /// </summary>
        public IReadOnlyList<string> ObligationTags { get; init; } = new List<string>();

        /// <summary>
        /// Validate structural invariants. Mirrors the shape of
        /// <c>CadencePattern.Validate</c> but enforces ductus-specific rules:
        /// Id non-empty/no-spaces, Offsets non-empty, Weight positive,
        /// AbsoluteSkeleton (if present) length-matching Offsets.
        /// </summary>
        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                error = "Ductus Id cannot be empty";
                return false;
            }

            if (Id.Contains(' '))
            {
                error = "Ductus Id must not contain spaces";
                return false;
            }

            if (Offsets == null || Offsets.Count < 1)
            {
                error = "Offsets must contain at least 1 degree";
                return false;
            }

            if (Weight <= 0)
            {
                error = "Weight must be positive";
                return false;
            }

            if (ModeNumber < 1 || ModeNumber > 8)
            {
                error = "ModeNumber must be in [1,8]";
                return false;
            }

            if (AbsoluteSkeleton != null && AbsoluteSkeleton.Count != Offsets.Count)
            {
                error = "AbsoluteSkeleton length must match Offsets length when provided";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>Length of the structural skeleton (event count, not elaborated note count).</summary>
        public int SkeletonLength => Offsets.Count;
    }
}
