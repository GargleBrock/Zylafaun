using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core;

/// <summary>
/// Heuristic phrase segmenter for corpus melody analysis.
/// Segments a pitch-degree sequence into phrases using weighted signals:
/// cadential target landing, stepwise descent approach, post-landing leap (any direction),
/// Volpiano dash corroboration, note-count plausibility, contour arch completion,
/// and pitch repetition at cadential targets.
///
/// Each note position accumulates a boundary likelihood score from all applicable
/// signals. Positions exceeding a threshold become phrase boundaries.
/// When a phrase exceeds the maximum length without reaching threshold, the
/// highest-scoring position in a lookback window is forced as a break.
/// </summary>
public static class CorpusPhraseSegmenter
{
    /// <summary>
    /// Segments a melody's relative pitch degrees into phrases using heuristic analysis.
    /// </summary>
    /// <param name="relativePitches">Pitch degrees relative to the modal final (0 = final).</param>
    /// <param name="mode">Church mode (1–8).</param>
    /// <param name="config">Segmentation configuration. Null uses defaults.</param>
    /// <param name="rawVolpiano">Optional raw Volpiano string for dash corroboration.</param>
    /// <returns>Ordered array of phrase segments covering the entire pitch sequence.</returns>
    public static ImmutableArray<PhraseSegment> Segment(
        IReadOnlyList<int> relativePitches,
        int mode,
        SegmenterConfig? config = null,
        string? rawVolpiano = null)
        => Segment(relativePitches, mode, noteWeights: null, config: config, rawVolpiano: rawVolpiano);

    /// <summary>
    /// Rhythm-aware overload. <paramref name="noteWeights"/> supplies a per-note
    /// relative weight (e.g., normalized duration). When provided, longer notes
    /// at cadence-eligible degrees receive a proportional boost — modelling the
    /// "approach to note + landing duration" constraint that distinguishes
    /// internal vs. final cadences during chant generation.
    /// </summary>
    public static ImmutableArray<PhraseSegment> Segment(
        IReadOnlyList<int> relativePitches,
        int mode,
        IReadOnlyList<double>? noteWeights,
        SegmenterConfig? config = null,
        string? rawVolpiano = null)
    {
        if (relativePitches == null || relativePitches.Count == 0)
            return [];

        if (noteWeights != null && noteWeights.Count != relativePitches.Count)
            throw new ArgumentException(
                $"noteWeights length ({noteWeights.Count}) must match relativePitches length ({relativePitches.Count}).",
                nameof(noteWeights));

        config ??= SegmenterConfig.Default;

        var cadenceInfo = CadenceTargets.ForMode(mode);
        var dashPositions = rawVolpiano != null
            ? MapVolpianoDashPositions(rawVolpiano)
            : null;

        // Get cadence-eligible degrees from ModalContract (user-editable)
        var modalContract = Zylafaun.Services.Generators.GregorianChant.Modal.ModalContract.Get(mode);
        var eligibleDegrees = modalContract.CadenceEligibleDegrees;

        // Score every position as a potential phrase boundary
        var scores = new double[relativePitches.Count];
        ScoreAllPositions(relativePitches, cadenceInfo, dashPositions, config, scores, eligibleDegrees, noteWeights);

        // Walk through scores, collecting phrase boundaries
        return CollectPhrases(relativePitches, scores, config);
    }

    // ════════════════════════════════════════════════════════════════════
    //  Signal Scoring
    // ════════════════════════════════════════════════════════════════════

    private static void ScoreAllPositions(
        IReadOnlyList<int> pitches,
        CadenceTargets targets,
        IReadOnlySet<int>? dashPositions,
        SegmenterConfig config,
        double[] scores,
        ImmutableArray<int> eligibleDegrees,
        IReadOnlyList<double>? noteWeights)
    {
        int n = pitches.Count;
        int leapThreshold = config.LeapThreshold;

        for (int i = 0; i < n; i++)
        {
            double score = 0.0;
            int degree = pitches[i];

            // Restrict internal cadences to user-editable modal targets only
            double landingWeight = targets.GetLandingWeight(degree, config);
            if (landingWeight > 0 && eligibleDegrees.Contains(degree))
            {
                score += landingWeight;

                // ── Signal 2: Stepwise descent approach (multiplicative with landing) ──
                int descentSteps = CountStepwiseDescent(pitches, i);
                if (descentSteps > 0)
                {
                    score += descentSteps * config.StepwiseDescentMultiplier * landingWeight;
                }

                // ── Signal 7: Pitch repetition at cadential target ──
                if (i > 0 && pitches[i - 1] == degree)
                {
                    score += config.PitchRepetitionWeight;
                }

                // ── Signal 8: Rhythmic agogic emphasis at the landing ──
                // A long note (relative to its neighbours) on a cadence-eligible degree
                // is one of the strongest cadence cues in chant. Only applies when
                // per-note durations have been supplied.
                if (noteWeights != null)
                {
                    double agogic = ComputeAgogicEmphasis(noteWeights, i);
                    if (agogic > 0)
                    {
                        score += agogic * config.AgogicEmphasisWeight * landingWeight;
                    }
                }

                // --- Custom: If final is approached by a single step and followed by a leap >= threshold, increase cadence desire ---
                // Only for finals
                if (degree == 0 && i > 0 && i < n - 1)
                {
                    int approach = Math.Abs(pitches[i] - pitches[i - 1]);
                    int followLeap = Math.Abs(pitches[i + 1] - pitches[i]);
                    if (approach == 1 && followLeap >= leapThreshold)
                    {
                        // Increase score proportionally to leap size (e.g., 0.5 * leap size)
                        score += 0.5 * followLeap;
                    }
                }
            }

            // ── Signal 3: Post-landing leap (any direction) ──
            if (i < n - 1)
            {
                int nextInterval = Math.Abs(pitches[i + 1] - degree);
                if (nextInterval >= leapThreshold)
                {
                    score += config.PostLandingLeapWeight;
                }
            }

            // ── Signal 4: Volpiano dash corroboration ──
            if (dashPositions != null && dashPositions.Contains(i))
            {
                score += config.VolpianoDashWeight;
            }

            scores[i] = score;
        }

        // ── Signal 6: Contour arch completion ──
        // Second pass: overlay arch completion scores using running phrase state
        ApplyArchCompletionScores(pitches, scores, config);
    }

    /// <summary>
    /// Returns how much longer the note at <paramref name="i"/> is than the
    /// average of its immediate neighbours, expressed as a unitless ratio
    /// minus one (0 = same as neighbours, 1 = twice as long, etc.). Negative
    /// or zero values mean no agogic emphasis and contribute nothing.
    /// </summary>
    private static double ComputeAgogicEmphasis(IReadOnlyList<double> weights, int i)
    {
        double here = weights[i];
        if (here <= 0) return 0;

        double prev = i > 0 ? weights[i - 1] : here;
        double next = i + 1 < weights.Count ? weights[i + 1] : here;
        double neighbour = (prev + next) * 0.5;
        if (neighbour <= 0) return 0;

        double ratio = here / neighbour;
        return ratio > 1.0 ? ratio - 1.0 : 0.0;
    }

    /// <summary>
    /// Counts how many of the preceding notes form a continuous stepwise descent
    /// into the note at <paramref name="landingIndex"/>.
    /// A stepwise descent is a chain where each preceding note is exactly 1 degree higher.
    /// </summary>
    private static int CountStepwiseDescent(IReadOnlyList<int> pitches, int landingIndex)
    {
        int steps = 0;
        for (int j = landingIndex - 1; j >= 0; j--)
        {
            int interval = pitches[j] - pitches[j + 1];
            if (interval == 1) // preceding note is exactly one step higher
                steps++;
            else
                break;
        }
        return steps;
    }

    /// <summary>
    /// Overlays contour arch completion scores. Tracks the running apex within
    /// a sliding phrase window. When the melody has risen significantly and then
    /// descended back to near the opening pitch, the arch is considered complete.
    /// </summary>
    private static void ApplyArchCompletionScores(
        IReadOnlyList<int> pitches,
        double[] scores,
        SegmenterConfig config)
    {
        int n = pitches.Count;
        int phraseStart = 0;
        int apex = pitches[0];
        int leapThreshold = config.LeapThreshold;

        for (int i = 1; i < n; i++)
        {
            int degree = pitches[i];
            if (degree > apex) apex = degree;

            int rise = apex - pitches[phraseStart];
            int currentFromStart = degree - pitches[phraseStart];

            // Arch is complete when: we rose at least LeapThreshold degrees above the opening,
            // and we've returned to within 1 degree of the opening pitch.
            if (rise >= leapThreshold && Math.Abs(currentFromStart) <= 1)
            {
                scores[i] += config.ArchCompletionWeight;
            }

            // Reset arch tracking at positions with high scores
            // (they'll likely become boundaries)
            if (scores[i] >= config.BoundaryThreshold * 0.8)
            {
                phraseStart = i + 1;
                apex = (i + 1 < n) ? pitches[i + 1] : degree;
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════
    //  Phrase Collection
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Walks through the scored positions and collects phrase boundaries.
    /// Applies note-count plausibility: suppresses boundaries that would create
    /// phrases shorter than <see cref="SegmenterConfig.MinPhraseLength"/>,
    /// and forces a break when a phrase exceeds <see cref="SegmenterConfig.MaxPhraseLength"/>.
    /// </summary>
    private static ImmutableArray<PhraseSegment> CollectPhrases(
        IReadOnlyList<int> pitches,
        double[] scores,
        SegmenterConfig config)
    {
        var result = ImmutableArray.CreateBuilder<PhraseSegment>();
        int phraseStart = 0;
        int n = pitches.Count;

        for (int i = 0; i < n; i++)
        {
            int notesSinceStart = i - phraseStart + 1;

            // Gate: suppress boundaries that would create too-short phrases
            if (notesSinceStart < config.MinPhraseLength)
                continue;

            // Also check that the remaining notes after a break would form
            // a viable phrase (at least MinPhraseLength notes left)
            int remaining = n - i - 1;
            if (remaining > 0 && remaining < config.MinPhraseLength)
                continue;

            bool isLastNote = (i == n - 1);
            bool exceedsMax = notesSinceStart >= config.MaxPhraseLength;

            // Progressive threshold lowering as phrase length grows
            double effectiveThreshold = config.BoundaryThreshold;
            if (notesSinceStart > config.MaxPhraseLength * 0.7)
            {
                double overshootRatio = (notesSinceStart - config.MaxPhraseLength * 0.7)
                                        / (config.MaxPhraseLength * 0.3);
                effectiveThreshold *= Math.Max(0.3, 1.0 - overshootRatio * 0.7);
            }

            if (isLastNote)
            {
                // Final phrase — always close it
                result.Add(new PhraseSegment(
                    phraseStart, i, notesSinceStart, pitches[i], scores[i]));
            }
            else if (scores[i] >= effectiveThreshold)
            {
                // Boundary detected
                result.Add(new PhraseSegment(
                    phraseStart, i, notesSinceStart, pitches[i], scores[i]));
                phraseStart = i + 1;
            }
            else if (exceedsMax)
            {
                // Forced break: find best scoring position in lookback window
                int forcedBreak = FindBestBreakInWindow(
                    scores, phraseStart + config.MinPhraseLength - 1, i);
                int forcedLen = forcedBreak - phraseStart + 1;
                result.Add(new PhraseSegment(
                    phraseStart, forcedBreak, forcedLen, pitches[forcedBreak], scores[forcedBreak]));
                phraseStart = forcedBreak + 1;
                // Re-evaluate current position in the context of the new phrase
                // (it may now be too early to break again)
            }
        }

        return result.ToImmutable();
    }

    /// <summary>
    /// Finds the position with the highest boundary score in [start, end].
    /// Used for forced breaks when a phrase exceeds maximum length.
    /// </summary>
    private static int FindBestBreakInWindow(double[] scores, int start, int end)
    {
        int best = start;
        double bestScore = scores[start];

        for (int i = start + 1; i <= end; i++)
        {
            if (scores[i] > bestScore)
            {
                bestScore = scores[i];
                best = i;
            }
        }

        return best;
    }

    // ════════════════════════════════════════════════════════════════════
    //  Volpiano Dash Position Mapping
    // ════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Maps raw Volpiano string to a set of pitch indices where triple (word)
    /// or quadruple+ (phrase/chant-section) dash boundaries occur.
    /// Returns the pitch index of the note immediately BEFORE the boundary.
    /// </summary>
    private static HashSet<int> MapVolpianoDashPositions(string raw)
    {
        var positions = new HashSet<int>();
        int pitchIndex = -1; // index into the pitch array

        string s = raw.Trim();
        // Strip clef marker
        if (s.StartsWith("1--", StringComparison.Ordinal))
            s = s[3..];
        else if (s.StartsWith("1-", StringComparison.Ordinal))
            s = s[2..];

        int i = 0;
        while (i < s.Length)
        {
            char ch = s[i];

            if (ch == '-')
            {
                int dashStart = i;
                while (i < s.Length && s[i] == '-')
                    i++;
                int dashCount = i - dashStart;

                // Triple or more dashes = word/phrase boundary
                if (dashCount >= 3 && pitchIndex >= 0)
                {
                    positions.Add(pitchIndex);
                }
            }
            else if (IsPitchChar(ch))
            {
                pitchIndex++;
                i++;
            }
            else
            {
                i++;
            }
        }

        return positions;
    }

    private static bool IsPitchChar(char ch)
    {
        if (ch == '8' || ch == '9') return true;
        char c = char.ToLowerInvariant(ch);
        return (c >= 'a' && c <= 'h') || (c >= 'j' && c <= 's');
    }
}

// ════════════════════════════════════════════════════════════════════
//  Data Model
// ════════════════════════════════════════════════════════════════════

/// <summary>
/// A single phrase detected by the <see cref="CorpusPhraseSegmenter"/>.
/// </summary>
/// <param name="StartIndex">Index of the first note in the pitch array.</param>
/// <param name="EndIndex">Index of the last note in the pitch array (inclusive).</param>
/// <param name="NoteCount">Number of notes in this phrase.</param>
/// <param name="CadentialPitch">The relative degree the phrase lands on.</param>
/// <param name="BoundaryScore">Accumulated heuristic score at the boundary point.</param>
public readonly record struct PhraseSegment(
    int StartIndex,
    int EndIndex,
    int NoteCount,
    int CadentialPitch,
    double BoundaryScore);

/// <summary>
/// Configuration for the <see cref="CorpusPhraseSegmenter"/> heuristic weights.
/// All weights are tunable to allow experimentation.
/// </summary>
public sealed record SegmenterConfig
{
    /// <summary>Weight for landing on the modal final (degree 0).</summary>
    public double FinalLandingWeight { get; init; } = 1.0;

    /// <summary>Weight for landing on the modal tenor/dominant.</summary>
    public double TenorLandingWeight { get; init; } = 0.6;

    /// <summary>Weight for landing on a known interior cadence pitch.</summary>
    public double InteriorCadenceWeight { get; init; } = 0.4;

    /// <summary>Per-step multiplier for stepwise descent into a cadential landing.</summary>
    public double StepwiseDescentMultiplier { get; init; } = 0.3;

    /// <summary>Weight for a post-landing upward leap confirming a breath/reset.</summary>
    public double PostLandingLeapWeight { get; init; } = 0.8;

    /// <summary>Weight for Volpiano triple/quadruple dash corroboration.</summary>
    public double VolpianoDashWeight { get; init; } = 0.5;

    /// <summary>Weight for contour arch completion (rise-then-return to opening).</summary>
    public double ArchCompletionWeight { get; init; } = 0.4;

    /// <summary>Weight for consecutive repetition at a cadential target.</summary>
    public double PitchRepetitionWeight { get; init; } = 0.2;

    /// <summary>
    /// Per-unit weight for agogic (durational) emphasis at a cadence-eligible
    /// landing. Multiplied by both the agogic ratio (note-length / neighbours)
    /// and the landing weight. Only applied when per-note durations are supplied.
    /// </summary>
    public double AgogicEmphasisWeight { get; init; } = 0.6;

    /// <summary>
    /// Diatonic-step interval threshold for treating an interval as a leap
    /// (default 3 = diatonic third). Used by post-landing leap, the
    /// step-then-leap final cadence rule, and arch completion.
    /// </summary>
    public int LeapThreshold { get; init; } = 3;

    /// <summary>Score threshold for accepting a boundary. Progressively lowered as phrase length approaches max.</summary>
    public double BoundaryThreshold { get; init; } = 1.5;

    /// <summary>Minimum phrase length in notes. Boundaries creating shorter phrases are suppressed.</summary>
    public int MinPhraseLength { get; init; } = 4;

    /// <summary>Maximum phrase length in notes before a forced break is sought.</summary>
    public int MaxPhraseLength { get; init; } = 30;

    public static SegmenterConfig Default { get; } = new();
}

/// <summary>
/// Mode-specific cadence target pitches expressed as degrees relative to the modal final.
/// Provides landing weight lookups for the phrase segmenter.
/// </summary>
internal readonly struct CadenceTargets
{
    /// <summary>Relative degree of the tenor/dominant (e.g., 4 for mode 1 = A above D).</summary>
    public int TenorDegree { get; }

    /// <summary>Relative degrees of interior cadence targets (excluding tenor).</summary>
    public ImmutableArray<int> InteriorDegrees { get; }

    private CadenceTargets(int tenorDegree, ImmutableArray<int> interiorDegrees)
    {
        TenorDegree = tenorDegree;
        InteriorDegrees = interiorDegrees;
    }

    /// <summary>
    /// Returns the landing weight for a given relative degree, or 0 if it's not a cadential target.
    /// </summary>
    public double GetLandingWeight(int relativeDegree, SegmenterConfig config)
    {
        if (relativeDegree == 0)
            return config.FinalLandingWeight;
        if (relativeDegree == TenorDegree)
            return config.TenorLandingWeight;
        if (InteriorDegrees.Contains(relativeDegree))
            return config.InteriorCadenceWeight;
        return 0.0;
    }

    /// <summary>
    /// Builds cadence targets for the given church mode.
    /// All pitches are expressed as diatonic degrees relative to the modal final (0 = final).
    /// </summary>
    public static CadenceTargets ForMode(int mode)
    {
        // Tenor degrees relative to final
        // Mode 1: A above D = +4, Mode 2: F above D = +2, etc.
        int tenorDegree = mode switch
        {
            1 => 4,  // D→A
            2 => 2,  // D→F
            3 => 7,  // E→C' (octave range)
            4 => 3,  // E→A
            5 => 4,  // F→C'
            6 => 2,  // F→A
            7 => 4,  // G→D'
            8 => 3,  // G→C'
            _ => 4   // Default
        };

        // Interior cadence targets relative to final (excluding tenor)
        var interiorDegrees = mode switch
        {
            // Mode 1 (Dorian): mediant F=+2, finalis D=0
            1 => [2],
            // Mode 2 (Hypodorian): finalis D=0, C=-1
            2 => [-1],
            // Mode 3 (Phrygian): A=+3, G=+2
            3 => [3, 2],
            // Mode 4 (Hypophrygian): G=+2
            4 => [2],
            // Mode 5 (Lydian): A=+2
            5 => [2],
            // Mode 6 (Hypolydian): (finalis already covered as degree 0)
            6 => ImmutableArray<int>.Empty,
            // Mode 7 (Mixolydian): C=+3, B=+2
            7 => [3, 2],
            // Mode 8 (Hypomixolydian): F=-1
            8 => [-1],
            _ => [2]
        };

        return new CadenceTargets(tenorDegree, [.. interiorDegrees]);
    }
}
