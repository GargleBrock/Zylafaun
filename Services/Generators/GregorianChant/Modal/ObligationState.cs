using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Phrase-scoped mutable accumulator that tracks obligation fulfillment state as
/// fragments are accepted across a sequence of WordNodes within a single phrase.
///
/// <para>The orchestration layer creates one <see cref="ObligationState"/> per phrase,
/// initializes it from the <see cref="ModalContract"/> and optionally links it to a
/// <see cref="ChantSectionObligationState"/> for cross-phrase tracking. After each fragment
/// is accepted, <see cref="Advance"/> updates phrase-local state. The scorer reads both
/// phrase-local and chant-section-level data.</para>
///
/// <para><b>Two-tier model:</b> Phrase-level state tracks leap compensation, centripetal
/// convergence, ambitus decay, and inter-fragment continuity. Chant-section-level state
/// (via <see cref="ChantSectionState"/>) tracks visit obligations (Tenor/Mediant/Finalis)
/// and ambitus exploration across the full chant section.</para>
/// </summary>
public sealed class ObligationState
{
    /// <summary>
    /// The modal contract governing this traversal.
    /// </summary>
    public ModalContract Contract { get; }

    /// <summary>
    /// Optional reference to the chant-section-level obligation state. When present, the
    /// <see cref="ObligationScorer"/> uses this for visit tracking and chant-section progress
    /// instead of relying solely on phrase-local visit flags.
    /// </summary>
    public ChantSectionObligationState? ChantSectionState { get; }

    /// <summary>
    /// Total number of structural positions (WordNodes) in the phrase.
    /// Used to compute phrase progress ratio for ambitus decay.
    /// </summary>
    public int TotalPositions { get; }

    /// <summary>
    /// Number of positions that have been filled so far (0-based counter).
    /// </summary>
    public int FilledPositions { get; private set; }

    /// <summary>
    /// Phrase progress as a ratio in [0, 1]. Used for ambitus decay and
    /// centripetal bias calculations.
    /// </summary>
    public double PhraseProgress => TotalPositions > 1
        ? (double)FilledPositions / (TotalPositions - 1)
        : 1.0;

    /// <summary>
    /// The last degree emitted by the most recently accepted fragment.
    /// Null before any fragment has been accepted. Used for inter-fragment
    /// continuity checks (interval compensation, tritone prohibition).
    /// </summary>
    public int? LastEmittedDegree { get; private set; }

    /// <summary>
    /// The last interval (signed, in scale degrees) that ended the most recently
    /// accepted fragment. Null before any fragment with ≥2 notes has been accepted.
    /// Used for consecutive same-direction leap detection.
    /// </summary>
    public int? LastInterval { get; private set; }

    /// <summary>
    /// Lowest degree observed so far in the phrase.
    /// </summary>
    public int ObservedFloor { get; private set; } = int.MaxValue;

    /// <summary>
    /// Highest degree observed so far in the phrase.
    /// </summary>
    public int ObservedCeiling { get; private set; } = int.MinValue;

    /// <summary>
    /// The local ambitus (observed ceiling - observed floor) in scale degrees.
    /// Returns 0 before any fragment has been accepted.
    /// </summary>
    public int ObservedAmbitus => ObservedCeiling > ObservedFloor
        ? ObservedCeiling - ObservedFloor
        : 0;

    /// <summary>
    /// Whether the Tenor pitch has been visited by an accepted fragment.
    /// </summary>
    public bool TenorVisited { get; private set; }

    /// <summary>
    /// Whether the Mediant pitch has been visited by an accepted fragment.
    /// </summary>
    public bool MediantVisited { get; private set; }

    /// <summary>
    /// Whether the Finalis pitch (degree 0) has been visited by an accepted
    /// fragment after the initial position. For terminal detection only —
    /// an Intonation starting on the Finalis does not count as terminal arrival.
    /// </summary>
    public bool FinalisVisited { get; private set; }

    /// <summary>
    /// Creates a new obligation state for the given modal contract and phrase length.
    /// </summary>
    /// <param name="contract">The modal contract for the current mode.</param>
    /// <param name="totalPositions">
    /// Total number of WordNode positions in the phrase. Must be ≥ 1.
    /// </param>
    /// <param name="chantSectionState">
    /// Optional chant-section-level state for cross-phrase obligation tracking.
    /// When provided, the scorer uses chant-section-scoped visit flags and chant-section
    /// progress to gate terminal obligations like Finalis arrival.
    /// </param>
    public ObligationState(ModalContract contract, int totalPositions,
        ChantSectionObligationState? chantSectionState = null)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (totalPositions < 1)
            throw new ArgumentOutOfRangeException(nameof(totalPositions),
                "A phrase must contain at least one position.");

        Contract = contract;
        TotalPositions = totalPositions;
        ChantSectionState = chantSectionState;
    }

    /// <summary>
    /// Advances the state after a fragment has been accepted at the current position.
    /// Updates visit flags, observed ambitus, and inter-fragment continuity state.
    /// </summary>
    /// <param name="degrees">
    /// The accepted fragment's degree sequence (scale degrees relative to finalis).
    /// Must be non-empty.
    /// </param>
    public void Advance(ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty)
            throw new ArgumentException("Degrees must be non-empty.", nameof(degrees));

        // ── Inter-fragment junction ──
        // If we have a previous fragment's last degree, the interval from that
        // degree to this fragment's first degree is a junction interval.
        if (LastEmittedDegree is { } prevDegree)
        {
            int junctionInterval = degrees[0] - prevDegree;
            // Update LastInterval to the junction for consecutive-leap tracking
            LastInterval = junctionInterval;
        }

        // ── Intra-fragment intervals ──
        for (int i = 1; i < degrees.Length; i++)
        {
            int interval = degrees[i] - degrees[i - 1];
            LastInterval = interval;
        }

        // ── Degree visits ──
        foreach (int degree in degrees)
        {
            if (degree < ObservedFloor) ObservedFloor = degree;
            if (degree > ObservedCeiling) ObservedCeiling = degree;

            if (degree == Contract.TenorDegree)
                TenorVisited = true;
            if (degree == Contract.MediantDegree)
                MediantVisited = true;
            if (degree == 0 && FilledPositions > 0)
                FinalisVisited = true;
        }

        // ── Update tail state ──
        LastEmittedDegree = degrees[^1];
        FilledPositions++;
    }

    /// <summary>
    /// Creates a snapshot copy of the current state. Useful for scoring multiple
    /// candidates against the same base state without mutation.
    /// </summary>
    public ObligationState Snapshot()
    {
        var copy = new ObligationState(Contract, TotalPositions, ChantSectionState)
        {
            FilledPositions = FilledPositions,
            LastEmittedDegree = LastEmittedDegree,
            LastInterval = LastInterval,
            ObservedFloor = ObservedFloor,
            ObservedCeiling = ObservedCeiling,
            TenorVisited = TenorVisited,
            MediantVisited = MediantVisited,
            FinalisVisited = FinalisVisited
        };
        return copy;
    }
}
