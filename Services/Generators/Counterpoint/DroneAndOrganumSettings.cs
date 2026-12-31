using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>Where in the chant the added voices, or the drone, are heard (rulings C216 and C218).
    /// Outside those passages they are silent and the chant is sung alone; but for
    /// <see cref="Throughout"/>, the piece begins and ends with the chant alone.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ChoirAlternation>))]
    public enum ChoirAlternation
    {
        /// <summary>From the first note to the last.</summary>
        Throughout,
        /// <summary>In every other phrase of the chant.</summary>
        EveryOtherPhrase,
        /// <summary>In the soloists' verses, but for the last word of each.</summary>
        VersesOnly,
    }

    /// <summary>Who sings the piece (ruling C219). It sets the octave the chant stands in, and the
    /// other voices, or the drone, stand where they stand against the chant.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<SungBy>))]
    public enum SungBy
    {
        /// <summary>The chant's final is D3, E3, F3 or G3, the finals of the medieval scale.</summary>
        Men,
        /// <summary>An octave higher.</summary>
        WomenAndBoys,
    }

    /// <summary>The octave of a chant, by who sings it (ruling C219).</summary>
    public static class ChantRegister
    {
        /// <summary>D3, the lowest of the four finals.</summary>
        private const int LowestFinal = 50;

        /// <summary>The lowest note most basses sing, E2.</summary>
        public const int LowestOfMostBasses = 40;

        /// <summary>The whole octaves, in semitones, by which a chant is moved: with men its final then
        /// stands from D3 to C sharp 4, with women and boys from D4 to C sharp 5.</summary>
        public static int Shift(int final, SungBy sungBy)
        {
            int aboveTheLowest = (((final - LowestFinal) % 12) + 12) % 12;
            return LowestFinal + aboveTheLowest + (sungBy == SungBy.WomenAndBoys ? 12 : 0) - final;
        }
    }

    /// <summary>What an agent in the style Early organum or Drone asks for in the place of its style's
    /// values (ruling C218).</summary>
    /// <param name="Alternation">Where the added voices, or the drone, are heard.</param>
    /// <param name="Intervals">Early organum: the interval of each added voice, in the order chosen.
    /// Null = the agent's texture says how many voices there are, and the style their interval.</param>
    /// <param name="Sounding">Drone: how it is sung.</param>
    /// <param name="SungBy">Who sings, which sets the octave of the chant.</param>
    public sealed record DroneAndOrganumSettings(
        ChoirAlternation Alternation = ChoirAlternation.Throughout,
        IReadOnlyList<ParallelInterval>? Intervals = null,
        DroneSounding Sounding = DroneSounding.Held,
        SungBy SungBy = SungBy.Men);
}