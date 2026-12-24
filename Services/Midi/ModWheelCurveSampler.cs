using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Models.Curves;

namespace Zylafaun.Services.Midi
{
    /// <summary>
    /// Reads a voice's mod wheel curve (D281 fourteenth amendment) as mod wheel values, 0 to
    /// 127, at even steps from the start of the piece: for playback, which is handed the values
    /// when it starts and so never reads a live curve on its own thread, and for an exported
    /// MIDI file. The curve's height 0 to 1, as the lane shows it, is the value 0 to 127.
    /// </summary>
    public static class ModWheelCurveSampler
    {
        /// <summary>
        /// The step the curve is read at: a 32nd of a quarter note, the step an aftertouch
        /// curve is written at in an exported file.
        /// </summary>
        public const ulong StepChronons = ChrononTime.CHRONONS_PER_QUARTER_NOTE / 32;

        /// <summary>The most values one curve is read into: about 31,000 quarter notes.</summary>
        private const long MostValues = 1_000_000;

        /// <summary>The mod wheel value of a curve height of 0 to 1.</summary>
        public static int ValueOf(double height) => (int)Math.Round(Math.Clamp(height, 0.0, 1.0) * 127.0);

        /// <summary>
        /// The curve's value at every step from chronon 0 to <paramref name="totalChronons"/>,
        /// the first at chronon 0. Past the curve's end it holds the value it ended on.
        /// </summary>
        public static int[] Values(Composition composition, IPiecewiseMeteredCurve curve, ulong totalChronons)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (curve == null) throw new ArgumentNullException(nameof(curve));

            long count = Math.Min(MostValues, (long)(totalChronons / StepChronons) + 1);
            var values = new int[Math.Max(1, count)];
            int measureHint = 0;
            int last = ValueOf(curve.Anchors.Count > 0 ? curve.Anchors[0].Y : 0.5);
            for (long i = 0; i < values.Length; i++)
            {
                try
                {
                    var position = StartPositionExHelpers.FromTicks(composition, (ulong)i * StepChronons, ref measureHint);
                    last = ValueOf(curve.Evaluate(position));
                }
                catch { /* a position the curve cannot read keeps the value before it */ }
                values[i] = last;
            }
            return values;
        }

        /// <summary>
        /// Where the value changes: the value at chronon 0, then each step whose value differs
        /// from the one before it.
        /// </summary>
        public static List<(ulong AtChronons, int Value)> Changes(Composition composition, IPiecewiseMeteredCurve curve,
            ulong totalChronons)
        {
            var values = Values(composition, curve, totalChronons);
            var changes = new List<(ulong AtChronons, int Value)>();
            for (int i = 0; i < values.Length; i++)
                if (i == 0 || values[i] != values[i - 1])
                    changes.Add(((ulong)i * StepChronons, values[i]));
            return changes;
        }

        /// <summary>
        /// The voices' mod wheel lanes as playback sends them over MIDI out: each voice that has
        /// a mod wheel curve and a MIDI number, in score order, on its sounding channel, its
        /// curve read up to <paramref name="endChronons"/>. Read on the calling thread, so the
        /// scheduler's thread never reads a live curve. The curves are first fitted to the bars
        /// (<see cref="Composition.FitModWheelCurvesToMeasures"/>).
        /// </summary>
        internal static List<Playback.PlaybackNoteScheduler.ModWheelLane> LanesForPlayback(Composition composition, long endChronons)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            var lanes = new List<Playback.PlaybackNoteScheduler.ModWheelLane>();
            foreach (var (channel, curve) in CurvesByChannel(composition))
                lanes.Add(new Playback.PlaybackNoteScheduler.ModWheelLane(channel, (long)StepChronons,
                    Values(composition, curve, (ulong)Math.Max(0, endChronons))));
            return lanes;
        }

        /// <summary>
        /// The mod wheel curve of each voice that has one and a MIDI number, in score order,
        /// with the sounding channel it goes out on, fitted to the bars
        /// (<see cref="Composition.FitModWheelCurvesToMeasures"/>).
        /// </summary>
        internal static List<(int Channel, IPiecewiseMeteredCurve Curve)> CurvesByChannel(Composition composition)
        {
            var curves = new List<(int Channel, IPiecewiseMeteredCurve Curve)>();
            composition.FitModWheelCurvesToMeasures();
            var soundingChannels = StaffMidiNumbers.SoundingChannels(composition);
            var voices = new List<ChannelMetadata>();
            foreach (var metadata in composition.ChannelMetadata.Values)
                if (metadata.IsSurface && metadata.ModWheelCurve != null) voices.Add(metadata);
            voices.Sort((a, b) =>
            {
                int byOrder = (a.ScoreOrder ?? a.ChannelIndex).CompareTo(b.ScoreOrder ?? b.ChannelIndex);
                return byOrder != 0 ? byOrder : a.ChannelIndex.CompareTo(b.ChannelIndex);
            });
            foreach (var voice in voices)
            {
                if (soundingChannels.TryGetValue(voice.ChannelIndex, out int channel))
                    curves.Add((channel, voice.ModWheelCurve!));
            }
            return curves;
        }

        /// <summary>The curve's mod wheel value at one place; null where the curve cannot be read.</summary>
        internal static int? ValueAt(Composition composition, IPiecewiseMeteredCurve curve, ulong chronon)
        {
            try
            {
                int measureHint = 0;
                return ValueOf(curve.Evaluate(StartPositionExHelpers.FromTicks(composition, chronon, ref measureHint)));
            }
            catch { return null; }
        }
    }
}
