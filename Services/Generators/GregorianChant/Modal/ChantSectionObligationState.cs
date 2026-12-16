namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Chant-section-scoped obligation state that persists across phrase boundaries within a
/// chant section (e.g., prima pars, secunda pars, or an entire antiphon).
///
/// <para>While <see cref="ObligationState"/> tracks phrase-local concerns (leap compensation,
/// centripetal convergence, ambitus decay), this class tracks obligations that span the
/// whole chant section:</para>
/// <list type="bullet">
///   <item><b>Visit flags</b> — Tenor, Mediant, and Finalis visits accumulate across phrases.
///     Interior phrases don't need to visit all three; the obligation is chant-section-wide.</item>
///   <item><b>Chant-section ambitus</b> — The full modal ambitus should be explored across the
///     chant section, not necessarily within a single phrase.</item>
///   <item><b>Chant-section progress</b> — Used to gate Finalis credit to terminal phrases
///     (the Finalis is primarily a piece-terminal obligation).</item>
///   <item><b>Pitch waypoints</b> — Optional melodic trajectory specification (maxima,
///     minima, recitation zones) that the scorer uses to bias candidate selection
///     toward the desired registral arc.</item>
/// </list>
///
/// <para>Usage pattern:</para>
/// <code>
///   var chantSection = new ChantSectionObligationState(contract, totalPhrases: 4);
///   for each phrase:
///       var phrase = new ObligationState(contract, wordCount, chantSection);
///       // ... generate words, score candidates ...
///       chantSection.CompletePhrase(phrase);
/// </code>
/// </summary>
public sealed class ChantSectionObligationState
{
    /// <summary>
    /// The modal contract governing this chant section.
    /// </summary>
    public ModalContract Contract { get; }

    /// <summary>
    /// Total number of phrases in the chant section.
    /// </summary>
    public int TotalPhrases { get; }

    /// <summary>
    /// Number of phrases completed so far.
    /// </summary>
    public int CompletedPhrases { get; private set; }

    /// <summary>
    /// Chant-section progress as a ratio in [0, 1]. Used to gate terminal obligations
    /// such as Finalis arrival.
    /// </summary>
    public double ChantSectionProgress => TotalPhrases > 1
        ? (double)CompletedPhrases / (TotalPhrases - 1)
        : 1.0;

    /// <summary>
    /// Whether the current phrase is the last phrase in the chant section.
    /// </summary>
    public bool IsTerminalPhrase => CompletedPhrases >= TotalPhrases - 1;

    // ──────────── Visit tracking (chant-section-scoped) ────────────

    /// <summary>
    /// Whether the Tenor has been visited in any phrase so far.
    /// </summary>
    public bool TenorVisited { get; private set; }

    /// <summary>
    /// Whether the Mediant has been visited in any phrase so far.
    /// </summary>
    public bool MediantVisited { get; private set; }

    /// <summary>
    /// Whether the Finalis has been visited in a non-initial context
    /// in any phrase so far.
    /// </summary>
    public bool FinalisVisited { get; private set; }

    // ──────────── Ambitus exploration (chant-section-scoped) ────────────

    /// <summary>
    /// Lowest degree observed across all phrases in the chant section.
    /// </summary>
    public int ObservedFloor { get; private set; } = int.MaxValue;

    /// <summary>
    /// Highest degree observed across all phrases in the chant section.
    /// </summary>
    public int ObservedCeiling { get; private set; } = int.MinValue;

    /// <summary>
    /// The chant-section-wide observed ambitus (ceiling - floor) in scale degrees.
    /// Returns 0 before any phrase has been completed.
    /// </summary>
    public int ObservedAmbitus => ObservedCeiling > ObservedFloor
        ? ObservedCeiling - ObservedFloor
        : 0;

    // ──────────── Pitch waypoints (melodic trajectory) ────────────

    /// <summary>
    /// Optional melodic trajectory specification. When present, the scorer biases
    /// candidate selection to approach maxima from below, depart downward, approach
    /// minima from above, depart upward, and sustain recitation zones near the Tenor.
    /// Null means no waypoint constraints.
    /// </summary>
    public WaypointSequence? Waypoints { get; }

    /// <summary>
    /// Creates a new chant-section obligation state.
    /// </summary>
    /// <param name="contract">The modal contract for the current mode.</param>
    /// <param name="totalPhrases">Total number of phrases in the chant section. Must be ≥ 1.</param>
    /// <param name="waypoints">
    /// Optional melodic trajectory specification. When provided, the scorer biases
    /// candidates toward the specified pitch waypoints.
    /// </param>
    public ChantSectionObligationState(ModalContract contract, int totalPhrases,
        WaypointSequence? waypoints = null)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (totalPhrases < 1)
            throw new ArgumentOutOfRangeException(nameof(totalPhrases),
                "A chant section must contain at least one phrase.");

        Contract = contract;
        TotalPhrases = totalPhrases;
        Waypoints = waypoints;
    }

    /// <summary>
    /// Merges the completed phrase's obligation data into the chant-section state and
    /// advances the phrase counter. Call this after all words in a phrase have
    /// been generated and accepted.
    /// </summary>
    /// <param name="phraseState">
    /// The phrase-level obligation state that has been fully advanced.
    /// </param>
    public void CompletePhrase(ObligationState phraseState)
    {
        ArgumentNullException.ThrowIfNull(phraseState);

        // Merge visit flags (union)
        if (phraseState.TenorVisited) TenorVisited = true;
        if (phraseState.MediantVisited) MediantVisited = true;
        if (phraseState.FinalisVisited) FinalisVisited = true;

        // Merge ambitus
        if (phraseState.ObservedFloor < ObservedFloor)
            ObservedFloor = phraseState.ObservedFloor;
        if (phraseState.ObservedCeiling > ObservedCeiling)
            ObservedCeiling = phraseState.ObservedCeiling;

        CompletedPhrases++;
    }

    /// <summary>
    /// Creates a snapshot copy of the current chant-section state. Useful for
    /// scoring multiple candidates without mutation.
    /// </summary>
    public ChantSectionObligationState Snapshot()
    {
        var copy = new ChantSectionObligationState(Contract, TotalPhrases, Waypoints)
        {
            CompletedPhrases = CompletedPhrases,
            TenorVisited = TenorVisited,
            MediantVisited = MediantVisited,
            FinalisVisited = FinalisVisited,
            ObservedFloor = ObservedFloor,
            ObservedCeiling = ObservedCeiling
        };
        return copy;
    }
}
