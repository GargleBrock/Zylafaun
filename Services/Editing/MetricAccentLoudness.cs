using System;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// D596: how loud a note is on its beat. The strongest beat of the meter's accent map (the
    /// first beat of the measure) sounds at full; each step of the map below it is
    /// <see cref="DropDbPerStep"/> softer. The rule and its figure are D86's METRIC accent
    /// pattern, until now heard only in the Rhythm Studio's audition; the drop is in decibels,
    /// turned into velocity by <see cref="MidiVelocity"/>.
    /// </summary>
    public static class MetricAccentLoudness
    {
        /// <summary>
        /// Decibels for each step down the accent map: D86's figure, "as a guess". The Rhythm
        /// Studio keeps the same figure in its own window (MetricAccentDropDbPerLevel).
        /// </summary>
        public const double DropDbPerStep = 5.0;

        /// <summary>
        /// How many steps of the accent map the event's beat lies below the strongest beat of the
        /// measure it stands in; 0 on the strongest, and where the measure has no accents.
        /// </summary>
        public static int StepsBelowStrongest(ChannelEvent evt)
        {
            const int countsPerBeat = 4;   // the resolution of ChannelEvent.AccentLevel
            var meter = MeterLookup.Meter(evt.OwningBar?.OwningMeasure, evt.Channel);
            if (meter == null) return 0;
            var accents = meter.BeatMap.GetAccents(countsPerBeat);
            if (accents.Length != Math.Max(1, meter.Signature.BeatsPerMeasure) * countsPerBeat) return 0;
            int strongest = (int)Math.Round(Math.Clamp(accents.Max(), 0.0, 1.0) * 8.0, MidpointRounding.AwayFromZero);
            return Math.Max(0, strongest - evt.AccentLevel);
        }

        /// <summary>The velocity <paramref name="steps"/> steps of the accent map softer than <paramref name="velocity"/>.</summary>
        public static int Softened(int velocity, int steps)
            => MidiVelocity.FromAttenuationDb(MidiVelocity.AttenuationDbOf(velocity) + Math.Max(0, steps) * DropDbPerStep);

        /// <summary>The loudest velocity struck by a note or a chord; 0 for anything else.</summary>
        public static int LoudestOf(ChannelEvent evt) => evt switch
        {
            ZyNote note => note.Velocity,
            ZyChord chord => chord.Notes.Select(n => n.Velocity).DefaultIfEmpty(0).Max(),
            _ => 0,
        };

        /// <summary>
        /// Gives a note the velocity, or a chord's loudest note, its other notes staying as much
        /// softer than that one as they were. A note at velocity 0 stays silent.
        /// </summary>
        public static void Set(ChannelEvent evt, int velocity)
        {
            switch (evt)
            {
                case ZyNote note when note.Velocity > 0:
                    note.Velocity = velocity;
                    break;
                case ZyChord chord:
                    double loudest = MidiVelocity.AttenuationDbOf(LoudestOf(chord));
                    foreach (var tone in chord.Notes.Where(t => t.Velocity > 0))
                        tone.Velocity = MidiVelocity.FromAttenuationDb(
                            MidiVelocity.AttenuationDbOf(velocity) + MidiVelocity.AttenuationDbOf(tone.Velocity) - loudest);
                    break;
            }
        }
    }
}
