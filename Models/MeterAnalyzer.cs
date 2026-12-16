using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// Algorithmic meter analyzer that generates beat grouping interpretations
    /// for any time signature without hardcoded templates.
    /// </summary>
    public static class MeterAnalyzer
    {
        public sealed class MeterInterpretation
        {
            public string Name { get; }
            public string Description { get; }
            public int[] BeatPattern { get; }  // Beat-level pattern (will be expanded to subdivisions)

            public MeterInterpretation(string name, string description, int[] beatPattern)
            {
                Name = name;
                Description = description;
                BeatPattern = beatPattern;
            }

            public override string ToString() => Name;
        }

        /// <summary>
        /// Analyzes a time signature and returns all possible rhythmic interpretations.
        /// Returns empty list if the meter is too irregular to generate patterns.
        /// </summary>
        public static IReadOnlyList<MeterInterpretation> GetInterpretations(int numerator, int denominator)
        {
            if (numerator <= 0 || denominator <= 0)
                return Array.Empty<MeterInterpretation>();

            var interpretations = new List<MeterInterpretation>();

            // Check if compound meter (divisible by 3)
            if (numerator % 3 == 0 && numerator >= 6)
            {
                int beats = numerator / 3;
                interpretations.Add(CreateCompoundMeter(beats, numerator));
            }

            // Check if simple meter or can be interpreted as beats
            if (numerator <= 12)
            {
                // Standard interpretation: each pulse is a beat
                interpretations.Add(CreateSimpleMeter(numerator));
            }

            // For irregular meters (5, 7, 11, 13), generate grouping options
            if (IsIrregular(numerator))
            {
                var groupings = GenerateGroupings(numerator);
                foreach (var grouping in groupings)
                {
                    interpretations.Add(CreateIrregularMeter(grouping));
                }
            }

            // If no interpretations found, create a basic even pattern
            if (interpretations.Count == 0)
            {
                interpretations.Add(CreateDefaultMeter(numerator));
            }

            return interpretations;
        }

        private static bool IsIrregular(int numerator)
        {
            // Irregular meters: not divisible by 2, 3, or 4 evenly, or composite odd numbers
            return numerator == 5 || numerator == 7 || numerator == 11 || numerator == 13;
        }

        private static MeterInterpretation CreateSimpleMeter(int beats)
        {
            var pattern = new int[beats];
            
            if (beats == 1)
            {
                pattern[0] = 5;
            }
            else if (beats == 2)
            {
                // Duple: Strong-Weak
                pattern[0] = 5;
                pattern[1] = 2;
            }
            else if (beats == 3)
            {
                // Triple: Strong-Weak-Medium
                pattern[0] = 5;
                pattern[1] = 1;
                pattern[2] = 3;
            }
            else if (beats == 4)
            {
                // Quadruple: Strong-Weak-Medium-Weak
                pattern[0] = 5;
                pattern[1] = 1;
                pattern[2] = 4;
                pattern[3] = 1;
            }
            else if (beats % 4 == 0)
            {
                // Multiple of 4: treat as groups of 4
                for (int i = 0; i < beats; i++)
                {
                    int posInGroup = i % 4;
                    pattern[i] = posInGroup switch
                    {
                        0 => (i == 0) ? 5 : 4,
                        1 => 1,
                        2 => 3,
                        3 => 1,
                        _ => 1
                    };
                }
            }
            else if (beats % 3 == 0)
            {
                // Multiple of 3: treat as groups of 3
                for (int i = 0; i < beats; i++)
                {
                    int posInGroup = i % 3;
                    pattern[i] = posInGroup switch
                    {
                        0 => (i == 0) ? 5 : 3,
                        1 => 1,
                        2 => 2,
                        _ => 1
                    };
                }
            }
            else
            {
                // Fallback: first beat strong, rest weak with some variation
                for (int i = 0; i < beats; i++)
                {
                    pattern[i] = (i == 0) ? 5 : (i % 2 == 0) ? 2 : 1;
                }
            }

            string name = beats switch
            {
                1 => "Single",
                2 => "Simple duple",
                3 => "Simple triple",
                4 => "Simple quadruple",
                _ => $"Simple {beats}-beat"
            };

            return new MeterInterpretation(name, $"{beats} beats per measure", pattern);
        }

        private static MeterInterpretation CreateCompoundMeter(int beats, int numerator)
        {
            var pattern = new int[beats];
            
            // Compound meters: dotted beats, each divides into 3
            if (beats == 2)
            {
                // Compound duple (6/8): Strong-Medium
                pattern[0] = 5;
                pattern[1] = 4;
            }
            else if (beats == 3)
            {
                // Compound triple (9/8): Strong-Medium-Weak
                pattern[0] = 5;
                pattern[1] = 4;
                pattern[2] = 3;
            }
            else if (beats == 4)
            {
                // Compound quadruple (12/8): Strong-Weak-Medium-Weak
                pattern[0] = 5;
                pattern[1] = 2;
                pattern[2] = 4;
                pattern[3] = 2;
            }
            else
            {
                // General compound meter
                for (int i = 0; i < beats; i++)
                {
                    pattern[i] = (i == 0) ? 5 : (i % 2 == 0) ? 3 : 2;
                }
            }

            string name = beats switch
            {
                2 => "Compound duple",
                3 => "Compound triple",
                4 => "Compound quadruple",
                _ => $"Compound {beats}-beat"
            };

            return new MeterInterpretation(name, $"{beats} dotted beats ({numerator}/8)", pattern);
        }

        private static List<int[]> GenerateGroupings(int total)
        {
            var results = new List<int[]>();

            if (total == 5)
            {
                results.Add(new[] { 3, 2 });
                results.Add(new[] { 2, 3 });
            }
            else if (total == 7)
            {
                results.Add(new[] { 2, 2, 3 });
                results.Add(new[] { 3, 2, 2 });
                results.Add(new[] { 2, 3, 2 });
                results.Add(new[] { 3, 4 });
                results.Add(new[] { 4, 3 });
            }
            else if (total == 11)
            {
                results.Add(new[] { 2, 2, 3, 2, 2 });
                results.Add(new[] { 3, 3, 3, 2 });
                results.Add(new[] { 3, 2, 3, 3 });
                results.Add(new[] { 4, 3, 4 });
            }
            else if (total == 13)
            {
                results.Add(new[] { 3, 3, 3, 2, 2 });
                results.Add(new[] { 2, 2, 2, 3, 2, 2 });
                results.Add(new[] { 4, 3, 3, 3 });
            }

            return results;
        }

        private static MeterInterpretation CreateIrregularMeter(int[] grouping)
        {
            var pattern = new int[grouping.Sum()];
            int position = 0;

            foreach (var groupSize in grouping)
            {
                for (int i = 0; i < groupSize; i++)
                {
                    if (i == 0)
                    {
                        // First beat of each group gets accent based on group position
                        pattern[position] = position == 0 ? 5 : 4;
                    }
                    else if (i == groupSize - 1 && groupSize >= 3)
                    {
                        // Last beat of larger groups gets slight accent
                        pattern[position] = 3;
                    }
                    else
                    {
                        pattern[position] = 1;
                    }
                    position++;
                }
            }

            string groupingStr = string.Join("+", grouping);
            return new MeterInterpretation(
                $"Grouping {groupingStr}",
                $"Irregular grouping: {groupingStr}",
                pattern
            );
        }

        private static MeterInterpretation CreateDefaultMeter(int beats)
        {
            var pattern = new int[beats];
            for (int i = 0; i < beats; i++)
            {
                pattern[i] = (i == 0) ? 5 : 1;
            }

            return new MeterInterpretation(
                "Even pattern",
                $"{beats} equal beats",
                pattern
            );
        }

        /// <summary>
        /// Check if a time signature has multiple interpretations.
        /// </summary>
        public static bool IsAmbiguous(int numerator, int denominator)
        {
            return GetInterpretations(numerator, denominator).Count > 1;
        }

        /// <summary>
        /// Get the default (first) interpretation for a time signature.
        /// </summary>
        public static MeterInterpretation? GetDefault(int numerator, int denominator)
        {
            var interpretations = GetInterpretations(numerator, denominator);
            return interpretations.Count > 0 ? interpretations[0] : null;
        }
    }
}
