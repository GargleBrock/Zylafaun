using System.Collections.Immutable;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core;

/// <summary>
/// Corpus-derived modal incipit profile for a single mode.
/// Built from Krumhansl-Schmuckler-style pitch-class correlation
/// applied as a sliding window over Volpiano transcriptions.
/// 
/// Used both for corpus analysis (measuring where modal identification locks in)
/// and at generation time (guiding incipit note selection toward modal clarity).
/// </summary>
public sealed record ModalIncipitProfile(
    /// <summary>Church mode number (1–8).</summary>
    int Mode,

    /// <summary>
    /// Reference pitch-class profile for this mode.
    /// Key: scale degree relative to final (e.g., 0 = final, 4 = dominant).
    /// Value: normalized frequency weight (sums to ~1.0).
    /// This is the "ideal" distribution that identifies the mode — analogous to
    /// major/minor key profiles in Krumhansl-Schmuckler.
    /// </summary>
    ImmutableDictionary<int, double> ReferencePitchProfile,

    /// <summary>
    /// Correlation confidence at each window size.
    /// Index = window size (number of notes, 0-based so index 0 = 1 note).
    /// Value = mean Pearson r correlation with the correct mode profile across corpus entries.
    /// This curve shows how quickly modal identity stabilizes.
    /// </summary>
    ImmutableArray<double> ConfidenceCurve,

    /// <summary>
    /// Minimum number of notes required for the correct mode to win the correlation
    /// contest against all other modes with confidence exceeding <see cref="LockInThreshold"/>.
    /// This is the empirically measured incipit window size for this mode.
    /// </summary>
    int LockInWindowSize,

    /// <summary>
    /// The correlation threshold used to determine lock-in.
    /// Typically 0.8 (strong correlation).
    /// </summary>
    double LockInThreshold,

    /// <summary>
    /// Number of corpus entries analyzed to produce this profile.
    /// </summary>
    int CorpusEntryCount,

    /// <summary>
    /// Per-degree distribution within the lock-in window.
    /// Key: scale degree relative to final.
    /// Value: normalized frequency of that degree occurring within the first
    /// <see cref="LockInWindowSize"/> notes across all corpus entries.
    /// This is the generation-time guidance: what degrees appear in successful incipits.
    /// </summary>
    ImmutableDictionary<int, double> IncipitWindowDegreeDistribution);

/// <summary>
/// Result of scoring a partial incipit against reference profiles at generation time.
/// Returned by the analyzer to guide the next note selection.
/// </summary>
public readonly record struct IncipitConfidenceScore(
    /// <summary>
    /// Pearson correlation of the partial incipit's pitch-class distribution
    /// against the target mode's reference profile. Range -1.0 to 1.0.
    /// </summary>
    double Correlation,

    /// <summary>
    /// True if the target mode currently wins the correlation contest
    /// (highest r among all 8 modes for this partial incipit).
    /// </summary>
    bool TargetModeLeads,

    /// <summary>
    /// How many notes have been evaluated so far.
    /// </summary>
    int WindowSize,

    /// <summary>
    /// True if <see cref="Correlation"/> exceeds the lock-in threshold
    /// and <see cref="TargetModeLeads"/> is true.
    /// Once locked in, the incipit region can transition to normal scoring.
    /// </summary>
    bool IsLockedIn);
