using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Tuning parameters for the Solesmes rhythm allocator.
///
/// The Solesmes approach (Dom Mocquereau's method) treats chant rhythm as
/// fundamentally equalist: all syllabic notes share an "elementary value"
/// with subtle modifications for:
/// <list type="bullet">
///   <item>Episema (horizontal dash) → slight lengthening of the marked note.</item>
///   <item>Ictus emphasis → gentle weight at rhythmic touchpoints.</item>
///   <item>Cadential broadening → progressive lengthening toward phrase/final cadences.</item>
///   <item>Liquescent/quilisma → slight shortening for ornamental passing tones.</item>
/// </list>
///
/// The ratio range is deliberately narrow (typically 0.7–1.6) compared to the
/// pseudo-metric 4:2:1:0.5 grid, producing the characteristically smooth,
/// flowing Solesmes rhythm.
///
/// All weights and factors are exposed as init-only properties so users can
/// tune behavior freely — keeping the system a "musical playground" per
/// copilot-instructions.
/// </summary>
public sealed record SolesmesParameters
{
    // ════════════════════════════════════════════════════════════════
    // Elementary value weights
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Base weight for ordinary syllabic notes (the "elementary value").
    /// In pure Solesmes theory every note starts from this value.
    /// Default: 1.0
    /// </summary>
    public double ElementaryWeight { get; init; } = 1.0;

    /// <summary>
    /// Weight for notes at phrase boundaries
    /// (<see cref="ChantNoteFlags.StartOfPhrase"/>).
    /// Slightly higher than elementary to mark structural breathing points.
    /// Default: 1.15
    /// </summary>
    public double PhraseStartWeight { get; init; } = 1.15;

    /// <summary>
    /// Weight for notes at word boundaries
    /// (<see cref="ChantNoteFlags.StartOfWord"/>).
    /// Default: 1.08
    /// </summary>
    public double WordStartWeight { get; init; } = 1.08;

    /// <summary>
    /// Weight for notes at neume boundaries
    /// (<see cref="ChantNoteFlags.StartOfNeume"/>).
    /// Default: 0.95 (neume-initial notes are slightly lighter than syllabic
    /// to keep melismatic passages flowing).
    /// </summary>
    public double NeumeStartWeight { get; init; } = 0.95;

    /// <summary>
    /// Weight for internal neume notes (no boundary flag).
    /// Slightly shorter than the elementary value — these are the rapid
    /// interior notes of neume groups.
    /// Default: 0.80
    /// </summary>
    public double InternalNoteWeight { get; init; } = 0.80;

    // ════════════════════════════════════════════════════════════════
    // Cadence weights
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Weight for the melody-final cadence note (mora vocis).
    /// In Solesmes practice the final note receives a definitive broadening
    /// but less extreme than the pseudo-metric Maxim.
    /// Default: 1.6
    /// </summary>
    public double CadenceFinalWeight { get; init; } = 1.6;

    /// <summary>
    /// Weight for medial/confinal cadence notes (phrase endings).
    /// Default: 1.35
    /// </summary>
    public double CadenceConfinalWeight { get; init; } = 1.35;

    /// <summary>
    /// Weight for imperfect cadence notes on the modal Tenor
    /// (<see cref="ChantNoteFlags.CadenceTenor"/>).
    /// These are word-boundary notes whose pitch matches the reciting tone —
    /// structurally significant resting points that deserve broadening between
    /// confinal phrase endings and ordinary internal cadences.
    /// Default: 1.25
    /// </summary>
    public double CadenceTenorWeight { get; init; } = 1.25;

    /// <summary>
    /// Weight for internal cadence notes (word-level boundary pauses).
    /// Default: 1.15
    /// </summary>
    public double CadenceInternalWeight { get; init; } = 1.15;

    // ════════════════════════════════════════════════════════════════
    // Episema / accent emphasis
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Multiplicative factor for notes carrying episema emphasis
    /// (proxied by <see cref="ChantNoteFlags.MelodyPeak"/> in the corpus data).
    /// The horizontal episema is the defining Solesmes performance mark —
    /// it lengthens the note without doubling it.
    /// Default: 1.35
    /// </summary>
    public double EpisemaFactor { get; init; } = 1.35;

    /// <summary>
    /// Additive boost for tonic word accent
    /// (<see cref="ChantNoteFlags.AccentWord"/>).
    /// In Solesmes, word accents receive gentle emphasis — less than
    /// the pseudo-metric Long value but perceptible.
    /// Default: 0.15
    /// </summary>
    public double WordAccentBoost { get; init; } = 0.15;

    /// <summary>
    /// Additive boost for phrase accent
    /// (<see cref="ChantNoteFlags.AccentPhrase"/>).
    /// Default: 0.10
    /// </summary>
    public double PhraseAccentBoost { get; init; } = 0.10;

    // ════════════════════════════════════════════════════════════════
    // Neume articulation factors
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Multiplicative factor for liquescent notes (slight shortening).
    /// Default: 0.75
    /// </summary>
    public double LiquescentFactor { get; init; } = 0.75;

    /// <summary>
    /// Multiplicative factor for quilisma notes (quick passing tone).
    /// Default: 0.70
    /// </summary>
    public double QuilismaFactor { get; init; } = 0.70;

    /// <summary>
    /// Multiplicative factor applied to the note preceding a quilisma
    /// (preparation lengthening — the quilisma pulls the preceding note
    /// slightly longer).
    /// Default: 1.20
    /// </summary>
    public double QuilismaPreparationFactor { get; init; } = 1.20;

    /// <summary>
    /// Multiplicative factor for oriscus notes (subtle anticipatory ornament).
    /// Default: 1.05
    /// </summary>
    public double OriscusFactor { get; init; } = 1.05;

    /// <summary>
    /// Multiplicative factor for melodic valley notes.
    /// In Solesmes practice, valleys are neutral.
    /// Default: 1.0
    /// </summary>
    public double MelodicValleyFactor { get; init; } = 1.0;

    // ════════════════════════════════════════════════════════════════
    // Contour shaping (arsis-thesis)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// When true, applies Solesmes arsis-thesis contour shaping:
    /// ascending runs shorten progressively (acceleration/élan) and
    /// descending runs lengthen progressively (deceleration/repose).
    /// Requires pitch data to be passed to the allocator.
    /// Default: true
    /// </summary>
    public bool EnableContourShaping { get; init; } = true;

    /// <summary>
    /// Maximum shortening factor applied to the last note in an ascending run
    /// (arsis — gathering energy, climbing acceleration).
    /// Interpolated linearly from 1.0 at the start of the run to this value
    /// at the end. Values below 1.0 shorten; 1.0 = no effect.
    /// Default: 0.85 (15% shorter at the top of the ascent).
    /// </summary>
    public double ArsisShortening { get; init; } = 0.85;

    /// <summary>
    /// Maximum lengthening factor applied to the last note in a descending run
    /// (thesis — releasing energy, descending deceleration).
    /// Interpolated linearly from 1.0 at the start of the run to this value
    /// at the end. Values above 1.0 lengthen; 1.0 = no effect.
    /// Default: 1.15 (15% longer at the bottom of the descent).
    /// </summary>
    public double ThesisLengthening { get; init; } = 1.15;

    /// <summary>
    /// Minimum number of consecutive notes moving in the same direction
    /// (ascending or descending) for contour shaping to engage.
    /// Isolated single-step motions are too short for perceptible arsis-thesis.
    /// Default: 2
    /// </summary>
    public int ContourMinRunLength { get; init; } = 2;

    /// <summary>
    /// How far the Arsis Urgency at 1 shortens the top of an ascending run (D443): 0.4,
    /// so the factor reaches 0.6 — the old Arsis shortening slider's lowest value.
    /// </summary>
    public const double BreathArsisShorteningDepth = 0.4;

    /// <summary>
    /// How far the Thesis Ritardando at 1 lengthens the bottom of a descending run (D443):
    /// 0.5, so the factor reaches 1.5 — the old Thesis lengthening slider's highest value.
    /// </summary>
    public const double BreathThesisLengtheningDepth = 0.5;

    /// <summary>
    /// These parameters with the contour shaping set by the Arsis / Thesis drawer of the
    /// Chant Suite Properties window (D443, his order 2026-11-05: every control of the
    /// arsis–thesis tempo effect lives there). <paramref name="arsis"/> and
    /// <paramref name="thesis"/> are the phrase's Arsis Urgency and Thesis Ritardando
    /// amounts in [0, 1] (each lean times the Rhythmic Weight). The shaping is on when
    /// either is above 0; the top of an ascending run is shortened to
    /// 1 − <see cref="BreathArsisShorteningDepth"/> × arsis, the bottom of a descending run
    /// lengthened to 1 + <see cref="BreathThesisLengtheningDepth"/> × thesis; the minimum
    /// run is the factory 2. The values the Solesmes page used to set for these four are
    /// not read.
    /// </summary>
    public SolesmesParameters WithContourFromBreath(double arsis, double thesis)
    {
        arsis = double.IsFinite(arsis) ? Math.Clamp(arsis, 0.0, 1.0) : 0.0;
        thesis = double.IsFinite(thesis) ? Math.Clamp(thesis, 0.0, 1.0) : 0.0;
        return this with
        {
            EnableContourShaping = arsis > 0.0 || thesis > 0.0,
            ArsisShortening = 1.0 - BreathArsisShorteningDepth * arsis,
            ThesisLengthening = 1.0 + BreathThesisLengtheningDepth * thesis,
            ContourMinRunLength = 2,
        };
    }

    // ════════════════════════════════════════════════════════════════
    // Global shaping
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Strength of 3-point moving-average smoothing applied after all
    /// weights are computed (0.0 = none, 1.0 = full average).
    /// Solesmes benefits from moderate smoothing to ensure flowing rhythm.
    /// Default: 0.20
    /// </summary>
    public double SmoothingStrength { get; init; } = 0.20;

    /// <summary>
    /// When true, applies closure broadening to the final portion of the
    /// melody — the characteristic Solesmes rallentando approach to cadences.
    /// Default: true
    /// </summary>
    public bool EnableClosureBroadening { get; init; } = true;

    /// <summary>
    /// Strength of the closure broadening effect.
    /// Default: 0.10
    /// </summary>
    public double ClosureBroadeningStrength { get; init; } = 0.10;

    /// <summary>
    /// Fraction of the melody (from the end) affected by closure broadening.
    /// Default: 0.15 (last 15% of notes).
    /// </summary>
    public double ClosureRegionFraction { get; init; } = 0.15;

    // ════════════════════════════════════════════════════════════════
    // Mora vocis enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// When true, enforces that the CadenceFinal note is at least
    /// <see cref="MoraVocisMinRatio"/> × the preceding note's duration.
    /// Default: true
    /// </summary>
    public bool EnableMoraVocis { get; init; } = true;

    /// <summary>
    /// Minimum ratio of finalis duration to its preceding note.
    /// Solesmes uses a gentler ratio than pseudo-metric — the broadening
    /// is already handled by the cadence weight and closure shaping.
    /// Default: 1.5
    /// </summary>
    public double MoraVocisMinRatio { get; init; } = 1.5;

    // ════════════════════════════════════════════════════════════════
    // Volpiano → Parameterized blend
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Blend factor between raw Volpiano-derived equal durations and the fully
    /// parameterized Solesmes rhythmic profile.
    /// <list type="bullet">
    ///   <item><c>0.0</c> = pure Volpiano (all notes equal duration).</item>
    ///   <item><c>1.0</c> = fully parameterized (Solesmes shaping applied).</item>
    /// </list>
    /// Intermediate values linearly interpolate between the two extremes,
    /// preserving the total chronon budget.
    /// Default: 1.0.  Range: 0.0–1.0.
    /// </summary>
    public double ParameterizationBlend { get; init; } = 1.0;

    // ════════════════════════════════════════════════════════════════
    // Note-value ratio controls
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Ratio of internal-note weight to elementary weight.
    /// Controls how much shorter internal neume notes are compared to
    /// syllabic notes.  Lower values create more contrast; values near
    /// 1.0 flatten the distinction (pure equalist).
    /// Default: 0.80.  Range: 0.4–1.0.
    /// </summary>
    public double ShortToNormalRatio { get; init; } = 0.80;

    /// <summary>
    /// Ratio of cadence/accent weight to elementary weight.
    /// Controls how much longer structural notes are compared to
    /// syllabic notes.  Higher values increase contrast; values near
    /// 1.0 flatten the distinction (pure equalist).
    /// Default: 1.35.  Range: 1.0–2.0.
    /// </summary>
    public double LongToNormalRatio { get; init; } = 1.35;

    // ════════════════════════════════════════════════════════════════
    // Long-note clustering controls
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Number of notes in the sliding window used for density-based cluster
    /// detection.  A cluster is flagged when the fraction of "long" notes
    /// (duration above the internal-note threshold) within the window meets or
    /// exceeds <see cref="ClusterDensityThreshold"/>.  Overlapping triggered
    /// windows are merged into a single cluster region.
    /// A value of 0 disables clustering intervention entirely.
    /// Default: 0 (disabled).  Typical active range: 6–12.
    /// </summary>
    public int ClusterWindowSize { get; init; } = 0;

    /// <summary>
    /// Fraction of notes within a <see cref="ClusterWindowSize"/> sliding window
    /// that must be "long" (above the internal-note threshold) for the window to
    /// be flagged as part of a cluster.  Lower values detect sparser clusters;
    /// higher values require denser concentrations.
    /// Default: 0.75.  Range: 0.5–1.0.
    /// </summary>
    public double ClusterDensityThreshold { get; init; } = 0.75;

    /// <summary>
    /// Controls how aggressively the thinning phase demotes structurally weak
    /// notes in a detected long-note cluster.  0.0 = no thinning; 1.0 = demote
    /// all eligible notes to internal-note weight.
    /// Default: 0.5.
    /// </summary>
    public double ClusterThinningStrength { get; init; } = 0.5;

    /// <summary>
    /// Controls how aggressively the redistribution phase rebalances weights
    /// within clusters that still exceed density thresholds after thinning.
    /// 0.0 = no redistribution; 1.0 = full alternating pattern.
    /// Default: 0.5.
    /// </summary>
    public double ClusterRedistributionStrength { get; init; } = 0.5;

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
    // Ictus grouping (binary/ternary aggregation — rhythme ondulant)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// When true, layers Mocquereau's ictus grouping on top of the pitch-driven
    /// <see cref="EnableContourShaping"/> pass: the uniform notes are carved into
    /// compound beats of two or three primary beats by a non-accentual ictus, with
    /// a gentle agogic touch at each ictus (the structural <i>rhythme ondulant</i>).
    /// Because it is count-based and independent of melodic direction, it
    /// <b>stacks with</b> — rather than replaces — contour shaping.
    /// Default: true.
    /// </summary>
    public bool EnableIctusGrouping { get; init; } = true;

    /// <summary>
    /// Overall strength of the ictus-grouping effect — the "stack" knob. Scales
    /// both the ictus touch and the within-group undulation.
    /// 0.0 = no effect (contour shaping alone); 1.0 = full.
    /// Default: 0.5.  Range: 0.0–1.0.
    /// </summary>
    public double IctusGroupingStrength { get; init; } = 0.5;

    /// <summary>
    /// Tie-breaking bias when a span between ictus anchors can be partitioned into
    /// either binary or ternary groups. 0.0 = always twos; 1.0 = always threes;
    /// intermediate values deterministically interleave (no RNG, seed-safe).
    /// Default: 0.4 (slight binary preference).  Range: 0.0–1.0.
    /// </summary>
    public double BinaryTernaryBias { get; init; } = 0.4;

    /// <summary>
    /// Agogic lengthening applied to each ictus note (the thesis landing) before
    /// scaling by <see cref="IctusGroupingStrength"/>. Non-accentual — this is
    /// duration weight only, never velocity. Default: 1.10.  Range: 1.0–1.4.
    /// </summary>
    public double IctusTouchWeight { get; init; } = 1.10;

    /// <summary>
    /// Within-group undulation depth: notes leaving an ictus lift (shorten)
    /// progressively toward the next landing (the arsis), scaled by
    /// <see cref="IctusGroupingStrength"/>. Expressed as the settle/lift factor at
    /// the ictus; 1.0 disables the intra-group wave (only the ictus touch remains).
    /// Default: 1.06.  Range: 1.0–1.25.
    /// </summary>
    public double IctusUndulation { get; init; } = 1.06;

    /// <summary>
    /// When true, cadence-flagged notes are forced ictus points (structural
    /// landings the count-back fills toward). Default: true.
    /// </summary>
    public bool IctusFromCadence { get; init; } = true;

    // ════════════════════════════════════════════════════════════════
    // Presets
    // ════════════════════════════════════════════════════════════════

    /// <summary>Standard Solesmes defaults — all values as documented above.</summary>
    public static SolesmesParameters Default { get; } = new();

    /// <summary>
    /// A more expressive preset with stronger episema emphasis and
    /// cadential broadening — closer to the dramatic Solesmes recordings
    /// of the mid-20th century.
    /// </summary>
    public static SolesmesParameters Expressive { get; } = new()
    {
        EpisemaFactor = 1.50,
        WordAccentBoost = 0.22,
        CadenceFinalWeight = 1.80,
        CadenceConfinalWeight = 1.50,
        ClosureBroadeningStrength = 0.15,
        SmoothingStrength = 0.15,
        ArsisShortening = 0.80,
        ThesisLengthening = 1.20,
        IctusGroupingStrength = 0.70,
        IctusTouchWeight = 1.14
    };

    /// <summary>
    /// A flatter preset — closer to pure equalist interpretation with
    /// minimal articulation differences. Good starting point for users
    /// who prefer the "all notes equal" school.
    /// </summary>
    public static SolesmesParameters Equalist { get; } = new()
    {
        PhraseStartWeight = 1.05,
        WordStartWeight = 1.02,
        NeumeStartWeight = 0.98,
        InternalNoteWeight = 0.92,
        CadenceFinalWeight = 1.30,
        CadenceConfinalWeight = 1.15,
        CadenceInternalWeight = 1.05,
        EpisemaFactor = 1.15,
        WordAccentBoost = 0.06,
        PhraseAccentBoost = 0.04,
        LiquescentFactor = 0.88,
        QuilismaFactor = 0.85,
        SmoothingStrength = 0.30,
        ClosureBroadeningStrength = 0.06,
        EnableContourShaping = false,
        EnableIctusGrouping = false
    };
}
