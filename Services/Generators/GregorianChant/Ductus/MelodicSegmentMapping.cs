using System;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Maps the editor-level <see cref="MelodicSegmentKind"/> taxonomy onto the six-function
    /// Ductus modal-function model plus an optional <see cref="GenreTag"/> qualifier.
    ///
    /// <para>The Ductus catalogue intentionally exposes only six modal functions
    /// (<see cref="ModalFunction"/>). Many editor segment kinds collapse onto the same
    /// function but differ by genre context (e.g. <see cref="MelodicSegmentKind.Body"/>
    /// and <see cref="MelodicSegmentKind.WideBody"/> are both <see cref="ModalFunction.PhraseBody"/>).
    /// The genre qualifier is therefore the
    /// disambiguating axis used at selection time. A <c>null</c> genre means
    /// "no genre constraint" and matches universal/genreless ductus.</para>
    /// </summary>
    public static class MelodicSegmentMapping
    {
        /// <summary>
        /// Returns <c>true</c> when the segment kind has a genuine ductus in the
        /// catalogue and should be realized via the Ductus pipeline; <c>false</c>
        /// when the kind has no native ductus and must be routed to the
        /// centonization fallback.
        ///
        /// <para>The Ductus catalogue exposes only six <see cref="ModalFunction"/>
        /// buckets; many editor segment kinds have historically been collapsed
        /// onto <see cref="ModalFunction.Terminatio"/> only because no better
        /// bucket existed. That collapse forces non-cadential closural / appendage
        /// kinds to behave as if they were terminations, which is musically wrong.
        /// Per design decision (2025-12), such segments now bypass the ductus
        /// selector entirely and are handed to the centonization path.</para>
        ///
        /// <para>Eligible (genuine ductus): <see cref="MelodicSegmentKind.Initium"/>,
        /// <see cref="MelodicSegmentKind.HighOpening"/>, <see cref="MelodicSegmentKind.Tenor"/>,
        /// <see cref="MelodicSegmentKind.Body"/>, <see cref="MelodicSegmentKind.WideBody"/>,
        /// <see cref="MelodicSegmentKind.Flexa"/>, <see cref="MelodicSegmentKind.Mediatio"/>,
        /// <see cref="MelodicSegmentKind.Termination"/>.</para>
        ///
        /// <para>Ineligible (centonize): <see cref="MelodicSegmentKind.Preparatio"/>,
        /// <see cref="MelodicSegmentKind.Cauda"/>, <see cref="MelodicSegmentKind.CadentialExtension"/>,
        /// <see cref="MelodicSegmentKind.TerminalMelismaAppendage"/>,
        /// <see cref="MelodicSegmentKind.InternalMelisma"/>,
        /// <see cref="MelodicSegmentKind.ConjunctiveClosure"/>,
        /// <see cref="MelodicSegmentKind.SoftDescentClosure"/>,
        /// <see cref="MelodicSegmentKind.FinalisLandingClosure"/>,
        /// <see cref="MelodicSegmentKind.EmphaticFinalisLandingClosure"/>.</para>
        ///
        /// <para><see cref="MelodicSegmentKind.Inventio"/> and
        /// <see cref="MelodicSegmentKind.Transitus"/> are free-invention kinds and
        /// are neither ductus-eligible nor centonized; the caller continues to
        /// handle them via the existing skip-with-warning path.</para>
        /// </summary>
        public static bool IsDuctusEligible(MelodicSegmentKind kind) => kind switch
        {
            MelodicSegmentKind.Initium      => true,
            MelodicSegmentKind.HighOpening  => true,
            MelodicSegmentKind.Tenor        => true,
            MelodicSegmentKind.Body         => true,
            MelodicSegmentKind.WideBody     => true,
            MelodicSegmentKind.Flexa        => true,
            MelodicSegmentKind.Mediatio     => true,
            MelodicSegmentKind.Termination  => true,

            // Closural / appendage / preparatory kinds: no honest ductus exists for
            // them in the catalogue. They previously collapsed onto Terminatio,
            // which produced finalis-landing cadences for words that should not
            // cadence (e.g. Preparatio). These now route to centonization.
            MelodicSegmentKind.Preparatio                    => false,
            MelodicSegmentKind.Cauda                         => false,
            MelodicSegmentKind.CadentialExtension            => false,
            MelodicSegmentKind.TerminalMelismaAppendage      => false,
            MelodicSegmentKind.InternalMelisma               => false,
            MelodicSegmentKind.ConjunctiveClosure            => false,
            MelodicSegmentKind.SoftDescentClosure            => false,
            MelodicSegmentKind.FinalisLandingClosure         => false,
            MelodicSegmentKind.EmphaticFinalisLandingClosure => false,

            // Free-invention kinds: caller skips with a warning; not centonized.
            MelodicSegmentKind.Inventio  => false,
            MelodicSegmentKind.Transitus => false,

            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind,
                $"Unmapped MelodicSegmentKind value: {kind}")
        };

        /// <summary>
        /// Returns the modal function and (optional) genre tag corresponding to a
        /// <see cref="MelodicSegmentKind"/>.
        ///
        /// <para><b>Note:</b> Several kinds (the closural / appendage set listed in
        /// <see cref="IsDuctusEligible"/>) still appear in the switch below mapped
        /// to <see cref="ModalFunction.Terminatio"/>, but those rows are dead for
        /// the runtime Ductus path: the caller now consults
        /// <see cref="IsDuctusEligible"/> first and routes ineligible kinds to the
        /// centonization fallback before <see cref="Map"/> is reached. The rows
        /// are retained for reference and for any non-Ductus consumer that still
        /// asks the question.</para>
        /// </summary>
        /// <exception cref="NotImplementedException">
        /// Thrown for free/generative kinds (<see cref="MelodicSegmentKind.Inventio"/>,
        /// <see cref="MelodicSegmentKind.Transitus"/>) — these have no canonical modal-function
        /// mapping and must be handled by a higher layer once their generator path is designed.
        /// </exception>
        public static (ModalFunction Function, GenreTag? Genre) Map(MelodicSegmentKind kind) => kind switch
        {
            // ── Opening ────────────────────────────────────────────────
            MelodicSegmentKind.Initium      => (ModalFunction.Initium, (GenreTag?)null),
            MelodicSegmentKind.HighOpening  => (ModalFunction.Initium, GenreTag.Responsory),

            // ── Sustained / Body ───────────────────────────────────────
            MelodicSegmentKind.Tenor        => (ModalFunction.Tenor, (GenreTag?)null),
            MelodicSegmentKind.Body         => (ModalFunction.PhraseBody, (GenreTag?)null),
            MelodicSegmentKind.WideBody     => (ModalFunction.PhraseBody, GenreTag.Responsory),

            // ── Inflection ─────────────────────────────────────────────
            MelodicSegmentKind.Flexa              => (ModalFunction.Flex, (GenreTag?)null),
            MelodicSegmentKind.Mediatio           => (ModalFunction.Mediatio, (GenreTag?)null),
            MelodicSegmentKind.InternalMelisma    => (ModalFunction.PhraseBody, GenreTag.Responsory),

            // ── Terminal ───────────────────────────────────────────────
            MelodicSegmentKind.Preparatio                    => (ModalFunction.Terminatio, (GenreTag?)null),
            MelodicSegmentKind.Termination                   => (ModalFunction.Terminatio, (GenreTag?)null),
            MelodicSegmentKind.ConjunctiveClosure            => (ModalFunction.Terminatio, GenreTag.OfficePsalmTone),
            MelodicSegmentKind.SoftDescentClosure            => (ModalFunction.Terminatio, GenreTag.Responsory),
            MelodicSegmentKind.FinalisLandingClosure         => (ModalFunction.Terminatio, GenreTag.Tract),
            MelodicSegmentKind.EmphaticFinalisLandingClosure => (ModalFunction.Terminatio, (GenreTag?)null),

            // ── Appendage ──────────────────────────────────────────────
            MelodicSegmentKind.Cauda                    => (ModalFunction.Terminatio, (GenreTag?)null),
            MelodicSegmentKind.TerminalMelismaAppendage => (ModalFunction.Terminatio, GenreTag.Alleluia),
            MelodicSegmentKind.CadentialExtension       => (ModalFunction.Terminatio, (GenreTag?)null),

            // ── Free / generative ──────────────────────────────────────
            // These kinds have no canonical modal-function mapping. Per the design
            // decision, raise here so the call site is forced to address them when
            // the user-driven free-invention pathway is designed.
            MelodicSegmentKind.Inventio  => throw new NotImplementedException(
                "MelodicSegmentKind.Inventio has no canonical (ModalFunction, GenreTag) mapping; " +
                "the free-invention generator pathway is not yet designed."),
            MelodicSegmentKind.Transitus => throw new NotImplementedException(
                "MelodicSegmentKind.Transitus has no canonical (ModalFunction, GenreTag) mapping; " +
                "the bridge/transition generator pathway is not yet designed."),

            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind,
                $"Unmapped MelodicSegmentKind value: {kind}")
        };
    }
}
