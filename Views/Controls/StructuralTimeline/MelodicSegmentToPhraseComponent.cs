namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Maps a structural <see cref="MelodicSegmentKind"/> (the editor-level taxonomy
/// that lives on a word's <c>MelodicSegment</c>) onto the matching
/// <see cref="PhraseComponentKind"/> (the phrase-level taxonomy stamped onto
/// every emitted <c>ChantSchematic</c>).
///
/// <para>This mapper exists because <see cref="WordNode"/> historically defaulted
/// every word's <see cref="WordNode.PhraseComponent"/> to
/// <see cref="PhraseComponentKind.Intonation"/>, which then propagated through
/// the schematic and provenance pipeline (see <c>ChantSchematic.PhraseComponent</c>
/// and <c>ProgenitorLink.ProvenancePhraseComponent</c>). The result was that
/// every emitted note carried an <c>Intonation</c> provenance regardless of the
/// word's actual structural role. Deriving the phrase component from the segment
/// kind closes that gap.</para>
///
/// <para>Anchor rows (musically authoritative):</para>
/// <list type="bullet">
///   <item><see cref="MelodicSegmentKind.Initium"/> → <see cref="PhraseComponentKind.Intonation"/>.</item>
///   <item><see cref="MelodicSegmentKind.Tenor"/> → <see cref="PhraseComponentKind.StableRecitation"/>.</item>
///   <item><see cref="MelodicSegmentKind.Mediatio"/> → <see cref="PhraseComponentKind.Transitional"/>.</item>
///   <item><see cref="MelodicSegmentKind.Termination"/> → <see cref="PhraseComponentKind.Cadential"/>.</item>
///   <item><see cref="MelodicSegmentKind.Preparatio"/> → <see cref="PhraseComponentKind.Transitional"/>
///         (explicitly NOT Cadential: Preparatio leads into the next word, it does not cadence).</item>
/// </list>
/// </summary>
public static class MelodicSegmentToPhraseComponent
{
    /// <summary>
    /// Returns the phrase component that best characterises a given segment kind
    /// for the purpose of provenance stamping and downstream phrase-level rules.
    /// </summary>
    public static PhraseComponentKind Map(MelodicSegmentKind segment) => segment switch
    {
        // ── Openings ──
        MelodicSegmentKind.Initium                       => PhraseComponentKind.Intonation,
        // High openings start at the top of the ambitus and descend toward tenor —
        // this matches Exclamatory's "begins at the top of the ambitus and
        // descends toward the tenor" definition.
        MelodicSegmentKind.HighOpening                   => PhraseComponentKind.Exclamatory,

        // ── Sustained / Body ──
        MelodicSegmentKind.Tenor                         => PhraseComponentKind.StableRecitation,
        MelodicSegmentKind.Body                          => PhraseComponentKind.StableRecitation,
        // WideBody actively explores a broader ambitus (moves the modal centre),
        // which lines up with the Progressive medial role.
        MelodicSegmentKind.WideBody                      => PhraseComponentKind.Progressive,

        // ── Inflection ──
        MelodicSegmentKind.Flexa                         => PhraseComponentKind.Parenthetical,
        MelodicSegmentKind.Mediatio                      => PhraseComponentKind.Transitional,
        MelodicSegmentKind.InternalMelisma               => PhraseComponentKind.Elaborative,

        // ── Pre-cadential / Cadential ──
        // Preparatio leads INTO the next word; it must not be marked Cadential.
        MelodicSegmentKind.Preparatio                    => PhraseComponentKind.Transitional,
        MelodicSegmentKind.Termination                   => PhraseComponentKind.Cadential,
        // Conjunctive closure is shaped to join the next opening; it functions
        // as a bridge between phrases more than a free-standing cadence.
        MelodicSegmentKind.ConjunctiveClosure            => PhraseComponentKind.Bridge,
        MelodicSegmentKind.SoftDescentClosure            => PhraseComponentKind.Cadential,
        MelodicSegmentKind.FinalisLandingClosure         => PhraseComponentKind.Cadential,
        MelodicSegmentKind.EmphaticFinalisLandingClosure => PhraseComponentKind.Cadential,

        // ── Appendage ──
        MelodicSegmentKind.Cauda                         => PhraseComponentKind.Cauda,
        MelodicSegmentKind.TerminalMelismaAppendage      => PhraseComponentKind.MelismaticSummary,
        MelodicSegmentKind.CadentialExtension            => PhraseComponentKind.Cadential,

        // ── Free / generative ──
        // Free invention has no fixed phrase role; default to the most neutral
        // medial slot (Elaborative) until the free-invention pathway is designed.
        MelodicSegmentKind.Inventio                      => PhraseComponentKind.Elaborative,
        MelodicSegmentKind.Transitus                     => PhraseComponentKind.Bridge,

        // Defensive fallback: any new MelodicSegmentKind added without a mapping
        // here will surface as Intonation (the legacy default) rather than throw,
        // so generation never aborts on an unmapped kind. The compiler-warning
        // route (an explicit switch with no default) is preferable, but this
        // helper is hot-path on every word emission.
        _                                                => PhraseComponentKind.Intonation
    };
}
