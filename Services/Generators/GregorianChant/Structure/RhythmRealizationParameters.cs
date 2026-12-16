using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

public enum CadenceDominanceScope
{
    Disabled,
    FinalOnly,
    FinalAndMedial
}

public sealed record RhythmRealizationParameters
{
    public double MaximMultiplier { get; init; } = 4.0;
    public double LongMultiplier { get; init; } = 2.0;
    public double NormalMultiplier { get; init; } = 1.0;
    public double ShortMultiplier { get; init; } = 0.5;

    /// <summary>
    /// Multiplier for imperfect cadences on the modal Tenor
    /// (<see cref="ChantNoteFlags.CadenceTenor"/> | <see cref="ChantNoteFlags.CadenceConfinal"/>).
    /// These are structurally promoted word-boundaries whose pitch matches the
    /// reciting tone — more significant than ordinary word-level pauses but
    /// slightly less weighty than explicit phrase-level confinal cadences.
    /// Default 1.75 sits between Long (2.0) and CadenceInternal (1.5).
    /// </summary>
    public double CadenceTenorMultiplier { get; init; } = 1.75;

    /// <summary>
    /// Multiplier for internal cadence points (<see cref="ChantNoteFlags.CadenceInternal"/>).
    /// These are word-level boundaries (triple-dash in Volpiano) that represent
    /// minor structural pauses — less significant than confinal phrase endings
    /// but more significant than ordinary syllabic notes.
    /// Default 1.5 sits between Normal (1.0) and Long (2.0).
    /// </summary>
    public double CadenceInternalMultiplier { get; init; } = 1.5;

    /// <summary>
    /// Multiplier for the cadence finalis (mora vocis).
    /// Musicological default is 2.0 (Long) — doubled relative to Normal
    /// syllabic notes, per the mora vocis principle.
    /// </summary>
    public double MoraVocisFinalMultiplier { get; init; } = 2.0;

    /// <summary>
    /// When <c>true</c>, enforces the mora vocis minimum-length rule:
    /// the finalis must be ≥ <see cref="MoraVocisMinRatio"/> × the
    /// immediately preceding note's duration.
    /// </summary>
    public bool EnableMoraVocis { get; init; } = true;

    /// <summary>
    /// Minimum ratio of finalis duration to its immediately preceding note.
    /// The mora vocis principle requires the finalis to be at least doubled
    /// (ratio 2.0) relative to the preceding syllabic note.
    /// </summary>
    public double MoraVocisMinRatio { get; init; } = 2.0;

    public bool EnableModalRoleInfluence { get; init; } = false;
    public double FinalisInfluence { get; init; } = 0.0;
    public double TenorInfluence { get; init; } = 0.0;
    public int FinalisInfluenceWindow { get; init; } = 4;

    public bool EnableObligationTrajectory { get; init; } = false;
    public double OpeningObligation { get; init; } = 0.0;
    public double MedialObligation { get; init; } = 0.0;
    public double ClosureObligation { get; init; } = 0.0;

    public bool EnforceCadenceTerminalConstraint { get; init; } = false;
    public double FinalToPenultMinRatio { get; init; } = 1.0;

    /// <summary>
    /// Controls whether cadence notes must dominate their immediate three-note approach.
    /// <list type="bullet">
    /// <item><see cref="CadenceDominanceScope.Disabled"/>: no cadence-approach dominance enforcement.</item>
    /// <item><see cref="CadenceDominanceScope.FinalOnly"/>: only <c>CadenceFinal</c> notes are enforced.</item>
    /// <item><see cref="CadenceDominanceScope.FinalAndMedial"/>: both <c>CadenceFinal</c> and <c>CadenceConfinal</c> are enforced.</item>
    /// </list>
    /// </summary>
    public CadenceDominanceScope CadenceApproachDominanceScope { get; init; } = CadenceDominanceScope.FinalAndMedial;

    /// <summary>
    /// When <c>true</c>, an interior cadence terminal that is approached by a
    /// melodic leap is agogically lengthened so the leap is "paid back" — the
    /// landing note must be long enough for the singer to relax from the jump.
    /// This is a modern restatement of the same instinct that produces the
    /// mora vocis at final cadences and the agogic broadening of mediatio
    /// terminals in Solesmes practice; here it is keyed off the *interval* of
    /// approach rather than just the cadence flag.
    /// </summary>
    public bool EnableLeapFulfillmentAgogic { get; init; } = true;

    /// <summary>
    /// Minimum ratio of a leap-approached cadence terminal's duration to the
    /// largest duration found in its approach window.  Default 1.5 keeps the
    /// terminal noticeably longer than the leaping approach without exploding
    /// the overall budget.
    /// </summary>
    public double LeapFulfillmentRatio { get; init; } = 1.5;

    /// <summary>
    /// Minimum diatonic degree span between the cadence terminal and any note
    /// in its approach window that qualifies as a "leap" for the agogic-
    /// fulfillment rule.  A diatonic third corresponds to a span of 2 (one
    /// skipped scale degree); 1 would mean step motion and is intentionally
    /// excluded — only true leaps trigger the rule.
    /// </summary>
    public int LeapFulfillmentMinDegreeSpan { get; init; } = 2;

    /// <summary>
    /// How many notes immediately preceding a cadence terminal are inspected
    /// for a leap.  A window of 2 catches both the direct approach interval
    /// and the leap-then-step gesture commonly used to set up mediatio
    /// cadences.
    /// </summary>
    public int LeapFulfillmentApproachWindow { get; init; } = 2;

    /// <summary>
    /// When <c>true</c>, enforces the apex-agogic rule (ISS-059, user obs
    /// 2026-06-14): the FIRST note of a REPEATED up-arch apex (a local maximum
    /// whose pitch is struck two or more times, rising into it) must not be
    /// shorter than the note that approached the apex — the high point of an
    /// arch carries agogic weight and a clipped repercussion there sounds weak.
    /// A STRUCTURAL apex (final / tenor) is always lengthened to ≥ its approach;
    /// a NON-structural apex is lengthened too, except for a rare deterministic
    /// exception (see <see cref="ApexAgogicNonStructuralShortChance"/>) where a
    /// shorter first note is musically valid. VALLEYS (downward-arch minima) are
    /// deliberately untouched — a short note at the bottom of an arch is valid.
    /// Requires the mode (for the structural-tone test) and the degree sequence;
    /// when either is unavailable the rule is a no-op.
    /// </summary>
    public bool EnableApexAgogic { get; init; } = true;

    /// <summary>
    /// Probability, in [0, 1], that a NON-structural repeated up-arch apex whose
    /// first note came out shorter than its approach is permitted to STAY shorter
    /// (the "rarely … and then only if not on a structural tone" relaxation).
    /// 0.0 = always lengthen non-structural apexes too; 1.0 = never lengthen them.
    /// Default 0.15 keeps short non-structural apexes genuinely rare. Structural
    /// apexes ignore this and are always lengthened. The roll is seeded from the
    /// degree sequence, so it reproduces deterministically.
    /// </summary>
    public double ApexAgogicNonStructuralShortChance { get; init; } = 0.15;

    public double SmoothingStrength { get; init; } = 0.0;

    /// <summary>
    /// When <c>true</c>, the pseudo-metric allocator uses fixed chronon values for
    /// each note-value category (Maxim = whole, Long = half, Normal = quarter,
    /// Short = eighth) instead of scaling proportionally to a budget.
    /// Global shaping, smoothing, and terminal constraints are bypassed so that
    /// every note of a given category has identical duration across all words.
    /// Stored under <see cref="StrictMensural"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool PseudoMetric
    {
        get => StrictMensural;
        init => StrictMensural = value;
    }

    /// <summary>
    /// The STORED name of <see cref="PseudoMetric"/> (D441), kept in saved files so
    /// every copy of the program reads and writes the same key. Code uses
    /// <see cref="PseudoMetric"/>.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public bool StrictMensural { get; init; } = true;

    // ════════════════════════════════════════════════════════════════
    // Metered agogic gradient (a "compromise with Solesmes")
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// When <c>true</c>, the pseudo-metric path replaces the per-note,
    /// independent decision-matrix snap with the metered realization on the bar grid:
    /// Pseudo-metric's even-eighth body, or (with <see cref="GradientRealization"/>
    /// at least one half) Free Metric's weighted note values graduated in mid-phrase.
    /// Its per-phrase note-length ramp (the Phrase Ramp and its Abrupt box) was removed
    /// by the D443 first amendment: tempo across the phrase is set in the Arsis / Thesis
    /// drawer.
    ///
    /// <para>The allocator receives a phrase-relative position window (see
    /// <see cref="PseudoMetricRhythmAllocator.Allocate"/>'s <c>phraseStart</c>/<c>phraseEnd</c>),
    /// computed by <c>MetricSurfaceEmissionStrategy</c> from each word's place in its
    /// phrase; Free Metric places its graduations by it.</para>
    ///
    /// <para>Default <c>false</c> so existing output and saved recipes are unchanged;
    /// only an explicit opt-in (the tuning dialog) activates it.</para>
    /// </summary>
    public bool EnableMeteredGradient { get; init; } = false;

    /// <summary>
    /// Slider in [0, 1] controlling how the metered gradient is <i>realized</i> in
    /// note values (only meaningful when <see cref="EnableMeteredGradient"/> is set):
    /// <list type="bullet">
    ///   <item><c>0.0</c> = <b>Strict</b>: the even-eighth body with its bounded
    ///         broadening into each cadence (no graduation).</item>
    ///   <item><c>1.0</c> = <b>Stepped extension</b>: mid-phrase notes are
    ///         <em>lengthened</em> by adding a 16th to each note of a pair (two
    ///         dotted-eighths = a dotted quarter) or a 32nd to each note of a quad
    ///         (four eighth+32nds = five eighths). The added 16ths/32nds sum to exactly
    ///         one eighth per group, so the run realigns to the grid; crucially, no note
    ///         is ever shorter than an eighth — the 16ths/32nds appear only as
    ///         extensions, never as bare notes ("the applications of thirty-seconds and
    ///         sixteenths must sum to an eighth note length so that the final ends on a
    ///         higher-order beat level").</item>
    /// </list>
    /// Intermediate values blend the two realizations. Default <c>0.0</c>.
    /// </summary>
    public double GradientRealization { get; init; } = 0.0;

    /// <summary>
    /// The GRANULARITY of Free Metric's timing adjustments (D441), as the denominator of
    /// the finest value allowed: <c>16</c>, <c>32</c> or <c>64</c>. It is the finest tail a
    /// lengthened note may carry — 16: only sixteenths (pairs of eighth+16th or
    /// quarter+16th); 32: sixteenths and thirty-seconds (quads of +32nd), the value until
    /// 2026-11-04; 64: also sixty-fourths (octets of +64th, eight notes each lengthened by
    /// a 64th, together one eighth) — and the grid every Free Metric length is snapped to.
    /// Any other number reads as 32. Pseudo-metric ignores it. Default <c>32</c>, so
    /// recipes saved before it existed regenerate as they were.
    /// </summary>
    public int FreeMetricGranularity { get; init; } = 32;

    /// <summary>
    /// D443 sixteenth amendment (his "yes" 2026-11-14 to a switch "that keeps the Arsis /
    /// Thesis sliders where they are and only stops them from changing the Pseudo-metric
    /// tempo"): true, the start value, lets the arsis and the thesis play through the tempo
    /// under Pseudo-metric (tenth amendment); false gives the chant no tempo curve, so it plays
    /// at its written tempo throughout, its written lengths as drawn. Free Metric ignores it.
    /// Default <c>true</c>, so recipes saved before it existed regenerate as they were.
    /// </summary>
    public bool ArsisThesisShapesTempo { get; init; } = true;

    /// <summary>The allowed granularities, coarsest first.</summary>
    public static readonly int[] FreeMetricGranularities = { 16, 32, 64 };

    /// <summary>
    /// True for the Free Metric mode (the Rhythm box's "Free Metric"): the fixed-value
    /// path with the metered gradient graduated (realization at least one half).
    /// Pseudo-metric is the same path with no graduation. Read by the D441 rest alignment
    /// and, as the 32nd-or-finer grid, by the cadence approach.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsFreeMetric => PseudoMetric && EnableMeteredGradient && GradientRealization >= 0.5;

    /// <summary><see cref="FreeMetricGranularity"/> as a length in chronons (any other
    /// number reads as the thirty-second).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public ulong FreeMetricGrainChronons => FreeMetricGranularity switch
    {
        16 => Zylafaun.Models.ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE,
        64 => Zylafaun.Models.ChrononTime.CHRONONS_PER_64TH_NOTE,
        _ => Zylafaun.Models.ChrononTime.CHRONONS_PER_32ND_NOTE,
    };

    /// <summary>
    /// Pseudo-metric cadence-approach broadening window: the maximum number of
    /// notes immediately before a cadence that are lengthened from the even-eighth
    /// body up to a quarter (the "longer notes toward the cadence" agogic that is the
    /// <i>only</i> rhythmic differentiation pseudo-metric carries — arsis–thesis is
    /// otherwise expressed by dynamics). This is the window for a FINAL cadence; medial
    /// cadences (confinal / internal / tenor) use half of it (rounded up, min 1), so the
    /// broadening is proportional to cadence strength. In every case the window is bounded
    /// so it can never consume more than half the notes since the previous cadence — an
    /// even-eighth core always survives, and the broadening reads by contrast. Only
    /// meaningful on the Strict metered path (<see cref="EnableMeteredGradient"/> with
    /// <see cref="GradientRealization"/> &lt; 0.5); see
    /// <see cref="PseudoMetricRhythmAllocator"/>'s RealizeStrictMetered. Default 3. Range 1–8.
    /// </summary>
    public int StrictCadenceApproachWindow { get; init; } = 3;

    // ════════════════════════════════════════════════════════════════
    // Duration Rates — per-length usage weights (the "Duration Rates" dialog
    // section). Latin names: a tempus is a sixteenth; the multipliers give
    // Primum=16th, Duplex=8th, Quadruplex=quarter, Octuplum=half,
    // Sedecuplum=whole. Each weight is a generative bias (incidence) in [0,1].
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// <b>TempusPrimum</b> (sixteenth) usage weight, [0,1]. Drives the "sprinkled
    /// sixteenth" embellishment: a single eighth is halved to a sixteenth and the
    /// preceding note lengthened by the borrowed sixteenth (grid-safe — the pair total
    /// is preserved). The effective chance is this weight scaled by a linear taper that
    /// falls toward the phrase final (fewer sixteenths at the cadence); sixteenths never
    /// touch an accent or cadence note and obey <see cref="MinSixteenthSpacing"/>.
    /// Sixteenths are not authentic Gregorian practice — a deliberate playground knob.
    /// Default 0.0 (off). See <see cref="PseudoMetricRhythmAllocator"/>'s ApplyDurationRates.
    /// </summary>
    public double UsageWeightPrimum { get; init; } = 0.0;

    /// <summary><b>TempusDuplex</b> (eighth) usage weight, [0,1]. The 8th/quarter/half
    /// balance is currently governed by the metered gradient / matrix assignment; this
    /// weight is persisted and surfaced for tuning but does not yet re-bias that balance
    /// (kept subordinate to the gradient by request). Default 0.45.</summary>
    public double UsageWeightDuplex { get; init; } = 0.45;

    /// <summary><b>TempusQuadruplex</b> (quarter) usage weight, [0,1]. See
    /// <see cref="UsageWeightDuplex"/>. Default 0.35.</summary>
    public double UsageWeightQuadruplex { get; init; } = 0.35;

    /// <summary><b>TempusOctuplum</b> (half) usage weight, [0,1]. See
    /// <see cref="UsageWeightDuplex"/>. Default 0.12.</summary>
    public double UsageWeightOctuplum { get; init; } = 0.12;

    /// <summary>
    /// <b>TempusSedecuplum</b> (whole) usage weight, [0,1]. With this probability the
    /// final cadence note is lengthened to a whole note. Available <i>only</i> at the
    /// final — never at a mediatio. Default 0.0 (off).
    /// </summary>
    public double UsageWeightSedecuplum { get; init; } = 0.0;

    /// <summary>
    /// Minimum number of notes that must separate two sprinkled sixteenths, in any
    /// context. Prevents sixteenths from clustering. Default 3. Range 1–8.
    /// </summary>
    public int MinSixteenthSpacing { get; init; } = 3;

    // ════════════════════════════════════════════════════════════════
    // Volpiano → Parameterized blend
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Blend factor between raw Volpiano-derived equal durations and the fully
    /// parameterized rhythmic profile.
    /// <list type="bullet">
    ///   <item><c>0.0</c> = pure Volpiano (all notes equal duration).</item>
    ///   <item><c>1.0</c> = fully parameterized (pseudo-metric shaping applied).</item>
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
    /// Probability that Normal-or-longer non-cadence notes keep their original
    /// value (PseudoMetric/FreeMetric only).  Notes that fail the roll are
    /// demoted to Short (eighth), interspersing eighths among quarters and
    /// longer values.
    ///
    /// <list type="bullet">
    ///   <item><c>1.0</c> = no demotion (traditional behavior).</item>
    ///   <item><c>0.5</c> = 50 % of eligible notes randomly become eighths.</item>
    ///   <item><c>0.2</c> = 80 % demoted — very eighth-heavy.</item>
    /// </list>
    ///
    /// Cadence notes (Final, Confinal, Internal, Tenor) are always protected.
    /// Solesmes uses this value as a duration-scaling ratio instead.
    /// Default 1.0 (no demotion).  Slider range: 0.2–1.0.
    /// </summary>
    public double ShortToNormalRatio { get; init; } = 1.0;

    /// <summary>
    /// Ratio of Long (half) to Normal (quarter) note duration.
    /// Default 2.0 gives the standard 2:1 pseudo-metric proportion.
    /// Lower values compress longs toward quarter length; higher values
    /// increase the contrast between structural and syllabic notes.
    /// Range: 1.2–4.0.
    /// </summary>
    public double LongToNormalRatio { get; init; } = 2.0;

    // ════════════════════════════════════════════════════════════════
    // Long-note clustering controls
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Number of notes in the sliding window used for density-based cluster
    /// detection.  A cluster is flagged when the fraction of "long" notes
    /// (duration above eighth note) within the window meets or exceeds
    /// <see cref="ClusterDensityThreshold"/>.  Overlapping triggered windows
    /// are merged into a single cluster region.
    /// A value of 0 disables clustering intervention entirely.
    /// Default: 0 (disabled).  Typical active range: 6–12.
    /// </summary>
    public int ClusterWindowSize { get; init; } = 0;

    /// <summary>
    /// Fraction of notes within a <see cref="ClusterWindowSize"/> sliding window
    /// that must be "long" (above eighth note) for the window to be flagged as
    /// part of a cluster.  Lower values detect sparser clusters; higher values
    /// require denser concentrations.
    /// Default: 0.75.  Range: 0.5–1.0.
    /// </summary>
    public double ClusterDensityThreshold { get; init; } = 0.75;

    /// <summary>
    /// Controls how aggressively the thinning phase demotes structurally weak
    /// notes in a detected long-note cluster.  0.0 = no thinning; 1.0 = demote
    /// all eligible notes in the cluster to eighth.
    /// Default: 0.5.
    /// </summary>
    public double ClusterThinningStrength { get; init; } = 0.5;

    /// <summary>
    /// Controls how aggressively the redistribution phase rebalances durations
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
    // D462 second amendment (2026-12-07, his "1, build it."): BREATHING PLACES INSIDE LONG
    // PHRASES. Since D517's third amendment a phrase ends only at a cadence word, and the rests
    // and held notes that fell after ordinary words at the staff-line ends went with the old
    // phrases: he heard "too many crochets. Not enough longer notes to give pauses, so it
    // feels a little bit pushed". With the switch on, when a run of notes has gone on for
    // BreathingPlaceAfterNotes or more without a real pause (a rest, or a note written a minim
    // or longer), the ordinary word that ends there has its last note held a written minim and
    // a rest of the Phrase Subordinate length follows it; not where fewer than
    // BreathingPlaceNotesToPhraseEnd notes remain before the phrase's end (its cadence pauses
    // soon enough). Pseudo-metric and Free Metric (MetricSurfaceEmissionStrategy). Unlike a
    // breath mark (D462: a rest taken out of the note, no time moving) a breathing place adds
    // time.
    // ════════════════════════════════════════════════════════════════

    /// <summary>The rhythm page's "Breathing places" switch (D462 second amendment). Default
    /// false: an experiment, off at start.</summary>
    public bool BreathingPlaces { get; init; } = false;

    /// <summary>How many notes in a row without a real pause make the next ordinary word's end a
    /// breathing place. Default 12 ("about a dozen notes"); 0 = none.</summary>
    public int BreathingPlaceAfterNotes { get; init; } = 12;

    /// <summary>The least number of notes that must remain before the phrase's end for a
    /// breathing place to be made. Default 6.</summary>
    public int BreathingPlaceNotesToPhraseEnd { get; init; } = 6;

    // ════════════════════════════════════════════════════════════════
    // D443 nineteenth amendment (2026-11-20, his formula): under Pseudo-metric the last note
    // of a cadence word must stand out from the notes before it. Its written length must be at
    // least ratio x M + spread weight x S, M and S the weighted mean and weighted standard
    // deviation of the written lengths of the notes before it, back to the previous rest and
    // at most the look-back; each note weighted w = 1 - a x - (1 - a) x^2, x the elapsed time
    // from the note's middle to the cadence note's start as a share of the look-back. A note
    // short of it is lengthened to the next written value (MetricSurfaceEmissionStrategy).
    // ════════════════════════════════════════════════════════════════

    /// <summary>The ratio for the last note of a MEDIAL cadence word (Mediatio). Default 1.5;
    /// 0 = the rule does not act there.</summary>
    public double CadenceFinalMedialRatio { get; init; } = 1.5;

    /// <summary>The ratio for the last note of a CLOSING word (Termination) inside a chant.
    /// Default 1.75; 0 = the rule does not act there.</summary>
    public double CadenceFinalClosingRatio { get; init; } = 1.75;

    /// <summary>The ratio for the chant's LAST note. Default 2 (the Solesmes doubling of the
    /// final); 0 = the rule does not act there.</summary>
    public double CadenceFinalChantEndRatio { get; init; } = 2.0;

    /// <summary>How many weighted standard deviations above the ratio x mean the last note must
    /// stand (z). Default 1; 0 = the mean alone.</summary>
    public double CadenceFinalSpreadWeight { get; init; } = 1.0;

    /// <summary>The weight curve's opening slope (a): 1 = a straight line falling to 0 at the
    /// look-back's edge; below 1 the weight falls gently near the cadence and steeper farther
    /// back. Default 0.5 (at a quarter of the look-back 0.84, at half 0.63, at three quarters
    /// 0.34).</summary>
    public double CadenceFinalNearSlope { get; init; } = 0.5;

    /// <summary>How far back the notes are read, in written bars, at most (a rest stops it
    /// sooner). Default 2.</summary>
    public double CadenceFinalLookBackBars { get; init; } = 2.0;

    public static RhythmRealizationParameters Neutral { get; } = new();

    public static RhythmRealizationParameters PlaygroundDefault { get; } = new()
    {
        EnableModalRoleInfluence = true,
        FinalisInfluence = 0.2,
        TenorInfluence = 0.15,
        FinalisInfluenceWindow = 5,
        EnableObligationTrajectory = true,
        OpeningObligation = 0.05,
        MedialObligation = 0.03,
        ClosureObligation = 0.12,
        EnforceCadenceTerminalConstraint = true,
        FinalToPenultMinRatio = 1.15,
        CadenceApproachDominanceScope = CadenceDominanceScope.FinalAndMedial,
        SmoothingStrength = 0.1,
        ShortToNormalRatio = 0.65
    };

    public static RhythmRealizationParameters ForTexture(TextureState texture) => texture switch
    {
        TextureState.Recitative => PlaygroundDefault with
        {
            TenorInfluence = 0.22,
            FinalisInfluence = 0.08,
            ClosureObligation = 0.08,
            SmoothingStrength = 0.06
        },
        TextureState.Ornate => PlaygroundDefault with
        {
            OpeningObligation = 0.08,
            MedialObligation = 0.05,
            ClosureObligation = 0.16,
            SmoothingStrength = 0.16
        },
        _ => PlaygroundDefault
    };
}
