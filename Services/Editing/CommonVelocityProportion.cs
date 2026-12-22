using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The velocity lane's wheel while several level sliders are open (D284, D290), as held by
    /// D520 tenth amendment (his word 2026-12-22, "yes, I take your recommendation"): every
    /// note of the open voices is multiplied by ONE common factor, and all of them stop
    /// together as soon as any one note reaches 0 or 127. Before, a note that reached 127
    /// stopped there on its own while the others went on rising.
    ///
    /// <para>The factor applies to the velocities captured at the first wheel move of a
    /// sequence. The wheel's travel since then is kept as a sum of the wheel's own steps
    /// (<see cref="WheelStepsPerNotch"/> a notch), an integer, so turning the wheel back to
    /// where the sequence began gives the factor 1 and every note its captured velocity
    /// exactly. At an end the travel may pass the stop by one turn, never more, so that turning
    /// back retraces the positions it came by.</para>
    ///
    /// <para>No window is needed: the operations take the velocities and the travel.</para>
    /// </summary>
    public static class CommonVelocityProportion
    {
        /// <summary>How much one notch of the wheel changes the factor (D284).</summary>
        public const double FactorPerNotch = 0.02;

        /// <summary>The highest factor the wheel reaches, whatever the velocities (D284).</summary>
        public const double FactorCeiling = 4.0;

        /// <summary>The wheel's own step count for one notch.</summary>
        public const int WheelStepsPerNotch = 120;

        /// <summary>
        /// The lowest and highest factor for these captured velocities: at the highest the
        /// loudest note is 127 (or the factor is <see cref="FactorCeiling"/>), at the lowest the
        /// softest note is 0. A note already at 127 makes the highest 1 and a note already at 0
        /// makes the lowest 1, so the wheel does not move that way at all.
        /// </summary>
        public static (double Lowest, double Highest) FactorRange(IEnumerable<int> captured)
        {
            int loudest = -1, softest = 128;
            foreach (int velocity in captured)
            {
                int v = Math.Clamp(velocity, 0, 127);
                loudest = Math.Max(loudest, v);
                softest = Math.Min(softest, v);
            }
            if (loudest < 0) return (1.0, 1.0);

            double highest = loudest == 0 ? FactorCeiling : Math.Min(FactorCeiling, 127.0 / loudest);
            // Just under half a velocity over the softest note: there it rounds to 0.
            double lowest = softest == 0 ? 1.0 : (0.5 - 1e-9) / softest;
            return (Math.Min(lowest, 1.0), Math.Max(highest, 1.0));
        }

        /// <summary>
        /// The travel after one turn of <paramref name="wheelDelta"/> wheel steps, and the factor
        /// there, held within <paramref name="range"/>. A turn toward an end the factor has
        /// already reached leaves the travel where it is.
        /// </summary>
        public static (int Travel, double Factor) Turn(int travel, int wheelDelta, (double Lowest, double Highest) range)
        {
            int next = travel + wheelDelta;
            if (wheelDelta > 0 && Raw(travel) >= range.Highest) next = travel;
            if (wheelDelta < 0 && Raw(travel) <= range.Lowest) next = travel;
            return (next, Math.Clamp(Raw(next), range.Lowest, range.Highest));
        }

        /// <summary>A captured velocity under the factor, rounded (a half upward), within 0..127.
        /// Only the lowest factor brings the softest note under a half, so it reaches 0 there
        /// and nowhere before.</summary>
        public static int Scaled(int captured, double factor)
            => Math.Clamp((int)Math.Round(captured * factor, MidpointRounding.AwayFromZero), 0, 127);

        private static double Raw(int travel) => 1.0 + travel * (FactorPerNotch / WheelStepsPerNotch);
    }
}
