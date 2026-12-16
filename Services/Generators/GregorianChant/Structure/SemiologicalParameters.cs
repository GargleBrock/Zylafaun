using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Tuning parameters for the Semiological rhythm allocator (Dom Eugène
/// Cardine's semiology).
///
/// <para>The semiological reading differs sharply from both neighbours:</para>
/// <list type="bullet">
///   <item><b>vs. PseudoMetric</b>: no 4:2:1:0.5 proportional grid — the
///         recitation core is a light, quick <i>currens</i>, essentially
///         undifferentiated.</item>
///   <item><b>vs. Solesmes</b>: no ictus grouping and no melody-directional
///         arsis/thesis undulation. Cardine times the line from the
///         <i>morphology of the neumes</i> (sign shapes), not from an
///         equalist beat or a count-back ictus.</item>
/// </list>
///
/// <para><b>The load-bearing principle</b> (per the tenor rhythm-decoupling
/// contract): the core is fast and even, and lengthening happens <i>only at the
/// cadence approach</i>. Volpiano encodes none of the significative letters or
/// episemata that a semiologist would read as "broaden here", so the generator
/// must <b>inject</b> the broadening the absent sign would have marked. That
/// injection is concentrated in the run-up to each structural junction — the
/// <see cref="CadenceApproachWindow"/> notes leading into a cadence ramp from the
/// currens value up to the cadence peak — leaving the recitation plateau itself
/// quick and flat.</para>
///
/// <para>All values are init-only so users can tune freely — the system is a
/// musical playground, not a reconstruction engine.</para>
/// </summary>
public sealed record SemiologicalParameters
{
    // ════════════════════════════════════════════════════════════════
    // Currens core (the undifferentiated plateau)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Base weight for ordinary syllabic notes — the <i>currens</i> value.
    /// Every core note starts here; unlike Solesmes there is no phrase/word
    /// boundary lift, because the semiological plateau is deliberately
    /// undifferentiated. Default: 1.0.
    /// </summary>
    public double CurrensWeight { get; init; } = 1.0;

    /// <summary>
    /// Weight for interior neume notes carrying no boundary flag — the true
    /// <i>currens</i>, the quickest notes in a melismatic group. Slightly below
    /// <see cref="CurrensWeight"/> so melisma interiors run lighter than the
    /// syllable-initial notes, but far less contrasted than the Solesmes
    /// internal-note dip. Default: 0.88.
    /// </summary>
    public double InternalNoteWeight { get; init; } = 0.88;

    // ════════════════════════════════════════════════════════════════
    // Cadence-approach broadening (the injected sign)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// How many notes immediately preceding (and including) a cadence-flagged
    /// note are progressively broadened. A window of 3 reproduces the typical
    /// "the last few notes lean into the cadence" semiological gesture. The ramp
    /// rises linearly from <see cref="CurrensWeight"/> at the window's first note
    /// to the cadence peak at the cadence note itself. Default: 3. Range: 1–6.
    /// </summary>
    public int CadenceApproachWindow { get; init; } = 3;

    /// <summary>
    /// Peak broadening factor (relative to <see cref="CurrensWeight"/>) reached at
    /// a <see cref="ChantNoteFlags.CadenceFinal"/> note — the definitive arrival.
    /// The richest of the four cadence peaks. Default: 2.0.
    /// </summary>
    public double CadenceFinalBroadening { get; init; } = 2.0;

    /// <summary>
    /// Peak broadening factor at a <see cref="ChantNoteFlags.CadenceConfinal"/>
    /// note (phrase-medial cadence). Default: 1.6.
    /// </summary>
    public double CadenceConfinalBroadening { get; init; } = 1.6;

    /// <summary>
    /// Peak broadening factor at a <see cref="ChantNoteFlags.CadenceTenor"/> note —
    /// the imperfect cadence on the reciting tone. Default: 1.4.
    /// </summary>
    public double CadenceTenorBroadening { get; init; } = 1.4;

    /// <summary>
    /// Peak broadening factor at a <see cref="ChantNoteFlags.CadenceInternal"/>
    /// note (word-level pause). The lightest junction. Default: 1.3.
    /// </summary>
    public double CadenceInternalBroadening { get; init; } = 1.3;

    // ════════════════════════════════════════════════════════════════
    // Neume morphology articulation (Cardine's nuances)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Multiplicative factor for quilisma notes — a quick passing tone.
    /// Default: 0.75.
    /// </summary>
    public double QuilismaFactor { get; init; } = 0.75;

    /// <summary>
    /// Multiplicative factor applied to the note preceding a quilisma — the
    /// preparatory note leans slightly long before the quick quilisma.
    /// Default: 1.15.
    /// </summary>
    public double QuilismaPreparationFactor { get; init; } = 1.15;

    /// <summary>
    /// Multiplicative factor for liquescent notes — a light, shortened
    /// articulation as the voice closes onto the following consonant.
    /// Default: 0.80.
    /// </summary>
    public double LiquescentFactor { get; init; } = 0.80;

    /// <summary>
    /// Multiplicative factor for oriscus notes — a subtle anticipatory lean.
    /// Default: 1.05.
    /// </summary>
    public double OriscusFactor { get; init; } = 1.05;

    /// <summary>
    /// Multiplicative factor for a melodic peak, proxying a note that carried an
    /// episema. Lighter than the Solesmes episema lengthening — semiology reads
    /// the broadening as morphological nuance, not a uniform performance mark.
    /// Default: 1.18.
    /// </summary>
    public double EpisemaFactor { get; init; } = 1.18;

    // ════════════════════════════════════════════════════════════════
    // Mora vocis enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// When true, enforces that a <see cref="ChantNoteFlags.CadenceFinal"/> note
    /// is at least <see cref="MoraVocisMinRatio"/> × the preceding note's
    /// duration. Default: true.
    /// </summary>
    public bool EnableMoraVocis { get; init; } = true;

    /// <summary>
    /// Minimum ratio of the finalis duration to its immediately preceding note.
    /// Default: 1.5 (the cadence-approach broadening already supplies most of the
    /// arrival weight, so the floor is gentle).
    /// </summary>
    public double MoraVocisMinRatio { get; init; } = 1.5;

    // ════════════════════════════════════════════════════════════════
    // Volpiano → parameterized blend
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Blend factor between raw equal (Volpiano) durations and the fully
    /// parameterized semiological profile. 0.0 = every note equal; 1.0 = full
    /// shaping. Preserves the total chronon budget. Default: 1.0. Range: 0.0–1.0.
    /// </summary>
    public double ParameterizationBlend { get; init; } = 1.0;

    // ════════════════════════════════════════════════════════════════
    // Breath time (D462: "It's actually breath time ... It's the time span which will have to
    // be estimated"), in seconds at BreathPlacement.EstimatedQuartersPerMinute.
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// The breath time, in seconds sung since the last rest or breath, at which a breath mark
    /// is due (D462); it falls after the next long note (<see cref="BreathPlacement"/>). A
    /// comfortable single breath of chant lasts roughly 8–12 seconds. Set to 0 for no breath
    /// marks. Default 12 (the old 3.5 whole notes at the studio's 72 quarters a minute, 11.7 s,
    /// rounded).
    /// </summary>
    public double BreathTargetSeconds { get; init; } = 12.0;

    /// <summary>
    /// The breath ceiling in seconds (D462): the latest a due breath looks for a long note
    /// before taking the first one after it, and the latest it may be moved onto a cadence.
    /// Default 15 (the user's phrase-length clamp). Set to 0 for no ceiling.
    /// </summary>
    public double BreathMaxSeconds { get; init; } = 15.0;

    /// <summary>
    /// The least breath time, in seconds since the last rest, before a detected cadence makes a
    /// medial cadence rest, and before a breath may be moved back onto a cadence mark (D462).
    /// Prevents cadence breaks from splitting very short phrases. Default 6 (the old 1.75 whole
    /// notes at 72, 5.8 s, rounded). Set to 0 for cadence breaks at any time.
    /// </summary>
    public double MinCadenceBreakSeconds { get; init; } = 6.0;

    // ════════════════════════════════════════════════════════════════
    // Presets
    // ════════════════════════════════════════════════════════════════

    /// <summary>Standard semiological defaults.</summary>
    public static SemiologicalParameters Default { get; } = new();

    /// <summary>
    /// A more pronounced reading — wider cadence-approach broadening and stronger
    /// neume morphology, closer to the expressive Cardine school recordings.
    /// </summary>
    public static SemiologicalParameters Expressive { get; } = new()
    {
        CadenceApproachWindow = 4,
        CadenceFinalBroadening = 2.4,
        CadenceConfinalBroadening = 1.85,
        CadenceTenorBroadening = 1.55,
        CadenceInternalBroadening = 1.4,
        EpisemaFactor = 1.30,
        QuilismaFactor = 0.68
    };

    /// <summary>
    /// A flatter reading — minimal broadening, the recitation core kept almost
    /// perfectly even (closest to a pure <i>currens</i> delivery).
    /// </summary>
    public static SemiologicalParameters PureCurrens { get; } = new()
    {
        InternalNoteWeight = 0.94,
        CadenceApproachWindow = 2,
        CadenceFinalBroadening = 1.6,
        CadenceConfinalBroadening = 1.35,
        CadenceTenorBroadening = 1.2,
        CadenceInternalBroadening = 1.15,
        EpisemaFactor = 1.08,
        QuilismaFactor = 0.85,
        LiquescentFactor = 0.9
    };
}
