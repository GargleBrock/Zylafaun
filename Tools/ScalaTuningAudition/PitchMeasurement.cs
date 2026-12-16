using System;

namespace ScalaTuningAudition
{
    /// <summary>
    /// Measures the fundamental frequency of a rendered note, so the audition can
    /// report what FluidSynth actually sounded rather than only what it was told to
    /// sound. Without this the audition could confirm that a tuning was accepted and
    /// still miss a tuning that never reached the audio.
    ///
    /// <para><b>Method.</b> Normalized autocorrelation, in two passes. The first pass
    /// searches every lag in the audible range and takes the shortest lag whose
    /// correlation comes within a whisker of the best — the standard guard against
    /// reporting a pitch one octave too low, since a signal correlates nearly as well
    /// with itself two periods away as with one. The second pass repeats the search
    /// near a large whole multiple of that period: measuring across fifty periods
    /// instead of one divides the error in the lag by fifty, which is what brings the
    /// result inside a cent.</para>
    /// </summary>
    internal static class PitchMeasurement
    {
        private const int CoarseWindow = 8192;
        private const int MinLag = 20;    // about 2200 Hz at 44.1 kHz
        private const int MaxLag = 1600;  // about 27.5 Hz at 44.1 kHz
        private const int MaxPeriodsToSpan = 50;

        /// <summary>
        /// The measured fundamental in Hz, or null when the buffer holds no usable
        /// periodic signal (silence, or a sound too short to measure).
        /// </summary>
        public static double? FundamentalHz(float[] samples, int sampleRate, double skipSeconds = 0.30)
        {
            ArgumentNullException.ThrowIfNull(samples);

            int start = (int)(sampleRate * skipSeconds);
            int length = samples.Length - start;
            if (length < MaxLag + CoarseWindow)
                return null;

            // Remove the mean: a constant offset correlates with itself at every lag
            // and would flatten the peaks the search depends on.
            var signal = new double[length];
            double mean = 0.0;
            for (int i = 0; i < length; i++)
                mean += samples[start + i];
            mean /= length;

            double energy = 0.0;
            for (int i = 0; i < length; i++)
            {
                signal[i] = samples[start + i] - mean;
                energy += signal[i] * signal[i];
            }

            if (energy / length < 1e-10)
                return null; // silence

            var coarseLag = CoarsestPeriod(signal, CoarseWindow);
            if (coarseLag is null)
                return null;

            return RefineAcrossManyPeriods(signal, sampleRate, coarseLag.Value);
        }

        private static double? CoarsestPeriod(double[] signal, int window)
        {
            double best = double.NegativeInfinity;
            int bestLag = -1;
            var correlation = new double[MaxLag + 1];

            for (int lag = MinLag; lag <= MaxLag; lag++)
            {
                double dot = 0.0, energyA = 0.0, energyB = 0.0;
                for (int i = 0; i < window; i++)
                {
                    double a = signal[i];
                    double b = signal[i + lag];
                    dot += a * b;
                    energyA += a * a;
                    energyB += b * b;
                }

                var denominator = Math.Sqrt(energyA * energyB);
                correlation[lag] = denominator > 0 ? dot / denominator : 0.0;
                if (correlation[lag] > best)
                {
                    best = correlation[lag];
                    bestLag = lag;
                }
            }

            if (bestLag < 0 || best < 0.30)
                return null;

            // Take the shortest lag that is essentially as good as the best one. The
            // true period always correlates at least this well, and any multiple of it
            // sits further right, so this rejects the octave-down answer.
            var threshold = best * 0.92;
            for (int lag = MinLag; lag <= bestLag; lag++)
            {
                if (correlation[lag] >= threshold &&
                    (lag == MinLag || correlation[lag] >= correlation[lag - 1]) &&
                    (lag == MaxLag || correlation[lag] >= correlation[lag + 1]))
                    return lag;
            }

            return bestLag;
        }

        private static double? RefineAcrossManyPeriods(double[] signal, int sampleRate, double coarsePeriod)
        {
            // Climb toward a long span in stages. A periodic signal correlates with
            // itself at EVERY whole multiple of its period, so a search window that is
            // wider than one period contains several peaks and may return the wrong
            // one — which, divided by the number of periods spanned, reads as a pitch
            // wrong by a fixed fraction rather than as an obvious blunder. Each stage
            // therefore searches only ±half a period around the estimate the previous
            // stage produced, which admits exactly one peak, and each stage's better
            // estimate is what makes the next, longer span safe.
            var period = coarsePeriod;

            foreach (var periods in new[] { 1, 4, 16, MaxPeriodsToSpan })
            {
                if (periods > MaxPeriodsToSpan)
                    break;

                var centre = period * periods;
                int low = Math.Max(1, (int)Math.Floor(centre - 0.5 * period));
                int high = (int)Math.Ceiling(centre + 0.5 * period);
                int window = signal.Length - high;
                if (window < 1024)
                    break; // no room left to span this many periods; keep what we have

                var refined = PeakLagBetween(signal, low, high, window);
                if (refined is null)
                    break;

                period = refined.Value / periods;
            }

            return period > 0 ? sampleRate / period : null;
        }

        /// <summary>
        /// The lag of the single correlation peak between two bounds, interpolated off
        /// the lag grid. Null when the peak sits on a bound, which means the window was
        /// placed wrongly and the result cannot be trusted.
        /// </summary>
        private static double? PeakLagBetween(double[] signal, int low, int high, int window)
        {
            double best = double.NegativeInfinity;
            int bestLag = -1;
            var correlation = new double[high - low + 1];

            for (int lag = low; lag <= high; lag++)
            {
                double dot = 0.0, energyA = 0.0, energyB = 0.0;
                for (int i = 0; i < window; i++)
                {
                    double a = signal[i];
                    double b = signal[i + lag];
                    dot += a * b;
                    energyA += a * a;
                    energyB += b * b;
                }

                var denominator = Math.Sqrt(energyA * energyB);
                correlation[lag - low] = denominator > 0 ? dot / denominator : 0.0;
                if (correlation[lag - low] > best)
                {
                    best = correlation[lag - low];
                    bestLag = lag;
                }
            }

            if (bestLag <= low || bestLag >= high)
                return null;

            var index = bestLag - low;
            return bestLag + ParabolicOffset(correlation[index - 1], correlation[index], correlation[index + 1]);
        }

        /// <summary>
        /// Where the true peak of a curve sampled at three whole-numbered points lies,
        /// as a fraction of a step either side of the middle one. The correlation is
        /// only measured at whole-numbered lags, and a period is very rarely a whole
        /// number of samples; without this the measurement is quantised to the lag
        /// grid, which at these lags is several cents wide.
        /// </summary>
        private static double ParabolicOffset(double before, double at, double after)
        {
            var denominator = before - 2.0 * at + after;
            if (Math.Abs(denominator) < 1e-12)
                return 0.0;
            return Math.Clamp(0.5 * (before - after) / denominator, -0.5, 0.5);
        }

        /// <summary>The interval between two frequencies, in cents.</summary>
        public static double CentsBetween(double fromHz, double toHz) => 1200.0 * Math.Log2(toHz / fromHz);
    }
}
