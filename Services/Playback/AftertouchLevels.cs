using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// The arithmetic of ruling D136 and its first amendment: reading the level a
    /// note's aftertouch curve stands at, and converting that level into the MIDI
    /// polyphonic key pressure byte that makes FluidSynth sound it. The byte is for the
    /// soundfont engine alone: a synthesizer outside the program and an exported MIDI file
    /// are given the level itself (D136 second amendment).
    ///
    /// <para>All of it is static and takes its arguments explicitly, so a caller with
    /// no window — playback, MIDI export, a test — gets identical numbers (D78).</para>
    ///
    /// <para><b>How the pressure byte is derived.</b> A SoundFont's own default
    /// modulator attenuates a note by <c>400 * log10(127 / velocity)</c> centibels
    /// below the level it would sound at velocity 127. Measured against the 8'
    /// Diapason from velocity 127 down to 20, every point lands within 0.1 dB of that
    /// law, so it is used here as exact. A note carrying an aftertouch curve is struck
    /// at the composition's velocity ceiling and the curve pulls it DOWN from there,
    /// which is why the pressure byte is the extra attenuation wanted, expressed as a
    /// fraction of <see cref="FullScaleCentibels"/>. Pressure 0 therefore means "no
    /// change", so a note that receives no pressure at all sounds exactly as it would
    /// without any of this — no omission can silence anything.</para>
    /// </summary>
    public static class AftertouchLevels
    {
        /// <summary>
        /// The modulator's full-scale attenuation in centibels — pressure 127 attenuates
        /// by this much. 960 cB (96 dB) is the SoundFont specification's own velocity
        /// range, which keeps a curve drawn to the bottom of the lane genuinely silent.
        /// The cost is a resolution of 96/127 = 0.76 dB per pressure step; that is below
        /// the roughly 1 dB a listener can distinguish, so a smooth curve sounds smooth.
        /// A smaller amount would give finer steps but would stop a curve reaching the
        /// bottom of its drawn range, which matters more.
        /// </summary>
        public const double FullScaleCentibels = 960.0;

        /// <summary>The velocity ceiling used when a composition names none.</summary>
        public const int DefaultVelocityCeiling = 100;

        /// <summary>
        /// How far below the velocity-127 level a note struck at <paramref name="level"/>
        /// sounds, in centibels. Level 0 is treated as full attenuation (silence).
        /// </summary>
        public static double AttenuationCentibels(int level)
        {
            if (level <= 0)
                return FullScaleCentibels;
            int v = Math.Min(level, 127);
            return Math.Min(FullScaleCentibels, 400.0 * Math.Log10(127.0 / v));
        }

        /// <summary>
        /// The headroom a velocity ceiling buys, in decibels: how far a curve can rise
        /// above a note struck at that ceiling. Reported to the user so the exchange
        /// rate is visible — ceiling 100 buys 4.1 dB, ceiling 64 buys 11.9 dB.
        /// </summary>
        public static double HeadroomDb(int ceilingVelocity)
            => AttenuationCentibels(ClampCeiling(ceilingVelocity)) / 10.0;

        /// <summary>Velocity ceilings below 1 or above 127 are meaningless.</summary>
        public static int ClampCeiling(int ceilingVelocity) => Math.Clamp(ceilingVelocity, 1, 127);

        /// <summary>
        /// The polyphonic key pressure byte that places a note struck at
        /// <paramref name="ceilingVelocity"/> onto <paramref name="level"/>.
        /// A level at or above the ceiling gives 0 — the ceiling is the loudest a
        /// curve can reach, by design.
        /// </summary>
        public static int PressureByte(int level, int ceilingVelocity)
        {
            double wanted = AttenuationCentibels(level) - AttenuationCentibels(ClampCeiling(ceilingVelocity));
            double scaled = 127.0 * wanted / FullScaleCentibels;
            return (int)Math.Round(Math.Clamp(scaled, 0.0, 127.0));
        }

        /// <summary>
        /// The level (0..127) a note's aftertouch curve stands at, measured
        /// <paramref name="offsetChronons"/> after the note's own onset.
        ///
        /// <para>The curve runs onset → anchors → note end, exactly as the Velocity /
        /// Aftertouch lane draws it: it starts at the note's own velocity, passes
        /// through each anchor, and holds the last anchor's value to the note's end.
        /// A <see cref="AftertouchSegmentKind.Curve"/> sub-segment uses the same
        /// slope-limited spline the lane draws, so what is heard is what is
        /// drawn.</para>
        /// </summary>
        public static int LevelAt(
            IReadOnlyList<NoteAftertouchAnchor>? anchors,
            IReadOnlyList<AftertouchSegmentKind>? kinds,
            int onsetLevel,
            ulong durationChronons,
            ulong offsetChronons)
        {
            onsetLevel = Math.Clamp(onsetLevel, 0, 127);
            if (anchors == null || anchors.Count == 0 || durationChronons == 0)
                return onsetLevel;

            BuildPoints(anchors, onsetLevel, durationChronons, out double[] xs, out double[] ys);

            double x = Math.Clamp(offsetChronons, 0.0, durationChronons);
            int s = 0;
            while (s + 2 < xs.Length && x > xs[s + 1]) s++;

            var kind = kinds != null && s < kinds.Count ? kinds[s] : AftertouchSegmentKind.Linear;
            double y = kind == AftertouchSegmentKind.Linear
                ? Interpolate(xs[s], ys[s], xs[s + 1], ys[s + 1], x)
                : Spline(xs, ys, s, x);

            return (int)Math.Round(Math.Clamp(y, 0.0, 127.0));
        }

        /// <summary>
        /// True when this note carries a curve at all. A note without one is struck at
        /// its own velocity and receives no pressure.
        /// </summary>
        public static bool HasCurve(ZyNote? note) => note is { AftertouchAnchors.Count: > 0 };

        private static void BuildPoints(
            IReadOnlyList<NoteAftertouchAnchor> anchors,
            int onsetLevel,
            ulong durationChronons,
            out double[] xs,
            out double[] ys)
        {
            int n = anchors.Count + 2;
            xs = new double[n];
            ys = new double[n];
            xs[0] = 0;
            ys[0] = onsetLevel;
            for (int i = 0; i < anchors.Count; i++)
            {
                xs[i + 1] = anchors[i].OffsetChronons;
                ys[i + 1] = anchors[i].Value;
            }
            // The shape holds the last anchor's value to the note's end.
            xs[n - 1] = durationChronons;
            ys[n - 1] = anchors[anchors.Count - 1].Value;
        }

        private static double Interpolate(double x0, double y0, double x1, double y1, double x)
        {
            double dx = x1 - x0;
            if (dx <= 0) return y1;
            double t = Math.Clamp((x - x0) / dx, 0.0, 1.0);
            return y0 + (y1 - y0) * t;
        }

        /// <summary>
        /// The slope-limited cubic the lane draws for a Curve sub-segment
        /// (<c>VelocityAftertouchLane.DrawCatmullRom</c>). The lane computes it in
        /// pixels; every quantity it uses is a ratio or a slope multiplied by the
        /// segment width, so the same arithmetic in chronon/level units yields the
        /// same shape.
        /// </summary>
        private static double Spline(double[] xs, double[] ys, int s, double x)
        {
            double x1 = xs[s], y1 = ys[s], x2 = xs[s + 1], y2 = ys[s + 1];
            double dx = x2 - x1;
            if (dx <= 0) return y2;

            double x0 = s > 0 ? xs[s - 1] : x1;
            double y0 = s > 0 ? ys[s - 1] : y1;
            double x3 = s + 2 < xs.Length ? xs[s + 2] : x2;
            double y3 = s + 2 < ys.Length ? ys[s + 2] : y2;

            bool leftDegen = x0 == x1 && y0 == y1;
            bool rightDegen = x3 == x2 && y3 == y2;
            double slopeLocal = (y2 - y1) / dx;

            double m1 = leftDegen ? slopeLocal : (y2 - y0) / Math.Max(1e-9, x2 - x0);
            double m2 = rightDegen ? slopeLocal : (y3 - y1) / Math.Max(1e-9, x3 - x1);

            double leftNeighborDx = leftDegen ? dx : Math.Max(1e-9, x1 - x0);
            double rightNeighborDx = rightDegen ? dx : Math.Max(1e-9, x3 - x2);
            double blend = Math.Min(1.0, dx / Math.Max(1e-9, 0.5 * (leftNeighborDx + rightNeighborDx)));

            m1 = blend * m1 + (1 - blend) * slopeLocal;
            m2 = blend * m2 + (1 - blend) * slopeLocal;

            if (slopeLocal == 0)
            {
                m1 = 0; m2 = 0;
            }
            else
            {
                if (Math.Sign(m1) != Math.Sign(slopeLocal)) m1 = 0;
                if (Math.Sign(m2) != Math.Sign(slopeLocal)) m2 = 0;
                double alpha = m1 / slopeLocal;
                double beta = m2 / slopeLocal;
                double mag2 = alpha * alpha + beta * beta;
                if (mag2 > 9)
                {
                    double tau = 3.0 / Math.Sqrt(mag2);
                    m1 = tau * alpha * slopeLocal;
                    m2 = tau * beta * slopeLocal;
                }
            }

            double t = Math.Clamp((x - x1) / dx, 0.0, 1.0);
            double t2 = t * t;
            double t3 = t2 * t;
            double h00 = 2 * t3 - 3 * t2 + 1;
            double h10 = t3 - 2 * t2 + t;
            double h01 = -2 * t3 + 3 * t2;
            double h11 = t3 - t2;
            return h00 * y1 + h10 * dx * m1 + h01 * y2 + h11 * dx * m2;
        }
    }
}
