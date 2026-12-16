using System;
using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// The program's ONE generator of metric accent patterns (ruling D217, 2026-08-22).
    /// Given a time signature — and, for an irregular meter, its grouping — it returns one
    /// accent level per 256th-note position across one measure, 0 (no accent) to 8 (the bar
    /// downbeat).
    ///
    /// <para>The pattern is COMPUTED, never tabulated. A measure is decomposed into its
    /// duple and triple levels: the downbeat takes level 8, each successively shorter
    /// division level takes the next level down, and a position keeps the strongest level
    /// that reaches it. Simple meters divide binarily, compound meters (numerator 6, 9 or
    /// 12) divide into beats of three, and an irregular meter is cut into the groups its
    /// grouping names, each group parsed as a small measure of its own and lowered two
    /// levels so a group head never rivals the bar downbeat.</para>
    ///
    /// <para>This code was the Meter Accent dialog's private Build Map machinery until
    /// 2026-08-22. It is the accent map the user sees in the Rhythm Studio's Accent Bars
    /// strip and has approved; D217 promotes it to the model so that the same map reaches
    /// <see cref="BeatMap"/>, the templates and everything else. The hand-written accent
    /// arrays it replaces contradicted it — 3/4 as strong-weak-medium, 12/8 failing to
    /// mirror 4/4 — which is why one generator now serves the whole program.</para>
    /// </summary>
    public static class MetricAccentMap
    {
        private const long CHRONONS_PER_WHOLE_NOTE = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const int MAX_SUBDIVISION_DENOMINATOR = 256;

        /// <summary>Duration of one unit of the given denominator, in chronons.</summary>
        private static ulong NDenomToDuration(int denominator) =>
            (ulong)(CHRONONS_PER_WHOLE_NOTE / Math.Max(1, denominator));

        /// <summary>The finest position the map distinguishes: a 256th note.</summary>
        private static ulong SmallestDefinedNDenomDuration() =>
            (ulong)(CHRONONS_PER_WHOLE_NOTE / MAX_SUBDIVISION_DENOMINATOR);

        /// <summary>
        /// Which of the three kinds a numerator makes. Compound needs a numerator divisible
        /// by 3 and greater than 3, so 3/4 is simple and 6/8 compound; an even numerator is
        /// simple; a prime numerator up to 13 is irregular; anything else falls to simple.
        /// </summary>
        public static MeterType Classify(int numerator)
        {
            if (numerator % 3 == 0 && numerator > 3) return MeterType.Compound;
            if (numerator % 2 == 0) return MeterType.Simple;
            if (IsIrregularPrimeNumerator(numerator)) return MeterType.Irregular;
            return MeterType.Simple;
        }

        /// <summary>
        /// The groupings an irregular numerator admits, in generation order; the first is
        /// the one <see cref="Build"/> uses when no grouping is supplied. 5 admits 2+3 and
        /// 3+2 only; the other irregular primes are cut into groups of 3 and 4.
        /// </summary>
        public static IReadOnlyList<int[]> Groupings(int numerator) =>
            GenerateIrregularGroupings(numerator);

        /// <summary>
        /// One accent level (0–8) per 256th-note position across one measure of the given
        /// signature. <paramref name="irregularGrouping"/> is used only for an irregular
        /// meter; passing null there takes the first grouping <see cref="Groupings"/>
        /// offers, so the call is always deterministic and never asks anything of a user.
        /// </summary>
        public static int[] Build(int numerator, int denominator, int[]? irregularGrouping = null)
        {
            numerator = Math.Max(1, numerator);
            denominator = Math.Max(1, denominator);

            ulong measureDuration = (ulong)numerator * NDenomToDuration(denominator);
            ulong accentDurationIncrement = SmallestDefinedNDenomDuration();
            int arraySize = (int)(measureDuration / accentDurationIncrement);
            if (arraySize <= 0) return Array.Empty<int>();

            switch (Classify(numerator))
            {
                case MeterType.Compound:
                    return ParseCompoundMeterInternal(numerator, denominator, arraySize, accentDurationIncrement);

                case MeterType.Irregular:
                {
                    var grouping = irregularGrouping;
                    if (grouping == null || grouping.Length == 0 || Sum(grouping) != numerator)
                    {
                        var available = GenerateIrregularGroupings(numerator);
                        if (available.Count == 0)
                            return ParseSimpleMeterInternal(numerator, denominator, arraySize, accentDurationIncrement);
                        grouping = available[0];
                    }
                    return ParseIrregularWithGrouping(
                        numerator, denominator, grouping, arraySize, accentDurationIncrement);
                }

                default:
                    return ParseSimpleMeterInternal(numerator, denominator, arraySize, accentDurationIncrement);
            }
        }

        /// <summary>
        /// The same map resampled to <paramref name="slots"/> evenly spaced positions across
        /// the measure and expressed as weights 0.0–1.0 (level ÷ 8) — the form
        /// <see cref="BeatMap"/> stores. <paramref name="slots"/> is normally
        /// numerator × counts-per-beat.
        /// </summary>
        public static double[] Weights(int numerator, int denominator, int slots, int[]? irregularGrouping = null)
        {
            slots = Math.Max(1, slots);
            int[] levels = Build(numerator, denominator, irregularGrouping);
            var weights = new double[slots];
            if (levels.Length == 0) return weights;

            for (int i = 0; i < slots; i++)
            {
                int index = (int)((long)i * levels.Length / slots);
                if (index >= levels.Length) index = levels.Length - 1;
                weights[i] = Math.Clamp(levels[index], 0, 8) / 8.0;
            }
            return weights;
        }

        /// <summary>The event count one bar must fall within for a displayed level to qualify.</summary>
        public const int MinEventsPerBarShown = 6;
        public const int MaxEventsPerBarShown = 12;

        /// <summary>
        /// Which accent level a rhythm surface should display down to, given one bar of a
        /// meter's accent map as 0–8 levels (his order 2026-08-22). Showing a level culls
        /// every beat below it, so the number of events left in a bar falls as the level
        /// rises. The rule: take the LOWEST level whose bar holds no fewer than
        /// <see cref="MinEventsPerBarShown"/> and no more than
        /// <see cref="MaxEventsPerBarShown"/> events — the busiest reading that still fits.
        ///
        /// <para>NOT RULED, and decided here: what to do when NO level lands inside the
        /// range, which happens where a map steps straight from too many events to too few.
        /// This takes the level whose count is nearest the range, and on a tie the LOWER
        /// level, keeping the busier reading. It is the one case the rule as stated does
        /// not settle.</para>
        /// </summary>
        public static int ChooseDisplayLevel(IReadOnlyList<int> barLevels)
        {
            if (barLevels == null || barLevels.Count == 0) return 0;

            int bestLevel = 1;
            int bestDistance = int.MaxValue;

            for (int level = 1; level <= 8; level++)
            {
                int count = 0;
                foreach (int value in barLevels)
                    if (value >= level) count++;

                // Counts only fall as the level rises, so the first level inside the range
                // is the lowest one inside it.
                if (count >= MinEventsPerBarShown && count <= MaxEventsPerBarShown)
                    return level;

                int distance = count < MinEventsPerBarShown
                    ? MinEventsPerBarShown - count
                    : count - MaxEventsPerBarShown;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestLevel = level;
                }
            }

            return bestLevel;
        }

        /// <summary>
        /// One bar of a signature's accent map as 0–8 levels at the given subdivision — the
        /// form <see cref="ChooseDisplayLevel"/> reads and the accent-bar strip fills from.
        /// </summary>
        public static int[] BarLevels(int numerator, int denominator, int countsPerBeat, int[]? irregularGrouping = null)
        {
            double[] weights = Weights(
                numerator, denominator,
                Math.Max(1, numerator) * Math.Max(1, countsPerBeat),
                irregularGrouping);

            var levels = new int[weights.Length];
            for (int i = 0; i < weights.Length; i++)
                levels[i] = Math.Clamp((int)Math.Round(weights[i] * 8.0), 0, 8);
            return levels;
        }

        private static int Sum(int[] values)
        {
            int total = 0;
            foreach (int v in values) total += v;
            return total;
        }

        private static bool IsIrregularPrimeNumerator(int numerator)
        {
            if (numerator <= 1 || numerator > 13)
                return false;
            if (numerator % 2 == 0 || numerator % 3 == 0)
                return false;

            // small range, simple primality test
            for (int i = 5; i * i <= numerator; i += 2)
            {
                if (numerator % i == 0)
                    return false;
            }
            return true;
        }

        private static int[] ParseSimpleMeterInternal(int numerator, int denominator, int arraySize, ulong accentDurationIncrement)
        {
            var div = new int[arraySize];
            for (int idx = 0; idx < arraySize; idx++)
                div[idx] = -1;

            ulong measureDuration = (ulong)numerator * NDenomToDuration(denominator);
            ulong segmentDuration = measureDuration;
            ulong numerDuration = segmentDuration / (ulong)numerator;
            
            div[0] = 8;

            // Calculate beat accent level
            int beatAccLevel;
            if (numerator != 3)
            {
                ulong dur = segmentDuration;
                int k = 1;
                while (dur != numerDuration)
                {
                    dur /= 2;
                    k++;
                }
                beatAccLevel = k;
            }
            else
            {
                beatAccLevel = 2; // startingAccentLevel + 1, where startingAccentLevel = 1
            }

            int startingAccentLevel = 1;
            ulong pO2Denominator = 1;
            ulong tripleBeatDuration = 0;

            for (int level = startingAccentLevel; level <= 8; level++)
            {
                ulong len;
                
                if (numerator == 3)
                {
                    if (level == startingAccentLevel)
                    {
                        len = segmentDuration;
                    }
                    else if (level == startingAccentLevel + 1)
                    {
                        tripleBeatDuration = segmentDuration / 3;
                        len = tripleBeatDuration;
                        if (pO2Denominator > 1)
                            pO2Denominator /= 2;
                    }
                    else
                    {
                        len = tripleBeatDuration / pO2Denominator;
                    }
                }
                else
                {
                    len = segmentDuration / pO2Denominator;
                }

                if (len < accentDurationIncrement)
                    break;

                int idxCount = (int)(segmentDuration / len);
                ulong levelIdxIncrementDuration = len;
                int levelIdxIncrement = (int)(levelIdxIncrementDuration / accentDurationIncrement);

                if (levelIdxIncrement <= 0)
                    break;

                int accentStrength = 9 - level;

                for (int i = 0; i < idxCount; i++)
                {
                    int idx = i * levelIdxIncrement;

                    if (idx >= arraySize)
                        break;

                    if (div[idx] >= 0)
                        continue;

                    div[idx] = Math.Max(0, accentStrength);
                }

                pO2Denominator *= 2;

                if (len <= accentDurationIncrement)
                    break;
            }

            for (int idx = 0; idx < arraySize; idx++)
            {
                if (div[idx] < 0)
                    div[idx] = 0;
            }

            return div;
        }
        private static int[] ParseCompoundMeterInternal(int numerator, int denominator, int arraySize, ulong accentDurationIncrement)
        {
            var div = new int[arraySize];
            for (int idx = 0; idx < arraySize; idx++)
                div[idx] = -1;

            ulong measureDuration = (ulong)numerator * NDenomToDuration(denominator);
            ulong segmentDuration = measureDuration;
            var levelDuration = new ulong[9];
            
            div[0] = 8;

            int levelsOfDuples = numerator;
            int levelsOfTriples;
            int levelDurationIdx = 0;
            int k = 0;

            levelDuration[levelDurationIdx++] = segmentDuration;

            while (levelsOfDuples % 2 == 0)
            {
                levelsOfDuples /= 2;
                levelDuration[levelDurationIdx] = levelDuration[levelDurationIdx - 1] / 2;
                levelDurationIdx++;
                k++;
            }

            levelsOfTriples = levelsOfDuples;
            while (levelsOfTriples % 3 == 0)
            {
                levelsOfTriples /= 3;
                levelDuration[levelDurationIdx] = levelDuration[levelDurationIdx - 1] / 3;
                levelDurationIdx++;
                k++;
            }

            for (int i = levelDurationIdx; i < 9; i++)
            {
                levelDuration[i] = levelDuration[i - 1] / 2;
            }

            int beatAccentLevel = k;
            int segmentStartingAccentLevel = 1;
            int levelsGreaterThanThisSegmentStartLevel = 0;
            
            for (int level = segmentStartingAccentLevel; level <= 8; level++)
            {
                int arrayIndex = level - (1 + levelsGreaterThanThisSegmentStartLevel);
                if (arrayIndex < 0 || arrayIndex >= levelDuration.Length)
                    break;
                    
                ulong len = levelDuration[arrayIndex];
                
                if (len < accentDurationIncrement)
                    break;

                int idxCountAtLevel = (int)(segmentDuration / len);
                ulong levelIdxIncrementDuration = len;
                int levelIdxIncrement = (int)(levelIdxIncrementDuration / accentDurationIncrement);

                if (levelIdxIncrement <= 0 || idxCountAtLevel > arraySize)
                    break;

                int accentStrength = 9 - level;

                for (int i = 0; i < idxCountAtLevel; i++)
                {
                    int idx = i * levelIdxIncrement;

                    if (idx >= arraySize)
                        break;

                    if (div[idx] >= 0)
                        continue;

                    div[idx] = Math.Max(0, accentStrength);
                }

                if (len <= accentDurationIncrement)
                    break;
            }

            for (int idx = 0; idx < arraySize; idx++)
            {
                if (div[idx] < 0)
                    div[idx] = 0;
            }

            return div;
        }
        private static List<int[]> GenerateIrregularGroupings(int numerator)
        {
            var result = new List<int[]>();
            var current = new List<int>();

            void Recurse(int remaining)
            {
                if (remaining == 0)
                {
                    result.Add(current.ToArray());
                    return;
                }

                if (numerator == 5)
                {
                    // Special case: 5/x parsed only as 2+3 or 3+2
                    foreach (var g in new[] { 2, 3 })
                    {
                        if (g > remaining) continue;
                        current.Add(g);
                        Recurse(remaining - g);
                        current.RemoveAt(current.Count - 1);
                    }
                }
                else
                {
                    // General irregular primes: only groups of 3 and 4; exclude 2 and 5
                    foreach (var g in new[] { 3, 4 })
                    {
                        if (g > remaining) continue;
                        current.Add(g);
                        Recurse(remaining - g);
                        current.RemoveAt(current.Count - 1);
                    }
                }
            }

            Recurse(numerator);
            return result;
        }
        private static int[] ParseIrregularWithGrouping(int numerator, int denominator, int[] grouping, int arraySize, ulong accentDurationIncrement)
        {
            var div = new int[arraySize];
            for (int i = 0; i < div.Length; i++) div[i] = -1;

            // bar downbeat
            div[0] = 8;

            ulong measureDuration = (ulong)numerator * NDenomToDuration(denominator);
            ulong beatDuration = NDenomToDuration(denominator);
            int subdivisionsPerBeat = (int)(beatDuration / accentDurationIncrement);

            int currentBeat = 0; // 0-based beat index within measure

            foreach (var g in grouping)
            {
                int groupStartBeat = currentBeat;
                int groupStartIndex = groupStartBeat * subdivisionsPerBeat; // 0-based index

                if (groupStartIndex == 0)
                {
                    // already level 8 at bar start
                }
                else
                {
                    if (div[groupStartIndex] < 7)
                        div[groupStartIndex] = 7;
                }

                int groupBeats = g;
                int groupDivisions = groupBeats * subdivisionsPerBeat;

                var local = ParseGroupAsMeasure(groupBeats, denominator, groupDivisions, accentDurationIncrement);

                for (int p = 0; p < groupDivisions && groupStartIndex + p < div.Length; p++)
                {
                    int globalIndex = groupStartIndex + p;

                    if (p == 0)
                        continue; // preserve 8/7 at group start

                    int localLevel = local[p];
                    int globalLevel = Math.Max(0, localLevel - 2); // offset so internals never reach 7/8

                    if (globalLevel > div[globalIndex])
                        div[globalIndex] = globalLevel;
                }

                currentBeat += g;
            }

            for (int i = 0; i < div.Length; i++)
            {
                if (div[i] < 0) div[i] = 0;
            }

            return div;
        }

        private static int[] ParseGroupAsMeasure(int groupBeats, int denominator, int groupDivisions, ulong accentDurationIncrement)
        {
            // Recursively parse the group as if it were a standalone measure
            // Groups of 2 or 4 beats: use simple meter (binary subdivision)
            // Groups of 3 beats: treat as compound meter if possible, otherwise simple
            
            if (groupBeats == 3)
            {
                // 3-beat group: treat as compound meter (one dotted beat)
                return ParseCompoundMeterInternal(groupBeats, denominator, groupDivisions, accentDurationIncrement);
            }
            else
            {
                // 2 or 4-beat groups: simple binary subdivision
                return ParseSimpleMeterInternal(groupBeats, denominator, groupDivisions, accentDurationIncrement);
            }
        }
    }
}
