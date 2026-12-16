using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Pure elaboration of an authored functional cell's interior (the cell-elaboration
/// slider feature). Ornament figures are inserted BEFORE authored tones; the authored
/// tones themselves are never altered, so the cell's opening (the splice-join target)
/// and its final cadential landing survive verbatim.
///
/// <para>An elaboration is one figure decorating one authored tone (the ELABORATED
/// note <c>b</c>), inserted between it and its authored predecessor. The figure's
/// contract (user spec 2026-07-07):</para>
/// <list type="bullet">
///   <item>It BEGINS with an instance of the elaborated note itself — an ornament
///         tone never opens the ornamentation.</item>
///   <item>It TERMINATES one step above or below the elaborated note, and the
///         authored elaborated note follows, so arrival is always by step.</item>
///   <item>It never moves farther than Degree scale steps from the elaborated note,
///         and it may restate the elaborated note along the way.</item>
///   <item>Motion inside the figure is stepwise except for AT MOST ONE leap, and
///         that leap is never larger than a third. (Endpoint parity makes the
///         third-leap mandatory for odd-length figures and impossible for
///         even-length ones — the walk builder enforces both.)</item>
/// </list>
///
/// <para>D280 second amendment (2026-09-04): one word receives at most ONE figure,
/// at a site drawn from the corpus's measured figure-position distribution
/// (<see cref="DrawInsertionSite"/>), with a length drawn from the corpus's
/// measured figure-size distribution within [2, Extent]
/// (<see cref="DrawFigureLength"/>). Whether a word fires at all is the caller's
/// per-word decision (<c>ChantWordProjectionEngine.TryElaborateCell</c> solves it
/// from the target-share dial). Deterministic for a given <see cref="Random"/>
/// stream. Grammar acceptance is the caller's business (the engine gates the
/// assembled word and falls back to the plain cell).</para>
/// </summary>
public static class CellElaborator
{
    /// <summary>
    /// Inserts one ornament figure BEFORE the authored tone at
    /// <paramref name="siteIndex"/> (the elaborated note), returning the elaborated
    /// pitch sequence, repercussion counts kept parallel (inserted ornaments sound
    /// once), and the INSERTED mask paralleling the returned pitches — true on
    /// every ornament tone added, false on every authored tone (D282: an inserted
    /// ornament must never read as an authored tone).
    /// <paramref name="repercussions"/> may be default/empty (meaning "all 1s")
    /// and is then returned as-is.
    /// </summary>
    /// <param name="siteIndex">Index of the authored tone the figure decorates
    /// (the figure is inserted between it and its predecessor); [1, Length−1].</param>
    /// <param name="figureLength">Inserted-note count, ≥ 2 (2 is the smallest
    /// figure that can honor both endpoint rules).</param>
    /// <param name="lowerNeighborPreference">Probability that the figure TERMINATES
    /// one step BELOW the elaborated note (arriving on it from below — the
    /// lower-neighbor character); otherwise it terminates one step above. Corpus,
    /// cadential words: 56% lower / 44% upper. 0.5 = no preference (either side,
    /// chosen by the walk itself, no direction rng drawn).</param>
    public static (ImmutableArray<int> Pitches, ImmutableArray<int> Repercussions, ImmutableArray<bool> Inserted) ElaborateAtSite(
        ImmutableArray<int> pitches,
        ImmutableArray<int> repercussions,
        Random rng,
        int siteIndex,
        int figureLength,
        int degree,
        double lowerNeighborPreference = 0.5)
    {
        if (pitches.IsDefaultOrEmpty || pitches.Length < 2
            || siteIndex < 1 || siteIndex >= pitches.Length
            || figureLength < 2 || degree < 1)
            return (pitches, repercussions, ImmutableArray<bool>.Empty);

        bool hasReps = !repercussions.IsDefaultOrEmpty
                       && repercussions.Length == pitches.Length;

        var outPitches = ImmutableArray.CreateBuilder<int>(pitches.Length + figureLength);
        var outReps = hasReps
            ? ImmutableArray.CreateBuilder<int>(pitches.Length + figureLength)
            : null;
        var outInserted = ImmutableArray.CreateBuilder<bool>(pitches.Length + figureLength);

        for (int i = 0; i < pitches.Length; i++)
        {
            if (i == siteIndex)
            {
                int b = pitches[i]; // the elaborated note
                int goalSide = lowerNeighborPreference == 0.5
                    ? 0
                    : rng.NextDouble() < lowerNeighborPreference ? -1 : 1;

                foreach (int note in BuildFigure(b, figureLength, degree, rng, goalSide))
                {
                    outPitches.Add(note);
                    outReps?.Add(1);
                    outInserted.Add(true);
                }
            }

            outPitches.Add(pitches[i]);
            outReps?.Add(hasReps ? repercussions[i] : 1);
            outInserted.Add(false);
        }

        return (outPitches.ToImmutable(),
                outReps?.ToImmutable() ?? repercussions,
                outInserted.ToImmutable());
    }

    // Corpus figure-position distribution (CADENTIAL_FIGURE_PLACEMENT.md,
    // 2026-09-04; 606 figures): how many collapsed soundings sit between a
    // figure's END (the tone it decorates) and the word's final sounding.
    // Buckets 0, 1, 2, 3, 4-or-more.
    private static readonly double[] SiteDistanceWeights = [0.353, 0.152, 0.097, 0.073, 0.325];

    // Corpus figure-size distribution by inserted length (same report): the
    // dominant X-Y-X (2 inserted tones) 89.4%, the 4-sounding class 9.4%, the
    // depth-5-and-deeper tail 1.2% (spread over lengths 4..Extent).
    private const double LengthWeight2 = 0.894;
    private const double LengthWeight3 = 0.094;
    private const double LengthWeightDeep = 0.012;

    /// <summary>
    /// Draws the insertion site — the index of the authored tone the figure will
    /// decorate — from the corpus's figure-position distribution: the site's
    /// distance to the word final, in collapsed soundings, follows
    /// <see cref="SiteDistanceWeights"/>. When the drawn distance has no matching
    /// site (a short cell), the site nearest that distance is taken (ties toward
    /// the final); several sites at the drawn distance split it uniformly.
    /// Returns an index in [1, Length−1]; the cell's opening (the splice-join
    /// target) is never a site.
    /// </summary>
    internal static int DrawInsertionSite(ImmutableArray<int> pitches, Random rng)
    {
        // Collapsed index of each tone (adjacent equal pitches share a sounding).
        var collapsedIndex = new int[pitches.Length];
        int c = 0;
        for (int i = 1; i < pitches.Length; i++)
        {
            if (pitches[i] != pitches[i - 1]) c++;
            collapsedIndex[i] = c;
        }
        int finalCollapsed = collapsedIndex[^1];

        // Bucket draw: 0..3 exact, 4 = "4 or more".
        double r = rng.NextDouble();
        int target = SiteDistanceWeights.Length - 1;
        double cum = 0;
        for (int b = 0; b < SiteDistanceWeights.Length; b++)
        {
            cum += SiteDistanceWeights[b];
            if (r < cum) { target = b; break; }
        }

        // Candidate sites at the drawn distance; else nearest by distance,
        // ties toward the final.
        var candidates = new List<int>();
        int bestGap = int.MaxValue;
        for (int j = 1; j < pitches.Length; j++)
        {
            int dist = finalCollapsed - collapsedIndex[j];
            bool matches = target < 4 ? dist == target : dist >= 4;
            int gap = matches ? 0 : Math.Abs(dist - target);
            if (gap < bestGap)
            {
                bestGap = gap;
                candidates.Clear();
            }
            if (gap == bestGap)
                candidates.Add(j);
        }
        if (bestGap > 0)
        {
            // Nearest-distance fallback: among equally-near sites keep the ones
            // closer to the final (the corpus's mass sits there).
            int minDist = int.MaxValue;
            foreach (int j in candidates)
                minDist = Math.Min(minDist, finalCollapsed - collapsedIndex[j]);
            candidates.RemoveAll(j => finalCollapsed - collapsedIndex[j] != minDist);
        }

        return candidates.Count == 1 ? candidates[0] : candidates[rng.Next(candidates.Count)];
    }

    /// <summary>
    /// Draws the figure's inserted-note count from the corpus's figure-size
    /// distribution, truncated to [2, <paramref name="extent"/>] and renormalized:
    /// 2 tones 89.4%, 3 tones 9.4%, and the deep tail 1.2% split evenly over
    /// lengths 4..extent. Extent 2 always returns 2 (no rng drawn).
    /// </summary>
    internal static int DrawFigureLength(Random rng, int extent)
    {
        if (extent <= 2)
            return 2;

        int deepCount = Math.Max(0, extent - 3);
        Span<double> w = stackalloc double[extent - 1]; // lengths 2..extent
        w[0] = LengthWeight2;
        w[1] = LengthWeight3;
        for (int k = 0; k < deepCount; k++)
            w[2 + k] = LengthWeightDeep / deepCount;

        double total = 0;
        foreach (double x in w) total += x;
        double r = rng.NextDouble() * total;
        double cum = 0;
        for (int k = 0; k < w.Length; k++)
        {
            cum += w[k];
            if (r < cum) return 2 + k;
        }
        return 2;
    }

    // Candidate moves, steps before the leap so the deterministic candidate order
    // is stable if the set ever changes.
    private static readonly int[] MoveSet = [1, -1, 2, -2];

    /// <summary>
    /// Builds one figure of <paramref name="n"/> notes around the elaborated note
    /// <paramref name="b"/>: a bounded walk starting ON <paramref name="b"/> and
    /// ending one step on the <paramref name="goalSide"/> of it (-1 below / +1
    /// above, drawn by the caller from the lower-neighbor preference; 0 = either
    /// side, the pre-preference behavior), all notes
    /// within <paramref name="degree"/> steps of it, stepwise except the single
    /// licensed third-leap. Every move is chosen only from candidates that can
    /// still complete the figure (a feasibility check, so construction never
    /// dead-ends and the rng draw count per site is a fixed function of the
    /// drawn length).
    /// </summary>
    private static int[] BuildFigure(int b, int n, int degree, Random rng, int goalSide)
    {
        // Endpoint parity: the walk covers n-1 moves from offset 0 to offset ±1.
        // A step flips parity, the third-leap (±2) preserves it — so an even-length
        // figure is steps-only and an odd-length figure spends exactly one leap.
        // This also encodes "at most one leap, no larger than a third".
        int leapsLeft = (n % 2 == 1) ? 1 : 0;

        var figure = new int[n];
        figure[0] = b;
        int offset = 0;

        var candidates = new int[4];
        for (int k = 1; k < n; k++)
        {
            int movesAfter = n - 1 - k;
            int count = 0;
            foreach (int d in MoveSet)
            {
                bool isLeap = Math.Abs(d) == 2;
                if (isLeap && leapsLeft == 0) continue;
                int next = offset + d;
                if (Math.Abs(next) > degree) continue;
                if (!CanFinish(next, movesAfter, leapsLeft - (isLeap ? 1 : 0), goalSide))
                    continue;
                candidates[count++] = d;
            }

            // The feasibility filter keeps every reached state completable, so
            // count is always >= 1; the inward step is a defensive fallback only.
            int move = count > 0
                ? candidates[rng.Next(count)]
                : (offset >= 1 ? -1 : 1);
            if (Math.Abs(move) == 2) leapsLeft--;
            offset += move;
            figure[k] = b + offset;
        }

        return figure;
    }

    /// <summary>
    /// Whether a walk sitting at <paramref name="offset"/> (relative to the
    /// elaborated note) can still reach the goal offset in exactly
    /// <paramref name="moves"/> moves, spending exactly <paramref name="leapsLeft"/>
    /// remaining third-leaps. <paramref name="goalSide"/> +1 or -1 fixes the goal
    /// (the figure's drawn terminal side); 0 accepts either — the pre-preference
    /// behavior. Steps are ±1; the leap is ±2. From the start state (offset 0)
    /// either goal is always reachable for every legal length, so fixing the side
    /// never dead-ends the builder.
    /// </summary>
    private static bool CanFinish(int offset, int moves, int leapsLeft, int goalSide)
    {
        for (int goal = 1; goal >= -1; goal -= 2)
        {
            if (goalSide != 0 && goal != goalSide) continue;
            if (leapsLeft == 0)
            {
                int d = Math.Abs(goal - offset);
                if (moves >= d && (moves - d) % 2 == 0) return true;
            }
            else
            {
                for (int leap = 2; leap >= -2; leap -= 4)
                {
                    int d = Math.Abs(goal - offset - leap);
                    if (moves - 1 >= d && (moves - 1 - d) % 2 == 0) return true;
                }
            }
        }
        return false;
    }
}
