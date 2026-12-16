using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// What an idiom or style tells the harmonic analyzer at the call (rulings D49.3 and
    /// D50.3/D50.4, 2026-07-29). The D26 pattern: supplied by the CALLER at each call,
    /// never stored on the analyzer asset — the asset is the tuned instrument, this is
    /// what the music at hand tells the caller. Absent, <see cref="Default"/> applies.
    /// <para>Version 1 carries exactly one fact: the interval-class consonance
    /// classification. The standing default marks the seconds, sevenths, and the tritone
    /// dissonant and the fourth consonant; a style that treats the fourth as dissonant
    /// against the lowest voice (the C9-12 pair grammar's own convention) supplies the
    /// fourth marked dissonant. The classification gates the D48/D49 stacked pair
    /// reading: which pairs the closest-clash reading and spread damping reach, and
    /// which two-pitch-class sonorities the D50.2 dissonant-dyad floor lifts. It gates
    /// on the STACKED class (the class in the close stacking over the lowest pitch
    /// class), so an asymmetric classification — fourth dissonant, fifth consonant —
    /// resolves by which tone sounds lower.</para>
    /// </summary>
    public sealed class HarmonicIdiomContext
    {
        private readonly bool[] _dissonant; // index = interval class 0-11

        /// <summary>The standing classification: {m2, M2, tritone, m7, M7} dissonant,
        /// everything else — the fourth included — consonant.</summary>
        public static readonly HarmonicIdiomContext Default =
            new HarmonicIdiomContext(new[] { 1, 2, 6, 10, 11 });

        /// <summary>A context whose dissonant interval classes are exactly
        /// <paramref name="dissonantIntervalClasses"/> (values 0–11).</summary>
        public HarmonicIdiomContext(IEnumerable<int> dissonantIntervalClasses)
        {
            ArgumentNullException.ThrowIfNull(dissonantIntervalClasses);
            _dissonant = new bool[12];
            foreach (int intervalClass in dissonantIntervalClasses)
            {
                if (intervalClass < 0 || intervalClass > 11)
                    throw new HarmonicAnalysisException(
                        $"HarmonicIdiomContext: interval class {intervalClass} is outside 0-11.");
                _dissonant[intervalClass] = true;
            }
        }

        /// <summary>Whether the idiom counts <paramref name="intervalClass"/> (0–11,
        /// the stacked class) as a dissonance.</summary>
        public bool IsDissonant(int intervalClass) => _dissonant[intervalClass];
    }
}
