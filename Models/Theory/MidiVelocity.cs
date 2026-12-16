using System;

namespace Zylafaun.Models.Theory
{
    /// <summary>
    /// Converts between MIDI velocity and loudness in decibels.
    /// <para>Velocity is not itself a loudness: it is a number from 1 to 127 that a
    /// synthesizer reads through a curve. The curve used here is the published default
    /// of the SoundFont 2 and DLS specifications, which is what General MIDI devices
    /// follow: a note's attenuation below full is <c>40 · log10(127 / velocity)</c>
    /// decibels. So velocity 127 sounds at full, and every 6 dB down is roughly half
    /// the amplitude.</para>
    /// <para>This matters wherever accents are stated in decibels — a fall of so many
    /// dB per accent level is a statement about loudness, and turning it into velocity
    /// without the curve would make the steps the wrong size.</para>
    /// </summary>
    public static class MidiVelocity
    {
        /// <summary>Loudest velocity, and the reference point: 0 dB of attenuation.</summary>
        public const int Loudest = 127;

        /// <summary>Softest velocity that still sounds — velocity 0 is a note-off.</summary>
        public const int Softest = 1;

        // The exponent's divisor in the SoundFont 2 / DLS default curve: attenuation
        // runs with the SQUARE of the velocity ratio, which is the 40 rather than 20.
        private const double DecibelsPerDecadeOfVelocity = 40.0;

        /// <summary>
        /// The velocity that sounds <paramref name="attenuationDb"/> decibels below
        /// full. Zero gives the loudest velocity; larger values give softer ones, and
        /// the result never falls below <see cref="Softest"/>.
        /// </summary>
        public static int FromAttenuationDb(double attenuationDb)
        {
            if (double.IsNaN(attenuationDb) || attenuationDb <= 0) return Loudest;

            double velocity = Loudest * Math.Pow(10.0, -attenuationDb / DecibelsPerDecadeOfVelocity);
            return Math.Clamp((int)Math.Round(velocity, MidpointRounding.AwayFromZero), Softest, Loudest);
        }

        /// <summary>
        /// How far below full a velocity sounds, in decibels — the inverse of
        /// <see cref="FromAttenuationDb"/>.
        /// </summary>
        public static double AttenuationDbOf(int velocity)
        {
            int clamped = Math.Clamp(velocity, Softest, Loudest);
            return DecibelsPerDecadeOfVelocity * Math.Log10(Loudest / (double)clamped);
        }
    }
}
