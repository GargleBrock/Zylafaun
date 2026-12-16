using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Forward / reverse linear-scan primitives over same-mode corpus melodies for
/// syllable-driven centonization. Each scan picks a random corpus entry from
/// the mode-N pool, picks a random valid syllable-boundary entry index, then
/// walks the melody in the requested direction looking for the first slice
/// whose endpoints align to syllable-or-stronger Volpiano boundaries and whose
/// length lies in <c>[minLength, maxLength]</c>, with the known endpoint
/// (head for Forward, tail for Reverse) matching the requested degree within
/// <paramref name="joinTolerance"/> diatonic steps.
///
/// On exhaustion the scanner throws <see cref="CentonizationExhaustedException"/>
/// rather than returning null — per the trial design, exhaustion is a visible
/// flag that future stochastic-fallback work will catch.
/// </summary>
/// <remarks>
/// TRIAL: 2025-12-09 syllable-boundary-threshold
/// Slice endpoints are admissible only at positions whose leading dash count
/// is &gt;= <see cref="MinBoundaryDashCount"/> (currently 2 = syllable boundary).
/// If hit rate is too low across modes / phrase types we may loosen this to 1
/// (intra-neume) or, more radically, drop the boundary requirement entirely.
/// Failure signature: pervasive CentonizationExhaustedException across modes
/// even when modal pool is well-populated.
/// </remarks>
public sealed class CorpusSyllableScanner
{
    /// <summary>
    /// Minimum leading-dash count for an admissible slice boundary.
    /// 2 = syllable boundary; 3 = word boundary; 4 = phrase boundary.
    /// </summary>
    public const int MinBoundaryDashCount = 2;

    /// <summary>
    /// Hard ceiling on per-call attempts before declaring exhaustion. Each
    /// attempt consists of: pick a melody, pick an entry index, scan from
    /// there. Sized loosely against typical mode-N pool size.
    /// </summary>
    public const int DefaultMaxAttempts = 256;

    private readonly CantusMelodyCorpusIndex _corpusIndex;
    private readonly VolpianoIndexMapService _volpianoMap;

    public CorpusSyllableScanner(CantusMelodyCorpusIndex corpusIndex, VolpianoIndexMapService? volpianoMap = null)
    {
        _corpusIndex = corpusIndex ?? throw new ArgumentNullException(nameof(corpusIndex));
        _volpianoMap = volpianoMap ?? VolpianoIndexMapService.Instance;
    }

    /// <summary>
    /// Forward scan: head is known. Returns the first admissible slice whose
    /// head degree is within <paramref name="joinTolerance"/> of
    /// <paramref name="knownHeadDegree"/>.
    /// </summary>
    public SyllableSlice ScanForward(
        int mode,
        int knownHeadDegree,
        int minLength,
        int maxLength,
        int joinTolerance,
        Random rng,
        int maxAttempts = DefaultMaxAttempts)
    {
        return Scan(
            mode,
            SyllableSearchDirection.Forward,
            knownHeadDegree: knownHeadDegree,
            knownTailDegree: null,
            minLength: minLength,
            maxLength: maxLength,
            joinTolerance: joinTolerance,
            rng: rng,
            maxAttempts: maxAttempts);
    }

    /// <summary>
    /// Reverse scan: tail is known. Returns the first admissible slice whose
    /// tail degree is within <paramref name="joinTolerance"/> of
    /// <paramref name="knownTailDegree"/>. Tolerance is honored for internal
    /// joins; callers that need exact-match terminal landings should pass 0.
    /// </summary>
    public SyllableSlice ScanReverse(
        int mode,
        int knownTailDegree,
        int minLength,
        int maxLength,
        int joinTolerance,
        Random rng,
        int maxAttempts = DefaultMaxAttempts)
    {
        return Scan(
            mode,
            SyllableSearchDirection.Reverse,
            knownHeadDegree: null,
            knownTailDegree: knownTailDegree,
            minLength: minLength,
            maxLength: maxLength,
            joinTolerance: joinTolerance,
            rng: rng,
            maxAttempts: maxAttempts);
    }

    private SyllableSlice Scan(
        int mode,
        SyllableSearchDirection direction,
        int? knownHeadDegree,
        int? knownTailDegree,
        int minLength,
        int maxLength,
        int joinTolerance,
        Random rng,
        int maxAttempts)
    {
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        if (minLength < 1) throw new ArgumentOutOfRangeException(nameof(minLength));
        if (maxLength < minLength) throw new ArgumentOutOfRangeException(nameof(maxLength));
        if (joinTolerance < 0) throw new ArgumentOutOfRangeException(nameof(joinTolerance));

        var pool = _corpusIndex.Query(mode, targetLength: null, max: int.MaxValue).ToImmutableArray();
        if (pool.IsDefaultOrEmpty)
        {
            throw new CentonizationExhaustedException(
                mode, direction, knownHeadDegree, knownTailDegree, minLength, maxLength,
                attemptsTried: 0,
                extraContext: "Empty mode pool.");
        }

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            var melody = pool[rng.Next(pool.Length)];
            if (melody.RelativeSteps.IsDefaultOrEmpty) continue;

            var dashCounts = GetLeadingDashCounts(melody);
            if (dashCounts.IsDefaultOrEmpty) continue;

            // Per-melody random entry index, then linear scan.
            int entry = rng.Next(melody.RelativeSteps.Length);
            var slice = direction switch
            {
                SyllableSearchDirection.Forward => TryFindForwardFromEntry(
                    melody, dashCounts, entry, knownHeadDegree!.Value,
                    minLength, maxLength, joinTolerance),
                SyllableSearchDirection.Reverse => TryFindReverseFromEntry(
                    melody, dashCounts, entry, knownTailDegree!.Value,
                    minLength, maxLength, joinTolerance),
                _ => null
            };

            if (slice is not null) return slice;
        }

        throw new CentonizationExhaustedException(
            mode, direction, knownHeadDegree, knownTailDegree, minLength, maxLength,
            attemptsTried: maxAttempts);
    }

    private SyllableSlice? TryFindForwardFromEntry(
        CantusMelodyEntry melody,
        ImmutableArray<byte> dashCounts,
        int startIndex,
        int knownHeadDegree,
        int minLength,
        int maxLength,
        int joinTolerance)
    {
        int n = melody.RelativeSteps.Length;
        // Walk forward from startIndex, wrapping once to cover the whole melody.
        for (int step = 0; step < n; step++)
        {
            int s = (startIndex + step) % n;
            if (!IsAdmissibleBoundary(dashCounts, s)) continue;
            if (Math.Abs(melody.RelativeSteps[s] - knownHeadDegree) > joinTolerance) continue;

            // Find the earliest admissible end boundary within length range.
            int eMin = s + minLength;
            int eMax = Math.Min(s + maxLength, n);
            for (int e = eMin; e <= eMax; e++)
            {
                // End boundary at index e means: a slice [s, e) ends just before
                // a pitch at index e whose leading dash count is admissible
                // (i.e., the next pitch lives on a syllable boundary), OR e == n
                // (slice runs to the end of the melody, treated as admissible).
                bool endAdmissible = e == n || IsAdmissibleBoundary(dashCounts, e);
                if (!endAdmissible) continue;
                int len = e - s;
                if (len < minLength || len > maxLength) continue;

                return BuildSlice(melody, s, e);
            }
        }
        return null;
    }

    private SyllableSlice? TryFindReverseFromEntry(
        CantusMelodyEntry melody,
        ImmutableArray<byte> dashCounts,
        int startIndex,
        int knownTailDegree,
        int minLength,
        int maxLength,
        int joinTolerance)
    {
        int n = melody.RelativeSteps.Length;
        // Walk backward from startIndex, wrapping once.
        for (int step = 0; step < n; step++)
        {
            // Candidate tail position: the last pitch of the slice.
            int tailIdx = (startIndex - step + n) % n;
            if (Math.Abs(melody.RelativeSteps[tailIdx] - knownTailDegree) > joinTolerance) continue;

            // The exclusive end of [s, e) is tailIdx + 1; that end must be admissible.
            int e = tailIdx + 1;
            bool endAdmissible = e == n || IsAdmissibleBoundary(dashCounts, e);
            if (!endAdmissible) continue;

            // Find the latest admissible start boundary that gives a valid length.
            int sMin = Math.Max(0, e - maxLength);
            int sMax = e - minLength;
            for (int s = sMax; s >= sMin; s--)
            {
                if (!IsAdmissibleBoundary(dashCounts, s)) continue;
                return BuildSlice(melody, s, e);
            }
        }
        return null;
    }

    /// <summary>
    /// A position is an admissible slice boundary if its leading dash count
    /// indicates a syllable-or-stronger break, OR it is the very first pitch
    /// of the melody (which is treated as a phrase boundary by convention).
    /// </summary>
    private static bool IsAdmissibleBoundary(ImmutableArray<byte> dashCounts, int index)
    {
        if (index == 0) return true;
        if (index < 0 || index >= dashCounts.Length) return false;
        return dashCounts[index] >= MinBoundaryDashCount;
    }

    private SyllableSlice BuildSlice(CantusMelodyEntry melody, int startIdx, int endIdx)
    {
        int len = endIdx - startIdx;
        var degrees = ImmutableArray.CreateRange(melody.RelativeSteps.Skip(startIdx).Take(len));

        var dashCounts = GetLeadingDashCounts(melody);
        var sliceDashes = ImmutableArray.CreateRange(dashCounts.Skip(startIdx).Take(len));

        // Volpiano char-span covers [startSpan.CharStart, endSpan.CharEnd).
        var spans = _volpianoMap.GetPitchToCharSpanMap(ToAnnotated(melody));
        VolpianoPitchCharSpan charSpan = (startIdx < spans.Length && endIdx - 1 < spans.Length)
            ? new VolpianoPitchCharSpan(spans[startIdx].CharStart, spans[endIdx - 1].CharEnd, spans[startIdx].LeadingDashes)
            : new VolpianoPitchCharSpan(0, 0);

        return new SyllableSlice(
            SourceMelody: melody,
            CharSpan: charSpan,
            PitchStartIndex: startIdx,
            PitchEndIndex: endIdx,
            Degrees: degrees,
            LeadingDashCounts: sliceDashes);
    }

    /// <summary>
    /// Build the per-melody leading-dash-count array using the same convention
    /// as <c>CantusIndexCentoFragmentSource</c>: the dash run the melody parser's walk
    /// counted (<see cref="VolpianoPitchCharSpan.LeadingDashes"/>, D465 third amendment),
    /// saturated to byte. Cached by melody id via <see cref="VolpianoIndexMapService"/>.
    /// </summary>
    private ImmutableArray<byte> GetLeadingDashCounts(CantusMelodyEntry melody)
    {
        var spans = _volpianoMap.GetPitchToCharSpanMap(ToAnnotated(melody));
        if (spans.IsDefaultOrEmpty) return ImmutableArray<byte>.Empty;

        int n = Math.Min(spans.Length, melody.RelativeSteps.Length);
        var builder = ImmutableArray.CreateBuilder<byte>(n);
        for (int i = 0; i < n; i++)
        {
            int dashRun = spans[i].LeadingDashes;
            if (dashRun < 0) dashRun = 0;
            if (dashRun > 255) dashRun = 255;
            builder.Add((byte)dashRun);
        }
        return builder.MoveToImmutable();
    }

    private static CantusAnnotatedMelodyEntry ToAnnotated(CantusMelodyEntry melody)
        => new(
            MelodyId: melody.MelodyId,
            Mode: melody.Mode,
            Raw: melody.Raw ?? string.Empty,
            Pitches: melody.RelativeSteps,
            Segments: ImmutableArray<CantusFunctionalSegment>.Empty);
}
