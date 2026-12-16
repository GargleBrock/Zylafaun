using System.Collections.Immutable;

namespace Zylafaun.Models.Pitch
{
    /// <summary>
    /// Organizational syntax for pitch material - describes the harmonic/melodic language.
    /// </summary>
    public enum Syntax
    {
        /// <summary>
        /// The diatonic modal pitch system (the church modes, tempered). Formerly
        /// misnamed ChantModalityTempered — the chant repertory is a STYLE realized
        /// on this system, not the system itself. Old saves carrying the legacy name
        /// are mapped in CompositionMapper.FromDto(IdiomDto).
        /// </summary>
        DiatonicModalTempered,
        Organum,
        ModalCounterpoint,
        BaroqueTonality,
        Tonality,
        RomanticTonality,
        Chromaticism,
        HarmonicModality,
        Minimalism,
        ToneRow
    }

    /// <summary>
    /// Idiom is the foundational pitch-organization triple:
    /// 1) pitch-class set
    /// 2) pitch-class set origin
    /// 3) organizational system kind
    ///
    /// NOTE: For the current development phase, the system only supports a single active Idiom.
    /// Multi-Idiom support is intentionally stubbed out (see <see cref="IdiomScope"/> and <see cref="IdiomSelection"/>).
    /// </summary>
    public sealed record Idiom(
        ImmutableArray<int> PitchClassSet,
        IdiomOrigin Origin,
        Syntax SystemKind)
    {
        // Note: primary constructor is used for now. Validation is performed by callers/factories.

        public static bool ValidatePitchClassSet(ImmutableArray<int> pcs, out string? message)
        {
            message = null;
            if (pcs.IsDefaultOrEmpty) { message = "Pitch-class set must not be empty."; return false; }

            var seen = new bool[12];
            foreach (var pc in pcs)
            {
                if (pc is < 0 or > 11) { message = "Pitch-class set contains a value outside [0..11]."; return false; }
                if (seen[pc]) { message = "Pitch-class set contains duplicates."; return false; }
                seen[pc] = true;
            }
            return true;
        }

        public override string ToString()
            => $"Idiom(System={SystemKind}, Origin={Origin.Kind}, PCS={{{string.Join(",", PitchClassSet)}}})";
    }

    public enum IdiomOriginKind
    {
        Unknown = 0,
        UserSpecified = 1,
        DerivedFromMaterial = 2,
        Imported = 3,
        Generated = 4
    }

    public sealed record IdiomOrigin(IdiomOriginKind Kind, string? Description = null, ImmutableDictionary<string, object?>? Metadata = null)
    {
        public static IdiomOrigin Unknown(string? description = null) => new(IdiomOriginKind.Unknown, description);
        public static IdiomOrigin UserSpecified(string? description = null) => new(IdiomOriginKind.UserSpecified, description);
    }

    /// <summary>
    /// Stub for future multi-Idiom routing. A scope identifies where an Idiom applies
    /// (e.g., a span, channels, or a deep-structure branch). Not yet enforced.
    /// </summary>
    public sealed record IdiomScope(
        string? ScopeId = null,
        ImmutableArray<int>? Channels = null,
        string? Notes = null);

    /// <summary>
    /// Stub for future multi-Idiom selection. During single-Idiom phase, implementations should
    /// return exactly one selection with <see cref="IsDominant"/> = true.
    /// </summary>
    public sealed record IdiomSelection(Idiom Idiom, IdiomScope Scope, bool IsDominant);

    public static class IdiomDefaults
    {
        public static Idiom DefaultCMajorLike()
            => Create(
                PitchClassSet: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
                Origin: IdiomOrigin.UserSpecified("Default"),
                SystemKind: Syntax.Tonality);

        public static Idiom Create(ImmutableArray<int> PitchClassSet, IdiomOrigin Origin, Syntax SystemKind)
        {
            if (Origin == null) throw new ArgumentNullException(nameof(Origin));
            if (PitchClassSet.IsDefault) PitchClassSet = ImmutableArray<int>.Empty;
            if (!Idiom.ValidatePitchClassSet(PitchClassSet, out var msg)) throw new ArgumentException(msg, nameof(PitchClassSet));
            return new Idiom(PitchClassSet, Origin, SystemKind);
        }
    }
}
