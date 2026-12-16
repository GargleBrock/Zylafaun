using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D488 (2026-11-10, his words at a B4 in a mode-4 recitation on G4): "For ornamentation of a
/// reciting tone however, it should move no more than a whole step away from the recitation
/// tone." A recitation word (a Tenor or a Flexa word) RECITES on one pitch — the
/// <see cref="RecitedDegree"/>, the note it sounds most — and every note standing between two
/// soundings of that pitch is an ornament of it, which may lie at most a third from it (D488
/// first amendment; a step before it). Notes before the first sounding and after the last (the way into the
/// recitation and the way out of it, the flex's dip among them) are not ornaments and are not
/// held to it. The walker's own decoration (<see cref="TenorDecorationGrammar"/>) only ever
/// moves a step; the profile and the word store are held to this rule.
/// <para>D489: the recited pitch is the mode's reciting tone, or one of its participating
/// tones (<see cref="RecitesOffTheTones"/>); the profile and the word store are held to this
/// too, the walker is not.</para>
/// </summary>
public static class RecitationOrnament
{
    /// <summary>The pitch a recitation word recites on: the degree it sounds most; where two
    /// are sounded equally often, the one nearer <paramref name="tenorDegree"/> (the mode's
    /// reciting tone), then the one sounded first. Null for a word with no notes.</summary>
    public static int? RecitedDegree(IReadOnlyList<int> degrees, int tenorDegree)
    {
        if (degrees.Count == 0) return null;
        var counts = new Dictionary<int, int>();
        var order = new List<int>();
        foreach (int d in degrees)
        {
            if (!counts.TryAdd(d, 1)) counts[d]++;
            else order.Add(d);
        }
        int best = order[0];
        foreach (int d in order)
        {
            int c = counts[d], b = counts[best];
            if (c > b || (c == b && Math.Abs(d - tenorDegree) < Math.Abs(best - tenorDegree)))
                best = d;
        }
        return best;
    }

    /// <summary>D489 (2026-11-10, his answer to "should a recitation word always recite on the
    /// mode's reciting tone?": "unless it has a participating tone, in which case recitations on
    /// the participating tone are allowed"): true when the word recites on a pitch that is
    /// neither the mode's reciting tone (<paramref name="tenorDegree"/>) nor one of the
    /// participating tones the mode declares (<paramref name="participatingTones"/>; none at
    /// start). Degrees from the final, compared as they stand (the reciting tone an octave
    /// down is not the reciting tone). A word with no notes does not break it.</summary>
    public static bool RecitesOffTheTones(
        IReadOnlyList<int> degrees, int tenorDegree, IReadOnlySet<int>? participatingTones)
        => RecitedDegree(degrees, tenorDegree) is int recited
            && recited != tenorDegree
            && participatingTones?.Contains(recited) != true;

    /// <summary>D488 first amendment (2026-11-15, his words: "ornaments stay within the third,
    /// with a preference for steps that matches the corpus"): the farthest an ornament may lie
    /// from the recited pitch, in steps (a third). It was one (a step).</summary>
    public const int MaxOrnamentSteps = 2;

    /// <summary>True when a note between two soundings of the recited pitch lies more than
    /// <see cref="MaxOrnamentSteps"/> from it — the ornament moves further than a third.</summary>
    public static bool Breaks(IReadOnlyList<int> degrees, int tenorDegree)
    {
        if (RecitedDegree(degrees, tenorDegree) is not int recited) return false;
        int first = -1, last = -1;
        for (int i = 0; i < degrees.Count; i++)
            if (degrees[i] == recited)
            {
                if (first < 0) first = i;
                last = i;
            }
        for (int i = first + 1; i < last; i++)
            if (Math.Abs(degrees[i] - recited) > MaxOrnamentSteps) return true;
        return false;
    }

    /// <summary>The distance in steps from the recited pitch of every ornament note (each note
    /// between two soundings of it that is not itself the recited pitch); empty when there is
    /// no recited pitch or no ornament.</summary>
    public static List<int> OrnamentDistances(IReadOnlyList<int> degrees, int tenorDegree)
    {
        var result = new List<int>();
        if (RecitedDegree(degrees, tenorDegree) is not int recited) return result;
        int first = -1, last = -1;
        for (int i = 0; i < degrees.Count; i++)
            if (degrees[i] == recited)
            {
                if (first < 0) first = i;
                last = i;
            }
        for (int i = first + 1; i < last; i++)
            if (degrees[i] != recited) result.Add(Math.Abs(degrees[i] - recited));
        return result;
    }
}
