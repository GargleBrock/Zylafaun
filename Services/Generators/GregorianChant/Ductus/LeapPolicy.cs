using System;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Centralized voice-leading thresholds used by the Ductus pipeline.
    /// <para>
    /// Per the project-wide convention "Use a named value initialized to a diatonic third
    /// for relative-extrema interval thresholds", the largest exposed syllabic leap lives
    /// here so cross-word bridging (in <see cref="DuctusMelodyGenerator"/>) and within-word
    /// texture smoothing (in <see cref="IdentityElaboratorBase"/>) stay in lockstep.
    /// </para>
    /// <para>
    /// The unit is signed diatonic ladder gaps (see
    /// <c>IdentityElaborators.DiatonicLadder</c>), not semitones. Adjacent notes differ by
    /// 1, a third differs by 2, and a fourth differs by 3. Syllabic texture may expose
    /// modest structural fourths; neumatic texture may expose thirds as controlled
    /// gestures; melismatic texture exposes no leaps at all, reducing every sounded
    /// interval to stepwise motion.
    /// </para>
    /// </summary>
    internal static class LeapPolicy
    {
        /// <summary>
        /// Largest exposed syllabic gap, expressed in diatonic ladder gaps. A value of 3
        /// permits a modest structural fourth but requires smoothing wider spans.
        /// </summary>
        public const int SyllabicMaxExposedDiatonicGap = 3;

        /// <summary>
        /// Largest exposed neumatic gap. Neumatic passages may expose a third as a
        /// controlled gesture, while fourths and wider are absorbed by passing motion.
        /// </summary>
        public const int NeumaticMaxExposedDiatonicGap = 2;

        /// <summary>
        /// Largest exposed melismatic gap. Melismas should flow by step; structural leaps
        /// are preserved as targets, not as audible surface jumps.
        /// </summary>
        public const int MelismaticMaxExposedDiatonicGap = 1;

        public static int MaxExposedDiatonicGap(TextureKind textureKind) => textureKind switch
        {
            TextureKind.Syllabic => SyllabicMaxExposedDiatonicGap,
            TextureKind.Neumatic => NeumaticMaxExposedDiatonicGap,
            TextureKind.Melismatic => MelismaticMaxExposedDiatonicGap,
            _ => SyllabicMaxExposedDiatonicGap,
        };

        public static bool RequiresSmoothing(int signedDiatonicGap, TextureKind textureKind)
            => System.Math.Abs(signedDiatonicGap) > MaxExposedDiatonicGap(textureKind);

        public static double ExposureFrequencyPercent(int absDiatonicGap, DuctusElaborationSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return absDiatonicGap switch
            {
                2 => settings.ThirdLeapFrequencyPercent,
                3 => settings.FourthLeapFrequencyPercent,
                _ => 100.0,
            };
        }

        public static bool IsLeap(int signedDiatonicGap)
            => Math.Abs(signedDiatonicGap) > MelismaticMaxExposedDiatonicGap;

        public static bool ShouldExposeLeap(
            int signedDiatonicGap,
            TextureKind textureKind,
            DuctusElaborationSettings settings,
            Random rng)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(rng);

            int absGap = Math.Abs(signedDiatonicGap);
            if (absGap <= MelismaticMaxExposedDiatonicGap)
                return true;
            if (textureKind == TextureKind.Melismatic)
                return false;
            if (RequiresSmoothing(signedDiatonicGap, textureKind))
                return false;

            double frequency = Math.Clamp(ExposureFrequencyPercent(absGap, settings), 0.0, 100.0);
            return frequency >= 100.0 || (frequency > 0.0 && rng.NextDouble() * 100.0 < frequency);
        }
    }
}
