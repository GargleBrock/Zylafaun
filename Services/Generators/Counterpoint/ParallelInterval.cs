using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The interval at which an added voice of early organum follows the chant (ruling C218). The
    /// first seven are the style's own; the others are Audax (ruling D605): outside the style, and
    /// sung only where Audax is on. Every one is an exact distance, the same under every note, but
    /// for <see cref="FourthBelow"/> (<see cref="EarlyOrganumWriter"/>).
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ParallelInterval>))]
    public enum ParallelInterval
    {
        Unison,
        FourthBelow,
        FifthBelow,
        OctaveBelow,
        FourthAbove,
        FifthAbove,
        OctaveAbove,

        // Audax.
        MinorSecondBelow,
        MajorSecondBelow,
        MinorThirdBelow,
        MajorThirdBelow,
        TritoneBelow,
        MinorSixthBelow,
        MajorSixthBelow,
        MinorSeventhBelow,
        MajorSeventhBelow,
        MinorSecondAbove,
        MajorSecondAbove,
        MinorThirdAbove,
        MajorThirdAbove,
        TritoneAbove,
        MinorSixthAbove,
        MajorSixthAbove,
        MinorSeventhAbove,
        MajorSeventhAbove,
    }

    /// <summary>What is known of the parallel intervals: their names, their sizes, and which of them
    /// may sound together.</summary>
    public static class ParallelIntervals
    {
        /// <summary>The most voices the chant and its added voices make (ruling C214, first amendment).</summary>
        public const int MostVoices = 4;

        private static readonly IReadOnlyDictionary<string, int> Sizes = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["MinorSecond"] = 1, ["MajorSecond"] = 2, ["MinorThird"] = 3, ["MajorThird"] = 4, ["Fourth"] = 5, ["Tritone"] = 6,
            ["Fifth"] = 7, ["MinorSixth"] = 8, ["MajorSixth"] = 9, ["MinorSeventh"] = 10, ["MajorSeventh"] = 11, ["Octave"] = 12,
        };

        /// <summary>Whether the interval is outside the style: any but the unison, the fourth, the fifth
        /// and the octave.</summary>
        public static bool IsAudax(ParallelInterval interval) => interval > ParallelInterval.OctaveAbove;

        /// <summary>The intervals to choose from, the style's own first.</summary>
        public static IReadOnlyList<ParallelInterval> Choices(bool audax) =>
            Enum.GetValues<ParallelInterval>().Where(i => audax || !IsAudax(i)).ToList();

        /// <summary>How many semitones from the chant, below it a negative number.</summary>
        public static int Semitones(ParallelInterval interval)
        {
            if (interval == ParallelInterval.Unison) return 0;
            string name = interval.ToString();
            bool below = name.EndsWith("Below", StringComparison.Ordinal);
            int size = Sizes[name[..^"Below".Length]]; // "Above" is as long
            return below ? -size : size;
        }

        /// <summary>The name on screen: "Fourth below".</summary>
        public static string NameOf(ParallelInterval interval)
        {
            string words = Regex.Replace(interval.ToString(), "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
            return char.ToUpperInvariant(words[0]) + words[1..];
        }

        /// <summary>The voices of one side of the chant, the nearest to it first. A voice in unison
        /// with the chant stands below it.</summary>
        public static IReadOnlyList<ParallelInterval> OnSide(IEnumerable<ParallelInterval> voices, bool above) =>
            voices.Where(v => Semitones(v) > 0 == above).OrderBy(v => Math.Abs(Semitones(v))).ToList();

        /// <summary>The first two of the intervals whose voices would sing something other than unisons,
        /// fourths, fifths and octaves against each other, as a fourth below and a fifth below, a second
        /// apart on every note; null where there are none.</summary>
        public static (ParallelInterval One, ParallelInterval Other)? Clash(IReadOnlyList<ParallelInterval> voices)
        {
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            for (int i = 0; i < voices.Count; i++)
                for (int j = i + 1; j < voices.Count; j++)
                    if (Math.Abs(Semitones(voices[i]) - Semitones(voices[j])) % 12 is not (0 or 5 or 7))
                        return (voices[i], voices[j]);
            return null;
        }

        /// <summary>Why early organum cannot be sung with these added voices, or null where it can: only
        /// perfect intervals sound (ruling C213), unless Audax is on (ruling D605).</summary>
        public static string? Refusal(IReadOnlyList<ParallelInterval> voices, bool audax)
        {
            if (voices is null) throw new ArgumentNullException(nameof(voices));
            if (voices.Count is < 1 or > MostVoices - 1)
                return $"Early organum has from one to {MostVoices - 1} added voices.";
            if (audax) return null;
            foreach (var voice in voices)
                if (IsAudax(voice)) return $"The {NameOf(voice).ToLowerInvariant()} is outside the style. It is sung only with Audax on.";
            return Clash(voices) is { } clash
                ? $"The voice a {NameOf(clash.One).ToLowerInvariant()} and the voice a {NameOf(clash.Other).ToLowerInvariant()} would be "
                  + "a second or a seventh apart on every note, which is outside the style. Choose another interval, or turn Audax on."
                : null;
        }
    }
}
