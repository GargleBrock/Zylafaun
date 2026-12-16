using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// D520 second amendment (his choice 2026-11-16, "1c"): the range scale of one voice's
    /// velocities. The same arithmetic as a line lane's range scale (D520,
    /// <see cref="Zylafaun.Models.Curves.IRangeScaledCurve"/>), on the velocity dimension: the
    /// dimension minimum is velocity 0, the dimension maximum 127.
    ///
    /// <para>Each note keeps two numbers while its voice's range scale is away from 0: its SET
    /// VELOCITY (<see cref="ZyNote.SetVelocity"/>) and the velocity that is played
    /// (<see cref="ZyNote.EffectiveVelocity"/>, which playback, MIDI export and the velocity
    /// lane read as before). The voice keeps the range scale itself, −1 to +1, among its
    /// channel's parameters. A change of the range scale rewrites every note's played velocity
    /// from its set velocity. At 0 the played velocity is the set velocity and the second
    /// number is dropped.</para>
    ///
    /// <para>D520 fourth amendment (2026-11-17): about the AVERAGE of the voice's set
    /// velocities, the notes' order kept. −1: every note plays at the average. Between −1 and
    /// 0: each note at that fraction of its distance from the average. +1: the notes spread
    /// about the average until the first of them reaches 0 or 127. A voice whose notes all
    /// have one set velocity has nothing to scale. (Until this amendment −1 played every note
    /// at 0 and +1 put the lowest at 0 and the highest at 127.)</para>
    ///
    /// <para>No window is needed: the operations take the notes and the number.</para>
    /// </summary>
    public static class VelocityRangeScale
    {
        /// <summary>The channel parameter the voice's range scale is kept under.</summary>
        public const string ParameterKey = "VelocityRangeScale";

        /// <summary>The voice's range scale; 0 when none is kept.</summary>
        public static double Of(ChannelMetadata? channel)
        {
            if (channel == null || !channel.Parameters.TryGetValue(ParameterKey, out var value) || value == null) return 0.0;
            try
            {
                double v = value switch
                {
                    double d => d,
                    JsonElement { ValueKind: JsonValueKind.Number } j => j.GetDouble(),
                    JsonElement { ValueKind: JsonValueKind.String } s
                        => double.Parse(s.GetString() ?? "0", CultureInfo.InvariantCulture),
                    IConvertible c => c.ToDouble(CultureInfo.InvariantCulture),
                    _ => 0.0,
                };
                return double.IsNaN(v) ? 0.0 : Math.Clamp(v, -1.0, 1.0);
            }
            catch { return 0.0; }
        }

        /// <summary>
        /// The gain and offset that turn a set velocity into the played one: played = set ×
        /// gain + offset. D520 fourth amendment: about the average of the voice's set
        /// velocities, the notes' order kept (<see cref="Zylafaun.Models.Curves.RangeScaleMap"/>).
        /// </summary>
        public static (double Gain, double Offset) Map(double scale, IEnumerable<int> setVelocities)
            => Zylafaun.Models.Curves.RangeScaleMap.About(scale, setVelocities.Select(v => (double)v), 127.0);

        /// <summary>The velocity played for a set velocity under a gain and offset, within 0 to 127.</summary>
        public static int Played(int setVelocity, double gain, double offset)
            => (int)Math.Clamp(Math.Round(setVelocity * gain + offset, MidpointRounding.AwayFromZero), 0, 127);

        private static int SetOf(ChannelEvent note) => SetVelocityOf(note) ?? PlayedOf(note);

        // The two note types (the metric note and the chant note without meter, third
        // amendment) each hold their own velocity and set velocity; an event of any other
        // kind has neither and is passed over.

        /// <summary>The velocity a note plays at; 0 for an event that is not a note.</summary>
        public static int PlayedOf(ChannelEvent note) => note switch
        {
            ZyNote n => n.EffectiveVelocity,
            ZyAMNote a => Math.Clamp(a.Velocity, 0, 127),
            _ => 0,
        };

        /// <summary>A note's set velocity; null when it keeps none.</summary>
        public static int? SetVelocityOf(ChannelEvent note) => note switch
        {
            ZyNote n => n.SetVelocity,
            ZyAMNote a => a.SetVelocity,
            _ => null,
        };

        private static void WriteSet(ChannelEvent note, int? setVelocity)
        {
            if (note is ZyNote n) n.SetVelocity = setVelocity;
            else if (note is ZyAMNote a) a.SetVelocity = setVelocity;
        }

        private static void WritePlayed(ChannelEvent note, int played)
        {
            played = Math.Clamp(played, 0, 127);
            if (note is ZyNote n)
            {
                int velocity = played - (n.SemiologicalOffset ?? 0);
                if (n.Velocity != velocity) n.Velocity = velocity;
            }
            else if (note is ZyAMNote a && a.Velocity != played) a.Velocity = played;
        }

        /// <summary>
        /// Brings each note's set velocity into agreement with what it now plays at, under
        /// the range scale the voice has had (<paramref name="scale"/>). A note whose played
        /// velocity is not what its set velocity gives — a velocity changed by hand or by any
        /// other part of the program since, or a note added since — has its set velocity read
        /// back from the velocity it plays at. Run before the range scale is changed, so no
        /// such change is lost. At −1, where every note plays at the average, nothing can be
        /// read back and a note keeps the set velocity it has.
        /// </summary>
        public static void Reconcile(IReadOnlyList<ChannelEvent> notes, double scale)
        {
            if (scale == 0.0)
            {
                foreach (var n in notes) WriteSet(n, null);
                return;
            }
            // The map the notes are now played by was made from the set velocities kept then;
            // a note added or changed since must not move the average it is read back through
            // (D520 fourth amendment: the map works about the average).
            var keptSets = notes.Select(SetVelocityOf).Where(v => v != null).Select(v => v!.Value).ToList();
            var (gain, offset) = Map(scale, keptSets.Count > 0 ? keptSets : notes.Select(SetOf));
            foreach (var n in notes)
            {
                int played = PlayedOf(n);
                int? kept = SetVelocityOf(n);
                if (kept is int set && Played(set, gain, offset) == played) continue;
                if (gain > 1e-6)
                    WriteSet(n, (int)Math.Clamp(Math.Round((played - offset) / gain, MidpointRounding.AwayFromZero), 0, 127));
                else if (kept == null)
                    WriteSet(n, played);
            }
        }

        /// <summary>
        /// Writes every note's played velocity from its set velocity under
        /// <paramref name="scale"/>. At 0 the played velocity is the set velocity and the
        /// notes' second number is dropped.
        /// </summary>
        public static void Apply(IReadOnlyList<ChannelEvent> notes, double scale)
        {
            var sets = notes.Select(SetOf).ToArray();
            var (gain, offset) = Map(scale, sets);
            for (int i = 0; i < notes.Count; i++)
            {
                WritePlayed(notes[i], scale == 0.0 ? sets[i] : Played(sets[i], gain, offset));
                WriteSet(notes[i], scale == 0.0 ? null : sets[i]);
            }
        }

        /// <summary>
        /// Sets one voice's range scale: keeps the number on the channel and rewrites the
        /// played velocity of <paramref name="notes"/>, the voice's notes. The caller runs
        /// <see cref="Reconcile"/> once before the first change of a gesture.
        /// </summary>
        public static void Set(ChannelMetadata channel, IReadOnlyList<ChannelEvent> notes, double scale)
        {
            double v = double.IsNaN(scale) ? 0.0 : Math.Clamp(scale, -1.0, 1.0);
            if (v == 0.0) channel.RemoveParameter(ParameterKey);
            else channel.SetParameter(ParameterKey, v);
            Apply(notes, v);
        }
    }
}
