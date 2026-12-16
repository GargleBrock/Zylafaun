using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Pure expansion of a clean melodic skeleton into its sounded surface, given per-note
/// repercussion (strophic) counts. A degree carrying count <c>k</c> is sounded <c>k</c>
/// times in succession (the MULTIPLY time model — each sounding occupies its own note
/// slot, so a count-3 note takes ~3× the time). This is the single place that turns
/// <see cref="Models.ChantSchematic.RepercussionCounts"/> into real soundings, used by
/// both <see cref="Models.SchematicProcessor"/> (realization) and the pseudo-metric
/// estimator (budget) so the two can never drift.
///
/// <para>Counts are aligned to the LEADING indices of the degree array, exactly as
/// <see cref="Models.ChantSchematic.SemitoneAdjustments"/> are: any trailing notes beyond
/// <c>counts.Length</c> (e.g. closure-policy bridge notes) implicitly sound once. A count
/// below 1 is treated as 1 defensively (validity is enforced upstream).</para>
/// </summary>
public static class RepercussionExpansion
{
    /// <summary>True when at least one count exceeds 1 — i.e. expansion changes anything.
    /// When false, every caller should skip expansion and stay byte-identical.</summary>
    public static bool HasExpansion(ImmutableArray<int> counts)
    {
        if (counts.IsDefaultOrEmpty) return false;
        foreach (int c in counts)
            if (c > 1) return true;
        return false;
    }

    /// <summary>
    /// Builds the two index maps for an expansion over <paramref name="count"/> structural
    /// notes. <c>structuralIndexOf[e]</c> gives the original structural slot of expanded
    /// sounding <c>e</c>; <c>attackSubIndex[e]</c> is 0 for the first sounding of a note and
    /// 1, 2, … for its tail soundings. When no count exceeds 1 the maps are the identity
    /// (<c>structuralIndexOf == [0..count)</c>, all sub-indices 0).
    /// </summary>
    public static (int[] StructuralIndexOf, int[] AttackSubIndex) BuildIndexMaps(
        ImmutableArray<int> counts, int count)
    {
        var structural = new List<int>(count);
        var sub = new List<int>(count);
        for (int i = 0; i < count; i++)
        {
            int c = (!counts.IsDefaultOrEmpty && i < counts.Length) ? counts[i] : 1;
            if (c < 1) c = 1;
            for (int k = 0; k < c; k++)
            {
                structural.Add(i);
                sub.Add(k);
            }
        }
        return (structural.ToArray(), sub.ToArray());
    }

    /// <summary>Expands any per-note value array by repeating each structural value across
    /// its soundings (degrees, semitone adjustments — anything that is identical across a
    /// note's repercussion).</summary>
    public static int[] ExpandValues(IReadOnlyList<int> source, int[] structuralIndexOf, int fallback = 0)
    {
        var result = new int[structuralIndexOf.Length];
        for (int e = 0; e < result.Length; e++)
        {
            int s = structuralIndexOf[e];
            result[e] = s < source.Count ? source[s] : fallback;
        }
        return result;
    }

    /// <summary>
    /// Expands note flags: the FIRST sounding keeps the structural note's full flags (word
    /// start, accent, cadence identity); every TAIL sounding keeps only
    /// <see cref="ChantNoteFlags.StartOfNeume"/> — it is a fresh attack but owns neither the
    /// word/syllable start nor the cadence role. This is what makes
    /// <c>EnforceApexAgogic</c> shape <c>A-A-A</c> long–short (the cadence flag stays on the
    /// first slot, so the tails are the borrow donors) and keeps the strophicus melismatic
    /// (one syllable, repeated notes).
    /// </summary>
    public static ChantNoteFlags[] ExpandFlags(
        IReadOnlyList<ChantNoteFlags> source, int[] structuralIndexOf, int[] attackSubIndex)
    {
        var result = new ChantNoteFlags[structuralIndexOf.Length];
        for (int e = 0; e < result.Length; e++)
        {
            int s = structuralIndexOf[e];
            ChantNoteFlags f = s < source.Count ? source[s] : ChantNoteFlags.None;
            if (attackSubIndex[e] > 0)
                f &= ChantNoteFlags.StartOfNeume;
            result[e] = f;
        }
        return result;
    }

    /// <summary>
    /// Expands per-note accent weights with the strophic LIFT: the first sounding carries the
    /// structural note's accent; each tail sounding <c>k</c> is graded down by
    /// <paramref name="tailDamping"/>^k, but never below <paramref name="tailFloor"/> × the
    /// first accent — so a short cadential strophicus keeps its geometric lift while a long
    /// recitation run (count up to 6) does not fade away (the 6th tenor sounding stays
    /// audible). <paramref name="fallback"/> is used when the source has no accent for a slot
    /// (mirrors <see cref="Models.SchematicProcessor"/>'s 0.5 default).
    /// </summary>
    public static double[] ExpandAccents(
        IReadOnlyList<double> source, int[] structuralIndexOf, int[] attackSubIndex,
        double tailDamping, double tailFloor = 0.5, double fallback = 0.5)
    {
        var result = new double[structuralIndexOf.Length];
        for (int e = 0; e < result.Length; e++)
        {
            int s = structuralIndexOf[e];
            double a = source.Count > 0
                ? (s < source.Count ? source[s] : source[source.Count - 1])
                : fallback;
            int k = attackSubIndex[e];
            if (k > 0)
            {
                double factor = Math.Max(Math.Pow(tailDamping, k), Math.Clamp(tailFloor, 0.0, 1.0));
                a = Math.Clamp(a * factor, 0.0, 1.0);
            }
            result[e] = a;
        }
        return result;
    }

    /// <summary>
    /// D278 as amended (2026-09-03): ADDS <paramref name="extensionChronons"/> to the LAST
    /// sounding of every repercussion run whose count is at least
    /// <paramref name="minimumCount"/>, in place. His rule, corpus-checked: "a
    /// repercussion greater than two in number generally extends the length of the last
    /// repercussion", with his scaling — the increment is absolute, so quick soundings
    /// gain proportionally more than long ones (the extension follows the run's
    /// velocity), and the run's COUNT never reduces it. Applied by
    /// <see cref="Models.SchematicProcessor"/> after the rhythm allocator (so every
    /// approach — PseudoMetric, Solesmes, Semiological — takes it) and mirrored exactly by
    /// the word-budget estimator. An increment of 0 is a no-op; adding a whole number of
    /// eighths keeps the pseudo-metric eighth grid intact.
    /// </summary>
    public static void ApplyFinalSoundingExtension(
        ulong[] durations, int[] structuralIndexOf, int[] attackSubIndex,
        ulong extensionChronons, int minimumCount)
    {
        if (extensionChronons == 0)
            return;

        int n = Math.Min(durations.Length, structuralIndexOf.Length);
        for (int e = 0; e < n; e++)
        {
            bool lastOfRun = e == n - 1 || structuralIndexOf[e + 1] != structuralIndexOf[e];
            if (!lastOfRun)
                continue;
            int runCount = attackSubIndex[e] + 1;
            if (runCount < minimumCount)
                continue;
            durations[e] += extensionChronons;
        }
    }

    /// <summary>
    /// Marks, per expanded sounding, the ones <see cref="ApplyFinalSoundingExtension"/>
    /// lengthens: the last sounding of each run of at least <paramref name="minimumCount"/>,
    /// when the increment is not 0. Read by <see cref="CadenceApproachSlowing"/> (D434),
    /// which begins a cadence approach after such a sounding rather than undo its length.
    /// </summary>
    public static bool[] ExtendedSoundings(
        int[] structuralIndexOf, int[] attackSubIndex, ulong extensionChronons, int minimumCount)
    {
        var marks = new bool[structuralIndexOf.Length];
        if (extensionChronons == 0)
            return marks;
        int n = structuralIndexOf.Length;
        for (int e = 0; e < n; e++)
        {
            bool lastOfRun = e == n - 1 || structuralIndexOf[e + 1] != structuralIndexOf[e];
            marks[e] = lastOfRun && attackSubIndex[e] + 1 >= minimumCount;
        }
        return marks;
    }

    /// <summary>
    /// The number of runs <see cref="ApplyFinalSoundingExtension"/> would extend — used by
    /// the word-budget estimator to add the matching footprint per extended run.
    /// </summary>
    public static int CountExtendedRuns(ImmutableArray<int> counts, int minimumCount)
    {
        if (counts.IsDefaultOrEmpty) return 0;
        int extended = 0;
        foreach (int c in counts)
            if (c >= minimumCount) extended++;
        return extended;
    }

    /// <summary>
    /// The inverse of expansion: collapses runs of CONSECUTIVE identical degrees into one
    /// skeleton degree carrying the run length as a count. Turns a stochastic recitation's
    /// repeated reciting-tone soundings (the walker's "repercussion dial") into a clean,
    /// unison-free skeleton + counts — so the schematic, shape-memory and conformance see
    /// one tenor note "×N" rather than N repeats, while realization re-expands to the SAME
    /// N soundings (identical pitches and durations; only the strophic accent lift is added).
    /// Returns empty counts when nothing repeats, so the caller stays byte-identical.
    /// </summary>
    public static (ImmutableArray<int> Skeleton, ImmutableArray<int> Counts) Collapse(
        ImmutableArray<int> degrees)
    {
        if (degrees.IsDefaultOrEmpty) return (degrees, ImmutableArray<int>.Empty);

        var skeleton = ImmutableArray.CreateBuilder<int>();
        var counts = new List<int>();
        int i = 0;
        bool anyRun = false;
        while (i < degrees.Length)
        {
            int run = 1;
            while (i + run < degrees.Length && degrees[i + run] == degrees[i]) run++;
            skeleton.Add(degrees[i]);
            counts.Add(run);
            if (run > 1) anyRun = true;
            i += run;
        }

        return anyRun
            ? (skeleton.ToImmutable(), [.. counts])
            : (degrees, ImmutableArray<int>.Empty);
    }
}
