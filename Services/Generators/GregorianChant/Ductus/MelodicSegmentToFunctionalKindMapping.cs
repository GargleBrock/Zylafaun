using System;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Maps a word's <see cref="MelodicSegmentKind"/> to the corpus-side
    /// <see cref="CantusFunctionalKind"/> bucket that γ corpus-fitting should draw from.
    ///
    /// <para>The four corpus buckets correspond to functional roles within a chant:
    /// <list type="bullet">
    ///   <item><see cref="CantusFunctionalKind.Incipit"/> — opening / modal-establishing material.</item>
    ///   <item><see cref="CantusFunctionalKind.Mediation"/> — sustained recitation and mid-cadence.</item>
    ///   <item><see cref="CantusFunctionalKind.Termination"/> — pre-cadential and final cadential material.</item>
    ///   <item><see cref="CantusFunctionalKind.Melisma"/> — internal/terminal melismatic expansions.</item>
    /// </list></para>
    ///
    /// <para>Free-invention segments (<see cref="MelodicSegmentKind.Inventio"/> and
    /// <see cref="MelodicSegmentKind.Transitus"/>) have no corpus counterpart and throw
    /// <see cref="NotSupportedException"/> — the caller should warn and skip per the
    /// established Phase 2 contract.</para>
    /// </summary>
    internal static class MelodicSegmentToFunctionalKindMapping
    {
        public static CantusFunctionalKind Map(MelodicSegmentKind segment) => segment switch
        {
            // Opening: establishes mode and reciting pitch.
            MelodicSegmentKind.Initium => CantusFunctionalKind.Incipit,
            MelodicSegmentKind.HighOpening => CantusFunctionalKind.Incipit,

            // Sustained: recitation/main body.
            MelodicSegmentKind.Tenor => CantusFunctionalKind.Mediation,
            MelodicSegmentKind.Body => CantusFunctionalKind.Mediation,
            MelodicSegmentKind.WideBody => CantusFunctionalKind.Mediation,

            // Inflection: minor articulation within recitation; treated as mediation
            // because it sits inside the recitation zone, not a true cadence.
            MelodicSegmentKind.Flexa => CantusFunctionalKind.Mediation,
            MelodicSegmentKind.Mediatio => CantusFunctionalKind.Mediation,

            // Internal melisma is the only mid-phrase melismatic segment.
            MelodicSegmentKind.InternalMelisma => CantusFunctionalKind.Melisma,

            // Terminal: pre-cadential and cadential closure.
            MelodicSegmentKind.Preparatio => CantusFunctionalKind.Termination,
            MelodicSegmentKind.Termination => CantusFunctionalKind.Termination,
            MelodicSegmentKind.ConjunctiveClosure => CantusFunctionalKind.Termination,
            MelodicSegmentKind.SoftDescentClosure => CantusFunctionalKind.Termination,
            MelodicSegmentKind.FinalisLandingClosure => CantusFunctionalKind.Termination,
            MelodicSegmentKind.EmphaticFinalisLandingClosure => CantusFunctionalKind.Termination,

            // Appendages: melismatic tails attached to the cadence.
            MelodicSegmentKind.Cauda => CantusFunctionalKind.Melisma,
            MelodicSegmentKind.TerminalMelismaAppendage => CantusFunctionalKind.Melisma,
            MelodicSegmentKind.CadentialExtension => CantusFunctionalKind.Melisma,

            // Free-invention has no corpus analogue; let the caller warn-and-skip.
            _ => throw new NotSupportedException(
                $"MelodicSegmentKind.{segment} has no CantusFunctionalKind mapping; " +
                $"free-invention segments are not eligible for γ corpus fitting.")
        };
    }
}
