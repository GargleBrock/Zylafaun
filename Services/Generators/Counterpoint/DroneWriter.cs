using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The style Drone (contended) (ruling C211): the chant over the mode's final,
    // and nothing else. The chant is not changed and no voice is searched for.
    //
    // WHAT IS DOCUMENTED: accompanying a melody "with a drone on the final of the
    // mode" is one of the two techniques the Scolica enchiriadis (late ninth
    // century) describes, as Richard Taruskin reads it (The Oxford History of
    // Western Music, volume 1, chapter 5). WHAT IS CONTENDED: that singers did so
    // before organum. No Western source before the ninth century shows it.
    //
    // Where the drone sounds and where it is silent is the texture's (continuous,
    // or intermittent: DronePlan, IntermittentDronePlanner); how it is sung there
    // is the style's (DroneSounding). A drone that moves between several degrees
    // of the mode is not written.
    //
    // Pure: no UI, no blackboard, no asset. MIDI pitches and chronons.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>How the drone is sung while it sounds.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<DroneSounding>))]
    public enum DroneSounding
    {
        /// <summary>One long note.</summary>
        Held,
        /// <summary>One long note under each stretch of the chant between two breaths, and silent
        /// while the chant breathes.</summary>
        Breathing,
        /// <summary>Sung again with every note of the chant, and silent where the chant is silent.</summary>
        Reiterated,
    }

    /// <summary>What a style says of its drone. A style that holds one is the chant and its drone:
    /// it has no other added voice.</summary>
    public sealed record DroneProfile(DroneSounding Sounding = DroneSounding.Held);

    /// <summary>Writes a drone as its style has it sung.</summary>
    public static class DroneWriter
    {
        /// <summary>
        /// The drone's notes: as they are held, or cut into one note for each stretch of the chant
        /// between two breaths, or into one for each note of the chant.
        /// Where a held note begins before the chant does (the drone's introduction), that time
        /// stays one long note.
        /// </summary>
        /// <param name="held">The drone as long notes, in the order of time.</param>
        /// <param name="chant">The chant's notes, in the order of time.</param>
        public static IReadOnlyList<VoiceEvent> Sung(
            IReadOnlyList<VoiceEvent> held, IReadOnlyList<VoiceEvent> chant, DroneSounding sounding)
        {
            if (held is null) throw new ArgumentNullException(nameof(held));
            if (chant is null) throw new ArgumentNullException(nameof(chant));
            if (sounding == DroneSounding.Held) return held;

            var sungWith = sounding == DroneSounding.Breathing ? Stretches(chant) : chant;
            var sung = new List<VoiceEvent>();
            foreach (var drone in held)
            {
                long end = drone.StartChronons + drone.LengthChronons;
                var under = sungWith
                    .Where(n => n.StartChronons < end && n.StartChronons + n.LengthChronons > drone.StartChronons)
                    .ToList();
                if (under.Count == 0) { sung.Add(drone); continue; }
                if (under[0].StartChronons > drone.StartChronons)
                    sung.Add(drone with { LengthChronons = under[0].StartChronons - drone.StartChronons });
                foreach (var note in under)
                {
                    long from = Math.Max(note.StartChronons, drone.StartChronons);
                    long to = Math.Min(note.StartChronons + note.LengthChronons, end);
                    sung.Add(new VoiceEvent(from, to - from, drone.Pitch));
                }
            }
            return sung;
        }

        /// <summary>The drone kept to the passages of the chant it is heard with (ruling C218): one long
        /// note under each, from its first note to the end of its last.</summary>
        /// <param name="held">The drone as long notes, in the order of time.</param>
        /// <param name="chant">The whole chant, in the order of time.</param>
        /// <param name="passages">The starts of the chant's notes in the passages.</param>
        public static IReadOnlyList<VoiceEvent> InPassages(
            IReadOnlyList<VoiceEvent> held, IReadOnlyList<VoiceEvent> chant, IReadOnlySet<long> passages)
        {
            if (held is null) throw new ArgumentNullException(nameof(held));
            if (passages is null) throw new ArgumentNullException(nameof(passages));
            return EarlyOrganumWriter.Sung(chant, passages).SelectMany(passage => held.Select(drone =>
                {
                    long from = Math.Max(drone.StartChronons, passage[0].StartChronons);
                    long to = Math.Min(drone.StartChronons + drone.LengthChronons, passage[^1].StartChronons + passage[^1].LengthChronons);
                    return drone with { StartChronons = from, LengthChronons = to - from };
                }))
                .Where(note => note.LengthChronons > 0).ToList();
        }

        /// <summary>The chant's stretches between two breaths, each as one note as long as its
        /// notes together. A breath is what it is in early organum: a rest shorter than that is
        /// sung through.</summary>
        private static IReadOnlyList<VoiceEvent> Stretches(IReadOnlyList<VoiceEvent> chant) =>
            EarlyOrganumWriter.Parts(chant)
                .Select(part => part[0] with { LengthChronons = part[^1].StartChronons + part[^1].LengthChronons - part[0].StartChronons })
                .ToList();
    }
}
