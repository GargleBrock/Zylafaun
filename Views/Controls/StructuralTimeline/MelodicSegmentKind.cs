using System;
using System.Collections.Generic;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Structurally distinct melodic segment kinds (the "word kinds") used at the
/// component/word level of the chant timeline.
/// </summary>
/// <remarks>
/// Liturgical labels were replaced with non-liturgical structural names in an
/// early rename, and kinds that were structurally identical (i.e., shared a
/// category-default behavior with another kind) were culled. Each remaining
/// kind either has a distinct specialized behavior in
/// <c>MelodicSegmentBehaviorRegistry</c> or is the canonical representative
/// of its category default. D297 (2026-09-07) reversed ONE of those renames:
/// the kind briefly called Opening is named <see cref="Initium"/> again,
/// because D287 made "initium" the ruling term and one word kind carries
/// exactly one name.
///
/// Rename / cull history (for backward-compatible deserialization see the
/// legacy alias map in <see cref="MelodicSegmentKindNames"/>):
///   Initium             → Opening → Initium (D297)
///   VerseInitium        → HighOpening
///   RespondCorpus       → Body
///   VerseCorpus         → WideBody
///   Differentia         → ConjunctiveClosure
///   VerseTermination    → SoftDescentClosure
///   FinalCell           → FinalisLandingClosure
///   Jubilus             → TerminalMelismaAppendage
///   Amen                → EmphaticFinalisLandingClosure
///   Intonation, OpeningCell                           → Initium
///   MedialCell, StrophicModule, RespondFormula        → Body
///   PunctuationCadence                                → Mediatio
///   MelodicRhyme, ThematicTermination                 → Termination
/// </remarks>
public enum MelodicSegmentKind
{
    // ═══════════════════════════════════════════════════════════════
    // OPENING SEGMENTS — Establish modal environment
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Initium: the canonical opening gesture (D287's term). Ascends
    /// from the finalis (or its lower neighbor) toward the tenor,
    /// defining the mode's scale and establishing the reciting pitch.
    /// </summary>
    Initium,

    /// <summary>
    /// HighOpening: high-register opening pivoting toward the upper
    /// ambitus. Distinct from <see cref="Initium"/> by a higher start
    /// degree and an explicit ascent bias.
    /// </summary>
    HighOpening,

    // ═══════════════════════════════════════════════════════════════
    // SUSTAINED / BODY SEGMENTS — Carry the text
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Tenor: the reciting tone passage. Sustained pitch on the modal
    /// tenor with minor ornamental fluctuations.
    /// </summary>
    Tenor,

    /// <summary>
    /// Body: the canonical mid-register body of a phrase. Neumatic
    /// texture; the default body kind.
    /// </summary>
    Body,

    /// <summary>
    /// WideBody: body material with neutralized ascent bias for broad
    /// ambitus exploration (the virtuosic center of a chant).
    /// </summary>
    WideBody,

    // ═══════════════════════════════════════════════════════════════
    // INFLECTION SEGMENTS — Internal articulation
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Flexa: a minor inflection one degree below the reciting tone.
    /// Closes on the flex tone (Tenor − 1).
    /// </summary>
    Flexa,

    /// <summary>
    /// Mediatio: a mid-cadence formula providing momentary closure
    /// without reaching the finalis. Typically lands on the tenor or
    /// confinalis. Canonical inflection-default kind.
    /// </summary>
    Mediatio,

    /// <summary>
    /// InternalMelisma: ornate expansion on accented syllables. Routes
    /// as melisma without creating an internal cadence.
    /// </summary>
    InternalMelisma,

    // ═══════════════════════════════════════════════════════════════
    // TERMINAL SEGMENTS — Approach and achieve closure
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Preparatio: pre-cadential descent. Behaves as a transitional
    /// internal cadence; its job is to lead into the next word, not to
    /// land on a closing degree.
    /// </summary>
    Preparatio,

    /// <summary>
    /// Termination: the canonical final cadence formula. Descends to
    /// or arrives at the modal finalis, providing full closure.
    /// </summary>
    Termination,

    /// <summary>
    /// ConjunctiveClosure: a deferred-closure terminal whose closing
    /// degree is conjunctive with the next phrase opening rather than
    /// hard-landed on the finalis.
    /// </summary>
    ConjunctiveClosure,

    /// <summary>
    /// SoftDescentClosure: terminal cadence with an explicitly softened
    /// descent bias.
    /// </summary>
    SoftDescentClosure,

    /// <summary>
    /// FinalisLandingClosure: terminal cadence that explicitly targets
    /// finalis resolution from a finalis-anchored opening.
    /// </summary>
    FinalisLandingClosure,

    /// <summary>
    /// EmphaticFinalisLandingClosure: terminal cadence that targets
    /// finalis resolution with a stronger ascent-bias parameter than
    /// <see cref="FinalisLandingClosure"/>, producing a more emphatic
    /// landing gesture.
    /// </summary>
    EmphaticFinalisLandingClosure,

    // ═══════════════════════════════════════════════════════════════
    // APPENDAGE SEGMENTS
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Cauda: optional melismatic tail after the main cadence. Always
    /// positioned last; only one per phrase. Canonical appendage default.
    /// </summary>
    Cauda,

    /// <summary>
    /// TerminalMelismaAppendage: a terminal appendage melisma that also
    /// carries final cadence weight (start and target both pinned to the
    /// finalis).
    /// </summary>
    TerminalMelismaAppendage,

    /// <summary>
    /// CadentialExtension: an appendage with explicit terminal cadence
    /// weight; finalis-bound start and target with neutral direction.
    /// </summary>
    CadentialExtension,

    // ═══════════════════════════════════════════════════════════════
    // FREE / GENERATIVE SEGMENTS
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Inventio: free melodic invention with neutral stochastic direction.
    /// Preserves whatever ending the generator produces.
    /// </summary>
    Inventio,

    /// <summary>
    /// Transitus: bridge passage with light transitional descent and no
    /// cadence. Connects two structural elements without strong closure.
    /// </summary>
    Transitus
}

/// <summary>
/// Functional category grouping for melodic segments.
/// </summary>
public enum MelodicSegmentCategory
{
    /// <summary>Opening segments: Establish modal pitch framework.</summary>
    Opening,

    /// <summary>Sustained segments: Carry text on the reciting tone.</summary>
    Sustained,

    /// <summary>Body segments: The main melodic content of the phrase.</summary>
    Body,

    /// <summary>Inflection segments: Internal articulation without full closure.</summary>
    Inflection,

    /// <summary>Terminal segments: Approach and achieve cadential closure.</summary>
    Terminal,

    /// <summary>Appendage segments: Optional extensions after closure.</summary>
    Appendage
}

/// <summary>
/// The one place stored kind-name strings are parsed. Saved composition
/// files and asset recipes store <see cref="MelodicSegmentKind"/> values as
/// their enum names, so every historical name a file may carry resolves
/// here; every reader of a stored kind string calls <see cref="TryParse"/>
/// rather than a bare <c>Enum.TryParse</c>. New code never writes the
/// legacy names.
/// </summary>
public static class MelodicSegmentKindNames
{
    private static readonly Dictionary<string, MelodicSegmentKind> LegacyAliases = new(StringComparer.Ordinal)
    {
        // D297 (2026-09-07): the kind is named Initium again; files saved
        // while it was called Opening carry that name.
        ["Opening"] = MelodicSegmentKind.Initium,

        // Renames from the liturgical-to-structural pass (kept as
        // distinct kinds under a structural name)
        ["VerseInitium"] = MelodicSegmentKind.HighOpening,
        ["RespondCorpus"] = MelodicSegmentKind.Body,
        ["VerseCorpus"] = MelodicSegmentKind.WideBody,
        ["Differentia"] = MelodicSegmentKind.ConjunctiveClosure,
        ["VerseTermination"] = MelodicSegmentKind.SoftDescentClosure,
        ["FinalCell"] = MelodicSegmentKind.FinalisLandingClosure,
        ["Jubilus"] = MelodicSegmentKind.TerminalMelismaAppendage,
        ["Amen"] = MelodicSegmentKind.EmphaticFinalisLandingClosure,

        // Culls from the same pass (collapsed onto the sibling that
        // already shared their category-default behavior)
        ["Intonation"] = MelodicSegmentKind.Initium,
        ["OpeningCell"] = MelodicSegmentKind.Initium,
        ["MedialCell"] = MelodicSegmentKind.Body,
        ["StrophicModule"] = MelodicSegmentKind.Body,
        ["RespondFormula"] = MelodicSegmentKind.Body,
        ["PunctuationCadence"] = MelodicSegmentKind.Mediatio,
        ["MelodicRhyme"] = MelodicSegmentKind.Termination,
        ["ThematicTermination"] = MelodicSegmentKind.Termination,
    };

    public static bool TryParse(string? raw, out MelodicSegmentKind kind)
    {
        if (!string.IsNullOrEmpty(raw) && LegacyAliases.TryGetValue(raw, out kind))
            return true;
        return Enum.TryParse(raw, out kind);
    }
}

/// <summary>
/// Extension methods for <see cref="MelodicSegmentKind"/>.
/// </summary>
public static class MelodicSegmentExtensions
{
    /// <summary>
    /// Gets the full display name using structural (non-liturgical) terminology.
    /// </summary>
    public static string GetDisplayName(this MelodicSegmentKind kind) => kind switch
    {
        MelodicSegmentKind.Initium => "Initium",
        MelodicSegmentKind.HighOpening => "High Opening",

        MelodicSegmentKind.Tenor => "Tenor",
        MelodicSegmentKind.Body => "Body",
        MelodicSegmentKind.WideBody => "Wide Body",

        MelodicSegmentKind.Flexa => "Flexa",
        MelodicSegmentKind.Mediatio => "Mediatio",
        MelodicSegmentKind.InternalMelisma => "Internal Melisma",

        MelodicSegmentKind.Preparatio => "Preparatio",
        MelodicSegmentKind.Termination => "Termination",
        MelodicSegmentKind.ConjunctiveClosure => "Conjunctive Closure",
        MelodicSegmentKind.SoftDescentClosure => "Soft-Descent Closure",
        MelodicSegmentKind.FinalisLandingClosure => "Finalis-Landing Closure",
        MelodicSegmentKind.EmphaticFinalisLandingClosure => "Emphatic Finalis-Landing Closure",

        MelodicSegmentKind.Cauda => "Cauda",
        MelodicSegmentKind.TerminalMelismaAppendage => "Terminal Melisma Appendage",
        MelodicSegmentKind.CadentialExtension => "Cadential Extension",

        MelodicSegmentKind.Inventio => "Inventio",
        MelodicSegmentKind.Transitus => "Transitus",

        _ => kind.ToString()
    };

    /// <summary>
    /// Gets a two-letter abbreviation for compact display.
    /// </summary>
    public static string GetAbbreviation(this MelodicSegmentKind kind) => kind switch
    {
        MelodicSegmentKind.Initium => "In",
        MelodicSegmentKind.HighOpening => "Ho",

        MelodicSegmentKind.Tenor => "Tn",
        MelodicSegmentKind.Body => "Bd",
        MelodicSegmentKind.WideBody => "Wb",

        MelodicSegmentKind.Flexa => "Fl",
        MelodicSegmentKind.Mediatio => "Md",
        MelodicSegmentKind.InternalMelisma => "Im",

        MelodicSegmentKind.Preparatio => "Pp",
        MelodicSegmentKind.Termination => "Tm",
        MelodicSegmentKind.ConjunctiveClosure => "Cc",
        MelodicSegmentKind.SoftDescentClosure => "Sc",
        MelodicSegmentKind.FinalisLandingClosure => "Fl2",
        MelodicSegmentKind.EmphaticFinalisLandingClosure => "Ef",

        MelodicSegmentKind.Cauda => "Cd",
        MelodicSegmentKind.TerminalMelismaAppendage => "Tm2",
        MelodicSegmentKind.CadentialExtension => "Ce",

        MelodicSegmentKind.Inventio => "Iv",
        MelodicSegmentKind.Transitus => "Tr",

        _ => "??"
    };

    /// <summary>
    /// Whether this kind is a final-resolution (closure) gesture — a cadence that
    /// arrives, as opposed to the <see cref="Preparatio"/> which only leads toward
    /// one. This is the shared definition of "something a Preparatio prepares": the
    /// Mediatio-promotion pass picks the last such word as the phrase's Terminatio,
    /// and the preparation-role pass treats a Preparatio with none of these after it
    /// as stranded (FUNC-PREP-02). Note this is NARROWER than
    /// <c>GetCategory() == Terminal</c>, which also contains <see cref="Preparatio"/>.
    /// </summary>
    public static bool IsCadentialClosure(this MelodicSegmentKind kind) => kind switch
    {
        MelodicSegmentKind.Termination => true,
        MelodicSegmentKind.ConjunctiveClosure => true,
        MelodicSegmentKind.SoftDescentClosure => true,
        MelodicSegmentKind.FinalisLandingClosure => true,
        MelodicSegmentKind.EmphaticFinalisLandingClosure => true,
        _ => false,
    };

    /// <summary>
    /// Gets the functional category of this melodic segment.
    /// </summary>
    public static MelodicSegmentCategory GetCategory(this MelodicSegmentKind kind) => kind switch
    {
        // Opening
        MelodicSegmentKind.Initium => MelodicSegmentCategory.Opening,
        MelodicSegmentKind.HighOpening => MelodicSegmentCategory.Opening,

        // Sustained/Body
        MelodicSegmentKind.Tenor => MelodicSegmentCategory.Sustained,
        MelodicSegmentKind.Body => MelodicSegmentCategory.Body,
        MelodicSegmentKind.WideBody => MelodicSegmentCategory.Body,

        // Inflection
        MelodicSegmentKind.Flexa => MelodicSegmentCategory.Inflection,
        MelodicSegmentKind.Mediatio => MelodicSegmentCategory.Inflection,
        MelodicSegmentKind.InternalMelisma => MelodicSegmentCategory.Inflection,

        // Terminal
        MelodicSegmentKind.Preparatio => MelodicSegmentCategory.Terminal,
        MelodicSegmentKind.Termination => MelodicSegmentCategory.Terminal,
        MelodicSegmentKind.ConjunctiveClosure => MelodicSegmentCategory.Terminal,
        MelodicSegmentKind.SoftDescentClosure => MelodicSegmentCategory.Terminal,
        MelodicSegmentKind.FinalisLandingClosure => MelodicSegmentCategory.Terminal,
        MelodicSegmentKind.EmphaticFinalisLandingClosure => MelodicSegmentCategory.Terminal,

        // Appendage
        MelodicSegmentKind.Cauda => MelodicSegmentCategory.Appendage,
        MelodicSegmentKind.TerminalMelismaAppendage => MelodicSegmentCategory.Appendage,
        MelodicSegmentKind.CadentialExtension => MelodicSegmentCategory.Appendage,

        // Free / generative
        MelodicSegmentKind.Inventio => MelodicSegmentCategory.Body,
        MelodicSegmentKind.Transitus => MelodicSegmentCategory.Body,

        _ => MelodicSegmentCategory.Sustained
    };

    /// <summary>
    /// Gets a descriptive tooltip for this melodic segment.
    /// </summary>
    public static string GetDescription(this MelodicSegmentKind kind) => kind switch
    {
        MelodicSegmentKind.Initium => "Initium: opening gesture ascending from finalis toward tenor",
        MelodicSegmentKind.HighOpening => "High-register opening with raised start and explicit ascent bias",

        MelodicSegmentKind.Tenor => "Reciting tone \u2014 sustained axis of the phrase",
        MelodicSegmentKind.Body => "Mid-register neumatic body of the phrase",
        MelodicSegmentKind.WideBody => "Body with neutralized ascent bias for broad ambitus exploration",

        MelodicSegmentKind.Flexa => "Minor inflection below tenor for sub-clauses (lands on Tenor \u2212 1)",
        MelodicSegmentKind.Mediatio => "Mid-cadence formula at the half-verse or structural mid-point",
        MelodicSegmentKind.InternalMelisma => "Ornate expansion on accented syllables (high NPS, no internal cadence)",

        MelodicSegmentKind.Preparatio => "Pre-cadential descent that leads into the next word rather than landing",
        MelodicSegmentKind.Termination => "Standard conclusion descending to finalis",
        MelodicSegmentKind.ConjunctiveClosure => "Deferred-closure terminal whose ending is conjunctive with the next opening",
        MelodicSegmentKind.SoftDescentClosure => "Terminal cadence with a softened descent bias",
        MelodicSegmentKind.FinalisLandingClosure => "Terminal cadence explicitly targeting finalis resolution",
        MelodicSegmentKind.EmphaticFinalisLandingClosure => "Terminal cadence with an emphatic finalis-targeted landing",

        MelodicSegmentKind.Cauda => "Optional melismatic appendage after the main cadence",
        MelodicSegmentKind.TerminalMelismaAppendage => "Appendage melisma carrying terminal cadence weight",
        MelodicSegmentKind.CadentialExtension => "Final melisma of the last iteration",

        MelodicSegmentKind.Inventio => "Free melodic invention; preserves the generated ending",
        MelodicSegmentKind.Transitus => "Bridge or transition passage without a strong cadential function",

        _ => ""
    };
}
