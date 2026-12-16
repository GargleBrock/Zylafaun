using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Converts a <see cref="Models.ChantSchematic"/> pitch list and its associated
/// <see cref="ChantNoteFlags"/> into discrete rhythmic durations following Dom
/// Eugène Cardine's semiology.
///
/// <para><b>Core principle</b>: the recitation core is a light, quick
/// <i>currens</i> — essentially undifferentiated, faster than the Solesmes
/// equalist value. There is no proportional grid (pseudo-metric) and no ictus /
/// arsis-thesis undulation (Solesmes). The one place the line systematically
/// broadens is the <b>cadence approach</b>: the notes leading into each
/// structural junction ramp up from the currens value to a cadence peak. Because
/// Volpiano encodes none of the significative letters or episemata a semiologist
/// would read, that broadening is <b>injected</b> here rather than extracted.</para>
///
/// <para>This is the third of the three pluggable timing functions over the same
/// regime-blind skeleton (cf. <see cref="SolesmesRhythmAllocator"/>,
/// <see cref="PseudoMetricRhythmAllocator"/>). It reads the shared cadence/junction
/// flags read-only and never relocates a junction — only the durational treatment
/// of the recitation core differs by regime.</para>
///
/// <para><b>Pipeline</b>:</para>
/// <list type="number">
///   <item>Phase 1: Assign the flat currens weights (interior melisma notes lighter).</item>
///   <item>Phase 2: Inject cadence-approach broadening (the regime's signature).</item>
///   <item>Phase 3: Apply neume-morphology articulation (quilisma, liquescent, oriscus, episema).</item>
///   <item>Phase 4: Scale weights → exact chronon durations (budget-fit).</item>
///   <item>Phase 5: Mora vocis enforcement at the final.</item>
///   <item>Phase 6: Blend toward equal (Volpiano) durations.</item>
///   <item>Phase 7: Cadence/mediatio minimum-duration floors.</item>
/// </list>
/// </summary>
public static class SemiologicalRhythmAllocator
{
    private static SemiologicalParameters _parameters = SemiologicalParameters.Default;

    /// <summary>
    /// Gets or sets the active parameter set. Defaults to
    /// <see cref="SemiologicalParameters.Default"/>. Reads
    /// <see cref="ChantGenerationOptions.Current"/> in preference to the legacy
    /// static field, matching the Solesmes/PseudoMetric allocators.
    /// </summary>
    public static SemiologicalParameters Parameters
    {
        get => ChantGenerationOptions.Current?.SemiologicalRhythm ?? _parameters;
        set => _parameters = value ?? SemiologicalParameters.Default;
    }

    // ════════════════════════════════════════════════════════════════
    // Public API
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Assigns semiological currens weights to each pitch, injects cadence-approach
    /// broadening, and scales the result to fit <paramref name="budgetChronons"/>,
    /// returning exact chronon durations that sum to the budget.
    /// </summary>
    /// <param name="noteFlags">Per-note structural/performance flags. When empty,
    /// every note receives the flat <see cref="SemiologicalParameters.CurrensWeight"/>.</param>
    /// <param name="noteCount">Number of pitches in the schematic.</param>
    /// <param name="texture">Texture state. Recitative damps both the cadence-approach
    /// broadening and the neume articulation toward the flat currens; Ornate amplifies
    /// the neume articulation.</param>
    /// <param name="budgetChronons">Total chronon budget; the returned durations sum
    /// exactly to this value.</param>
    /// <returns>Array of <paramref name="noteCount"/> chronon durations summing to
    /// <paramref name="budgetChronons"/>. Empty when <paramref name="noteCount"/> ≤ 0
    /// or <paramref name="budgetChronons"/> is 0.</returns>
    public static ulong[] Allocate(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        ulong budgetChronons)
    {
        if (noteCount <= 0 || budgetChronons == 0)
            return [];

        if (noteCount == 1)
            return [budgetChronons];

        var p = Parameters;

        double[] weights = ComputeWeights(noteFlags, noteCount, texture);

        // Phase 4: Scale weights → exact chronon durations.
        var durations = ScaleToChronons(weights, budgetChronons);

        // Phase 5: Mora vocis enforcement at the final.
        EnforceMoraVocis(durations, noteFlags, noteCount, p);

        // Phase 6: Blend toward equal (Volpiano) durations.
        ApplyParameterizationBlend(durations, p.ParameterizationBlend);

        // Phase 7: Cadence/mediatio minimum-duration floors (shared with the
        // Solesmes/PseudoMetric pathways so cadences never fall below the contract
        // minimum regardless of regime).
        EnforceCadenceMinimums(durations, noteFlags);

        return durations;
    }

    /// <summary>
    /// Returns the raw semiological weights (Phases 1–3) without scaling to
    /// chronons. Useful for inspection and testing.
    /// </summary>
    public static double[] ComputeWeights(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture)
    {
        if (noteCount <= 0)
            return [];

        var p = Parameters;

        // Phase 1: flat currens core.
        double[] weights = AssignCurrensWeights(noteFlags, noteCount, p);

        // Phase 2: inject cadence-approach broadening (the regime signature).
        ApplyCadenceApproachBroadening(weights, noteFlags, noteCount, texture, p);

        // Phase 3: neume-morphology articulation.
        ApplyArticulation(weights, noteFlags, noteCount, texture, p);

        return weights;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 1: Currens core
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Assigns the flat currens base. Unlike Solesmes there is no phrase/word
    /// boundary lift — the recitation plateau is deliberately undifferentiated.
    /// Only interior neume notes (no boundary flag) dip to the lighter
    /// <see cref="SemiologicalParameters.InternalNoteWeight"/>, keeping melisma
    /// interiors quick.
    /// </summary>
    private static double[] AssignCurrensWeights(
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SemiologicalParameters p)
    {
        var weights = new double[noteCount];
        bool hasFlags = !noteFlags.IsDefaultOrEmpty && noteFlags.Length == noteCount;

        for (int i = 0; i < noteCount; i++)
        {
            if (!hasFlags)
            {
                weights[i] = p.CurrensWeight;
                continue;
            }

            var f = noteFlags[i];

            // Interior neume note: the true currens (no syllable/word/phrase start,
            // but inside a neume group).
            bool isBoundary =
                (f & (ChantNoteFlags.StartOfPhrase | ChantNoteFlags.StartOfWord
                    | ChantNoteFlags.StartOfSyllable)) != 0;

            if (!isBoundary && (f & ChantNoteFlags.StartOfNeume) == 0)
                weights[i] = p.InternalNoteWeight;
            else
                weights[i] = p.CurrensWeight;
        }

        return weights;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 2: Cadence-approach broadening (the injected sign)
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// The signature of the semiological reading: lengthening happens <i>only at
    /// the cadence approach</i>. For each cadence-flagged note the
    /// <see cref="SemiologicalParameters.CadenceApproachWindow"/> notes ending at it
    /// are scaled by a linear ramp rising from 1.0 (no change) at the window's first
    /// note to the cadence peak at the cadence note itself. The peak depends on the
    /// junction strength (final &gt; confinal &gt; tenor &gt; internal).
    ///
    /// <para>The ramp is applied as <c>max</c> against any broadening already
    /// written, so when two cadence windows overlap the stronger junction wins
    /// rather than the two compounding.</para>
    ///
    /// <para>Recitative texture damps the broadening toward the flat currens; the
    /// recitation core barely leans into its cadences. SemiOrnate/Ornate use it as
    /// written.</para>
    /// </summary>
    private static void ApplyCadenceApproachBroadening(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        SemiologicalParameters p)
    {
        if (noteFlags.IsDefaultOrEmpty || noteFlags.Length != noteCount)
            return;

        int window = Math.Max(1, p.CadenceApproachWindow);

        double broadeningScale = texture switch
        {
            TextureState.Recitative => 0.5,
            _ => 1.0
        };

        // Per-note maximum broadening factor; 1.0 = untouched.
        var factor = new double[noteCount];
        for (int i = 0; i < noteCount; i++)
            factor[i] = 1.0;

        for (int i = 0; i < noteCount; i++)
        {
            double peak = CadencePeak(noteFlags[i], p);
            if (peak <= 1.0)
                continue;

            // Scale the peak by texture, keeping a floor of 1.0 (no inversion).
            double scaledPeak = 1.0 + (peak - 1.0) * broadeningScale;

            // Ramp from 1.0 at (i - window + 1) up to scaledPeak at the cadence
            // note i. When the window collapses to a single note (cadence at the
            // start of the word, or window == 1) that note still takes the full
            // peak (t = 1.0).
            int rampStart = Math.Max(0, i - window + 1);
            int span = i - rampStart;
            for (int j = rampStart; j <= i; j++)
            {
                double t = span == 0 ? 1.0 : (double)(j - rampStart) / span;
                double rampValue = 1.0 + (scaledPeak - 1.0) * t;
                if (rampValue > factor[j])
                    factor[j] = rampValue;
            }
        }

        for (int i = 0; i < noteCount; i++)
            weights[i] *= factor[i];
    }

    /// <summary>
    /// The peak broadening factor for a note, chosen by its strongest cadence flag.
    /// Returns 1.0 (no broadening) when the note carries no cadence flag.
    /// </summary>
    private static double CadencePeak(ChantNoteFlags f, SemiologicalParameters p)
    {
        if ((f & ChantNoteFlags.CadenceFinal) != 0)
            return p.CadenceFinalBroadening;
        if ((f & ChantNoteFlags.CadenceConfinal) != 0)
            return p.CadenceConfinalBroadening;
        if ((f & ChantNoteFlags.CadenceTenor) != 0)
            return p.CadenceTenorBroadening;
        if ((f & ChantNoteFlags.CadenceInternal) != 0)
            return p.CadenceInternalBroadening;
        return 1.0;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 3: Neume-morphology articulation
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies Cardine's morphological nuances from the neume flags: quilisma is a
    /// quick passing tone (with a preparatory lean on its predecessor), liquescent
    /// is light, oriscus leans slightly, and a melodic peak proxies an episema-bearing
    /// note. Articulation is texture-scaled: Recitative damps every factor toward
    /// 1.0 (flatter), Ornate amplifies them.
    /// </summary>
    private static void ApplyArticulation(
        double[] weights,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        TextureState texture,
        SemiologicalParameters p)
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

            if ((f & ChantNoteFlags.Quilisma) != 0)
            {
                factor *= Scale(p.QuilismaFactor, articulationScale);
                if (i > 0)
                    weights[i - 1] *= Scale(p.QuilismaPreparationFactor, articulationScale);
            }

            if ((f & ChantNoteFlags.Liquescent) != 0)
                factor *= Scale(p.LiquescentFactor, articulationScale);

            if ((f & ChantNoteFlags.Oriscus) != 0)
                factor *= Scale(p.OriscusFactor, articulationScale);

            if ((f & ChantNoteFlags.MelodyPeak) != 0)
                factor *= Scale(p.EpisemaFactor, articulationScale);

            weights[i] *= factor;
        }
    }

    /// <summary>
    /// Scales an articulation factor toward or away from 1.0 (neutral) by the
    /// texture articulation scale.
    /// </summary>
    private static double Scale(double baseFactor, double articulationScale)
        => 1.0 + (baseFactor - 1.0) * articulationScale;

    // ════════════════════════════════════════════════════════════════
    // Phase 4: Scale to chronons (largest-remainder, budget-exact)
    // ════════════════════════════════════════════════════════════════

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

        ulong allocated = 0;
        for (int i = 0; i < count; i++)
        {
            double exact = (weights[i] / sum) * budgetChronons;
            durations[i] = (ulong)exact;
            fractions[i] = exact - durations[i];
            allocated += durations[i];
        }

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
    // Phase 5: Mora vocis enforcement
    // ════════════════════════════════════════════════════════════════

    private static void EnforceMoraVocis(
        ulong[] durations,
        ImmutableArray<ChantNoteFlags> noteFlags,
        int noteCount,
        SemiologicalParameters p)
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

            ulong preceding = durations[i - 1];
            if (preceding == 0)
                continue;

            ulong required = (ulong)Math.Ceiling(preceding * p.MoraVocisMinRatio);
            if (durations[i] >= required)
                continue;

            ulong deficit = required - durations[i];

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
    // Phase 6: Volpiano → parameterized blend
    // ════════════════════════════════════════════════════════════════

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

        durations[^1] = total > runningSum ? total - runningSum : 1;
    }

    // ════════════════════════════════════════════════════════════════
    // Phase 7: Cadence / mediatio minimum-duration enforcement
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Enforces the chant rhythm contract on cadenced notes, mirroring the
    /// Solesmes/PseudoMetric rule so all three pathways are symmetric:
    ///   • <see cref="ChantNoteFlags.CadenceFinal"/>    → ≥ dotted quarter.
    ///   • <see cref="ChantNoteFlags.CadenceConfinal"/> → ≥ quarter (mediatio).
    ///   • <see cref="ChantNoteFlags.CadenceInternal"/> → ≥ quarter (mediatio).
    /// Shortfall is borrowed from the longest non-cadence donor; if none can spare,
    /// the cadence note is still raised to the floor (the rule is inviolable).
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

            ulong floor;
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
