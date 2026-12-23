using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    // Ruling C200 (2026-12-23, his "concern here is not just the parallel triads, but all of
    // Lassus' techniques"): three prices on a candidate note, each a style value, each 0 for
    // Palestrina and then without any effect.
    //   VoiceCrossingPrice   for each generated voice the note would stand on the wrong side of.
    //                        The program's inner voices were crossed far more of the time than
    //                        Lassus's or Palestrina's.
    //   MinorTriadPrice      for a note that completes a minor triad. Lassus's triads are major
    //                        more often than Palestrina's.
    //   RootMovePrices       for how the root moves from the sonority before the note to the one
    //                        it makes. Lassus's roots fall by a fifth, or rise by one, far more
    //                        often than by a third; the program's moved by thirds.
    // All three are read by the look ahead for complete triads as well (ruling C199).
    public sealed partial class JointVoiceSearchEngine
    {
        [ThreadStatic] internal static double ProbeVoiceCrossingPrice;
        [ThreadStatic] internal static double ProbeMinorTriadPrice;
        /// <summary>The prices of a root that stays (index 0; nothing) and of one that rises by 1 to 11
        /// semitones, a fall counted as the rise to the same note name; null = not weighed.</summary>
        [ThreadStatic] internal static double[]? ProbeRootMovePrices;

        internal static double[]? RootMovePricesOf(
            (double FallsAFifth, double RisesAFifth, double FallsAThird, double RisesAThird,
                double FallsAStep, double RisesAStep, double MovesATritone) p)
            => p == default ? null : new[]
            {
                0, p.RisesAStep, p.RisesAStep, p.RisesAThird, p.RisesAThird, p.FallsAFifth, p.MovesATritone,
                p.RisesAFifth, p.FallsAThird, p.FallsAThird, p.FallsAStep, p.FallsAStep,
            };

        private double VoiceCrossingPrice(int slot, int pitch, List<Other> judged)
        {
            if (ProbeVoiceCrossingPrice == 0) return 0;
            int rank = _registerRank[slot], crossed = 0;
            foreach (var o in judged)
                if (o.IsFree && (rank < o.RegisterRank ? pitch < o.Pitch : pitch > o.Pitch)) crossed++;
            return ProbeVoiceCrossingPrice * crossed;
        }

        private static double MinorTriadPrice(int pitch, List<Other> judged)
        {
            if (ProbeMinorTriadPrice == 0 || judged.Count < 2) return 0;
            int names = 1 << (((pitch % 12) + 12) % 12);
            foreach (var o in judged) names |= 1 << (((o.Pitch % 12) + 12) % 12);
            if (System.Numerics.BitOperations.PopCount((uint)names) != 3) return 0;
            for (int r = 0; r < 12; r++)
                if (names == (1 << r | 1 << (r + 3) % 12 | 1 << (r + 7) % 12)) return ProbeMinorTriadPrice;
            return 0;
        }

        /// <summary>The root of the sonority standing just before the column; a note that sounds
        /// alone is its own root; -1 where all are silent.</summary>
        private int StyleRootBefore(PhaseState st, int col)
        {
            if (RootStandingBefore(st, col) is int root and >= 0) return root;
            if (col <= 0) return -1;
            int alone = -1;
            for (int v = 0; v < _req.FreeSlots.Count; v++)
                if (SoundingPitchAt(st, v, col - 1) is int p)
                {
                    int name = ((p % 12) + 12) % 12;
                    if (alone >= 0 && alone != name) return -1;
                    alone = name;
                }
            return alone;
        }

        private double StyleRootMovePrice(int slot, int pitch, List<Other> judged, int rootBefore)
        {
            if (ProbeRootMovePrices is not { } prices || rootBefore < 0 || _writesOneToOne[slot]) return 0;
            int mask = 1 << (((pitch % 12) + 12) % 12), lowest = pitch;
            foreach (var o in judged)
            {
                mask |= 1 << (((o.Pitch % 12) + 12) % 12);
                if (o.Pitch < lowest) lowest = o.Pitch;
            }
            // One note name alone is a root only in the lowest voice: a higher voice generated
            // first sings its own line, and the root is made under it.
            bool alone = (mask & (mask - 1)) == 0;
            if (alone && _registerRank[slot] != MaxRegisterRank()) return 0;
            int root = alone ? ((pitch % 12) + 12) % 12 : RootOfMask(mask, ((lowest % 12) + 12) % 12);
            return root < 0 ? 0 : prices[(root - rootBefore + 12) % 12];
        }
    }
}
