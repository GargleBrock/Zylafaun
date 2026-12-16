using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Distributes a chant unit's top-down chronon budget across its words,
/// reserving room for post-allocation overhead (phrase rests, mora vocis,
/// finalis sustain) so the final surface footprint matches the user's
/// percent-space proportions.
///
/// <para><b>Context</b>: The user sets proportional durations on the structural
/// timeline (percent-space).  <see cref="ChantMelodyGenerator.GenerateMelodies"/>
/// converts those proportions into a per-unit chronon budget
/// (<see cref="ChantMelodyGenerator.ChantUnitResult.UnitChrononBudget"/>).
/// This allocator divides that budget among the unit's words while accounting
/// for the chronons that <see cref="ChantMelodyGenerator.ProcessAndEmitAll"/>
/// will add post-allocation.</para>
///
/// <para><b>Overhead model</b>: Three sources of post-allocation growth:</para>
/// <list type="bullet">
///   <item><b>Phrase rest gaps</b>: one eighth-note per phrase boundary
///         (except the last phrase).</item>
///   <item><b>Mora vocis</b>: cadence-final note extension at each phrase end.
///         Estimated conservatively per phrase, scaled by genre.</item>
///   <item><b>Finalis sustain</b>: the final note extended by a quarter-to-half-note
///         (midpoint estimate) unless suppressed by pseudo-metric.</item>
/// </list>
///
/// <para><b>Genre heuristics</b>: Inherently short chant forms (antiphons,
/// psalm tones) have compact note sequences that cannot fill an arbitrarily
/// large budget without grotesque padding.  <see cref="GenreExtensionFactor"/>
/// provides a ceiling multiplier so the allocator can cap the budget at a
/// musically reasonable level.  Longer forms (graduals, tracts, hymns)
/// tolerate more proportional stretching.</para>
/// </summary>
public static class ProportionalBudgetAllocator
{
    /// <summary>
    /// Distributes <paramref name="unitBudget"/> chronons across the words in a
    /// chant unit, subtracting estimated overhead first so that post-allocation
    /// additions in <see cref="ChantMelodyGenerator.ProcessAndEmitAll"/> bring
    /// the total back to approximately <paramref name="unitBudget"/>.
    /// </summary>
    /// <param name="words">The word schematics for the unit.</param>
    /// <param name="unitBudget">Total chronon budget for the entire unit
    /// (from the user's percent-space proportions).</param>
    /// <param name="phraseCount">Number of phrases in the unit.</param>
    /// <param name="genre">Chant type — affects overhead estimates.</param>
    /// <param name="approach">Rhythm approach — affects finalis sustain suppression
    /// and mora vocis ratio.</param>
    /// <returns>Per-word chronon allocations (same length as <paramref name="words"/>).
    /// Each value is the <see cref="SchematicProcessor.Length"/> to set for that word.
    /// Returns <c>null</c> when <paramref name="unitBudget"/> is zero or
    /// <paramref name="words"/> is empty.</returns>
    public static ulong[]? AllocateWordBudgets(
        IReadOnlyList<ChantMelodyGenerator.WordSchematic> words,
        ulong unitBudget,
        int phraseCount,
        ChantLevelKind genre,
        RhythmApproach approach)
    {
        if (words.Count == 0 || unitBudget == 0)
            return null;

        // The 12-second "soft phrase-length governor" that stood here was
        // REMOVED by his 2026-08-13 ruling: no phrase-length ceiling exists —
        // the 12-second figure was single-singer breath physiology, and a
        // choir sustains past it by staggered breathing. The user's requested
        // budget is honored as given.

        // ── Estimate post-allocation overhead ──
        ulong overhead = EstimateOverhead(phraseCount, genre, approach);

        // The word-allocatable portion is the budget minus overhead.
        // Floor at 50 % of budget so overhead estimation errors never
        // starve the actual note content.
        ulong wordPool = unitBudget > overhead
            ? unitBudget - overhead
            : unitBudget / 2;

        // ── Distribute pool across words proportionally to EstimatedChronons ──
        ulong totalEstimated = 0;
        foreach (var w in words)
            totalEstimated += w.Schematic.EstimatedChronons;

        var budgets = new ulong[words.Count];

        if (totalEstimated == 0)
        {
            // No estimates — distribute evenly.
            ulong perWord = wordPool / (ulong)words.Count;
            ulong remainder = wordPool - perWord * (ulong)words.Count;
            for (int i = 0; i < budgets.Length; i++)
                budgets[i] = perWord + (i == budgets.Length - 1 ? remainder : 0);
            return budgets;
        }

        // Proportional distribution with rounding correction.
        ulong allocated = 0;
        for (int i = 0; i < words.Count; i++)
        {
            double ratio = (double)words[i].Schematic.EstimatedChronons / totalEstimated;
            ulong share = (ulong)(wordPool * ratio);

            // Minimum: every word gets at least one eighth note so it
            // doesn't collapse to zero (which would trigger the
            // SchematicProcessor fallback to EstimatedChronons).
            if (share < ChrononTime.CHRONONS_PER_EIGHTH_NOTE && words[i].Schematic.EstimatedChronons > 0)
                share = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

            budgets[i] = share;
            allocated += share;
        }

        // Distribute any rounding remainder to the last word.
        if (allocated < wordPool)
            budgets[^1] += wordPool - allocated;

        return budgets;
    }

    /// <summary>
    /// Estimates the chronon overhead that post-allocation additions will
    /// consume for a chant unit.  Used to reserve budget so that the overhead
    /// fits within the user's proportional allocation rather than on top of it.
    /// </summary>
    private static ulong EstimateOverhead(
        int phraseCount,
        ChantLevelKind genre,
        RhythmApproach approach)
    {
        ulong overhead = 0;

        // ── Phrase rest gaps ──
        // One eighth-note rest after each phrase except the last.
        int phraseGapCount = Math.Max(0, phraseCount - 1);
        overhead += (ulong)phraseGapCount * ChrononTime.CHRONONS_PER_EIGHTH_NOTE;

        // Intra-phrase breath marks reserve NOTHING here: since his
        // 2026-08-13 ruling a breath fits INSIDE the note it shortens, so
        // it consumes no time of its own.

        // ── Mora vocis ──
        // Each phrase ending may extend the final note.  Estimate one
        // eighth-note per phrase, scaled by genre density.
        double moraScale = GenreMoraScale(genre);
        overhead += (ulong)(phraseCount * moraScale * ChrononTime.CHRONONS_PER_EIGHTH_NOTE);

        // ── Finalis sustain ──
        // Midpoint of quarter-to-half-note.
        {
            ulong avgFinalis =
                (ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_HALF_NOTE) / 2;
            overhead += avgFinalis;
        }

        return overhead;
    }

    /// <summary>
    /// Returns a genre-specific scaling factor for the average mora vocis
    /// overhead per phrase.  Genres with more internal cadences produce
    /// proportionally more overhead.
    /// </summary>
    private static double GenreMoraScale(ChantLevelKind genre) => genre switch
    {
        ChantLevelKind.Antiphon => 0.8,
        ChantLevelKind.PsalmTone => 1.5,
        ChantLevelKind.Hymn => 1.3,
        ChantLevelKind.Responsory => 1.2,
        ChantLevelKind.Gradual => 1.4,
        ChantLevelKind.Tract => 1.4,
        ChantLevelKind.Introit => 1.1,
        ChantLevelKind.Communion => 1.1,
        ChantLevelKind.Kyrie => 1.0,
        ChantLevelKind.GloriaInExcelsis => 1.2,
        ChantLevelKind.Credo => 1.3,
        ChantLevelKind.Sanctus => 1.0,
        ChantLevelKind.AgnusDei => 1.0,
        _ => 1.0
    };

    /// <summary>
    /// Returns the maximum factor by which a genre's bottom-up estimate can be
    /// stretched when the user's proportional budget exceeds content needs.
    ///
    /// <para>Inherently short forms (antiphons, psalm tones) have compact note
    /// sequences — stretching them beyond ~1.4× produces unnaturally long notes.
    /// Melismatic forms (graduals, tracts, alleluias) can absorb more stretch
    /// because their ornamental passages benefit from spacious delivery.
    /// Free composition has no ceiling constraint.</para>
    ///
    /// <para>This is <b>not</b> a hard cap on musical output — it is a soft
    /// heuristic that keeps the proportional budget allocator from assigning
    /// more chronons than the genre can musically sustain.  Excess budget is
    /// redistributed to sibling units that can use it.</para>
    /// </summary>
    public static double GenreExtensionFactor(ChantLevelKind genre) => genre switch
    {
        // Short formulaic forms: tight ceiling.
        ChantLevelKind.Antiphon => 1.4,
        ChantLevelKind.PsalmTone => 1.3,
        ChantLevelKind.GloriaPatri => 1.3,
        ChantLevelKind.BenedicamusDomino => 1.3,
        ChantLevelKind.Litany => 1.3,

        // Moderate forms: some stretch room.
        ChantLevelKind.Kyrie => 1.5,
        ChantLevelKind.Sanctus => 1.5,
        ChantLevelKind.AgnusDei => 1.5,
        ChantLevelKind.Introit => 1.6,
        ChantLevelKind.Communion => 1.6,
        ChantLevelKind.Responsory => 1.6,

        // Extended forms: generous stretch.
        ChantLevelKind.Hymn => 1.8,
        ChantLevelKind.GloriaInExcelsis => 1.8,
        ChantLevelKind.Credo => 1.8,
        ChantLevelKind.Offertory => 1.8,
        ChantLevelKind.Sequence => 1.8,

        // Melismatic forms: most stretch tolerance.
        ChantLevelKind.Gradual => 2.0,
        ChantLevelKind.Tract => 2.0,
        ChantLevelKind.Alleluia => 2.0,

        // Undefined chant: no constraint.
        ChantLevelKind.UndefinedChant => 10.0,

        _ => 1.5
    };

    // ─────────────────────────────────────────────────────────────────────
    // Morphology-aware overloads (phased landing)
    //
    // These accept a MelodicMorphologyProfile directly. They derive their
    // mora-vocis scale and ceiling factor from morphology dimensions rather than
    // from the legacy liturgical genre enum. The legacy ChantLevelKind-based
    // entry points above remain for transitional callers and route through
    // the bridge in MelodicMorphologyProfile.ToLegacyKind().
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Morphology-aware overload of <see cref="AllocateWordBudgets"/>.</summary>
    public static ulong[]? AllocateWordBudgets(
        IReadOnlyList<ChantMelodyGenerator.WordSchematic> words,
        ulong unitBudget,
        int phraseCount,
        MelodicMorphologyProfile profile,
        RhythmApproach approach)
        => AllocateWordBudgets(words, unitBudget, phraseCount,
                               profile.ToLegacyKind(), approach);

    /// <summary>
    /// Mora-vocis scale derived from the morphology profile's cadential goal
    /// and ornament load — heavier cadences and more ornament produce more
    /// mora-vocis overhead per phrase. This is the morphology-dimension analog of
    /// the legacy <c>GenreMoraScale</c>; values are intentionally close to
    /// the legacy figures to preserve current rhythmic feel.
    /// </summary>
    public static double MoraScaleFor(MelodicMorphologyProfile profile)
    {
        double cadenceWeight = profile.Cadence switch
        {
            CadentialGoal.Final => 1.2,
            CadentialGoal.Subfinal => 1.15,
            CadentialGoal.Mediant => 1.1,
            CadentialGoal.Tenor => 1.0,
            CadentialGoal.Participant => 1.0,
            _ => 1.0,
        };
        double ornamentWeight = profile.Ornament switch
        {
            OrnamentLoad.High => 1.25,
            OrnamentLoad.Moderate => 1.1,
            OrnamentLoad.Low => 1.0,
            _ => 1.0,
        };
        return cadenceWeight * ornamentWeight;
    }

    /// <summary>
    /// Morphology-dimension ceiling factor: how far the per-unit chronon budget
    /// may stretch beyond the bottom-up estimate. Density and boundary scale
    /// drive the result — short, compact units get tight ceilings; long,
    /// melismatic units get generous ones.
    /// </summary>
    public static double ExtensionFactorFor(MelodicMorphologyProfile profile)
    {
        // Density dimension: Sparse → syllabic-like, Dense → melismatic-like.
        double density = profile.Density switch
        {
            MelodicDensity.Sparse => 1.4,
            MelodicDensity.Moderate => 1.6,
            MelodicDensity.Dense => 2.0,
            _ => 1.5,
        };
        // Boundary scale: smaller scale ⇒ tighter ceiling.
        double scale = profile.Boundary switch
        {
            BoundaryScale.Cell => 0.85,
            BoundaryScale.Subphrase => 0.95,
            BoundaryScale.Phrase => 1.0,
            BoundaryScale.Cadence => 1.15,
            _ => 1.0,
        };
        return density * scale;
    }
}
