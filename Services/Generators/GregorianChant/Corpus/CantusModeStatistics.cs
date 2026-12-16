namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed record CantusModeStatistics(
        int Mode,
        int MelodyCount,
        int FinalRelativeIndex,
        int AmbitusLowRelative,
        int AmbitusHighRelative,
        int DominantRelative,
        IReadOnlyDictionary<int, double> DegreeFrequency,
        int AmbitusMinAbsolute = -5,
        int AmbitusMaxAbsolute = 8,
        IReadOnlyDictionary<int, double>? IncipitDegreeFrequency = null,
        int IncipitLockInWindowSize = 5,
        IReadOnlyDictionary<int, double>? IncipitWindowDegreeDistribution = null,
        int BNoteCount = 0,
        int MarkedFlatCount = 0,
        int InferredFlatCount = 0)
    {
        /// <summary>
        /// Modal color (ISS-191, 2026-08-25): B notes at any octave across the
        /// mode's full melodies (<see cref="BNoteCount"/>), the transcriber-
        /// marked flats among them (<see cref="MarkedFlatCount"/>), and the
        /// D233-consumable inferred flats among the unmarked
        /// (<see cref="InferredFlatCount"/>). The remainder is UNDECIDED, not
        /// B♮. Measurement and reporting only — nothing generated reads these
        /// until a later ruling wires them.
        /// </summary>
        public double MarkedFlatShare => BNoteCount == 0 ? 0 : (double)MarkedFlatCount / BNoteCount;
        public double InferredFlatShare => BNoteCount == 0 ? 0 : (double)InferredFlatCount / BNoteCount;

        public bool IsAuthentic => Mode % 2 == 1;

        /// <summary>
        /// Frequency distribution of opening (first) notes in corpus melodies.
        /// Key: scale degree relative to final (0 = final, 4 = fifth, etc.)
        /// Value: proportion of melodies that open on this degree (0.0 to 1.0, sums to ~1.0)
        /// Contains ALL observed opening degrees, including outliers.
        /// </summary>
        public IReadOnlyDictionary<int, double> IncipitDegreeFrequency { get; init; } =
            IncipitDegreeFrequency ?? new Dictionary<int, double>();

        /// <summary>
        /// Corpus-measured minimum number of notes for confident modal identification.
        /// Derived from Krumhansl-Schmuckler-style sliding-window correlation analysis.
        /// Default is 5 (fallback if no corpus analysis has been run).
        /// </summary>
        public int IncipitLockInWindowSize { get; init; } = IncipitLockInWindowSize;

        /// <summary>
        /// Degree distribution within the lock-in window across corpus entries.
        /// Key: scale degree relative to final.
        /// Value: normalized frequency within the first <see cref="IncipitLockInWindowSize"/> notes.
        /// Used at generation time to bias incipit note selection toward modal clarity.
        /// </summary>
        public IReadOnlyDictionary<int, double> IncipitWindowDegreeDistribution { get; init; } =
            IncipitWindowDegreeDistribution ?? new Dictionary<int, double>();
    }

    public static class CantusModeStatisticsExtractor
    {
        public static IReadOnlyDictionary<int, CantusModeStatistics> Compute(CantusMelodyCorpus corpus)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));

            // Filter out ductus entries (psalm tone differentiae, cadence templates, etc.)
            // which are identified by having only single dashes between scale degrees
            var byMode = corpus.Melodies
                .Where(m => m.Mode is >= 1 and <= 8)
                .Where(m => m.IsFullMelody()) // Exclude ductus data
                .GroupBy(m => m.Mode)
                .ToDictionary(g => g.Key, g => ComputeForMode(g.Key, g));

            return byMode;
        }

        private static CantusModeStatistics ComputeForMode(int mode, IEnumerable<CantusMelodyEntry> melodies)
        {
            var perDegreeCounts = new Dictionary<int, long>();
            var incipitCounts = new Dictionary<int, int>(); // First note frequency

            int melodyCount = 0;

            // Use the theoretical modal final, not the empirical last pitch
            // Mode 1-2: D (index 3), Mode 3-4: E (index 4), Mode 5-6: F (index 5), Mode 7-8: G (index 6)
            int finalIndex = GetFinalPitchIndex(mode);

            var ambitusLows = new List<int>();
            var ambitusHighs = new List<int>();
            int bNotes = 0, markedFlats = 0, inferredFlats = 0;

            foreach (var m in melodies)
            {
                var pitches = CantusPitchExtractor.ExpandToPitchIndices(m.Raw);
                if (pitches.Count == 0) continue;

                melodyCount++;

                // Modal color (ISS-191): marked + D233-consumable inferred flats.
                var (b, marked, inferred) = FlatInference.FlatColorMeasurement.Measure(m);
                bNotes += b;
                markedFlats += marked;
                inferredFlats += inferred;

                int min = pitches.Min();
                int max = pitches.Max();

                ambitusLows.Add(min - finalIndex);
                ambitusHighs.Add(max - finalIndex);

                // Track first (opening) note for incipit statistics
                int firstPitchRel = pitches[0] - finalIndex;
                if (incipitCounts.TryGetValue(firstPitchRel, out var incipitCount))
                    incipitCounts[firstPitchRel] = incipitCount + 1;
                else
                    incipitCounts[firstPitchRel] = 1;

                foreach (var p in pitches)
                {
                    int rel = p - finalIndex;
                    if (perDegreeCounts.TryGetValue(rel, out var c))
                        perDegreeCounts[rel] = c + 1;
                    else
                        perDegreeCounts[rel] = 1;
                }
            }

            if (melodyCount == 0)
            {
                return new CantusModeStatistics(
                    Mode: mode,
                    MelodyCount: 0,
                    FinalRelativeIndex: 0,
                    AmbitusLowRelative: -5,
                    AmbitusHighRelative: 8,
                    DominantRelative: 5,
                    DegreeFrequency: new Dictionary<int, double>(),
                    IncipitDegreeFrequency: new Dictionary<int, double>());
            }


            int ambitusLow = Percentile(ambitusLows, 0.10);
            int ambitusHigh = Percentile(ambitusHighs, 0.90);

            // Also track absolute min/max found in corpus
            int ambitusMin = ambitusLows.Count > 0 ? ambitusLows.Min() : -5;
            int ambitusMax = ambitusHighs.Count > 0 ? ambitusHighs.Max() : 8;

            // Use theoretical modal dominant (reciting tone), not empirical most-frequent pitch
            int dominant = GetDominantDegree(mode);

            double total = perDegreeCounts.Values.Sum(v => (double)v);
            var freq = perDegreeCounts
                .OrderBy(k => k.Key)
                .ToDictionary(k => k.Key, k => k.Value / total);

            // Compute incipit frequency distribution (all observed opening degrees)
            double incipitTotal = incipitCounts.Values.Sum();
            var incipitFreq = incipitCounts
                .OrderByDescending(k => k.Value) // Most common first
                .ThenBy(k => k.Key)
                .ToDictionary(k => k.Key, k => k.Value / incipitTotal);

            return new CantusModeStatistics(
                Mode: mode,
                MelodyCount: melodyCount,
                FinalRelativeIndex: finalIndex,
                AmbitusLowRelative: ambitusLow,
                AmbitusHighRelative: ambitusHigh,
                DominantRelative: dominant,
                DegreeFrequency: freq,
                AmbitusMinAbsolute: ambitusMin,
                AmbitusMaxAbsolute: ambitusMax,
                IncipitDegreeFrequency: incipitFreq,
                BNoteCount: bNotes,
                MarkedFlatCount: markedFlats,
                InferredFlatCount: inferredFlats);
        }

        private static int Percentile(List<int> values, double percentile)
        {
            if (values.Count == 0) return 0;
            values.Sort();
            int idx = (int)Math.Round((values.Count - 1) * percentile);
            idx = Math.Clamp(idx, 0, values.Count - 1);
            return values[idx];
        }

        /// <summary>
        /// Returns the Volpiano pitch index for the modal final.
        /// Mode 1-2: D (index 3), Mode 3-4: E (index 4), Mode 5-6: F (index 5), Mode 7-8: G (index 6)
        /// </summary>
        private static int GetFinalPitchIndex(int mode)
        {
            return mode switch
            {
                1 or 2 => 3,  // D
                3 or 4 => 4,  // E
                5 or 6 => 5,  // F
                7 or 8 => 6,  // G
                _ => 3        // Default to D
            };
        }

        /// <summary>
        /// Returns the theoretical dominant (reciting tone) as a scale degree offset from the final.
        /// Based on traditional Gregorian modal theory.
        /// </summary>
        private static int GetDominantDegree(int mode)
        {
            return mode switch
            {
                1 => 4,  // Mode 1 (Dorian authentic): A, 5th above D
                2 => 2,  // Mode 2 (Dorian plagal): F, 3rd above D
                3 => 5,  // Mode 3 (Phrygian authentic): C (shifted from B), 6th above E
                4 => 3,  // Mode 4 (Phrygian plagal): A, 4th above E
                5 => 4,  // Mode 5 (Lydian authentic): C, 5th above F
                6 => 2,  // Mode 6 (Lydian plagal): A, 3rd above F
                7 => 4,  // Mode 7 (Mixolydian authentic): D, 5th above G
                8 => 3,  // Mode 8 (Mixolydian plagal): C, 4th above G
                _ => 4   // Default to 5th
            };
        }
    }
}
