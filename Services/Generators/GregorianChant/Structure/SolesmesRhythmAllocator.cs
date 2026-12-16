using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Converts a <see cref="Models.ChantSchematic"/> pitch list and its associated
/// <see cref="ChantNoteFlags"/> into discrete rhythmic durations following
/// Dom Mocquereau's Solesmes method.
///
/// <para><b>Core principle</b>: all syllabic notes share a near-equal "elementary
/// value."  Subtle modifications arise from:</para>
/// <list type="bullet">
///   <item>Episema (horizontal dash) — slight lengthening of the marked note,
///         proxied by <see cref="ChantNoteFlags.MelodyPeak"/> in the corpus data.</item>
///   <item>Ictus emphasis — gentle weight at structural touchpoints
///         (word/phrase boundaries).</item>
///   <item>Cadential broadening — progressive lengthening toward phrase/final cadences.</item>
///   <item>Neume articulations — quilisma (quick passing), liquescent (shortened),
///         oriscus (slight lengthening).</item>
/// </list>
///
/// <para>The weight ratio range is deliberately narrow (typically 0.7–1.6)
/// compared to the pseudo-metric 4:2:1:0.5 grid, producing the characteristically
/// smooth, flowing Solesmes rhythm.</para>
///
/// <para><b>Pipeline</b>:</para>
/// <list type="number">
///   <item>Phase 1: Assign near-uniform elementary weights from structural flags.</item>
///   <item>Phase 2: Apply cadence overrides (final, confinal, internal broadening).</item>
///   <item>Phase 3: Apply accent boosts (word, phrase).</item>
///   <item>Phase 4: Apply neume articulation heuristics (episema, quilisma, liquescent, oriscus).</item>
///   <item>Phase 4½: Apply contour shaping — arsis (ascending acceleration) / thesis (descending deceleration).</item>
///   <item>Phase 5: Global shaping (closure broadening, smoothing).</item>
///   <item>Phase 6: Scale weights → exact chronon durations (budget-fit).</item>
///   <item>Phase 7: Mora vocis enforcement.</item>
/// </list>
/// </summary>
public static class SolesmesRhythmAllocator
{
    private static SolesmesParameters _parameters = SolesmesParameters.Default;

    /// <summary>
    /// Gets or sets the active parameter set. Defaults to <see cref="SolesmesParameters.Default"/>.
    /// </summary>
    public static SolesmesParameters Parameters
    {
        get => ChantGenerationOptions.Current?.SolesmesRhythm ?? _parameters;
        set => _parameters = value ?? SolesmesParameters.Default;
    }

    // ════════════════════════════════════════════════════════════════
    // Public API
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Assigns Solesmes elementary weights to each pitch in the schematic and
    /// scales them to fit <paramref name="budgetChronons"/>, returning exact
    /// chronon durations that sum to the budget.
    /// </summary>
    /// <param name="noteFlags">
    /// Per-note structural/performance flags.  When empty, every note receives
    /// the <see cref="SolesmesParameters.ElementaryWeight"/> (uniform allocation).
    /// </param>
    /// <param name="noteCount">Number of pitches in the schematic.</param>
    /// <param name="texture">
    /// Texture state influencing articulation sensitivity:
    /// <list type="bullet">
    ///   <item><b>Recitative</b>: dampened articulations (flatter rhythm).</item>
    ///   <item><b>Ornate</b>: enhanced episema emphasis.</item>
    ///   <item><b>SemiOrnate</b>: follows parameters as written.</item>
    /// </list>
    /// </param>
    /// <param name="budgetChronons">
    /// Total chronon budget.  The returned durations will sum exactly to this value.
    /// </param>
    /// <param name="pitches">
    /// Optional per-note scale degrees (or diatonic pitch indices) for contour-based
    /// arsis-thesis shaping.  When non-empty and
    /// <see cref="SolesmesParameters.EnableContourShaping"/> is true, ascending runs
    /// shorten and descending runs lengthen progressively.
    /// </param>
    /// <param name="breath">
    /// The phrase's Arsis Urgency and Thesis Ritardando amounts (D443), set by the
    /// Arsis / Thesis drawer of the Chant Suite Properties window: when given they set the
    /// contour shaping (<see cref="SolesmesParameters.WithContourFromBreath"/>) in place of
    /// the stored contour values. Null (callers outside the studio's emission) = the stored
    /// values, as before.
    /// </param>
    /// <returns>
    /// Array of <paramref name="noteCount"/> chronon durations summing to
    /// <paramref name="budgetChronons"/>.  Empty array when
    /// <paramref name="noteCount"/> ≤ 0 or <paramref name="budgetChronons"/> is 0.
    /// </returns>
    public static ulong[] Allocate(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        ulong budgetChronons,
        ImmutableArray<int> pitches = default,
        (double Arsis, double Thesis)? breath = null)
    {
        if (noteCount <= 0 || budgetChronons == 0)
            return [];

        if (noteCount == 1)
            return [budgetChronons];

        var p = breath is { } b ? Parameters.WithContourFromBreath(b.Arsis, b.Thesis) : Parameters;

        // Phase 1: Assign near-uniform elementary weights.
        double[] weights = AssignElementaryWeights(noteFlags, noteCount, p);

        // Phase 1b: Apply user-facing ratio parameters.
        ApplyRatioParameters(weights, noteFlags, noteCount, p);

        // Phase 2: Apply cadence overrides (pitch-gated for CadenceFinal).
        ApplyCadenceOverrides(weights, noteFlags, noteCount, p, pitches);

        // Phase 3: Apply accent boosts.
        ApplyAccentBoosts(weights, noteFlags, noteCount, p);

        // Phase 4: Apply neume articulation heuristics.
        ApplyArticulationHeuristics(weights, noteFlags, noteCount, texture, p);

        // Phase 4½: Apply contour shaping (arsis-thesis).
        ApplyContourShaping(weights, pitches, noteCount, texture, p);

        // Phase 4¾: Apply ictus grouping (binary/ternary aggregation), stacked
        // on top of the pitch-driven contour shaping above.
        ApplyIctusGrouping(weights, noteFlags, noteCount, p);

        // Phase 5: Global shaping.
        ApplyGlobalShaping(weights, noteCount, p);

        // Phase 6: Scale weights → exact chronon durations.
        var durations = ScaleToChronons(weights, budgetChronons);

        // Phase 7: Mora vocis enforcement (gated for directional runs).
        EnforceMoraVocis(durations, noteFlags, noteCount, p, pitches);

        // Phase 8: Cluster thinning then redistribution.
        ApplyClusterThinning(durations, noteFlags, p);
        ApplyClusterRedistribution(durations, noteFlags, p);

        // Phase 9: Blend toward equal (Volpiano) durations.
        ApplyParameterizationBlend(durations, p.ParameterizationBlend);

        // Phase 10: Cadence/mediatio minimum-duration rule.  Solesmes
        // cadential broadening is gradual rather than pseudo-metric; it can leave
        // a final or mediatio note shorter than the chant rhythm contract
        // requires.  Enforce the same floors here as in the pseudo-metric path:
        //   • CadenceFinal     → ≥ dotted quarter
        //   • CadenceConfinal  → ≥ quarter (mediatio)
        //   • CadenceInternal  → ≥ quarter (mediatio)
        EnforceCadenceMinimums(durations, noteFlags);

        return durations;
    }

    /// <summary>
    /// Returns the raw Solesmes weights without scaling to chronons.
    /// Useful for inspection, testing, and visualization.
    /// </summary>
    public static double[] ComputeWeights(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        ImmutableArray<int> pitches = default)
    {
        if (noteCount <= 0)
            return [];

        var p = Parameters;
        double[] weights = AssignElementaryWeights(noteFlags, noteCount, p);
        ApplyCadenceOverrides(weights, noteFlags, noteCount, p, pitches);
        ApplyAccentBoosts(weights, noteFlags, noteCount, p);
        ApplyArticulationHeuristics(weights, noteFlags, noteCount, texture, p);
        ApplyContourShaping(weights, pitches, noteCount, texture, p);
        ApplyIctusGrouping(weights, noteFlags, noteCount, p);
        ApplyGlobalShaping(weights, noteCount, p);
        return weights;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 1: Elementary weight assignment
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Assigns a near-uniform base weight to each note.  The Solesmes method
    /// treats all syllabic notes as fundamentally equal; structural boundaries
    /// receive only gentle differentiation.
    ///
    /// Priority (first match wins):
    /// <list type="table">
    ///   <listheader><term>Condition</term><description>Weight</description></listheader>
    ///   <item><term>StartOfPhrase</term><description><see cref="SolesmesParameters.PhraseStartWeight"/></description></item>
    ///   <item><term>StartOfWord</term><description><see cref="SolesmesParameters.WordStartWeight"/></description></item>
    ///   <item><term>StartOfSyllable</term><description><see cref="SolesmesParameters.ElementaryWeight"/></description></item>
    ///   <item><term>StartOfNeume</term><description><see cref="SolesmesParameters.NeumeStartWeight"/></description></item>
    ///   <item><term>Default (internal)</term><description><see cref="SolesmesParameters.InternalNoteWeight"/></description></item>
    /// </list>
    /// </summary>
    private static double[] AssignElementaryWeights(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p)
    {
        var weights = new double[noteCount];
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        for (int i = 0; i < noteCount; i++)
        {
            if (!hasFlags)
            {
                weights[i] = p.ElementaryWeight;
                continue;
            }

            var f = noteFlags[i];

            if ((f & ChantNoteFlags.StartOfPhrase) != 0)
                weights[i] = p.PhraseStartWeight;
            else if ((f & ChantNoteFlags.StartOfWord) != 0)
                weights[i] = p.WordStartWeight;
            else if ((f & ChantNoteFlags.StartOfSyllable) != 0)
                weights[i] = p.ElementaryWeight;
            else if ((f & ChantNoteFlags.StartOfNeume) != 0)
                weights[i] = p.NeumeStartWeight;
            else
                weights[i] = p.InternalNoteWeight;
        }

        return weights;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 2: Cadence overrides
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Overrides the elementary weight for cadence-flagged notes.
    /// Cadence notes in Solesmes receive broadening but less extreme
    /// than the pseudo-metric approach.
    ///
    /// <b>CadenceFinal gating:</b> The full <see cref="SolesmesParameters.CadenceFinalWeight"/>
    /// is only applied when the final note is at a melodic extremum (direction change
    /// or isolated pitch) — a true cadential arrival.  When the final note is merely
    /// the terminus of a directional run (stepwise descent or ascent to the finalis),
    /// it receives only the <see cref="SolesmesParameters.ElementaryWeight"/> and the
    /// contour shaping phase handles the natural deceleration.
    /// </summary>
    private static void ApplyCadenceOverrides(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p,
        ImmutableArray<int> pitches = default)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        for (int i = 0; i < noteCount; i++)
        {
            var f = noteFlags[i];

            if ((f & ChantNoteFlags.CadenceFinal) != 0)
            {
                if (IsFinalInDirectionalRun(pitches, i))
                    weights[i] = p.ElementaryWeight;
                else
                    weights[i] = p.CadenceFinalWeight;
            }
            else if ((f & ChantNoteFlags.CadenceTenor) != 0)
                weights[i] = p.CadenceTenorWeight;
            else if ((f & ChantNoteFlags.CadenceConfinal) != 0)
                weights[i] = p.CadenceConfinalWeight;
            else if ((f & ChantNoteFlags.CadenceInternal) != 0)
                weights[i] = p.CadenceInternalWeight;
        }
    }

    /// <summary>
    /// Returns true when the note at <paramref name="index"/> is the tail end of a
    /// directional run (≥2 preceding intervals moving in the same direction).
    /// Repeated pitches continue the surrounding direction — they do not
    /// break the run.
    /// In that context, the contour shaping phase provides natural cadential
    /// broadening; applying <see cref="SolesmesParameters.CadenceFinalWeight"/>
    /// on top would create an unnatural bump that interrupts the flow.
    /// </summary>
    private static bool IsFinalInDirectionalRun(ImmutableArray<int> pitches, int index)
    {
        if (pitches.IsDefaultOrEmpty || pitches.Length <= index)
            return false;

        // Need at least 2 preceding notes to establish a directional run.
        if (index < 2)
            return false;

        // Walk backwards to find the effective direction of each interval,
        // treating repeated pitches as transparent (they inherit the nearest
        // non-zero direction).
        int dir1 = pitches[index] - pitches[index - 1];
        int dir2 = pitches[index - 1] - pitches[index - 2];

        // If the immediate interval is unison, look further back for direction.
        if (dir1 == 0)
        {
            for (int k = index - 2; k >= 0; k--)
            {
                int d = pitches[k + 1] - pitches[k];
                if (d != 0) { dir1 = d; break; }
            }
        }
        if (dir2 == 0)
        {
            for (int k = index - 3; k >= 0; k--)
            {
                int d = pitches[k + 1] - pitches[k];
                if (d != 0) { dir2 = d; break; }
            }
        }

        // Both effective directions must be non-zero and agree.
        if (dir1 == 0 || dir2 == 0)
            return false;

        return (dir1 > 0 && dir2 > 0) || (dir1 < 0 && dir2 < 0);
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3: Accent boosts
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies gentle additive boosts for accent-flagged notes.
    /// In Solesmes, word and phrase accents receive subtle emphasis —
    /// less aggressive than pseudo-metric Long values but perceptible.
    /// Cadence notes are excluded (already have dedicated weights).
    /// </summary>
    private static void ApplyAccentBoosts(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        const ChantNoteFlags cadenceMask =
            ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
            | ChantNoteFlags.CadenceTenor | ChantNoteFlags.CadenceInternal;

        for (int i = 0; i < noteCount; i++)
        {
            var f = noteFlags[i];

            if ((f & cadenceMask) != 0)
                continue;

            if ((f & ChantNoteFlags.AccentWord) != 0)
                weights[i] += p.WordAccentBoost;

            if ((f & ChantNoteFlags.AccentPhrase) != 0)
                weights[i] += p.PhraseAccentBoost;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 4: Neume articulation heuristics
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies multiplicative articulation factors derived from neume-level
    /// performance marks:
    /// <list type="bullet">
    ///   <item>MelodyPeak → episema proxy (the defining Solesmes lengthening mark).</item>
    ///   <item>Quilisma → quick passing tone + preparation lengthening on predecessor.</item>
    ///   <item>Liquescent → shortened articulation.</item>
    ///   <item>Oriscus → subtle anticipatory ornament.</item>
    ///   <item>MelodyValley → configurable (neutral by default).</item>
    /// </list>
    ///
    /// Texture modulates articulation sensitivity:
    /// <list type="bullet">
    ///   <item>Recitative: dampens all factors toward 1.0 (flatter rhythm).</item>
    ///   <item>Ornate: amplifies episema emphasis.</item>
    /// </list>
    /// </summary>
    private static void ApplyArticulationHeuristics(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        SolesmesParameters p)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        double articulationScale = texture switch
        {
            TextureState.Recitative => 0.5,
            TextureState.Ornate => 1.3,
            _ => 1.0
        };

        for (int i = 0; i < noteCount; i++)
        {
            var f = noteFlags[i];
            double factor = 1.0;

            // Quilisma: quick passing tone.
            if ((f & ChantNoteFlags.Quilisma) != 0)
            {
                factor *= ScaleArticulationFactor(p.QuilismaFactor, articulationScale);

                // Preparation: lengthen the preceding note.
                if (i > 0)
                    weights[i - 1] *= ScaleArticulationFactor(p.QuilismaPreparationFactor, articulationScale);
            }

            // Liquescent: shortened articulation.
            if ((f & ChantNoteFlags.Liquescent) != 0)
                factor *= ScaleArticulationFactor(p.LiquescentFactor, articulationScale);

            // Oriscus: anticipatory ornament.
            if ((f & ChantNoteFlags.Oriscus) != 0)
                factor *= ScaleArticulationFactor(p.OriscusFactor, articulationScale);

            // Episema proxy: melodic peak → characteristic Solesmes lengthening.
            if ((f & ChantNoteFlags.MelodyPeak) != 0)
                factor *= ScaleArticulationFactor(p.EpisemaFactor, articulationScale);

            // Melodic valley: configurable (neutral by default).
            if ((f & ChantNoteFlags.MelodyValley) != 0)
                factor *= ScaleArticulationFactor(p.MelodicValleyFactor, articulationScale);

            weights[i] *= factor;
        }
    }

    /// <summary>
    /// Scales an articulation factor toward or away from 1.0 (neutral)
    /// based on the texture articulation scale.
    /// </summary>
    private static double ScaleArticulationFactor(double baseFactor, double articulationScale)
    {
        double deviation = baseFactor - 1.0;
        return 1.0 + (deviation * articulationScale);
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 4½: Contour shaping (arsis-thesis)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies the Solesmes arsis-thesis principle: melodic direction governs
    /// rhythmic momentum.
    /// <list type="bullet">
    ///   <item><b>Arsis (ascending runs)</b>: notes shorten progressively —
    ///         the melody gathers energy climbing upward.</item>
    ///   <item><b>Thesis (descending runs)</b>: notes lengthen progressively —
    ///         the melody decelerates as it descends toward repose.
    ///         A floor of <see cref="SolesmesParameters.ElementaryWeight"/> is
    ///         enforced before lengthening so that internal-neume shortening
    ///         does not produce unnaturally fast descending passages.</item>
    /// </list>
    ///
    /// Runs shorter than <see cref="SolesmesParameters.ContourMinRunLength"/>
    /// are ignored.
    ///
    /// Texture modulates the effect:
    /// <list type="bullet">
    ///   <item>Recitative: halved effect (flatter contour).</item>
    ///   <item>Ornate: full effect.</item>
    /// </list>
    /// </summary>
    private static void ApplyContourShaping(
        double[] weights,
        ImmutableArray<int> pitches,
        int noteCount,
        TextureState texture,
        SolesmesParameters p)
    {
        if (!p.EnableContourShaping)
            return;
        if (pitches.IsDefaultOrEmpty || pitches.Length != noteCount)
            return;
        if (noteCount < 2)
            return;

        double textureScale = texture switch
        {
            TextureState.Recitative => 0.5,
            _ => 1.0
        };

        // Effective factors, scaled by texture.
        double arsisTarget = 1.0 + (p.ArsisShortening - 1.0) * textureScale;
        double thesisTarget = 1.0 + (p.ThesisLengthening - 1.0) * textureScale;
        int minRun = Math.Max(1, p.ContourMinRunLength);
        double elementaryFloor = p.ElementaryWeight;

        // Detect directional runs and apply shaping.
        // A "run" is a consecutive sequence of notes moving in the same
        // direction (ascending or descending).  A repeated pitch continues
        // the current run rather than breaking it — a repeated note
        // mid-gesture maintains the rhythmic momentum of the surrounding
        // ascent or descent.
        int runStart = 0;
        int runDirection = 0; // -1 descending, 0 none, +1 ascending

        for (int i = 1; i <= noteCount; i++)
        {
            int dir = 0;
            if (i < noteCount)
            {
                int diff = pitches[i] - pitches[i - 1];
                dir = diff > 0 ? 1 : diff < 0 ? -1 : 0;
            }

            // Repeated pitch (dir == 0) continues the current run
            // direction — it does not reset the directional momentum.
            if (dir == 0 && i < noteCount && runDirection != 0)
                dir = runDirection;

            // If direction changed or we hit the end, finalize the previous run.
            if (dir != runDirection || i == noteCount)
            {
                int runLen = i - runStart;

                if (runLen >= minRun && runDirection != 0)
                {
                    bool isThesis = runDirection < 0;
                    double targetFactor = isThesis ? thesisTarget : arsisTarget;

                    for (int j = runStart; j < runStart + runLen; j++)
                    {
                        double t = (double)(j - runStart) / Math.Max(1, runLen - 1);
                        double factor = 1.0 + (targetFactor - 1.0) * t;

                        if (isThesis)
                        {
                            // Thesis: enforce a floor at the elementary weight
                            // before applying the lengthening factor.  Without
                            // this, InternalNoteWeight (0.80) compounds with the
                            // thesis factor and descending passages stay
                            // unnaturally fast — the exact opposite of the
                            // Solesmes deceleration heard in recordings.
                            weights[j] = Math.Max(weights[j], elementaryFloor) * factor;
                        }
                        else
                        {
                            // Arsis: straightforward multiplicative shortening.
                            weights[j] *= factor;
                        }
                    }
                }

                runStart = i > 0 ? i - 1 : 0;
                runDirection = dir;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 4¾: Ictus grouping (binary/ternary aggregation)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies Mocquereau's ictus grouping: the uniform notes are carved into
    /// compound beats of two or three primary beats by a non-accentual ictus,
    /// and a gentle agogic touch marks each ictus (the thesis landing) while the
    /// notes leaving it lift (shorten) toward the next landing — the structural
    /// <i>rhythme ondulant</i>.
    ///
    /// <para>This is structural (count-based), independent of melodic direction,
    /// so it <b>stacks on top of</b> <see cref="ApplyContourShaping"/> rather than
    /// replacing it. Scaled by <see cref="SolesmesParameters.IctusGroupingStrength"/>
    /// so the two models can be balanced. Fully deterministic (no RNG) — preserves
    /// seed reproducibility.</para>
    /// </summary>
    private static void ApplyIctusGrouping(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p)
    {
        if (!p.EnableIctusGrouping || p.IctusGroupingStrength <= 0)
            return;
        if (noteCount < 2)
            return;

        bool[] isIctus = ComputeIctusGroups(noteFlags, noteCount, p);

        double s = Math.Clamp(p.IctusGroupingStrength, 0.0, 1.0);
        double touch = 1.0 + (p.IctusTouchWeight - 1.0) * s;
        double undul = 1.0 + (p.IctusUndulation - 1.0) * s;

        int g = 0;
        while (g < noteCount)
        {
            // [start, end) is one compound beat (2–3 notes, occasionally 1 when
            // two forced anchors are adjacent).
            int start = g;
            int end = start + 1;
            while (end < noteCount && !isIctus[end]) end++;
            int len = end - start;

            // Ictus landing: agogic lengthening (thesis).
            weights[start] *= touch;

            // Arsis lift: notes after the ictus shorten progressively toward the
            // next landing, producing the undulating wave.
            if (undul > 1.0 && len > 1)
            {
                double lift = 1.0 / undul; // max shortening just before the next ictus
                for (int j = start + 1; j < end; j++)
                {
                    double t = (double)(j - start) / len;
                    double factor = 1.0 + (lift - 1.0) * t;
                    weights[j] *= factor;
                }
            }

            g = end;
        }
    }

    /// <summary>
    /// Computes ictus positions by Mocquereau's count-back rule, returning a
    /// per-note flag array (true = the note begins a compound beat). Public so the
    /// piano roll can later draw ictus marks over the a-metric Solesmes channel.
    ///
    /// <para>Placement: structural anchors (note 0, and — when
    /// <see cref="SolesmesParameters.IctusFromCadence"/> is set — cadence-flagged
    /// landings) are forced ictus; the spans between consecutive anchors are then
    /// filled with groups of two and three primary beats
    /// (<see cref="PartitionTwosAndThrees"/>), biased by
    /// <see cref="SolesmesParameters.BinaryTernaryBias"/>. Deterministic.</para>
    /// </summary>
    public static bool[] ComputeIctusGroups(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p)
    {
        var isIctus = new bool[noteCount];
        if (noteCount <= 0)
            return isIctus;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        // 1. Forced anchors: the first note plus every cadence landing.
        var anchors = new List<int> { 0 };
        if (hasFlags && p.IctusFromCadence)
        {
            const ChantNoteFlags cadenceMask =
                ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                | ChantNoteFlags.CadenceTenor | ChantNoteFlags.CadenceInternal;
            for (int i = 0; i < noteCount; i++)
                if ((noteFlags[i] & cadenceMask) != 0)
                    anchors.Add(i);
        }
        anchors.Add(noteCount); // exclusive end sentinel
        anchors = anchors.Distinct().OrderBy(x => x).ToList();

        // 2. Fill each [anchor, nextAnchor) span with groups of 2 and 3.
        for (int a = 0; a < anchors.Count - 1; a++)
        {
            int from = anchors[a];
            int span = anchors[a + 1] - from;
            if (span <= 0) continue;

            int idx = from;
            foreach (int groupLen in PartitionTwosAndThrees(span, p.BinaryTernaryBias))
            {
                if (idx < noteCount) isIctus[idx] = true;
                idx += groupLen;
            }
        }

        isIctus[0] = true;
        return isIctus;
    }

    /// <summary>
    /// Expresses <paramref name="span"/> as an ordered list of group lengths, each
    /// 2 or 3 (Mocquereau never permits 1 or ≥4). <paramref name="bias"/> drives
    /// the binary-vs-ternary choice deterministically via a running accumulator
    /// (0 = all twos, 1 = all threes). A span of 1 (adjacent forced anchors) yields
    /// a single degenerate group of 1.
    /// </summary>
    private static List<int> PartitionTwosAndThrees(int span, double bias)
    {
        var groups = new List<int>();
        int rem = span;
        if (rem <= 0) return groups;
        if (rem == 1) { groups.Add(1); return groups; }

        double b = Math.Clamp(bias, 0.0, 1.0);
        double acc = 0.0;

        while (rem > 0)
        {
            int pick;
            if (rem == 2) pick = 2;
            else if (rem == 3) pick = 3;
            else if (rem == 4) pick = 2;       // 2+2 — never leave a trailing 1
            else                                // rem >= 5: free choice, both safe
            {
                acc += b;
                bool three = acc >= 1.0;
                if (three) acc -= 1.0;
                pick = three ? 3 : 2;
            }
            groups.Add(pick);
            rem -= pick;
        }

        return groups;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 5: Global shaping
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies global shaping to the weight array:
    /// <list type="bullet">
    ///   <item>Closure broadening: the final portion of the melody progressively
    ///         broadens — the characteristic Solesmes rallentando at cadences.</item>
    ///   <item>Smoothing: 3-point moving average to ensure flowing rhythm
    ///         without abrupt transitions between adjacent notes.</item>
    /// </list>
    /// </summary>
    private static void ApplyGlobalShaping(
        double[] weights,
        int noteCount,
        SolesmesParameters p)
    {
        if (noteCount <= 1)
            return;

        // Closure broadening: last portion of the melody gets progressively longer.
        if (p.EnableClosureBroadening && p.ClosureBroadeningStrength > 0 && p.ClosureRegionFraction > 0)
        {
            int closureStart = (int)(noteCount * (1.0 - p.ClosureRegionFraction));
            if (closureStart < 0) closureStart = 0;

            for (int i = closureStart; i < noteCount; i++)
            {
                double progress = (double)(i - closureStart) / Math.Max(1, noteCount - 1 - closureStart);
                weights[i] *= (1.0 + p.ClosureBroadeningStrength * progress);
            }
        }

        // 3-point moving average smoothing.
        if (p.SmoothingStrength > 0 && noteCount > 2)
        {
            var copy = (double[])weights.Clone();
            for (int i = 1; i < noteCount - 1; i++)
            {
                double localMean = (copy[i - 1] + copy[i] + copy[i + 1]) / 3.0;
                weights[i] = copy[i] * (1.0 - p.SmoothingStrength) + localMean * p.SmoothingStrength;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 6: Scale to chronons (budget-fit)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Scales the weight array so that the resulting integer durations sum
    /// exactly to <paramref name="budgetChronons"/> using the largest-remainder
    /// method.
    /// </summary>
    private static ulong[] ScaleToChronons(double[] weights, ulong budgetChronons)
    {
        int count = weights.Length;
        var durations = new ulong[count];
        var fractions = new double[count];

        double sum = 0;
        for (int i = 0; i < count; i++)
            sum += weights[i];

        if (sum <= 0)
        {
            ulong each = budgetChronons / (ulong)count;
            Array.Fill(durations, each);
            durations[count - 1] += budgetChronons - each * (ulong)count;
            return durations;
        }

        // Floor pass.
        ulong allocated = 0;
        for (int i = 0; i < count; i++)
        {
            double exact = (weights[i] / sum) * budgetChronons;
            durations[i] = (ulong)exact;
            fractions[i] = exact - durations[i];
            allocated += durations[i];
        }

        // Distribute remainder by largest-fractional-part.
        ulong remainder = budgetChronons - allocated;
        if (remainder > 0)
        {
            var indices = Enumerable.Range(0, count)
                .OrderByDescending(i => fractions[i])
                .ToArray();

            for (int r = 0; r < (int)remainder && r < count; r++)
                durations[indices[r]]++;
        }

        return durations;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 7: Mora vocis enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Ensures every <see cref="ChantNoteFlags.CadenceFinal"/> note has a duration
    /// ≥ <see cref="SolesmesParameters.MoraVocisMinRatio"/> × the immediately
    /// preceding note's duration.
    ///
    /// Chronons are borrowed from earlier notes to preserve the total budget.
    /// </summary>
    private static void EnforceMoraVocis(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p,
        ImmutableArray<int> pitches = default)
    {
        if (!p.EnableMoraVocis || p.MoraVocisMinRatio <= 0)
            return;
        if (noteCount < 2)
            return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        for (int i = 1; i < noteCount; i++)
        {
            if ((noteFlags[i] & ChantNoteFlags.CadenceFinal) == 0)
                continue;

            // Gate: skip mora vocis when the final sits inside a directional run —
            // contour shaping already provides natural broadening there.
            if (IsFinalInDirectionalRun(pitches, i))
                continue;

            ulong preceding = durations[i - 1];
            if (preceding == 0)
                continue;

            ulong required = (ulong)Math.Ceiling(preceding * p.MoraVocisMinRatio);
            if (durations[i] >= required)
                continue;

            ulong deficit = required - durations[i];

            // Borrow from the preceding note first, then from earlier notes.
            ulong borrowed = BorrowFrom(durations, i - 1, deficit);
            for (int j = i - 2; j >= 0 && borrowed < deficit; j--)
                borrowed += BorrowFrom(durations, j, deficit - borrowed);

            durations[i] += borrowed;
        }
    }

    /// <summary>
    /// Borrows up to <paramref name="needed"/> chronons from <paramref name="index"/>,
    /// leaving at least 1 chronon remaining.
    /// </summary>
    private static ulong BorrowFrom(ulong[] durations, int index, ulong needed)
    {
        if (needed == 0 || durations[index] <= 1)
            return 0;

        ulong available = durations[index] - 1;
        ulong take = Math.Min(available, needed);
        durations[index] -= take;
        return take;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 1b: Ratio parameter application
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Adjusts raw elementary weights to reflect user-facing ratio parameters.
    /// <see cref="SolesmesParameters.ShortToNormalRatio"/> scales internal-note
    /// weights relative to the elementary value; <see cref="SolesmesParameters.LongToNormalRatio"/>
    /// scales above-elementary weights.
    ///
    /// Only non-cadence notes are affected — cadence weights are set by
    /// higher-priority rules in Phase 2.
    /// </summary>
    private static void ApplyRatioParameters(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SolesmesParameters p)
    {
        // Defaults: ShortToNormal=0.80, LongToNormal=1.35.
        // Scale factors are relative to the defaults.
        double shortScale = p.ShortToNormalRatio / 0.80;
        double longScale = p.LongToNormalRatio / 1.35;

        if (Math.Abs(shortScale - 1.0) < 0.001 && Math.Abs(longScale - 1.0) < 0.001)
            return;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        for (int i = 0; i < noteCount; i++)
        {
            if (hasFlags)
            {
                var f = noteFlags[i];
                if ((f & (ChantNoteFlags.CadenceFinal | ChantNoteFlags.CadenceConfinal
                        | ChantNoteFlags.CadenceInternal | ChantNoteFlags.CadenceTenor)) != 0)
                    continue;
            }

            if (weights[i] < p.ElementaryWeight)
                weights[i] *= shortScale;
            else if (weights[i] > p.ElementaryWeight)
                weights[i] *= longScale;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 8: Cluster thinning & redistribution
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Detects dense clusters of "long" notes (duration above the Solesmes
    /// internal-note threshold) using a sliding window of size
    /// <see cref="SolesmesParameters.ClusterWindowSize"/>.
    /// A window is flagged when the fraction of long notes meets or exceeds
    /// <see cref="SolesmesParameters.ClusterDensityThreshold"/>.
    /// Overlapping flagged windows are merged into a single cluster region.
    /// The structurally weakest notes in each cluster are demoted toward the
    /// short reference duration.
    /// </summary>
    private static void ApplyClusterThinning(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        SolesmesParameters p)
    {
        int windowSize = p.ClusterWindowSize;
        if (windowSize <= 0 || p.ClusterThinningStrength <= 0)
            return;

        int n = durations.Length;
        if (n < windowSize)
            return;

        // Solesmes threshold: use the smallest duration as the "short" reference,
        // then treat anything above 150% of that as "long".
        ulong shortRef = ulong.MaxValue;
        for (int i = 0; i < n; i++)
            if (durations[i] < shortRef) shortRef = durations[i];
        ulong threshold = shortRef + shortRef / 2;

        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == n;

        // Mark each note index as belonging to a flagged window.
        var inCluster = new bool[n];
        for (int i = 0; i <= n - windowSize; i++)
        {
            int longCount = 0;
            for (int j = i; j < i + windowSize; j++)
                if (durations[j] > threshold) longCount++;

            if ((double)longCount / windowSize >= p.ClusterDensityThreshold)
            {
                for (int j = i; j < i + windowSize; j++)
                    inCluster[j] = true;
            }
        }

        // Extract merged cluster regions.
        int regionStart = -1;
        for (int i = 0; i <= n; i++)
        {
            bool active = i < n && inCluster[i];
            if (active && regionStart < 0)
            {
                regionStart = i;
            }
            else if (!active && regionStart >= 0)
            {
                int regionLen = i - regionStart;
                ThinCluster(durations, noteFlags, hasFlags, regionStart, regionLen, shortRef, p);
                regionStart = -1;
            }
        }
    }

    private static void ThinCluster(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        bool hasFlags,
        int start, int length,
        ulong shortDuration,
        SolesmesParameters p)
    {
        // Threshold: 150% of short reference.
        ulong threshold = shortDuration + shortDuration / 2;

        var scores = new (int index, int importance)[length];
        for (int j = 0; j < length; j++)
        {
            int idx = start + j;
            int imp = 0;
            if (hasFlags && idx < noteFlags.Length)
            {
                var f = noteFlags[idx];
                if ((f & ChantNoteFlags.CadenceFinal) != 0) imp += 100;
                if ((f & ChantNoteFlags.CadenceConfinal) != 0) imp += 80;
                if ((f & ChantNoteFlags.CadenceTenor) != 0) imp += 70;
                if ((f & ChantNoteFlags.CadenceInternal) != 0) imp += 60;
                if ((f & ChantNoteFlags.AccentWord) != 0) imp += 50;
                if ((f & ChantNoteFlags.AccentPhrase) != 0) imp += 40;
                if ((f & ChantNoteFlags.MelodyPeak) != 0) imp += 30;
                if ((f & ChantNoteFlags.StartOfSyllable) != 0) imp += 20;
                if ((f & ChantNoteFlags.StartOfNeume) != 0) imp += 10;
            }
            scores[j] = (idx, imp);
        }

        Array.Sort(scores, (a, b) => a.importance.CompareTo(b.importance));

        // Count long notes in the cluster to determine how many to demote.
        int longInCluster = 0;
        for (int j = 0; j < length; j++)
            if (durations[start + j] > threshold) longInCluster++;

        int demoteCount = (int)Math.Ceiling(longInCluster * p.ClusterThinningStrength);
        demoteCount = Math.Min(demoteCount, length);

        for (int d = 0; d < demoteCount; d++)
        {
            int idx = scores[d].index;
            durations[idx] = shortDuration;
        }
    }

    /// <summary>
    /// After thinning, performs a second density-based scan for remaining
    /// long-note clusters and redistributes durations within them using
    /// randomized variation (not a mechanical pattern).  The cluster's total
    /// chronon budget is always preserved.
    /// </summary>
    private static void ApplyClusterRedistribution(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        SolesmesParameters p)
    {
        int windowSize = p.ClusterWindowSize;
        if (windowSize <= 0 || p.ClusterRedistributionStrength <= 0)
            return;

        int n = durations.Length;
        if (n < windowSize)
            return;

        ulong shortRef = ulong.MaxValue;
        for (int i = 0; i < n; i++)
            if (durations[i] < shortRef) shortRef = durations[i];
        ulong threshold = shortRef + shortRef / 2;

        var inCluster = new bool[n];
        for (int i = 0; i <= n - windowSize; i++)
        {
            int longCount = 0;
            for (int j = i; j < i + windowSize; j++)
                if (durations[j] > threshold) longCount++;

            if ((double)longCount / windowSize >= p.ClusterDensityThreshold)
            {
                for (int j = i; j < i + windowSize; j++)
                    inCluster[j] = true;
            }
        }

        int regionStart = -1;
        for (int i = 0; i <= n; i++)
        {
            bool active = i < n && inCluster[i];
            if (active && regionStart < 0)
            {
                regionStart = i;
            }
            else if (!active && regionStart >= 0)
            {
                int regionLen = i - regionStart;
                RedistributeCluster(durations, regionStart, regionLen, shortRef, p);
                regionStart = -1;
            }
        }
    }

    private static void RedistributeCluster(
        ulong[] durations,
        int start, int length,
        ulong shortDuration,
        SolesmesParameters p)
    {
        ulong budget = 0;
        for (int j = 0; j < length; j++)
            budget += durations[start + j];

        if (budget == 0 || length <= 1)
            return;

        // Generate randomized variation targets that break up the monotony of
        // consecutive long notes WITHOUT introducing an equally artificial
        // alternating long-short pattern.  Each note gets a random weight;
        // the weights are normalized so the cluster's total chronon budget is
        // preserved exactly.  See PseudoMetricRhythmAllocator.RedistributeCluster
        // for the parallel implementation and rationale.
        var rng = new Random(start * 31 + length * 17);
        var weights = new double[length];
        double weightSum = 0.0;
        for (int j = 0; j < length; j++)
        {
            weights[j] = 0.3 + rng.NextDouble() * 0.7;
            weightSum += weights[j];
        }

        var targets = new ulong[length];
        ulong assigned = 0;
        for (int j = 0; j < length - 1; j++)
        {
            targets[j] = (ulong)(budget * (weights[j] / weightSum));
            if (targets[j] < 1) targets[j] = 1;
            assigned += targets[j];
        }
        targets[length - 1] = budget > assigned ? budget - assigned : 1;

        double s = p.ClusterRedistributionStrength;
        for (int j = 0; j < length; j++)
        {
            int idx = start + j;
            durations[idx] = (ulong)(durations[idx] * (1.0 - s) + targets[j] * s);
            if (durations[idx] < 1) durations[idx] = 1;
        }
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 9: Volpiano → Parameterized blend
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Blends the shaped duration array toward equal (Volpiano) durations.
    /// At blend 1.0 the array is unchanged; at 0.0 every note gets the same
    /// duration (total / noteCount).  The total chronon budget is preserved.
    /// </summary>
    private static void ApplyParameterizationBlend(ulong[] durations, double blend)
    {
        if (blend >= 1.0 || durations.Length <= 1)
            return;

        ulong total = 0;
        for (int i = 0; i < durations.Length; i++)
            total += durations[i];

        double uniform = (double)total / durations.Length;
        double b = Math.Clamp(blend, 0.0, 1.0);

        ulong runningSum = 0;
        for (int i = 0; i < durations.Length - 1; i++)
        {
            double blended = uniform * (1.0 - b) + durations[i] * b;
            durations[i] = Math.Max(1UL, (ulong)Math.Round(blended));
            runningSum += durations[i];
        }

        // Assign remainder to the last note to preserve the exact total.
        durations[^1] = total > runningSum ? total - runningSum : 1;
    }

    // ════════════════════════════════════════════════════════════════
    // Cadence / mediatio minimum-duration enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Enforces the chant rhythm contract on cadenced notes.  Mirrors the
    /// pseudo-metric rule so both rhythm pathways are symmetric:
    ///   • <see cref="ChantNoteFlags.CadenceFinal"/>    → ≥ dotted quarter.
    ///   • <see cref="ChantNoteFlags.CadenceConfinal"/> → ≥ quarter (mediatio).
    ///   • <see cref="ChantNoteFlags.CadenceInternal"/> → ≥ quarter (mediatio).
    ///
    /// Shortfall is borrowed from the longest non-cadence donor; if no donor
    /// can spare chronons, the cadence note is still raised to the floor and
    /// the total is allowed to expand slightly (the rule is inviolable).
    /// </summary>
    private static void EnforceCadenceMinimums(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags)
    {
        if (durations.Length == 0) return;
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != durations.Length)
            return;

        ulong eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
        ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        ulong dottedQuarter = quarter + eighth;

        for (int i = 0; i < durations.Length; i++)
        {
            var f = noteFlags[i];

            ulong floor = 0;
            if ((f & ChantNoteFlags.CadenceFinal) != 0)
                floor = dottedQuarter;
            else if ((f & (ChantNoteFlags.CadenceConfinal | ChantNoteFlags.CadenceInternal)) != 0)
                floor = quarter;
            else
                continue;

            if (durations[i] >= floor) continue;

            ulong deficit = floor - durations[i];
            durations[i] = floor;

            while (deficit > 0)
            {
                int donor = -1;
                ulong donorDur = 0;
                for (int j = 0; j < durations.Length; j++)
                {
                    if (j == i) continue;
                    var df = noteFlags[j];
                    if ((df & (ChantNoteFlags.CadenceFinal
                             | ChantNoteFlags.CadenceConfinal
                             | ChantNoteFlags.CadenceInternal)) != 0)
                        continue;
                    if (durations[j] <= eighth) continue;
                    if (durations[j] > donorDur)
                    {
                        donor = j;
                        donorDur = durations[j];
                    }
                }

                if (donor < 0) break;

                ulong spare = durations[donor] - eighth;
                ulong take = spare >= deficit ? deficit : spare;
                durations[donor] -= take;
                deficit -= take;
            }
        }
    }
}
