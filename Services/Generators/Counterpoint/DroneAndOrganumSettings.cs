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

    /// <summary>What an agent in the style Early organum or Drone asks for in the place of its style's
    /// values (ruling C218).</summary>
    /// <param name="Alternation">Where the added voices, or the drone, are heard.</param>
    /// <param name="Intervals">Early organum: the interval of each added voice, in the order chosen.
    /// Null = the agent's texture says how many voices there are, and the style their interval.</param>
    /// <param name="Sounding">Drone: how it is sung.</param>
    public sealed record DroneAndOrganumSettings(
        ChoirAlternation Alternation = ChoirAlternation.Throughout,
        IReadOnlyList<ParallelInterval>? Intervals = null,
        DroneSounding Sounding = DroneSounding.Held);
}