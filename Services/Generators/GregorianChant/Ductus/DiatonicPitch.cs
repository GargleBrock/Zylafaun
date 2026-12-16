namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Diatonic pitch names used by the ductus catalogue (D, E, F, G, A, B, C),
    /// plus <see cref="BFlat"/> as a discrete value where the source or mode requires it.
    ///
    /// Phase 1 design choice: B-flat is modeled as a distinct enum value rather than
    /// "B + accidental." A proper accidental-modeling refactor (separating natural pitch
    /// from inflection) is a known future task and is deliberately deferred to keep the
    /// catalogue translation literal.
    ///
    /// Octave is carried separately (e.g., via <c>OctaveOffset</c> on absolute-skeleton
    /// fields); this enum is octave-agnostic.
    /// </summary>
    public enum DiatonicPitch
    {
        D,
        E,
        F,
        G,
        A,
        B,
        C,

        /// <summary>B-flat. Discrete value Phase 1; see type-level remarks.</summary>
        BFlat,
    }
}
