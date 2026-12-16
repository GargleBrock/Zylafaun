using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback
{
    public static class PerformanceTimeConverter
    {
        public static System.TimeSpan TicksToTimeSpan(long ticks, int ppq, int bpm)
        {
            if (ppq <= 0) ppq = 480;
            if (bpm <= 0) bpm = 120;

            double secondsPerTick = (60.0 / bpm) / ppq;
            return System.TimeSpan.FromSeconds(ticks * secondsPerTick);
        }

        public static ScheduledNote FromZyNote(ZyNote note, Composition composition)
        {
            // Chronons are the single source of truth for time. The note's
            // AbsoluteStartTime and MetricChronons are CHRONONS (the composition's
            // measure grid is chronons too), so convert chronons → playback seconds
            // here — this IS the last-step translation. (Do NOT treat chronons as MIDI
            // ticks; that misread scheduled everything years out and only the first
            // onset ever sounded.) ScheduledNote is wall-clock TimeSpan, not a PPQ tick
            // stream, so there is no tick stage in this path.
            int bpm = composition.Tempo > 0 ? composition.Tempo : 120;
            double secondsPerChronon = (60.0 / bpm) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;

            var start = System.TimeSpan.FromSeconds((double)note.AbsoluteStartTime * secondsPerChronon);
            var dur = System.TimeSpan.FromSeconds((double)(note.MetricChronons ?? 0UL) * secondsPerChronon);

            // Velocity is note data (D104): the note's EffectiveVelocity — its
            // Velocity plus the interpreter's SemiologicalOffset — is what sounds.
            return new ScheduledNote(note.Channel, note.MidiNoteNum, note.EffectiveVelocity, start, dur);
        }

        /// <summary>
        /// Converts a ZyNote with chronon-based timing (workspace mode) to a ScheduledNote.
        /// </summary>
        public static ScheduledNote FromZyNoteChronon(ZyNote note, int bpm = 120)
        {
            if (bpm <= 0) bpm = 120;
            double secondsPerChronon = (60.0 / bpm) / (double)ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            var start = System.TimeSpan.FromSeconds((double)note.AbsoluteStartTime * secondsPerChronon);
            var dur = System.TimeSpan.FromSeconds((double)(note.MetricChronons ?? 0UL) * secondsPerChronon);
            return new ScheduledNote(note.Channel, note.MidiNoteNum, note.EffectiveVelocity, start, dur);
        }

        public static IEnumerable<ScheduledNote> FromPitchSequence(
            IEnumerable<int> pitches,
            System.TimeSpan noteDuration,
            int channel = 0,
            int velocity = 80)
        {
            if (noteDuration <= System.TimeSpan.Zero)
                yield break;

            var offset = System.TimeSpan.Zero;

            foreach (var pitch in pitches ?? Enumerable.Empty<int>())
            {
                yield return new ScheduledNote(channel, pitch, velocity, offset, noteDuration);
                offset += noteDuration;
            }
        }
    }
}
