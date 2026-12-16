using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Playback
{
    /// <summary>
    /// What a drag of the cursor across the notes sounds (D543): a note begins to sound
    /// when the cursor, moving later in time, crosses its start, and stops when the cursor
    /// crosses its end. A chain of tied notes is ONE note here, as it is in playback: it
    /// is attacked once, at the start of its first part, and released once, at the end of
    /// its last part; the cursor crossing a place where two tied parts meet does nothing.
    /// The view only sends the steps found here to the player.
    /// </summary>
    public static class CursorDragAudition
    {
        /// <summary>One thing for the player to do: begin a note (<see cref="IsAttack"/>
        /// true) or end it. <see cref="Start"/> is the chronon the note begins at; with
        /// the channel and the pitch it names the note in the held set.
        /// <see cref="Channel"/> is the note's own channel in the composition or the
        /// asset, as it stands on the note; the view finds the sounding channel for it
        /// (<see cref="Midi.StaffMidiNumbers.SoundingChannelOf"/>).</summary>
        public readonly record struct Step(bool IsAttack, int Channel, int Pitch, int Velocity, long Start);

        /// <summary>
        /// The notes the drag is measured against: each chain of tied notes joined into
        /// one note of the chain's whole length (playback's own joining,
        /// <see cref="ScheduledPlaybackService.MergeTiedSegments"/>), and notes without a
        /// length left out. <paramref name="soundingNotes"/> are the sounding notes of the
        /// piece or the asset, a chord's notes among them.
        /// </summary>
        public static List<ZyNote> JoinTiedNotes(IEnumerable<ZyNote>? soundingNotes) =>
            ScheduledPlaybackService.MergeTiedSegments(soundingNotes ?? Enumerable.Empty<ZyNote>())
                .Where(n => n.MetricChronons is > 0)
                .ToList();

        /// <summary>
        /// The steps of one move of the cursor from <paramref name="fromChronon"/> to
        /// <paramref name="toChronon"/> over <paramref name="joinedNotes"/> (from
        /// <see cref="JoinTiedNotes"/>). A note whose start lies in the stretch moved
        /// over is attacked, only when the move runs later in time (moving earlier would
        /// meet a note's end before its start); a held note whose end lies in the stretch
        /// is released. <paramref name="held"/> is the set of notes this drag has sounding;
        /// it is updated here, so a note is never attacked twice or released unattacked.
        /// </summary>
        public static List<Step> StepsCrossed(
            IReadOnlyList<ZyNote> joinedNotes,
            double fromChronon,
            double toChronon,
            ISet<(int Channel, int Pitch, long Start)> held)
        {
            var steps = new List<Step>();
            if (joinedNotes is null || held is null) return steps;

            bool movesLater = toChronon >= fromChronon;
            long min = (long)Math.Floor(Math.Min(fromChronon, toChronon));
            long max = (long)Math.Ceiling(Math.Max(fromChronon, toChronon));

            foreach (var note in joinedNotes)
            {
                if (note?.MetricChronons is not > 0) continue;

                long noteStart = unchecked((long)note.AbsoluteStartTime);
                long noteEnd = noteStart + unchecked((long)note.MetricChronons.Value);

                int channel = note.Channel;
                int pitch = note.MidiNoteNum;
                var key = (channel, pitch, noteStart);

                bool crossedStart = noteStart >= min && noteStart <= max;
                bool crossedEnd = noteEnd >= min && noteEnd <= max;

                if (crossedStart && movesLater && held.Add(key))
                    steps.Add(new Step(true, channel, pitch, Math.Clamp(note.Velocity, 1, 127), noteStart));

                if (crossedEnd && held.Remove(key))
                    steps.Add(new Step(false, channel, pitch, 0, noteStart));
            }

            return steps;
        }
    }
}
