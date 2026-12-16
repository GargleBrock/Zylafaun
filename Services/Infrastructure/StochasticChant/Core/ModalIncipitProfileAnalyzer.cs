using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core;

/// <summary>
/// Krumhansl-Schmuckler-style modal pitch-class profile analyzer adapted for
/// diatonic Gregorian modes. Builds reference profiles from the Volpiano corpus,
/// measures incipit lock-in windows via sliding-window correlation, and provides
/// generation-time guidance for incipit note selection.
/// 
/// Two usage paths:
///   1. Corpus analysis: <see cref="BuildProfiles"/> → <see cref="ModalIncipitProfile"/> per mode.
///   2. Generation-time: <see cref="ScorePartialIncipit"/> → <see cref="IncipitConfidenceScore"/>.
/// </summary>
public static class ModalIncipitProfileAnalyzer
{
    /// <summary>Default correlation threshold for lock-in detection.</summary>
    public const double DefaultLockInThreshold = 0.8;

    /// <summary>Maximum window size to evaluate (notes). Beyond this, mode should be clear.</summary>
    public const int MaxWindowSize = 30;

    /// <summary>
    /// Minimum margin by which the target mode's mean correlation must exceed
    /// every competing mode's mean correlation before lock-in is declared.
    /// Prevents lock-in when the target mode is only marginally ahead.
    /// </summary>
    public const double WinMarginThreshold = 0.05;

    // ════════════════════════════════════════════════════════════════════
    //  Corpus Analysis Path
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Builds modal incipit profiles for all modes present in the corpus.
    /// This is the main corpus analysis entry point.
    /// </summary>
    /// <param name="corpus">The Volpiano melody corpus.</param>
    /// <param name="lockInThreshold">Correlation threshold for lock-in (default 0.8).</param>
    /// <returns>Dictionary mapping mode number (1–8) to its incipit profile.</returns>
    public static ImmutableDictionary<int, ModalIncipitProfile> BuildProfiles(
        CantusMelodyCorpus corpus,
        double lockInThreshold = DefaultLockInThreshold)
    {
        if (corpus == null) throw new ArgumentNullException(nameof(corpus));

        // Extract pitch sequences per mode (full melodies only, no ductus templates)
        var melodyPitchesByMode = corpus.Melodies
            .Where(m => m.Mode is >= 1 and <= 8 && m.IsFullMelody())
            .GroupBy(m => m.Mode)
            .ToDictionary(
                g => g.Key,
                g => g.Select(m => ExtractRelativePitches(m)).Where(p => p.Count > 0).ToList());

        // Phase 1: Build reference profiles (aggregate pitch-class distributions per mode)
        var referenceProfiles = new Dictionary<int, ImmutableDictionary<int, double>>();
        foreach (var (mode, pitchSequences) in melodyPitchesByMode)
        {
            referenceProfiles[mode] = BuildReferenceProfile(pitchSequences);
        }

        // Phase 2: For each mode, compute sliding-window confidence curves
        var result = ImmutableDictionary.CreateBuilder<int, ModalIncipitProfile>();

        foreach (var (mode, pitchSequences) in melodyPitchesByMode)
        {
            var profile = AnalyzeMode(
                mode, pitchSequences, referenceProfiles, lockInThreshold);
            result[mode] = profile;
        }

        return result.ToImmutable();
    }

    /// <summary>
    /// Builds a single reference profile from a set of pitch sequences.
    /// This produces the "ideal" pitch-class histogram for a mode.
    /// </summary>
    private static ImmutableDictionary<int, double> BuildReferenceProfile(
        List<IReadOnlyList<int>> pitchSequences)
    {
        var counts = new Dictionary<int, long>();
        long total = 0;

        foreach (var seq in pitchSequences)
        {
            foreach (int degree in seq)
            {
                counts.TryGetValue(degree, out long c);
                counts[degree] = c + 1;
                total++;
            }
        }

        if (total == 0)
            return ImmutableDictionary<int, double>.Empty;

        return counts.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value / (double)total);
    }

    /// <summary>
    /// Analyzes a single mode: computes the confidence curve and lock-in point.
    /// </summary>
    private static ModalIncipitProfile AnalyzeMode(
        int mode,
        List<IReadOnlyList<int>> pitchSequences,
        Dictionary<int, ImmutableDictionary<int, double>> allReferenceProfiles,
        double lockInThreshold)
    {
        var confidenceCurve = ImmutableArray.CreateBuilder<double>(MaxWindowSize);
        int lockInWindow = MaxWindowSize; // default if never locks in

        // For each window size, compute mean correlation with correct mode
        for (int w = 1; w <= MaxWindowSize; w++)
        {
            // Accumulate per-mode mean correlations across all melodies at window w
            var sumByMode = new Dictionary<int, double>();
            foreach (int m in allReferenceProfiles.Keys)
                sumByMode[m] = 0;
            int validCount = 0;

            foreach (var seq in pitchSequences)
            {
                if (seq.Count < w) continue;

                // Build pitch-class distribution for first w notes
                var windowDist = BuildWindowDistribution(seq, 0, w);
                validCount++;

                // Correlate with every mode's reference profile
                foreach (var (m, profile) in allReferenceProfiles)
                {
                    sumByMode[m] += PearsonCorrelation(windowDist, profile);
                }
            }

            double targetMeanR = validCount > 0 ? sumByMode[mode] / validCount : 0;
            confidenceCurve.Add(targetMeanR);

            // Lock-in: target mode's mean r beats every competing mode's mean r
            // by at least WinMarginThreshold, with a minimal floor to avoid
            // triggering on noise at very small window sizes.
            if (lockInWindow == MaxWindowSize && validCount > 0 && targetMeanR >= 0.3)
            {
                bool targetWinsOnAggregate = true;
                foreach (var (otherMode, _) in allReferenceProfiles)
                {
                    if (otherMode == mode) continue;
                    double otherMeanR = sumByMode[otherMode] / validCount;
                    if (otherMeanR >= targetMeanR - WinMarginThreshold)
                    {
                        targetWinsOnAggregate = false;
                        break;
                    }
                }
                if (targetWinsOnAggregate)
                {
                    lockInWindow = w;
                }
            }
        }

        // Build the incipit window degree distribution (what degrees appear in the lock-in window)
        var incipitWindowDist = BuildIncipitWindowDegreeDistribution(pitchSequences, lockInWindow);

        return new ModalIncipitProfile(
            Mode: mode,
            ReferencePitchProfile: allReferenceProfiles[mode],
            ConfidenceCurve: confidenceCurve.ToImmutable(),
            LockInWindowSize: lockInWindow,
            LockInThreshold: lockInThreshold,
            CorpusEntryCount: pitchSequences.Count,
            IncipitWindowDegreeDistribution: incipitWindowDist);
    }

    /// <summary>
    /// Builds a normalized pitch-class distribution from a subsequence of degrees.
    /// </summary>
    private static Dictionary<int, double> BuildWindowDistribution(
        IReadOnlyList<int> degrees, int start, int count)
    {
        var dist = new Dictionary<int, double>();
        int end = Math.Min(start + count, degrees.Count);
        int n = end - start;
        if (n <= 0) return dist;

        for (int i = start; i < end; i++)
        {
            int d = degrees[i];
            dist.TryGetValue(d, out double v);
            dist[d] = v + 1;
        }

        // Normalize
        foreach (var key in dist.Keys.ToList())
            dist[key] /= n;

        return dist;
    }

    /// <summary>
    /// Builds the distribution of degrees within the lock-in window across all corpus entries.
    /// </summary>
    private static ImmutableDictionary<int, double> BuildIncipitWindowDegreeDistribution(
        List<IReadOnlyList<int>> pitchSequences, int windowSize)
    {
        var counts = new Dictionary<int, long>();
        long total = 0;

        foreach (var seq in pitchSequences)
        {
            int w = Math.Min(windowSize, seq.Count);
            for (int i = 0; i < w; i++)
            {
                int d = seq[i];
                counts.TryGetValue(d, out long c);
                counts[d] = c + 1;
                total++;
            }
        }

        if (total == 0)
            return ImmutableDictionary<int, double>.Empty;

        return counts.ToImmutableDictionary(
            kv => kv.Key,
            kv => kv.Value / (double)total);
    }

    // ════════════════════════════════════════════════════════════════════
    //  Generation-Time Path
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Scores a partial incipit during generation against the target mode's
    /// reference profile. Call this after each note is committed during the
    /// incipit window to assess whether the mode has been established.
    /// </summary>
    /// <param name="partialIncipit">Degrees committed so far (relative to final).</param>
    /// <param name="targetMode">The mode being generated.</param>
    /// <param name="profiles">Pre-built profiles from <see cref="BuildProfiles"/>.</param>
    /// <returns>Confidence score indicating modal clarity of the partial incipit.</returns>
    public static IncipitConfidenceScore ScorePartialIncipit(
        ReadOnlySpan<int> partialIncipit,
        int targetMode,
        IReadOnlyDictionary<int, ModalIncipitProfile> profiles)
    {
        if (partialIncipit.IsEmpty || !profiles.TryGetValue(targetMode, out var targetProfile))
        {
            return new IncipitConfidenceScore(
                Correlation: 0, TargetModeLeads: false,
                WindowSize: partialIncipit.Length, IsLockedIn: false);
        }

        // Build distribution from partial incipit
        var dist = new Dictionary<int, double>();
        for (int i = 0; i < partialIncipit.Length; i++)
        {
            int d = partialIncipit[i];
            dist.TryGetValue(d, out double v);
            dist[d] = v + 1;
        }
        foreach (var key in dist.Keys.ToList())
            dist[key] /= partialIncipit.Length;

        // Correlate with target mode
        double targetR = PearsonCorrelation(dist, targetProfile.ReferencePitchProfile);

        // Check if target mode leads
        bool leads = true;
        foreach (var (mode, profile) in profiles)
        {
            if (mode == targetMode) continue;
            double otherR = PearsonCorrelation(dist, profile.ReferencePitchProfile);
            if (otherR >= targetR)
            {
                leads = false;
                break;
            }
        }

        bool lockedIn = leads && targetR >= targetProfile.LockInThreshold;

        return new IncipitConfidenceScore(
            Correlation: targetR,
            TargetModeLeads: leads,
            WindowSize: partialIncipit.Length,
            IsLockedIn: lockedIn);
    }

    /// <summary>
    /// Evaluates how much adding a candidate degree would improve (or degrade)
    /// modal clarity of the incipit. Used by the scoring model to bias note
    /// selection toward degrees that strengthen modal identification.
    /// </summary>
    /// <param name="partialIncipit">Degrees committed so far (relative to final).</param>
    /// <param name="candidateDegree">Proposed next degree.</param>
    /// <param name="targetMode">The mode being generated.</param>
    /// <param name="profiles">Pre-built profiles from <see cref="BuildProfiles"/>.</param>
    /// <returns>
    /// Positive value if adding this degree improves modal clarity;
    /// negative if it degrades it. Magnitude indicates strength of effect.
    /// </returns>
    public static double EvaluateCandidateDegree(
        ReadOnlySpan<int> partialIncipit,
        int candidateDegree,
        int targetMode,
        IReadOnlyDictionary<int, ModalIncipitProfile> profiles)
    {
        if (!profiles.TryGetValue(targetMode, out var targetProfile))
            return 0;

        // Score current state
        var currentScore = ScorePartialIncipit(partialIncipit, targetMode, profiles);

        // Score with candidate appended
        var extended = new int[partialIncipit.Length + 1];
        partialIncipit.CopyTo(extended);
        extended[^1] = candidateDegree;

        var extendedScore = ScorePartialIncipit(extended, targetMode, profiles);

        // Return improvement in correlation
        return extendedScore.Correlation - currentScore.Correlation;
    }

    /// <summary>
    /// Builds a mapping of each mode to the top N modes it is most confused with,
    /// based on the similarity of their reference pitch-class profiles.
    /// </summary>
    /// <param name="profiles">Pre-computed modal profiles from corpus analysis.</param>
    /// <param name="maxCompetitors">Maximum number of competing modes to return per mode.</param>
    /// <returns>
    /// Dictionary mapping each mode to an array of mode numbers,
    /// ordered by descending confusion correlation.
    /// </returns>
    public static ImmutableDictionary<int, ImmutableArray<int>> BuildConfusionPriorityModes(
        IReadOnlyDictionary<int, ModalIncipitProfile> profiles,
        int maxCompetitors = 2)
    {
        if (profiles == null) throw new ArgumentNullException(nameof(profiles));
        if (maxCompetitors < 1) throw new ArgumentOutOfRangeException(nameof(maxCompetitors));

        var result = ImmutableDictionary.CreateBuilder<int, ImmutableArray<int>>();

        foreach (var (mode, profile) in profiles.OrderBy(x => x.Key))
        {
            var rivals = profiles
                .Where(x => x.Key != mode)
                .Select(x => new
                {
                    Mode = x.Key,
                    Correlation = PearsonCorrelation(profile.ReferencePitchProfile, x.Value.ReferencePitchProfile)
                })
                .OrderByDescending(x => x.Correlation)
                .ThenBy(x => x.Mode)
                .Take(maxCompetitors)
                .Select(x => x.Mode)
                .ToImmutableArray();

            result[mode] = rivals;
        }

        return result.ToImmutable();
    }

    // ════════════════════════════════════════════════════════════════════
    //  Correlation Engine
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Computes Pearson product-moment correlation between two sparse
    /// pitch-class distributions over their union of keys.
    /// </summary>
    internal static double PearsonCorrelation(
        IReadOnlyDictionary<int, double> observed,
        IReadOnlyDictionary<int, double> reference)
    {
        // Collect all degrees present in either distribution
        var allKeys = new HashSet<int>(observed.Keys);
        allKeys.UnionWith(reference.Keys);

        if (allKeys.Count < 2)
            return 0; // Can't compute correlation with fewer than 2 points

        int n = allKeys.Count;
        double sumX = 0, sumY = 0, sumXX = 0, sumYY = 0, sumXY = 0;

        foreach (int key in allKeys)
        {
            observed.TryGetValue(key, out double x);
            reference.TryGetValue(key, out double y);

            sumX += x;
            sumY += y;
            sumXX += x * x;
            sumYY += y * y;
            sumXY += x * y;
        }

        double numerator = n * sumXY - sumX * sumY;
        double denominator = Math.Sqrt((n * sumXX - sumX * sumX) * (n * sumYY - sumY * sumY));

        if (denominator < 1e-12)
            return 0;

        return numerator / denominator;
    }

    // ════════════════════════════════════════════════════════════════════
    //  Pitch Extraction Helper
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Extracts relative pitch degrees (relative to modal final) from a corpus entry.
    /// </summary>
    private static IReadOnlyList<int> ExtractRelativePitches(CantusMelodyEntry entry)
    {
        var absolute = CantusPitchExtractor.ExpandToPitchIndices(entry.Raw);
        if (absolute.Count == 0) return Array.Empty<int>();

        int finalPitch = GetFinalPitchIndex(entry.Mode);
        var relative = new int[absolute.Count];
        for (int i = 0; i < absolute.Count; i++)
            relative[i] = absolute[i] - finalPitch;

        return relative;
    }

    /// <summary>
    /// Returns the Volpiano pitch index for the modal final.
    /// </summary>
    private static int GetFinalPitchIndex(int mode) => mode switch
    {
        1 or 2 => 3,  // D
        3 or 4 => 4,  // E
        5 or 6 => 5,  // F
        7 or 8 => 6,  // G
        _ => 3
    };
}
