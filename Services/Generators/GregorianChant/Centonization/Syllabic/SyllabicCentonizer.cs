using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// What is known going into word assembly.
/// At least one of <see cref="HeadDegree"/> / <see cref="TailDegree"/> must be set;
/// if both are set, the centonizer bisects.
/// </summary>
/// <param name="Mode">Church mode 1..8.</param>
/// <param name="HeadDegree">Known head pitch degree, or null.</param>
/// <param name="TailDegree">Known tail pitch degree, or null.</param>
/// <param name="MinSyllableLength">Minimum pitch count per syllable slice.</param>
/// <param name="MaxSyllableLength">Maximum pitch count per syllable slice.</param>
/// <param name="JoinTolerance">±tolerance (in degree units) for join points between syllables. Internal joins use this; terminal landings should use 0.</param>
/// <param name="MaxSyllables">Hard cap on syllable count for this word. Used to bound the bisect convergence loop.</param>
public sealed record WordRequest(
    int Mode,
    int? HeadDegree,
    int? TailDegree,
    int MinSyllableLength,
    int MaxSyllableLength,
    int JoinTolerance,
    int MaxSyllables);

/// <summary>
/// Result of building a word: an ordered list of syllable slices.
/// </summary>
public sealed record WordResult(ImmutableArray<SyllableSlice> Syllables)
{
    public int TotalLength
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Syllables.Length; i++) n += Syllables[i].Length;
            return n;
        }
    }
}

/// <summary>
/// Orchestrates word assembly from one or more syllable slices using the
/// forward / reverse / bisect rule:
///
/// • Only head known   → forward scan, single syllable.
/// • Only tail known   → reverse scan, single syllable.
/// • Both ends known   → forward syllable from head + reverse syllable from
///                       tail; iterate (each iteration extends one side and
///                       updates the open end) until the open ends meet
///                       within <see cref="WordRequest.JoinTolerance"/>.
///
/// Per the trial design, exhaustion of the corpus search at any iteration
/// step propagates as <see cref="CentonizationExhaustedException"/>.
/// </summary>
/// <remarks>
/// TRIAL: 2025-12-09 syllable-join-tolerance
/// The bisect convergence test is "do the two open ends agree within
/// JoinTolerance diatonic steps." JoinTolerance is recommended at ±1 for
/// internal joins. If results show audible bumps at the meeting point we
/// may either tighten this to 0 (exact) or replace the meeting test with a
/// step-leap rule (≤ third).
///
/// TRIAL: 2025-12-09 word-length-emergence
/// Word length is not a parameter — it emerges from how many syllables it
/// takes for the bisect convergence to succeed, capped at
/// <see cref="WordRequest.MaxSyllables"/>. If the cap is hit before
/// convergence, we throw rather than truncating; this is intentional so
/// failures are visible.
/// </remarks>
public sealed class SyllabicCentonizer
{
    private readonly CorpusSyllableScanner _scanner;

    public SyllabicCentonizer(CorpusSyllableScanner scanner)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
    }

    public WordResult BuildWord(WordRequest request, Random rng)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        if (rng is null) throw new ArgumentNullException(nameof(rng));
        if (request.HeadDegree is null && request.TailDegree is null)
            throw new ArgumentException(
                "WordRequest must specify at least one of HeadDegree / TailDegree.",
                nameof(request));
        if (request.MaxSyllables < 1) throw new ArgumentOutOfRangeException(nameof(request));

        // Forward-only ── only head known.
        if (request.HeadDegree is int head && request.TailDegree is null)
        {
            var slice = _scanner.ScanForward(
                request.Mode,
                head,
                request.MinSyllableLength,
                request.MaxSyllableLength,
                request.JoinTolerance,
                rng);
            return new WordResult(ImmutableArray.Create(slice));
        }

        // Reverse-only ── only tail known.
        if (request.HeadDegree is null && request.TailDegree is int tailOnly)
        {
            var slice = _scanner.ScanReverse(
                request.Mode,
                tailOnly,
                request.MinSyllableLength,
                request.MaxSyllableLength,
                request.JoinTolerance,
                rng);
            return new WordResult(ImmutableArray.Create(slice));
        }

        // Bisect ── both ends known.
        return BisectAssemble(request, rng);
    }

    private WordResult BisectAssemble(WordRequest request, Random rng)
    {
        int curHead = request.HeadDegree!.Value;
        int curTail = request.TailDegree!.Value;
        int tol = request.JoinTolerance;

        // If head and tail already meet within tolerance, a single forward
        // syllable from head whose tail happens to land within tol of curTail
        // would be ideal — but in the bisect case we know both ends, so we
        // produce a forward + reverse pair that meet in the middle.
        var forwardChain = new List<SyllableSlice>();
        var reverseChain = new List<SyllableSlice>();

        // Alternating extension: extend the side with "more room" first; for
        // simplicity here we alternate strictly. Convergence test after each
        // pair is "does forward-chain tail meet reverse-chain head within tol".
        for (int iter = 0; iter < request.MaxSyllables; iter++)
        {
            // Forward extension from curHead.
            var f = _scanner.ScanForward(
                request.Mode,
                curHead,
                request.MinSyllableLength,
                request.MaxSyllableLength,
                tol,
                rng);
            forwardChain.Add(f);
            curHead = f.TailDegree;

            // Convergence check after forward extension.
            if (Math.Abs(curHead - curTail) <= tol)
                return Compose(forwardChain, reverseChain);

            if (forwardChain.Count + reverseChain.Count >= request.MaxSyllables) break;

            // Reverse extension from curTail.
            var r = _scanner.ScanReverse(
                request.Mode,
                curTail,
                request.MinSyllableLength,
                request.MaxSyllableLength,
                tol,
                rng);
            reverseChain.Add(r);
            curTail = r.HeadDegree;

            if (Math.Abs(curHead - curTail) <= tol)
                return Compose(forwardChain, reverseChain);

            if (forwardChain.Count + reverseChain.Count >= request.MaxSyllables) break;
        }

        throw new CentonizationExhaustedException(
            request.Mode,
            SyllableSearchDirection.Bisect,
            request.HeadDegree,
            request.TailDegree,
            request.MinSyllableLength,
            request.MaxSyllableLength,
            attemptsTried: forwardChain.Count + reverseChain.Count,
            extraContext: $"Bisect did not converge within {request.MaxSyllables} syllables (tol={tol}).");
    }

    private static WordResult Compose(List<SyllableSlice> forward, List<SyllableSlice> reverse)
    {
        var builder = ImmutableArray.CreateBuilder<SyllableSlice>(forward.Count + reverse.Count);
        for (int i = 0; i < forward.Count; i++) builder.Add(forward[i]);
        // Reverse chain was assembled outward from the tail; reading it back
        // from last-added to first-added gives the chronological order from
        // the meeting point to the tail.
        for (int i = reverse.Count - 1; i >= 0; i--) builder.Add(reverse[i]);
        return new WordResult(builder.ToImmutable());
    }
}
